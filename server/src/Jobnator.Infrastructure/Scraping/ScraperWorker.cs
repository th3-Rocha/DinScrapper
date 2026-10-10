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
    private static readonly TimeSpan MinSleep = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan MaxSleep = TimeSpan.FromHours(6);
    private static readonly TimeSpan QuietHoursRecheck = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ErrorRetry = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan CleanupEvery = TimeSpan.FromHours(1);
    private static readonly TimeSpan HealthAlertCooldown = TimeSpan.FromHours(6);

    /// <summary>Per-profile random extra delay (0–20% of the interval), re-rolled after each run.</summary>
    private readonly Dictionary<int, TimeSpan> _jitter = [];
    private DateTimeOffset _lastCleanup = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await StartupAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var manual = new List<int?>();
            while (coordinator.Triggers.TryRead(out var t)) manual.Add(t);
            while (coordinator.WakeSignals.TryRead(out _)) { }

            // Paused and nothing requested: don't touch the database at all (lets Neon suspend).
            TimeSpan? sleep = null;
            try
            {
                if (!coordinator.Paused || manual.Count > 0)
                {
                    var untilNextDue = await RunDueProfilesAsync(manual, stoppingToken);

                    if (clock.GetUtcNow() - _lastCleanup > CleanupEvery)
                    {
                        await CleanupAsync(stoppingToken);
                        _lastCleanup = clock.GetUtcNow();
                    }

                    bool heldByQuietHours;
                    await using (var scope = scopes.CreateAsyncScope())
                        heldByQuietHours = await scope.ServiceProvider.GetRequiredService<NotificationService>().NotifyPendingAsync(stoppingToken);

                    if (!coordinator.Paused)
                    {
                        // Sleep until the next search is due instead of polling the database every minute.
                        sleep = untilNextDue ?? MaxSleep;
                        if (heldByQuietHours && sleep > QuietHoursRecheck) sleep = QuietHoursRecheck;
                        sleep = TimeSpan.FromTicks(Math.Clamp(sleep.Value.Ticks, MinSleep.Ticks, MaxSleep.Ticks));
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Scraper loop error");
                sleep = ErrorRetry;
            }

            coordinator.NextRunAt = sleep is { } s ? clock.GetUtcNow() + s : null;
            if (sleep is null) logger.LogInformation("Scraper paused: waiting for resume or a manual search");

            // Wake up when the next search is due, on a manual trigger, or when profiles/settings change.
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            try
            {
                await Task.WhenAny(
                    coordinator.Triggers.WaitToReadAsync(wait.Token).AsTask(),
                    coordinator.WakeSignals.WaitToReadAsync(wait.Token).AsTask(),
                    Task.Delay(sleep ?? Timeout.InfiniteTimeSpan, wait.Token));
            }
            finally
            {
                await wait.CancelAsync();
            }
        }
    }

    /// <returns>Time until the next scheduled run of any enabled profile; null when there is none.</returns>
    private async Task<TimeSpan?> RunDueProfilesAsync(List<int?> manual, CancellationToken ct)
    {
        List<SearchProfile> profiles;
        Dictionary<int, DateTimeOffset> lastStarts;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();
            profiles = await db.Profiles.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct);
            lastStarts = await db.ScrapeRuns
                .Where(r => r.ProfileId != null)
                .GroupBy(r => r.ProfileId!.Value)
                .Select(g => new { g.Key, Last = g.Max(r => r.StartedAt) })
                .ToDictionaryAsync(x => x.Key, x => x.Last, ct);
        }

        var runAll = manual.Contains(null);
        TimeSpan? next = null;
        foreach (var profile in profiles)
        {
            var now = clock.GetUtcNow();
            var interval = TimeSpan.FromMinutes(Math.Max(5, profile.IntervalMinutes));
            var dueIn = lastStarts.TryGetValue(profile.Id, out var last)
                ? last + interval + _jitter.GetValueOrDefault(profile.Id) - now
                : TimeSpan.Zero;

            var requested = runAll && profile.Enabled || manual.Contains(profile.Id);
            var due = profile.Enabled && !coordinator.Paused && dueIn <= TimeSpan.Zero;
            if (requested || due)
            {
                await RunProfileAsync(profile, ct);
                _jitter[profile.Id] = TimeSpan.FromSeconds(Random.Shared.Next(0, (int)(interval.TotalSeconds * 0.2) + 1));
                dueIn = interval + _jitter[profile.Id];
            }

            if (profile.Enabled && (next is null || dueIn < next)) next = dueIn;
        }
        return next;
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

    /// <summary>Loads the pause flag and closes runs that a restart left as "running".</summary>
    private async Task StartupAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();
            coordinator.Paused = await db.Settings.AsNoTracking().Select(s => s.ScraperPaused).SingleAsync(ct);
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
            logger.LogError(ex, "Scraper startup check failed");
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
