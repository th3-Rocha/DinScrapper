using System.Net;
using Jobnator.Core.Domain;

namespace Jobnator.Infrastructure.Scraping;

public sealed class LinkedInBlockedException(HttpStatusCode status)
    : Exception($"LinkedIn refused the request (HTTP {(int)status}).")
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>
/// LinkedIn's public guest endpoints: they return HTML fragments without login and are much
/// lighter than rendering the full site in a browser.
/// </summary>
public sealed class LinkedInGuestClient(HttpClient http)
{
    public const int PageSize = 10;

    public static void Configure(HttpClient http)
    {
        http.BaseAddress = new Uri("https://www.linkedin.com");
        http.Timeout = TimeSpan.FromSeconds(20);
        http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36");
        // English labels are the most stable; the parser still understands PT/IT.
        http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");
    }

    public static string BuildSearchQuery(SearchProfile profile, int start)
    {
        var query = new List<string>
        {
            $"keywords={Uri.EscapeDataString(profile.Keywords)}",
            $"location={Uri.EscapeDataString(profile.Location)}",
            "f_TPR=r86400", // posted in the last 24h
            $"start={start}",
        };
        var workplaces = profile.WorkplaceTypes.Where(w => w != WorkplaceType.Unknown).Select(w => ((int)w).ToString()).ToList();
        if (workplaces.Count > 0) query.Add($"f_WT={Uri.EscapeDataString(string.Join(',', workplaces))}");
        return "/jobs-guest/jobs/api/seeMoreJobPostings/search?" + string.Join('&', query);
    }

    /// <summary>Returns the search results HTML, or empty when there are no more results.</summary>
    public async Task<string> SearchAsync(SearchProfile profile, int start, CancellationToken ct)
    {
        using var res = await http.GetAsync(BuildSearchQuery(profile, start), ct);
        // Past the last page LinkedIn answers 400 or an empty body.
        if (res.StatusCode == HttpStatusCode.BadRequest) return "";
        ThrowIfBlocked(res);
        return await res.Content.ReadAsStringAsync(ct);
    }

    /// <summary>Returns the posting HTML, or null if the posting no longer exists.</summary>
    public async Task<string?> GetPostingAsync(long linkedInId, CancellationToken ct)
    {
        using var res = await http.GetAsync($"/jobs-guest/jobs/api/jobPosting/{linkedInId}", ct);
        if (res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return null;
        ThrowIfBlocked(res);
        return await res.Content.ReadAsStringAsync(ct);
    }

    private static void ThrowIfBlocked(HttpResponseMessage res)
    {
        // 999 is LinkedIn's custom "request denied" status.
        if (res.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized || (int)res.StatusCode == 999)
            throw new LinkedInBlockedException(res.StatusCode);
        res.EnsureSuccessStatusCode();
    }
}
