using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;

namespace Jobnator.Infrastructure.Sources;

/// <summary>
/// gupy.io, the largest job board in Brazil. The public search page embeds the results
/// (with full descriptions and workplace type) in its Next.js data, so one request per term is enough.
/// </summary>
public sealed partial class GupySource(HttpClient http, TimeProvider clock) : IJobSource
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(3);

    public JobSource Source => JobSource.Gupy;

    public static void Configure(HttpClient http)
    {
        http.BaseAddress = new Uri("https://portal.gupy.io");
        http.Timeout = TimeSpan.FromSeconds(20);
        http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36");
        http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pt-BR,pt;q=0.9");
    }

    public async Task<IReadOnlyList<Listing>> SearchAsync(SearchProfile profile, CancellationToken ct)
    {
        var listings = new Dictionary<string, Listing>();
        var terms = SearchTerms.Split(profile.Keywords);
        for (var i = 0; i < terms.Count; i++)
        {
            if (i > 0) await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(800, 1800)), ct);
            using var res = await http.GetAsync($"/job-search/term={Uri.EscapeDataString(terms[i])}", ct);
            if (res.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                throw new SourceBlockedException(Source, $"HTTP {(int)res.StatusCode}");
            res.EnsureSuccessStatusCode();

            foreach (var l in Parse(await res.Content.ReadAsStringAsync(ct), clock.GetUtcNow()))
                listings.TryAdd(l.ExternalId, l);
        }
        return listings.Values.ToList();
    }

    public Task<(RawJob? Job, string? Html)> FetchAsync(Listing listing, CancellationToken ct) =>
        Task.FromResult<(RawJob?, string?)>((listing.Details, null));

    public static IReadOnlyList<Listing> Parse(string html, DateTimeOffset now)
    {
        var match = NextData().Match(html);
        if (!match.Success) return [];

        using var doc = JsonDocument.Parse(match.Groups[1].Value);
        if (!doc.RootElement.TryGetProperty("props", out var props) ||
            !props.TryGetProperty("pageProps", out var page) ||
            !page.TryGetProperty("initialJobList", out var list) ||
            !list.TryGetProperty("data", out var data))
            return [];

        var result = new List<Listing>();
        foreach (var j in data.EnumerateArray())
        {
            var id = j.GetProperty("id").ToString();
            var published = DateTimeOffset.TryParse(Str(j, "publishedDate"), out var p) ? p : (DateTimeOffset?)null;
            if (published is not null && now - published > MaxAge) continue;

            var title = Str(j, "name").Trim();
            var company = Str(j, "careerPageName").Trim();
            var location = string.Join(", ", new[] { Str(j, "city"), Str(j, "state") }.Where(s => s.Length > 0).Distinct());
            var url = Str(j, "jobUrl").Split('?')[0];
            var workplace = Str(j, "workplaceType") switch
            {
                "remote" => WorkplaceType.Remote,
                "hybrid" => WorkplaceType.Hybrid,
                "on-site" or "onsite" or "presential" => WorkplaceType.OnSite,
                _ => WorkplaceType.Unknown,
            };
            var listed = published is { } d ? DateOnly.FromDateTime(d.UtcDateTime) : (DateOnly?)null;

            var raw = new RawJob
            {
                Source = JobSource.Gupy,
                ExternalId = id,
                Url = url,
                Title = title,
                Company = company,
                Location = location.Length > 0 ? location : "Brasil",
                ListedDate = listed,
                Description = HtmlText.ToPlainText(Str(j, "description").Replace("\n", "<br>")),
                KnownWorkplace = workplace,
                IsEasyApply = false,
            };
            result.Add(new Listing(id, url, title, company, raw.Location, listed, raw));
        }
        return result;
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    [GeneratedRegex(@"<script id=""__NEXT_DATA__""[^>]*>(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex NextData();
}
