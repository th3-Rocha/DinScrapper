using System.Net;
using System.Text.Json;
using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;

namespace Jobnator.Infrastructure.Sources;

/// <summary>
/// himalayas.app — remote jobs worldwide via its public JSON API. Many are restricted to some countries;
/// the pipeline compares those restrictions with the profile location.
/// </summary>
public sealed class HimalayasSource(HttpClient http, TimeProvider clock) : IJobSource
{
    // Remote jobs stay open longer and the API sorts by relevance, so look a week back.
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

    public JobSource Source => JobSource.Himalayas;

    public static void Configure(HttpClient http)
    {
        http.BaseAddress = new Uri("https://himalayas.app");
        http.Timeout = TimeSpan.FromSeconds(20);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Jobnator/2.0 (personal job alerts)");
    }

    public async Task<IReadOnlyList<Listing>> SearchAsync(SearchProfile profile, CancellationToken ct)
    {
        var listings = new Dictionary<string, Listing>();
        var terms = SearchTerms.Split(profile.Keywords);
        for (var i = 0; i < terms.Count; i++)
        {
            if (i > 0) await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(500, 1200)), ct);
            using var res = await http.GetAsync($"/jobs/api/search?q={Uri.EscapeDataString(terms[i])}&limit=50", ct);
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

    public static IReadOnlyList<Listing> Parse(string json, DateTimeOffset now)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("jobs", out var jobs)) return [];

        var result = new List<Listing>();
        foreach (var j in jobs.EnumerateArray())
        {
            var guid = Str(j, "guid");
            if (guid.Length == 0) continue;

            DateTimeOffset? published = long.TryParse(Str(j, "pubDate"), out var unix) ? DateTimeOffset.FromUnixTimeSeconds(unix)
                : j.TryGetProperty("pubDate", out var pd) && pd.ValueKind == JsonValueKind.Number ? DateTimeOffset.FromUnixTimeSeconds(pd.GetInt64()) : null;
            if (published is not null && now - published > MaxAge) continue;

            var restrictions = j.TryGetProperty("locationRestrictions", out var lr) && lr.ValueKind == JsonValueKind.Array
                ? lr.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList()
                : [];
            var location = restrictions.Count > 0 ? "Remote · " + string.Join(", ", restrictions.Take(4)) : "Remote · Worldwide";
            var url = Str(j, "applicationLink") is { Length: > 0 } link ? link : guid;
            var listed = published is { } d ? DateOnly.FromDateTime(d.UtcDateTime) : (DateOnly?)null;

            var raw = new RawJob
            {
                Source = JobSource.Himalayas,
                ExternalId = guid,
                Url = url,
                Title = Str(j, "title").Trim(),
                Company = Str(j, "companyName").Trim(),
                Location = location,
                ListedDate = listed,
                Description = HtmlText.ToPlainText(Str(j, "description")),
                EmploymentType = Str(j, "employmentType"),
                KnownWorkplace = WorkplaceType.Remote,
                LocationRestrictions = restrictions,
            };
            result.Add(new Listing(guid, url, raw.Title, raw.Company, location, listed, raw));
        }
        return result;
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? v.ValueKind switch
        {
            JsonValueKind.String => v.GetString() ?? "",
            JsonValueKind.Number => v.GetRawText(),
            _ => "",
        } : "";
}
