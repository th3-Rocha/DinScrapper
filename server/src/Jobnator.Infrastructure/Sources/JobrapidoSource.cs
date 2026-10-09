using System.Globalization;
using System.Net;
using System.Text.Json;
using AngleSharp.Html.Parser;
using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;
using Jobnator.Core.Text;

namespace Jobnator.Infrastructure.Sources;

/// <summary>
/// it.jobrapido.com — Italian job aggregator (collects offers from Italian boards and agencies).
/// Results carry their data in a <c>data-advert</c> JSON attribute; each job's preview page has a
/// schema.org JobPosting with the full description.
/// </summary>
public sealed class JobrapidoSource(HttpClient http, TimeProvider clock) : IJobSource
{
    private static readonly HtmlParser Parser = new();
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(3);
    private static readonly string[] ItalyNames = ["italy", "italia"];

    public JobSource Source => JobSource.Jobrapido;

    public static void Configure(HttpClient http)
    {
        http.BaseAddress = new Uri("https://it.jobrapido.com");
        http.Timeout = TimeSpan.FromSeconds(20);
        http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36");
        http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("it-IT,it;q=0.9");
    }

    public async Task<IReadOnlyList<Listing>> SearchAsync(SearchProfile profile, CancellationToken ct)
    {
        // A country-wide search is the default; "Italy" as location would only narrow it to a fake city.
        var location = ItalyNames.Contains(TextNormalizer.Normalize(profile.Location).Trim()) ? "" : profile.Location;
        var listings = new Dictionary<string, Listing>();
        var terms = SearchTerms.Split(profile.Keywords);
        for (var i = 0; i < terms.Count; i++)
        {
            if (i > 0) await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(1000, 2200)), ct);
            var url = $"/?w={Uri.EscapeDataString(terms[i])}&l={Uri.EscapeDataString(location)}&sortby=publish_date";
            foreach (var l in ParseSearch(await GetAsync(url, ct), clock.GetUtcNow()))
                listings.TryAdd(l.ExternalId, l);
        }
        return listings.Values.ToList();
    }

    public async Task<(RawJob? Job, string? Html)> FetchAsync(Listing listing, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(1000, 2500)), ct);
        var html = await GetAsync($"/jobpreview/{listing.ExternalId}", ct);
        return (ParsePreview(html, listing), html);
    }

    private async Task<string> GetAsync(string url, CancellationToken ct)
    {
        using var res = await http.GetAsync(url, ct);
        if (res.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            throw new SourceBlockedException(Source, $"HTTP {(int)res.StatusCode}");
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadAsStringAsync(ct);
    }

    public static IReadOnlyList<Listing> ParseSearch(string html, DateTimeOffset now)
    {
        var doc = Parser.ParseDocument(html);
        var result = new List<Listing>();
        foreach (var el in doc.QuerySelectorAll(".result-item[data-advert]"))
        {
            try
            {
                using var json = JsonDocument.Parse(el.GetAttribute("data-advert")!);
                var a = json.RootElement;
                if (a.TryGetProperty("isSponsored", out var sp) && sp.ValueKind == JsonValueKind.True) continue;

                var id = Str(a, "advertId");
                if (id.Length == 0) continue;
                var listed = ParseItalianDate(Str(a, "date"), now);
                if (listed is { } d && now.UtcDateTime.Date - d.ToDateTime(TimeOnly.MinValue) > MaxAge) continue;

                result.Add(new Listing(
                    id,
                    $"https://it.jobrapido.com/jobpreview/{id}",
                    HtmlText.Inline(Str(a, "title")),
                    HtmlText.Inline(Str(a, "company")),
                    HtmlText.Inline(Str(a, "locationsLabel").Length > 0 ? Str(a, "locationsLabel") : Str(a, "location")),
                    listed));
            }
            catch (JsonException)
            {
                // A malformed card shouldn't break the whole page.
            }
        }
        return result;
    }

    public static RawJob? ParsePreview(string html, Listing listing)
    {
        var doc = Parser.ParseDocument(html);
        foreach (var script in doc.QuerySelectorAll("script[type='application/ld+json']"))
        {
            JsonDocument json;
            try { json = JsonDocument.Parse(script.TextContent); }
            catch (JsonException) { continue; }

            using (json)
            {
                var posting = FindPosting(json.RootElement);
                if (posting is not { } p) continue;

                var company = p.TryGetProperty("hiringOrganization", out var org)
                    ? org.ValueKind == JsonValueKind.String ? org.GetString() ?? "" : Str(org, "name")
                    : "";
                var remote = Str(p, "jobLocationType").Equals("TELECOMMUTE", StringComparison.OrdinalIgnoreCase);

                return new RawJob
                {
                    Source = JobSource.Jobrapido,
                    ExternalId = listing.ExternalId,
                    Url = listing.Url,
                    Title = HtmlText.Inline(Str(p, "title")) is { Length: > 0 } t ? t : listing.Title,
                    Company = company.Length > 0 ? company : listing.Company,
                    Location = Address(p) is { Length: > 0 } loc ? loc : listing.Location,
                    ListedDate = DateOnly.TryParse(Str(p, "datePosted"), CultureInfo.InvariantCulture, out var d) ? d : listing.ListedDate,
                    Description = HtmlText.ToPlainText(Str(p, "description")),
                    EmploymentType = Str(p, "employmentType").Replace('_', ' ').ToLowerInvariant(),
                    KnownWorkplace = remote ? WorkplaceType.Remote : WorkplaceType.Unknown,
                };
            }
        }

        // Some previews (offers from other aggregators) have no JSON-LD: read the visible page instead.
        var body = doc.QuerySelector(".typo--basic-light, [class*='typo--basic']");
        if (body is null) return null;
        var companyDd = doc.QuerySelectorAll("dt")
            .FirstOrDefault(dt => dt.TextContent.Contains("Azienda", StringComparison.OrdinalIgnoreCase))?.NextElementSibling;
        var published = doc.QuerySelector("time[datetime]")?.GetAttribute("datetime");
        DateOnly? listed = long.TryParse(published, out var ms)
            ? DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime)
            : listing.ListedDate;

        return new RawJob
        {
            Source = JobSource.Jobrapido,
            ExternalId = listing.ExternalId,
            Url = listing.Url,
            Title = HtmlText.Inline(doc.QuerySelector("h1")?.InnerHtml) is { Length: > 0 } h1 ? h1 : listing.Title,
            Company = HtmlText.Inline(companyDd?.InnerHtml) is { Length: > 0 } c ? c : listing.Company,
            Location = listing.Location,
            ListedDate = listed,
            Description = HtmlText.ToPlainText(body),
        };
    }

    private static JsonElement? FindPosting(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Array)
            return e.EnumerateArray().Select(FindPosting).FirstOrDefault(x => x is not null);
        if (e.ValueKind != JsonValueKind.Object) return null;
        if (Str(e, "@type") == "JobPosting") return e;
        return e.TryGetProperty("@graph", out var g) ? FindPosting(g) : null;
    }

    private static string Address(JsonElement posting)
    {
        if (!posting.TryGetProperty("jobLocation", out var loc)) return "";
        var place = loc.ValueKind == JsonValueKind.Array ? loc.EnumerateArray().FirstOrDefault() : loc;
        if (place.ValueKind != JsonValueKind.Object || !place.TryGetProperty("address", out var a)) return "";
        return string.Join(", ", new[] { Str(a, "addressLocality"), Str(a, "addressRegion") }.Where(s => s.Length > 0).Distinct());
    }

    /// <summary>"09 ott" → date in the current year (or last year if that would be in the future).</summary>
    public static DateOnly? ParseItalianDate(string text, DateTimeOffset now)
    {
        var parts = text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !int.TryParse(parts[0], out var day)) return null;
        string[] months = ["gen", "feb", "mar", "apr", "mag", "giu", "lug", "ago", "set", "ott", "nov", "dic"];
        var month = Array.IndexOf(months, parts[1].ToLowerInvariant().TrimEnd('.')[..Math.Min(3, parts[1].Length)]) + 1;
        if (month == 0 || day is < 1 or > 31) return null;

        var year = now.Year;
        if (month > now.Month || (month == now.Month && day > now.Day)) year--;
        return DateOnly.TryParseExact($"{year:D4}-{month:D2}-{day:D2}", "yyyy-MM-dd", out var d) ? d : null;
    }

    private static string Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
