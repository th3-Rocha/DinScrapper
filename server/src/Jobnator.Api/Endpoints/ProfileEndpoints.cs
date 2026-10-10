using Jobnator.Api.Contracts;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Persistence;
using Jobnator.Infrastructure.Scraping;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Api.Endpoints;

public static class ProfileEndpoints
{
    public static void MapProfileEndpoints(this IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/profiles").WithTags("Profiles");

        g.MapGet("/", async (JobnatorDbContext db, CancellationToken ct) =>
            Results.Ok((await db.Profiles.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct)).Select(p => p.ToDto())));

        g.MapGet("/{id:int}", async (int id, JobnatorDbContext db, CancellationToken ct) =>
            await db.Profiles.FindAsync([id], ct) is { } p ? Results.Ok(p.ToDto()) : Results.NotFound());

        g.MapPost("/", async (ProfileRequest req, JobnatorDbContext db, ScrapeCoordinator coordinator, CancellationToken ct) =>
        {
            var errors = Validation.Profile(req);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var profile = new SearchProfile();
            profile.Apply(req);
            db.Profiles.Add(profile);
            await db.SaveChangesAsync(ct);
            coordinator.Wake();
            return Results.Created($"/api/v1/profiles/{profile.Id}", profile.ToDto());
        });

        g.MapPut("/{id:int}", async (int id, ProfileRequest req, JobnatorDbContext db, ScrapeCoordinator coordinator, CancellationToken ct) =>
        {
            var profile = await db.Profiles.FindAsync([id], ct);
            if (profile is null) return Results.NotFound();
            var errors = Validation.Profile(req);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            profile.Apply(req);
            await db.SaveChangesAsync(ct);
            coordinator.Wake();
            return Results.Ok(profile.ToDto());
        });

        g.MapDelete("/{id:int}", async (int id, JobnatorDbContext db, CancellationToken ct) =>
        {
            var deleted = await db.Profiles.Where(p => p.Id == id).ExecuteDeleteAsync(ct);
            return deleted > 0 ? Results.NoContent() : Results.NotFound();
        });
    }
}
