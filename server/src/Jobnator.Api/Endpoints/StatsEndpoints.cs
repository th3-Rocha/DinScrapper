using Jobnator.Api.Contracts;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Api.Endpoints;

public static class StatsEndpoints
{
    public static void MapStatsEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/stats", async (JobnatorDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow();
            var since14 = now.AddDays(-14);
            var since7 = now.AddDays(-7);
            var since24h = now.AddHours(-24);

            var scraped = await db.Jobs.AsNoTracking().Where(j => j.ScrapedAt >= since14).Select(j => j.ScrapedAt).ToListAsync(ct);
            var perDay = scraped.GroupBy(d => DateOnly.FromDateTime(d.UtcDateTime))
                .OrderBy(g => g.Key).Select(g => new DayCount(g.Key, g.Count())).ToList();

            var topCompanies = (await db.Jobs.AsNoTracking().Where(j => j.Status != JobStatus.Hidden)
                    .GroupBy(j => j.Company).Select(g => new { Company = g.Key, Count = g.Count() })
                    .OrderByDescending(c => c.Count).Take(10).ToListAsync(ct))
                .Select(c => new CompanyCount(c.Company, c.Count)).ToList();

            var runs = await db.ScrapeRuns.AsNoTracking().Include(r => r.Profile).Where(r => r.StartedAt >= since7)
                .OrderByDescending(r => r.StartedAt).ToListAsync(ct);
            var reasons = runs.SelectMany(r => r.FilteredByReason)
                .GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => g.Sum(kv => kv.Value));

            return Results.Ok(new StatsDto(
                perDay, topCompanies, reasons, await JobEndpoints.CountsAsync(db, ct),
                runs.Count(r => r.StartedAt >= since24h), runs.Where(r => r.StartedAt >= since24h).Sum(r => r.New),
                runs.FirstOrDefault()?.ToDto()));
        }).WithTags("Stats");
    }
}
