using Jobnator.Api.Contracts;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Persistence;
using Jobnator.Infrastructure.Scraping;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Api.Endpoints;

/// <summary>Export / import of settings, profiles and rules (not jobs) as JSON.</summary>
public static class BackupEndpoints
{
    public static void MapBackupEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/export", async (JobnatorDbContext db, CancellationToken ct) =>
        {
            var profiles = await db.Profiles.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct);
            var names = profiles.ToDictionary(p => p.Id, p => p.Name);
            var rules = await db.Rules.AsNoTracking().OrderBy(r => r.Id).ToListAsync(ct);
            var settings = await db.Settings.AsNoTracking().SingleAsync(ct);

            return Results.Ok(new BackupDto(1, settings.ToDto(), profiles.Select(p => p.ToRequest()).ToList(),
                rules.Select(r => new BackupRule(r.Target, r.MatchType, r.Value, r.Action, r.Enabled,
                    r.ProfileId is { } id ? names.GetValueOrDefault(id) : null)).ToList()));
        }).WithTags("Backup");

        // Merges: settings are replaced, profiles matched by name are updated, missing rules are added.
        api.MapPost("/import", async (BackupDto backup, JobnatorDbContext db, ScrapeCoordinator coordinator, CancellationToken ct) =>
        {
            if (backup.Version != 1) return Results.ValidationProblem(new Dictionary<string, string[]> { ["version"] = ["Unsupported backup version."] });
            var errors = Validation.Settings(backup.Settings);
            foreach (var p in backup.Profiles) foreach (var e in Validation.Profile(p)) errors[$"profiles.{p.Name}.{e.Key}"] = e.Value;
            foreach (var r in backup.Rules) foreach (var e in Validation.Rule(r.Target, r.MatchType, r.Value)) errors[$"rules.{r.Value}.{e.Key}"] = e.Value;
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            SettingsEndpoints.Apply(await db.Settings.SingleAsync(ct), backup.Settings);

            var profiles = await db.Profiles.ToListAsync(ct);
            foreach (var req in backup.Profiles)
            {
                var profile = profiles.FirstOrDefault(p => p.Name.Equals(req.Name.Trim(), StringComparison.OrdinalIgnoreCase));
                if (profile is null)
                {
                    profile = new SearchProfile();
                    db.Profiles.Add(profile);
                    profiles.Add(profile);
                }
                profile.Apply(req);
            }
            await db.SaveChangesAsync(ct);

            var existing = await db.Rules.ToListAsync(ct);
            var added = 0;
            foreach (var r in backup.Rules)
            {
                var profileId = r.ProfileName is null ? null : profiles.FirstOrDefault(p => p.Name == r.ProfileName)?.Id;
                if (existing.Any(e => e.Target == r.Target && e.MatchType == r.MatchType && e.Action == r.Action && e.ProfileId == profileId &&
                                      e.Value.Equals(r.Value, StringComparison.OrdinalIgnoreCase)))
                    continue;
                db.Rules.Add(new FilterRule { Target = r.Target, MatchType = r.MatchType, Value = r.Value.Trim(), Action = r.Action, Enabled = r.Enabled, ProfileId = profileId });
                added++;
            }
            await db.SaveChangesAsync(ct);

            coordinator.Paused = backup.Settings.ScraperPaused;
            coordinator.Wake();
            return Results.Ok(new { profiles = backup.Profiles.Count, rulesAdded = added });
        }).WithTags("Backup");
    }
}
