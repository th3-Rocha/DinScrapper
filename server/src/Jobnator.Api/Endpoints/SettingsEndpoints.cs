using Jobnator.Api.Contracts;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Persistence;
using Jobnator.Infrastructure.Scraping;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Api.Endpoints;

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/settings").WithTags("Settings");

        g.MapGet("/", async (JobnatorDbContext db, CancellationToken ct) =>
            Results.Ok((await db.Settings.AsNoTracking().SingleAsync(ct)).ToDto()));

        g.MapPut("/", async (SettingsDto req, JobnatorDbContext db, ScrapeCoordinator coordinator, CancellationToken ct) =>
        {
            var errors = Validation.Settings(req);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var s = await db.Settings.SingleAsync(ct);
            Apply(s, req);
            await db.SaveChangesAsync(ct);

            // The worker keeps the flag in memory; wake it so pausing/resuming takes effect right away.
            coordinator.Paused = s.ScraperPaused;
            coordinator.Wake();
            return Results.Ok(s.ToDto());
        });
    }

    public static void Apply(AppSettings s, SettingsDto req)
    {
        s.Language = SupportedLanguages.All.First(l => l.Equals(req.Language, StringComparison.OrdinalIgnoreCase));
        s.ScraperPaused = req.ScraperPaused;
        s.RetentionDays = req.RetentionDays;
        s.NotificationMode = req.NotificationMode;
        s.NotifyLanguages = (req.NotifyLanguages ?? []).Distinct().ToList();
        s.NotifyWorkplaceTypes = (req.NotifyWorkplaceTypes ?? []).Distinct().ToList();
        s.NotifySources = (req.NotifySources ?? []).Distinct().ToList();
        s.NotifyMinMatchScore = req.NotifyMinMatchScore;
        s.NotifyMaxApplicants = req.NotifyMaxApplicants;
        s.NotifyEasyApplyOnly = req.NotifyEasyApplyOnly;
        s.TimeZone = req.TimeZone;
        s.QuietHoursStart = string.IsNullOrEmpty(req.QuietHoursStart) ? null : TimeOnly.ParseExact(req.QuietHoursStart, "HH:mm");
        s.QuietHoursEnd = string.IsNullOrEmpty(req.QuietHoursEnd) ? null : TimeOnly.ParseExact(req.QuietHoursEnd, "HH:mm");
        s.HighlightKeywords = (req.HighlightKeywords ?? []).Select(k => k.Trim()).Where(k => k.Length > 0).Distinct().ToList();
        s.HealthAlertThreshold = req.HealthAlertThreshold;
    }
}
