using System.Text.RegularExpressions;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Jobnator.Infrastructure.Notifications;

public sealed partial class NotificationService(JobnatorDbContext db, IPushClient push, TimeProvider clock, ILogger<NotificationService> logger)
{
    /// <summary>Pending jobs older than this are never pushed (e.g. after long quiet hours).</summary>
    private static readonly TimeSpan MaxPendingAge = TimeSpan.FromHours(24);

    /// <summary>Pushes every job that hasn't been handled yet, honoring language filter, quiet hours and mode.</summary>
    /// <returns>True when jobs are waiting for quiet hours to end.</returns>
    public async Task<bool> NotifyPendingAsync(CancellationToken ct)
    {
        var held = false;
        var settings = await db.Settings.SingleAsync(ct);
        var now = clock.GetUtcNow();
        var pending = await db.Jobs.Where(j => j.NotifiedAt == null).OrderBy(j => j.ScrapedAt).ToListAsync(ct);
        if (pending.Count == 0) return false;

        var eligible = new List<Job>();
        foreach (var job in pending)
        {
            var wanted = ShouldNotify(job, settings);
            if (!wanted || now - job.ScrapedAt > MaxPendingAge) job.NotifiedAt = now;
            else eligible.Add(job);
        }

        if (eligible.Count > 0 && IsQuietTime(settings, now))
        {
            held = true;
        }
        else if (eligible.Count > 0)
        {
            var devices = await db.Devices.Where(d => d.NotificationsEnabled).ToListAsync(ct);
            var messages = devices.SelectMany(d => BuildJobMessages(d, eligible, settings.NotificationMode)).ToList();
            if (messages.Count > 0) await SendAndPruneAsync(messages, ct);
            foreach (var job in eligible) job.NotifiedAt = now;
            logger.LogInformation("Notified {Jobs} job(s) to {Devices} device(s)", eligible.Count, devices.Count);
        }

        await db.SaveChangesAsync(ct);
        return held;
    }

    /// <summary>The user's notification filters: which kinds of jobs deserve a push.</summary>
    public static bool ShouldNotify(Job job, AppSettings s) =>
        job.Status == JobStatus.New &&
        (s.NotifyLanguages.Count == 0 || s.NotifyLanguages.Contains(job.Language)) &&
        (s.NotifyWorkplaceTypes.Count == 0 || s.NotifyWorkplaceTypes.Contains(job.WorkplaceType)) &&
        (s.NotifySources.Count == 0 || s.NotifySources.Contains(job.Source)) &&
        job.MatchScore >= s.NotifyMinMatchScore &&
        (s.NotifyMaxApplicants is not { } max || job.ApplicantCount is null || job.ApplicantCount <= max) &&
        (!s.NotifyEasyApplyOnly || job.IsEasyApply);

    public async Task SendHealthAlertAsync(int failedRuns, string reasons, CancellationToken ct)
    {
        var devices = await db.Devices.Where(d => d.NotificationsEnabled).ToListAsync(ct);
        var messages = devices.Select(d =>
        {
            var t = PushTexts.For(d.Language);
            return new PushMessage(d.PushToken, t.HealthTitle, string.Format(t.HealthBody, failedRuns, reasons), new { type = "health" });
        }).ToList();
        if (messages.Count > 0) await SendAndPruneAsync(messages, ct);
    }

    public async Task SendTestAsync(Device device, CancellationToken ct)
    {
        var t = PushTexts.For(device.Language);
        await SendAndPruneAsync([new PushMessage(device.PushToken, t.TestTitle, t.TestBody, new { type = "test" })], ct);
    }

    public static bool IsQuietTime(AppSettings settings, DateTimeOffset utcNow)
    {
        if (settings.QuietHoursStart is not { } start || settings.QuietHoursEnd is not { } end || start == end) return false;

        TimeZoneInfo tz;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone); }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { tz = TimeZoneInfo.Utc; }

        var local = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, tz).DateTime);
        // Ranges like 23:00–08:00 wrap around midnight.
        return start < end ? local >= start && local < end : local >= start || local < end;
    }

    private static IEnumerable<PushMessage> BuildJobMessages(Device device, List<Job> jobs, NotificationMode mode)
    {
        var t = PushTexts.For(device.Language);

        if (mode == NotificationMode.Digest && jobs.Count > 1)
        {
            var lines = jobs.Take(4).Select(j => $"• {j.Title} — {j.Company}").ToList();
            if (jobs.Count > 4) lines.Add(string.Format(t.AndMore, jobs.Count - 4));
            yield return new PushMessage(device.PushToken, string.Format(t.NewJobsTitle, jobs.Count), string.Join('\n', lines), new { type = "digest" });
            yield break;
        }

        foreach (var job in jobs)
        {
            var meta = new[]
            {
                job.Company,
                t.Workplace(job.WorkplaceType),
                job.ApplicantCount is { } n ? string.Format(t.Applicants, n > 200 ? "200+" : n.ToString()) : "",
            }.Where(s => s.Length > 0);

            var snippet = Whitespace().Replace(job.Description, " ").Trim();
            if (snippet.Length > 100) snippet = snippet[..100] + "…";

            yield return new PushMessage(
                device.PushToken,
                string.Format(t.NewJobTitle, job.Title),
                string.Join(" · ", meta) + (snippet.Length > 0 ? "\n" + snippet : ""),
                new { type = "job", jobId = job.Id, url = job.Url },
                CategoryId: "job");
        }
    }

    private async Task SendAndPruneAsync(IReadOnlyList<PushMessage> messages, CancellationToken ct)
    {
        var dead = await push.SendAsync(messages, ct);
        if (dead.Count == 0) return;

        // Uninstalled app / expired token: stop sending to it.
        await db.Devices.Where(d => dead.Contains(d.PushToken))
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.NotificationsEnabled, false), ct);
        logger.LogWarning("Disabled {Count} device(s) that are no longer registered", dead.Count);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
