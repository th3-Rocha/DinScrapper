using Jobnator.Api.Contracts;
using Jobnator.Core.Domain;
using Jobnator.Core.Rules;
using Jobnator.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Api.Endpoints;

public static class JobEndpoints
{
    public static void MapJobEndpoints(this IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/jobs").WithTags("Jobs");

        g.MapGet("/", async (
            JobnatorDbContext db, string? status, string? language, string? workplace, int? profileId,
            string? q, string? sort, string? cursor, int? limit, string? source, CancellationToken ct) =>
        {
            var query = db.Jobs.AsNoTracking().AsQueryable();

            var statuses = ParseEnums<JobStatus>(status);
            query = statuses.Count > 0 ? query.Where(j => statuses.Contains(j.Status)) : query.Where(j => j.Status != JobStatus.Hidden);

            var languages = ParseEnums<JobLanguage>(language);
            if (languages.Count > 0) query = query.Where(j => languages.Contains(j.Language));

            var workplaces = ParseEnums<WorkplaceType>(workplace);
            if (workplaces.Count > 0) query = query.Where(j => workplaces.Contains(j.WorkplaceType));

            if (profileId is not null) query = query.Where(j => j.ProfileId == profileId);

            var sources = ParseEnums<JobSource>(source);
            if (sources.Count > 0) query = query.Where(j => sources.Contains(j.Source));

            if (!string.IsNullOrWhiteSpace(q))
            {
                var pattern = $"%{q.Trim()}%";
                query = query.Where(j => EF.Functions.ILike(j.Title, pattern) || EF.Functions.ILike(j.Company, pattern) || EF.Functions.ILike(j.Location, pattern));
            }

            query = sort switch
            {
                "posted" => query.OrderByDescending(j => j.PostedAt).ThenByDescending(j => j.Id),
                "applicants" => query.OrderBy(j => j.ApplicantCount ?? int.MaxValue).ThenByDescending(j => j.Id),
                "score" => query.OrderByDescending(j => j.MatchScore).ThenByDescending(j => j.Id),
                _ => query.OrderByDescending(j => j.ScrapedAt).ThenByDescending(j => j.Id),
            };

            var take = Math.Clamp(limit ?? 30, 1, 100);
            var offset = int.TryParse(cursor, out var c) && c > 0 ? c : 0;
            var items = await query.Skip(offset).Take(take + 1).ToListAsync(ct);
            var next = items.Count > take ? (offset + take).ToString() : null;

            return Results.Ok(new Page<JobSummaryDto>(items.Take(take).Select(j => j.ToSummary()).ToList(), next));
        });

        g.MapGet("/counts", async (JobnatorDbContext db, CancellationToken ct) => Results.Ok(await CountsAsync(db, ct)));

        g.MapGet("/{id:int}", async (int id, JobnatorDbContext db, CancellationToken ct) =>
            await db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, ct) is { } job
                ? Results.Ok(new JobDetailDto(job.ToSummary(), job.Description))
                : Results.NotFound());

        g.MapPatch("/{id:int}", async (int id, UpdateJobRequest req, JobnatorDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var job = await db.Jobs.FindAsync([id], ct);
            if (job is null) return Results.NotFound();

            if (req.Status is { } status && status != job.Status)
            {
                if (!Enum.IsDefined(status)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["status"] = ["Invalid status."] });
                job.Status = status;
                job.StatusChangedAt = clock.GetUtcNow();
                job.NotifiedAt ??= clock.GetUtcNow(); // acted on already: no push needed
            }
            if (req.Note is not null) job.Note = req.Note.Length == 0 ? null : req.Note[..Math.Min(4000, req.Note.Length)];

            await db.SaveChangesAsync(ct);
            return Results.Ok(job.ToSummary());
        });

        // "Block this company / word": creates a rule and applies it to jobs already stored.
        g.MapPost("/{id:int}/block", async (int id, BlockJobRequest req, JobnatorDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var job = await db.Jobs.FindAsync([id], ct);
            if (job is null) return Results.NotFound();
            if (req.Action == RuleAction.Allow)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["action"] = ["Use drop or hide."] });

            var (matchType, value) = req.Target switch
            {
                RuleTarget.Company => (RuleMatchType.Exact, string.IsNullOrWhiteSpace(req.Value) ? job.Company : req.Value.Trim()),
                _ => (RuleMatchType.WholeWord, req.Value?.Trim() ?? ""),
            };
            var errors = Validation.Rule(req.Target, matchType, value);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var rule = new FilterRule { Target = req.Target, MatchType = matchType, Value = value, Action = req.Action, CreatedAt = clock.GetUtcNow() };
            db.Rules.Add(rule);
            await db.SaveChangesAsync(ct);

            var hidden = await ApplyRuleToStoredJobsAsync(db, rule, clock.GetUtcNow(), ct);
            return Results.Ok(new BlockJobResponse(rule.ToDto(), hidden));
        });

        // Bulk delete. By default saved/applied jobs are kept; `all=true` deletes every job.
        // Deleted jobs are remembered, so the boards that still list them don't bring them back as "new".
        g.MapDelete("/", async (JobnatorDbContext db, TimeProvider clock, string? status, bool? all, CancellationToken ct) =>
        {
            var statuses = all == true ? Enum.GetValues<JobStatus>().ToList() : ParseEnums<JobStatus>(status);
            if (statuses.Count == 0) statuses = [JobStatus.New, JobStatus.Seen, JobStatus.Dismissed, JobStatus.Hidden];

            var codes = statuses.Select(s => (int)s).ToArray();
            var now = clock.GetUtcNow();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO seen_postings (source, external_id, reason, seen_at)
                SELECT source, external_id, 'cleared', {now} FROM jobs WHERE status = ANY({codes})
                ON CONFLICT DO NOTHING
                """, ct);
            var deleted = await db.Jobs.Where(j => statuses.Contains(j.Status)).ExecuteDeleteAsync(ct);
            return Results.Ok(new { deleted });
        });
    }

    public static async Task<JobCountsDto> CountsAsync(JobnatorDbContext db, CancellationToken ct)
    {
        var counts = await db.Jobs.GroupBy(j => j.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        int Get(JobStatus s) => counts.GetValueOrDefault(s);
        return new JobCountsDto(Get(JobStatus.New), Get(JobStatus.Seen), Get(JobStatus.Saved), Get(JobStatus.Applied), Get(JobStatus.Dismissed), Get(JobStatus.Hidden));
    }

    /// <summary>Hides New/Seen jobs that match a new rule. Saved/applied jobs are left alone.</summary>
    public static async Task<int> ApplyRuleToStoredJobsAsync(JobnatorDbContext db, FilterRule rule, DateTimeOffset now, CancellationToken ct)
    {
        if (rule.Action == RuleAction.Allow || !rule.Enabled) return 0;

        var candidates = await db.Jobs.Where(j => j.Status == JobStatus.New || j.Status == JobStatus.Seen).ToListAsync(ct);
        var hidden = 0;
        foreach (var j in candidates)
        {
            if (rule.ProfileId is not null && rule.ProfileId != j.ProfileId) continue;
            if (!RuleEngine.Matches(rule, new RuleSubject(j.Title, j.Company, j.Location, j.Description))) continue;
            j.Status = JobStatus.Hidden;
            j.HiddenByRuleId = rule.Id;
            j.StatusChangedAt = now;
            j.NotifiedAt ??= now;
            hidden++;
        }
        if (hidden > 0)
        {
            rule.HitCount += hidden;
            rule.LastHitAt = now;
        }
        await db.SaveChangesAsync(ct);
        return hidden;
    }

    /// <summary>Parses "new,saved" (camelCase or PascalCase) into enum values; unknown values are ignored.</summary>
    public static List<T> ParseEnums<T>(string? csv) where T : struct, Enum =>
        (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(v => Enum.TryParse<T>(v, ignoreCase: true, out var e) && Enum.IsDefined(e) ? e : (T?)null)
            .OfType<T>()
            .Distinct()
            .ToList();
}
