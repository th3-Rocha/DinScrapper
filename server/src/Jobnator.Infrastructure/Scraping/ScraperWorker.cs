using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Notifications;
using Jobnator.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jobnator.Infrastructure.Scraping;

/// <summary>
/// Schedules scrapes per profile, handles manual triggers, sends notifications and health alerts,
/// and cleans up old data. Scheduling is based on <see cref="ScrapeRun"/> history in the database,
/// so a dyno restart doesn't reset the schedule (an overdue run starts right away).
/// </summary>
public sealed class ScraperWorker(
    IServiceScopeFactory scopes,
    ScrapeCoordinator coordinator,
    TimeProvider clock,
    ILogger<ScraperWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan CleanupEvery = TimeSpan.FromHours(1);
    private static readonly TimeSpan HealthAlertCooldown = TimeSpan.FromHours(6);

    /// <summary>Per-profile random extra delay (0–20% of the interval), re-rolled after each run.</summary>
    private readonly Dictionary<int, TimeSpan> _jitter = [];
    private DateTimeOffset _lastCleanup = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await MarkInterruptedRunsAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var manual = new List<int?>();
                while (coordinator.Triggers.TryRead(out var t)) manual.Add(t);

                await RunDueProfilesAsync(manual, stoppingToken);

                if (clock.GetUtcNow() - _lastCleanup > CleanupEvery)
                {
                    await CleanupAsync(stoppingToken);
                    _lastCleanup = clock.GetUtcNow();
                }

                // Quiet hours may have ended since the last run: flush pending notifications.
                await using (var scope = scopes.CreateAsyncScope())
                    await scope.ServiceProvider.GetRequiredService<NotificationService>().NotifyPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Scraper loop error");
            }

            // Wake up on the next tick or as soon as a manual trigger arrives.
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            wait.CancelAfter(Tick);
            try { await coordinator.Triggers.WaitToReadAsync(wait.Token); }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) { }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task RunDueProfilesAsync(List<int?> manual, CancellationToken ct)
    {
        List<SearchProfile> profiles;
        Dictionary<int, DateTimeOffset> lastStarts;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();
            profiles = await db.Profiles.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct);
            // A profile is due when its oldest-run board is due, so all its boards stay in step.
            lastStarts = await db.ScrapeRuns
                .Where(r => r.ProfileId != null)
                .GroupBy(r => r.ProfileId!.Value)
                .Select(g => new { g.Key, Last = g.Max(r => r.StartedAt) })
                .ToDictionaryAsync(x => x.Key, x => x.Last, ct);
        }

        var runAll = manual.Contains(null);
        var now = clock.GetUtcNow();
        foreach (var profile in profiles)
        {
            var requested = runAll && profile.Enabled || manual.Contains(profile.Id);
            var interval = TimeSpan.FromMinutes(Math.Max(5, profile.IntervalMinutes));
            var jitter = _jitter.GetValueOrDefault(profile.Id);
            var due = profile.Enabled && (!lastStarts.TryGetValue(profile.Id, out var last) || now - last >= interval + jitter);
            if (!requested && !due) continue;

            await RunProfileAsync(profile, ct);
            _jitter[profile.Id] = TimeSpan.FromSeconds(Random.Shared.Next(0, (int)(interval.TotalSeconds * 0.2) + 1));
        }
    }

    private async Task RunProfileAsync(SearchProfile profile, CancellationToken ct)
    {
        coordinator.SetRunning(profile.Id);
        try
        {
            var sources = profile.Sources.Count > 0 ? profile.Sources.Distinct().ToList() : [JobSource.LinkedIn];
            foreach (var source in sources)
            {
                await using var scope = scopes.CreateAsyncScope();
                var run = await scope.ServiceProvider.GetRequiredService<ScrapeService>().RunAsync(profile, source, ct);
                var notifications = scope.ServiceProvider.GetRequiredService<NotificationService>();
                await notifications.NotifyPendingAsync(ct);
                await CheckHealthAsync(scope.ServiceProvider, profile, run, notifications, ct);
            }
        }
        finally
        {
            coordinator.SetIdle();
        }
    }

    private async Task CheckHealthAsync(IServiceProvider services, SearchProfile profile, ScrapeRun latest, NotificationService notifications, CancellationToken ct)
    {
        if (IsHealthy(latest)) return;

        var db = services.GetRequiredService<JobnatorDbContext>();
        var settings = await db.Settings.SingleAsync(ct);
        var threshold = Math.Max(1, settings.HealthAlertThreshold);
        var recent = await db.ScrapeRuns.AsNoTracking()
            .Where(r => r.ProfileId == profile.Id && r.Source == latest.Source && r.Status != ScrapeRunStatus.Running)
            .OrderByDescending(r => r.StartedAt).Take(threshold).ToListAsync(ct);

        if (recent.Count < threshold || recent.Any(IsHealthy)) return;
        var now = clock.GetUtcNow();
        if (settings.LastHealthAlertAt is { } lastAlert && now - lastAlert < HealthAlertCooldown) return;

        var reasons = latest.Source + ": " + string.Join(", ", recent.Select(r => r.ParseErrors > 0 && r.Status == ScrapeRunStatus.Ok ? "parse" : r.Status.ToString().ToLowerInvariant()).Distinct());
        await notifications.SendHealthAlertAsync(recent.Count, reasons, ct);
        settings.LastHealthAlertAt = now;
        await db.SaveChangesAsync(ct);
        logger.LogWarning("Health alert sent: {Count} unhealthy runs ({Reasons})", recent.Count, reasons);
    }

    /// <summary>A run is unhealthy if it failed, found nothing, or could parse at most half of the new postings.</summary>
    public static bool IsHealthy(ScrapeRun run)
    {
        if (run.Status != ScrapeRunStatus.Ok) return false;
        var fetched = run.CardsFound - run.Skipped;
        return run.ParseErrors == 0 || run.ParseErrors * 2 < fetched;
    }

    private async Task MarkInterruptedRunsAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();
            var now = clock.GetUtcNow();
            var count = await db.ScrapeRuns.Where(r => r.Status == ScrapeRunStatus.Running)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, ScrapeRunStatus.Error)
                    .SetProperty(r => r.ErrorMessage, "Interrupted by a server restart.")
                    .SetProperty(r => r.FinishedAt, now), ct);
            if (count > 0) logger.LogInformation("Marked {Count} interrupted run(s)", count);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not mark interrupted runs");
        }
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();
        var settings = await db.Settings.AsNoTracking().SingleAsync(ct);
        var now = clock.GetUtcNow();

        var jobCutoff = now.AddDays(-Math.Max(1, settings.RetentionDays));
        var expired = db.Jobs.Where(j => j.ScrapedAt < jobCutoff && j.Status != JobStatus.Saved && j.Status != JobStatus.Applied);

        // Boards keep listing a job for days: remember deleted ones so they don't come back as "new".
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO seen_postings (source, external_id, reason, seen_at)
            SELECT source, external_id, 'expired', {now} FROM jobs
            WHERE scraped_at < {jobCutoff} AND status NOT IN ({(int)JobStatus.Saved}, {(int)JobStatus.Applied})
            ON CONFLICT DO NOTHING
            """, ct);
        var jobs = await expired.ExecuteDeleteAsync(ct);

        // Longer than any board's listing window (Himalayas: 7 days).
        var seenCutoff = now.AddDays(-Math.Max(14, settings.RetentionDays));
        var seen = await db.SeenPostings.Where(s => s.SeenAt < seenCutoff).ExecuteDeleteAsync(ct);

        var runCutoff = now.AddDays(-30);
        var runs = await db.ScrapeRuns.Where(r => r.StartedAt < runCutoff).ExecuteDeleteAsync(ct);

        if (jobs + seen + runs > 0)
            logger.LogInformation("Cleanup: removed {Jobs} old job(s), {Seen} seen posting(s), {Runs} old run(s)", jobs, seen, runs);
    }
}
