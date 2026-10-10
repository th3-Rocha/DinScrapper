using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;
using Jobnator.Core.Rules;
using Jobnator.Infrastructure.Persistence;
using Jobnator.Infrastructure.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Jobnator.Infrastructure.Scraping;

/// <summary>Runs one scrape of one board for one profile and records it as a <see cref="ScrapeRun"/>.</summary>
public sealed class ScrapeService(
    JobnatorDbContext db,
    IEnumerable<IJobSource> sources,
    TimeProvider clock,
    ILogger<ScrapeService> logger)
{
    private const int MaxSnapshots = 20;
    private static readonly TimeSpan DuplicateWindow = TimeSpan.FromDays(14);

    public async Task<ScrapeRun> RunAsync(SearchProfile profile, JobSource sourceId, CancellationToken ct)
    {
        var source = sources.First(s => s.Source == sourceId);
        var run = new ScrapeRun { ProfileId = profile.Id, StartedAt = clock.GetUtcNow(), Source = sourceId };
        db.ScrapeRuns.Add(run);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Scrape started: {Source} for profile {Profile} ({Id})", sourceId, profile.Name, profile.Id);

        try
        {
            await ScrapeAsync(profile, source, run, ct);
            run.Status = run.CardsFound == 0 ? ScrapeRunStatus.Empty : ScrapeRunStatus.Ok;
        }
        catch (SourceBlockedException ex)
        {
            run.Status = ScrapeRunStatus.Captcha;
            run.ErrorMessage = ex.Message;
            logger.LogWarning("Scrape blocked: {Message}", ex.Message);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            run.Status = ScrapeRunStatus.Timeout;
            run.ErrorMessage = $"{sourceId} did not answer in time.";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            run.Status = ScrapeRunStatus.Error;
            run.ErrorMessage = $"{ex.GetType().Name}: {ex.Message}";
            logger.LogError(ex, "Scrape failed: {Source} for profile {Id}", sourceId, profile.Id);
        }
        finally
        {
            run.FinishedAt = clock.GetUtcNow();
            // Save even when the caller's token was cancelled (shutdown), so the run isn't left "running".
            await db.SaveChangesAsync(CancellationToken.None);
        }

        logger.LogInformation("Scrape finished: {Source} {Status} — {Cards} found, {New} new, {Skipped} known, {Errors} parse errors, filtered {Filtered}",
            sourceId, run.Status, run.CardsFound, run.New, run.Skipped, run.ParseErrors,
            string.Join(", ", run.FilteredByReason.Select(kv => $"{kv.Key}={kv.Value}")));
        return run;
    }

    private async Task ScrapeAsync(SearchProfile profile, IJobSource source, ScrapeRun run, CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().SingleAsync(ct);
        var rules = await db.Rules.Where(r => r.Enabled).ToListAsync(ct);

        // 1. Recent listings from the board.
        var listings = await source.SearchAsync(profile, ct);
        run.CardsFound = listings.Count;
        if (listings.Count == 0) return;

        // 2. Skip postings already stored or already dropped in a previous run.
        var ids = listings.Select(l => l.ExternalId).ToList();
        var known = (await db.Jobs.Where(j => j.Source == source.Source && ids.Contains(j.ExternalId)).Select(j => j.ExternalId).ToListAsync(ct))
            .Concat(await db.SeenPostings.Where(s => s.Source == source.Source && ids.Contains(s.ExternalId)).Select(s => s.ExternalId).ToListAsync(ct))
            .ToHashSet();
        run.Skipped = known.Count;

        // 3. Fetch (if needed), classify and filter each new posting.
        foreach (var listing in listings.Where(l => !known.Contains(l.ExternalId)))
        {
            RawJob? raw = listing.Details;

            // The list already shows the title: don't spend a request on a job the title filter would drop
            // (unless an Allow rule would let it through anyway).
            if (raw is null && listing.Title.Length > 0 && !JobPipeline.TitleMatches(profile, listing.Title) &&
                RuleEngine.Evaluate(new RuleSubject(listing.Title, listing.Company, listing.Location, ""), rules, profile.Id).Action != RuleAction.Allow)
            {
                Count(run, FilterReasons.Title);
                db.SeenPostings.Add(new SeenPosting { Source = source.Source, ExternalId = listing.ExternalId, Reason = FilterReasons.Title, SeenAt = clock.GetUtcNow() });
                await db.SaveChangesAsync(ct);
                continue;
            }

            if (raw is null)
            {
                var (job, html) = await source.FetchAsync(listing, ct);
                if (job is null && html is null) { run.Skipped++; continue; }
                if (job is null)
                {
                    run.ParseErrors++;
                    await SaveSnapshotAsync(run, listing.Url, $"{source.Source} posting could not be parsed", html!, ct);
                    continue;
                }
                raw = job;
            }

            var now = clock.GetUtcNow();
            var result = JobPipeline.Process(raw, profile, settings, rules, now);

            if (result.MatchedRule is { } rule)
            {
                rule.HitCount++;
                rule.LastHitAt = now;
            }

            if (!result.Accepted)
            {
                Count(run, result.DroppedReason!);
                db.SeenPostings.Add(new SeenPosting { Source = source.Source, ExternalId = listing.ExternalId, Reason = result.DroppedReason!, SeenAt = now });
                await db.SaveChangesAsync(ct);
                continue;
            }

            var newJob = result.Job!;
            newJob.DuplicateKey = JobPipeline.DuplicateKey(newJob.Company, newJob.Title);
            var since = now - DuplicateWindow;
            var original = await db.Jobs
                .Where(j => j.DuplicateKey == newJob.DuplicateKey && j.ScrapedAt >= since && j.DuplicateOfJobId == null)
                .Select(j => (int?)j.Id)
                .FirstOrDefaultAsync(ct);
            if (original is not null)
            {
                // Same job seen before (repost, or the same offer on another board): keep it hidden and silent.
                newJob.DuplicateOfJobId = original;
                newJob.Status = JobStatus.Hidden;
                newJob.NotifiedAt = now;
                Count(run, "duplicate");
            }
            else if (newJob.Status == JobStatus.Hidden)
            {
                newJob.NotifiedAt = now;
                Count(run, FilterReasons.Rule(newJob.HiddenByRuleId!.Value) + ":hidden");
            }
            else
            {
                run.New++;
            }

            db.Jobs.Add(newJob);
            await db.SaveChangesAsync(ct);
        }
    }

    private static void Count(ScrapeRun run, string reason)
    {
        // Reassign so EF's value comparer sees the jsonb column as changed.
        var copy = new Dictionary<string, int>(run.FilteredByReason);
        copy[reason] = copy.GetValueOrDefault(reason) + 1;
        run.FilteredByReason = copy;
    }

    private async Task SaveSnapshotAsync(ScrapeRun run, string url, string reason, string html, CancellationToken ct)
    {
        db.FailedPageSnapshots.Add(new FailedPageSnapshot { ScrapeRunId = run.Id, Url = url, Reason = reason, Html = html, CapturedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct);

        var stale = await db.FailedPageSnapshots.OrderByDescending(s => s.CapturedAt).Skip(MaxSnapshots).Select(s => s.Id).ToListAsync(ct);
        if (stale.Count > 0) await db.FailedPageSnapshots.Where(s => stale.Contains(s.Id)).ExecuteDeleteAsync(ct);
    }
}
