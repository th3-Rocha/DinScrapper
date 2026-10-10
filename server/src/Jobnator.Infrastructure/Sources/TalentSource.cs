using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;
using Jobnator.Core.Text;

namespace Jobnator.Infrastructure.Sources;

/// <summary>
/// talent.com — job aggregator with one site per country (it.talent.com, br.talent.com…), chosen from
/// the profile location. Result cards have title/company/location/date; the job page has the description.
/// Reachable from datacenter IPs, unlike most Italian boards.
/// </summary>
public sealed class TalentSource(HttpClient http, TimeProvider clock) : IJobSource
{
    private static readonly HtmlParser Parser = new();
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(3);

    /// <summary>Country sites: subdomain, the location name the site expects, and how the profile may spell it.</summary>
    private static readonly (string Subdomain, string LocalName, string[] Names)[] Countries =
    [
        ("it", "Italia", ["italy", "italia"]),
        ("br", "Brasil", ["brazil", "brasil"]),
        ("pt", "Portugal", ["portugal"]),
        ("es", "España", ["spain", "espana", "espanha"]),
        ("de", "Deutschland", ["germany", "deutschland", "alemanha"]),
        ("fr", "France", ["france", "franca"]),
        ("uk", "United Kingdom", ["united kingdom", "uk", "england"]),
    ];

    public JobSource Source => JobSource.Talent;

    public static void Configure(HttpClient http)
    {
        http.Timeout = TimeSpan.FromSeconds(20);
        http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36");
        http.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,*/*;q=0.8");
    }

    /// <summary>Picks the country site and the location text for a profile location like "Italy" or "Milano, Italia".</summary>
    public static (string BaseUrl, string Location) ResolveSite(string profileLocation)
    {
        var normalized = TextNormalizer.Normalize(profileLocation).Trim();
        foreach (var (subdomain, localName, names) in Countries)
        {
            if (!names.Any(normalized.Contains)) continue;
            // Just the country → search country-wide; otherwise keep the city the user typed.
            var location = names.Contains(normalized) ? localName : profileLocation;
            return ($"https://{subdomain}.talent.com", location);
        }
        return ("https://www.talent.com", profileLocation);
    }

    public async Task<IReadOnlyList<Listing>> SearchAsync(SearchProfile profile, CancellationToken ct)
    {
        var (baseUrl, location) = ResolveSite(profile.Location);
        var listings = new Dictionary<string, Listing>();
        var terms = SearchTerms.Split(profile.Keywords);
        for (var i = 0; i < terms.Count; i++)
        {
            if (i > 0) await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(1000, 2200)), ct);
            var url = $"{baseUrl}/jobs?k={Uri.EscapeDataString(terms[i])}&l={Uri.EscapeDataString(location)}&date=3";
            foreach (var l in ParseSearch(await GetAsync(url, ct), baseUrl, clock.GetUtcNow()))
                listings.TryAdd(l.ExternalId, l);
        }
        return listings.Values.ToList();
    }

    public async Task<(RawJob? Job, string? Html)> FetchAsync(Listing listing, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(1000, 2500)), ct);
        var html = await GetAsync(listing.Url, ct);
        return (ParseView(html, listing), html);
    }

    private async Task<string> GetAsync(string url, CancellationToken ct)
    {
        using var res = await http.GetAsync(url, ct);
        if (res.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            throw new SourceBlockedException(Source, $"HTTP {(int)res.StatusCode}");
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadAsStringAsync(ct);
    }

    public static IReadOnlyList<Listing> ParseSearch(string html, string baseUrl, DateTimeOffset now)
    {
        var doc = Parser.ParseDocument(html);
        var result = new List<Listing>();
        foreach (var card in doc.QuerySelectorAll("[data-testid^='jobcard-container-']"))
        {
            var id = card.GetAttribute("data-new-id") ?? card.GetAttribute("data-testid")!["jobcard-container-".Length..];
            if (string.IsNullOrEmpty(id)) continue;

            var updated = DateTimeOffset.TryParse(card.QuerySelector("time")?.GetAttribute("datetime"), out var t) ? t : (DateTimeOffset?)null;
            if (updated is not null && now - updated > MaxAge) continue;

            // The snippet is kept as a fallback description in case the job page can't be parsed.
            var snippet = card.QuerySelector("[class*='JobCard_snippet']");
            snippet?.QuerySelector("a")?.Remove();
            var listing = new Listing(
                id,
                $"{baseUrl}/view?id={id}",
                Text(card.QuerySelector("[class*='JobCard_title']")),
                Text(card.QuerySelector("[class*='JobCard_company']")),
                Text(card.QuerySelector("[class*='JobCard_location']")),
                updated is { } d ? DateOnly.FromDateTime(d.UtcDateTime) : null);
            result.Add(listing);
            Snippets[id] = Text(snippet);
        }
        return result;
    }

    // Small id → snippet cache between the search and the fetch of the same run.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Snippets = new();

    /// <summary>Null only when the page has neither a title nor any description (layout change or block page).</summary>
    public static RawJob? ParseView(string html, Listing listing)
    {
        var doc = Parser.ParseDocument(html);
        var title = Text(doc.QuerySelector("h1"));
        var description = FindDescription(doc);
        Snippets.TryRemove(listing.ExternalId, out var snippet);
        if (description.Length == 0) description = snippet ?? "";
        if (title.Length == 0 && description.Length == 0) return null;

        return new RawJob
        {
            Source = JobSource.Talent,
            ExternalId = listing.ExternalId,
            Url = listing.Url,
            Title = title.Length > 0 ? title : listing.Title,
            Company = listing.Company,
            Location = listing.Location,
            ListedDate = listing.ListedDate,
            Description = description,
        };
    }

    /// <summary>
    /// Class names on the job page are hashed, so the description is found by shape: the element right after
    /// the "job description" heading, or else the block with the most paragraph/list text.
    /// </summary>
    private static string FindDescription(IDocument doc)
    {
        string[] headings = ["descrizione dell", "descricao da vaga", "job description", "descripcion", "description du poste", "stellenbeschreibung"];
        var heading = doc.QuerySelectorAll("span, h2, h3")
            .FirstOrDefault(e => e.ChildElementCount == 0 && headings.Any(TextNormalizer.Normalize(e.TextContent).Contains));
        if (heading?.NextElementSibling is { } next && next.TextContent.Trim().Length > 80)
            return HtmlText.ToPlainText(next);

        var best = doc.QuerySelectorAll("main div")
            .Where(d => d.Children.Count(c => c.LocalName is "p" or "ul" or "ol") >= 2)
            .OrderByDescending(d => d.Children.Where(c => c.LocalName is "p" or "ul" or "ol").Sum(c => c.TextContent.Length))
            .FirstOrDefault();
        return best is null ? "" : HtmlText.ToPlainText(best);
    }

    private static string Text(IElement? e) => e is null ? "" : string.Join(' ', e.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
