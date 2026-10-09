using System.Net;
using Jobnator.Core.Domain;

namespace Jobnator.Infrastructure.Sources;

/// <summary>
/// LinkedIn's public guest endpoints: they return HTML fragments without login and are much
/// lighter than rendering the full site in a browser.
/// </summary>
public sealed class LinkedInGuestClient(HttpClient http)
{
    /// <summary>Waits before retrying after HTTP 429. Overridable in tests.</summary>
    public static TimeSpan[] RateLimitBackoff { get; set; } = [TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(60)];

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
        using var res = await GetWithBackoffAsync(BuildSearchQuery(profile, start), ct);
        // Past the last page LinkedIn answers 400 or an empty body.
        if (res.StatusCode == HttpStatusCode.BadRequest) return "";
        ThrowIfBlocked(res);
        return await res.Content.ReadAsStringAsync(ct);
    }

    /// <summary>Returns the posting HTML, or null if the posting no longer exists.</summary>
    public async Task<string?> GetPostingAsync(string linkedInId, CancellationToken ct)
    {
        using var res = await GetWithBackoffAsync($"/jobs-guest/jobs/api/jobPosting/{linkedInId}", ct);
        if (res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return null;
        ThrowIfBlocked(res);
        return await res.Content.ReadAsStringAsync(ct);
    }

    /// <summary>On HTTP 429 waits and retries (LinkedIn's limit resets after a short pause) before giving up.</summary>
    private async Task<HttpResponseMessage> GetWithBackoffAsync(string url, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var res = await http.GetAsync(url, ct);
            if (res.StatusCode != HttpStatusCode.TooManyRequests || attempt >= RateLimitBackoff.Length) return res;
            res.Dispose();
            await Task.Delay(RateLimitBackoff[attempt], ct);
        }
    }

    private static void ThrowIfBlocked(HttpResponseMessage res)
    {
        // 999 is LinkedIn's custom "request denied" status.
        if (res.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized || (int)res.StatusCode == 999)
            throw new SourceBlockedException(JobSource.LinkedIn, $"HTTP {(int)res.StatusCode}");
        res.EnsureSuccessStatusCode();
    }
}
