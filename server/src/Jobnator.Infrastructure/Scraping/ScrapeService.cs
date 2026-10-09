using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;
using Jobnator.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Jobnator.Infrastructure.Scraping;

/// <summary>Runs one scrape for one profile and records it as a <see cref="ScrapeRun"/>.</summary>
public sealed class ScrapeService(
    JobnatorDbContext db,
    LinkedInGuestClient linkedIn,
    TimeProvider clock,
    ILogger<ScrapeService> logger)
{
    private const int MaxSnapshots = 20;
    private static readonly TimeSpan DuplicateWindow = TimeSpan.FromDays(14);

    /// <summary>Delay between posting requests; randomized so traffic doesn't look robotic.</summary>
    public Func<TimeSpan> RequestDelay { get; set; } = () => TimeSpan.FromMilliseconds(Random.Shared.Next(1200, 3200));

    public async Task<ScrapeRun> RunAsync(SearchProfile profile, CancellationToken ct)
    {
        var run = new ScrapeRun { ProfileId = profile.Id, StartedAt = clock.GetUtcNow(), Source = ScrapeSource.GuestApi };
        db.ScrapeRuns.Add(run);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Scrape started for profile {Profile} ({Id})", profile.Name, profile.Id);

        try
        {
            await ScrapeAsync(profile, run, ct);
            run.Status = run.CardsFound == 0 ? ScrapeRunStatus.Empty : ScrapeRunStatus.Ok;
        }
        catch (LinkedInBlockedException ex)
        {
            run.Status = ScrapeRunStatus.Captcha;
            run.ErrorMessage = ex.Message;
            logger.LogWarning("LinkedIn blocked the scrape: {Message}", ex.Message);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            run.Status = ScrapeRunStatus.Timeout;
            run.ErrorMessage = "LinkedIn did not answer in time.";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            run.Status = ScrapeRunStatus.Error;
            run.ErrorMessage = $"{ex.GetType().Name}: {ex.Message}";
            logger.LogError(ex, "Scrape failed for profile {Id}", profile.Id);
        }
        finally
        {
            run.FinishedAt = clock.GetUtcNow();
            // Save even when the caller's token was cancelled (shutdown), so the run isn't left "running".
            await db.SaveChangesAsync(CancellationToken.None);
        }

        logger.LogInformation("Scrape finished: {Status} — {Cards} cards, {New} new, {Skipped} skipped, {Errors} parse errors, filtered {Filtered}",
            run.Status, run.CardsFound, run.New, run.Skipped, run.ParseErrors, string.Join(", ", run.FilteredByReason.Select(kv => $"{kv.Key}={kv.Value}")));
        return run;
    }

    private async Task ScrapeAsync(SearchProfile profile, ScrapeRun run, CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().SingleAsync(ct);
        var rules = await db.Rules.Where(r => r.Enabled).ToListAsync(ct);

        // 1. Collect cards from the result pages.
        var cards = new Dictionary<long, SearchCard>();
        for (var page = 0; page < Math.Max(1, profile.MaxPages); page++)
        {
            if (page > 0) await Task.Delay(RequestDelay(), ct);
            var html = await linkedIn.SearchAsync(profile, cards.Count, ct);
            var found = LinkedInHtmlParser.ParseSearchResults(html);
            var added = found.Count(c => cards.TryAdd(c.LinkedInId, c));
            if (found.Count == 0 || added == 0) break;
        }
        run.CardsFound = cards.Count;
        if (cards.Count == 0) return;

        // 2. Skip postings already stored or already dropped in a previous run.
        var ids = cards.Keys.ToList();
        var known = (await db.Jobs.Where(j => ids.Contains(j.LinkedInId)).Select(j => j.LinkedInId).ToListAsync(ct))
            .Concat(await db.SeenPostings.Where(s => ids.Contains(s.LinkedInId)).Select(s => s.LinkedInId).ToListAsync(ct))
            .ToHashSet();
        run.Skipped = known.Count;

        // 3. Fetch, classify and filter each new posting.
        foreach (var card in cards.Values.Where(c => !known.Contains(c.LinkedInId)))
        {
            await Task.Delay(RequestDelay(), ct);
            var html = await linkedIn.GetPostingAsync(card.LinkedInId, ct);
            if (html is null) { run.Skipped++; continue; }

            var raw = LinkedInHtmlParser.ParseJobPosting(html, card);
            if (raw is null)
            {
                run.ParseErrors++;
                await SaveSnapshotAsync(run, card.Url, "Job posting could not be parsed", html, ct);
                continue;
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
                db.SeenPostings.Add(new SeenPosting { LinkedInId = card.LinkedInId, Reason = result.DroppedReason!, SeenAt = now });
                await db.SaveChangesAsync(ct);
                continue;
            }

            var job = result.Job!;
            job.DuplicateKey = JobPipeline.DuplicateKey(job.Company, job.Title);
            var since = now - DuplicateWindow;
            var original = await db.Jobs
                .Where(j => j.DuplicateKey == job.DuplicateKey && j.ScrapedAt >= since && j.DuplicateOfJobId == null)
                .Select(j => (int?)j.Id)
                .FirstOrDefaultAsync(ct);
            if (original is not null)
            {
                // Repost of a job we already have: keep it for reference, but hidden and silent.
                job.DuplicateOfJobId = original;
                job.Status = JobStatus.Hidden;
                job.NotifiedAt = now;
                Count(run, "duplicate");
            }
            else if (job.Status == JobStatus.Hidden)
            {
                job.NotifiedAt = now;
                Count(run, FilterReasons.Rule(job.HiddenByRuleId!.Value) + ":hidden");
            }
            else
            {
                run.New++;
            }

            db.Jobs.Add(job);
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
