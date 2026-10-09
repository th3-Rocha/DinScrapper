using Jobnator.Api.Contracts;
using Jobnator.Core.Domain;
using Jobnator.Core.Rules;
using Jobnator.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Api.Endpoints;

public static class RuleEndpoints
{
    public static void MapRuleEndpoints(this IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/rules").WithTags("Rules");

        g.MapGet("/", async (JobnatorDbContext db, CancellationToken ct) =>
            Results.Ok((await db.Rules.AsNoTracking().OrderBy(r => r.Target).ThenBy(r => r.Value).ToListAsync(ct)).Select(r => r.ToDto())));

        g.MapPost("/", async (RuleRequest req, JobnatorDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var errors = await ValidateAsync(req, db, ct);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var rule = new FilterRule
            {
                Target = req.Target, MatchType = req.MatchType, Value = req.Value.Trim(), Action = req.Action,
                ProfileId = req.ProfileId, Enabled = req.Enabled, CreatedAt = clock.GetUtcNow(),
            };
            db.Rules.Add(rule);
            await db.SaveChangesAsync(ct);
            await JobEndpoints.ApplyRuleToStoredJobsAsync(db, rule, clock.GetUtcNow(), ct);
            return Results.Created($"/api/v1/rules/{rule.Id}", rule.ToDto());
        });

        g.MapPut("/{id:int}", async (int id, RuleRequest req, JobnatorDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var rule = await db.Rules.FindAsync([id], ct);
            if (rule is null) return Results.NotFound();
            var errors = await ValidateAsync(req, db, ct);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            rule.Target = req.Target;
            rule.MatchType = req.MatchType;
            rule.Value = req.Value.Trim();
            rule.Action = req.Action;
            rule.ProfileId = req.ProfileId;
            rule.Enabled = req.Enabled;
            await db.SaveChangesAsync(ct);
            await JobEndpoints.ApplyRuleToStoredJobsAsync(db, rule, clock.GetUtcNow(), ct);
            return Results.Ok(rule.ToDto());
        });

        g.MapDelete("/{id:int}", async (int id, JobnatorDbContext db, CancellationToken ct) =>
        {
            var deleted = await db.Rules.Where(r => r.Id == id).ExecuteDeleteAsync(ct);
            return deleted > 0 ? Results.NoContent() : Results.NotFound();
        });

        // Dry run against stored jobs: "how many would this rule catch?"
        g.MapPost("/test", async (RuleTestRequest req, JobnatorDbContext db, CancellationToken ct) =>
        {
            var errors = Validation.Rule(req.Target, req.MatchType, req.Value);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var rule = new FilterRule { Target = req.Target, MatchType = req.MatchType, Value = req.Value, Enabled = true };
            var jobs = await db.Jobs.AsNoTracking().OrderByDescending(j => j.ScrapedAt).Take(500)
                .Select(j => new { j.Title, j.Company, j.Location, j.Description }).ToListAsync(ct);
            var matches = jobs.Where(j => RuleEngine.Matches(rule, new RuleSubject(j.Title, j.Company, j.Location, j.Description))).ToList();
            return Results.Ok(new RuleTestResponse(jobs.Count, matches.Count, matches.Take(5).Select(j => $"{j.Title} — {j.Company}").ToList()));
        });
    }

    private static async Task<Dictionary<string, string[]>> ValidateAsync(RuleRequest req, JobnatorDbContext db, CancellationToken ct)
    {
        var errors = Validation.Rule(req.Target, req.MatchType, req.Value);
        if (!Enum.IsDefined(req.Action)) errors["action"] = ["Invalid action."];
        if (req.ProfileId is { } pid && !await db.Profiles.AnyAsync(p => p.Id == pid, ct)) errors["profileId"] = ["Profile not found."];
        return errors;
    }
}
