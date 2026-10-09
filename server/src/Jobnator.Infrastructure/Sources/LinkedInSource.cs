using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;

namespace Jobnator.Infrastructure.Sources;

public sealed class LinkedInSource(LinkedInGuestClient client) : IJobSource
{
    public JobSource Source => JobSource.LinkedIn;

    /// <summary>Delay between requests; randomized so traffic doesn't look robotic.</summary>
    public static Func<TimeSpan> RequestDelay { get; set; } = () => TimeSpan.FromMilliseconds(Random.Shared.Next(2000, 4500));

    public async Task<IReadOnlyList<Listing>> SearchAsync(SearchProfile profile, CancellationToken ct)
    {
        var cards = new Dictionary<string, Listing>();
        for (var page = 0; page < Math.Max(1, profile.MaxPages); page++)
        {
            if (page > 0) await Task.Delay(RequestDelay(), ct);
            var found = LinkedInHtmlParser.ParseSearchResults(await client.SearchAsync(profile, cards.Count, ct));
            var added = found.Count(c => cards.TryAdd(c.ExternalId, c));
            if (found.Count == 0 || added == 0) break;
        }
        return cards.Values.ToList();
    }

    public async Task<(RawJob? Job, string? Html)> FetchAsync(Listing listing, CancellationToken ct)
    {
        await Task.Delay(RequestDelay(), ct);
        var html = await client.GetPostingAsync(listing.ExternalId, ct);
        return html is null ? (null, null) : (LinkedInHtmlParser.ParseJobPosting(html, listing), html);
    }
}
