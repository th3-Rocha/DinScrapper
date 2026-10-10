using Jobnator.Api.Contracts;
using Jobnator.Infrastructure.Persistence;
using Jobnator.Infrastructure.Scraping;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Api.Endpoints;

public static class ScrapeEndpoints
{
    public static void MapScrapeEndpoints(this IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/scrape-runs").WithTags("Scraper");

        g.MapPost("/", async (TriggerScrapeRequest? req, ScrapeCoordinator coordinator, JobnatorDbContext db, CancellationToken ct) =>
        {
            if (req?.ProfileId is { } pid && !await db.Profiles.AnyAsync(p => p.Id == pid, ct)) return Results.NotFound();
            coordinator.Trigger(req?.ProfileId);
            return Results.Accepted("/api/v1/scrape-runs/current", new { queued = true, alreadyRunning = coordinator.IsRunning });
        });

        g.MapGet("/", async (JobnatorDbContext db, int? profileId, int? limit, CancellationToken ct) =>
        {
            var query = db.ScrapeRuns.AsNoTracking().Include(r => r.Profile).AsQueryable();
            if (profileId is not null) query = query.Where(r => r.ProfileId == profileId);
            var runs = await query.OrderByDescending(r => r.StartedAt).Take(Math.Clamp(limit ?? 20, 1, 100)).ToListAsync(ct);
            return Results.Ok(runs.Select(r => r.ToDto()));
        });

        g.MapGet("/current", async (ScrapeCoordinator coordinator, JobnatorDbContext db, CancellationToken ct) =>
        {
            var last = await db.ScrapeRuns.AsNoTracking().Include(r => r.Profile).OrderByDescending(r => r.StartedAt).FirstOrDefaultAsync(ct);
            return Results.Ok(new ScraperStatusDto(coordinator.IsRunning, coordinator.RunningProfileId, last?.ToDto(),
                coordinator.Paused, coordinator.Paused ? null : coordinator.NextRunAt));
        });

        api.MapGet("/snapshots", async (JobnatorDbContext db, CancellationToken ct) =>
                Results.Ok(await db.FailedPageSnapshots.AsNoTracking().OrderByDescending(s => s.CapturedAt)
                    .Select(s => new SnapshotDto(s.Id, s.ScrapeRunId, s.Url, s.Reason, s.CapturedAt)).ToListAsync(ct)))
            .WithTags("Scraper");

        api.MapGet("/snapshots/{id:int}", async (int id, JobnatorDbContext db, CancellationToken ct) =>
                await db.FailedPageSnapshots.FindAsync([id], ct) is { } s ? Results.Content(s.Html, "text/plain; charset=utf-8") : Results.NotFound())
            .WithTags("Scraper");
    }
}
