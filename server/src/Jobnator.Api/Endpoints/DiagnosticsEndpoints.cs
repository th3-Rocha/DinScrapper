using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Jobnator.Api.Endpoints;

/// <summary>
/// "Can the server reach this job board?" — fetches a public page from the server's own IP address
/// (datacenter IPs are often blocked even when the same page opens fine at home).
/// </summary>
public static partial class DiagnosticsEndpoints
{
    public const string ClientName = "probe";

    public sealed record ProbeResult(string Url, int Status, long Bytes, string? Title, string? Server, bool LooksBlocked, long ElapsedMs, string? Error);

    public static void MapDiagnosticsEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/diagnostics/probe", async (string url, IHttpClientFactory factory, CancellationToken ct) =>
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["url"] = ["An https:// URL is required."] });
            if (!await IsPublicHostAsync(uri.Host, ct))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["url"] = ["Only public hosts can be probed."] });

            var started = DateTime.UtcNow;
            try
            {
                using var res = await factory.CreateClient(ClientName).GetAsync(uri, ct);
                var body = await res.Content.ReadAsStringAsync(ct);
                var title = TitleRegex().Match(body) is { Success: true } m ? WebUtility.HtmlDecode(m.Groups[1].Value.Trim()) : null;
                var status = (int)res.StatusCode;
                var blocked = status is 401 or 403 or 429 or 503 or 999 ||
                              BlockWords().IsMatch(title ?? "") || (body.Length < 20_000 && BlockWords().IsMatch(body));
                return Results.Ok(new ProbeResult(url, status, body.Length, title, res.Headers.Server.ToString(), blocked,
                    (long)(DateTime.UtcNow - started).TotalMilliseconds, null));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                return Results.Ok(new ProbeResult(url, 0, 0, null, null, true, (long)(DateTime.UtcNow - started).TotalMilliseconds, ex.Message));
            }
        }).WithTags("Diagnostics");
    }

    /// <summary>Refuses loopback/private addresses so the probe can't be pointed at internal services.</summary>
    private static async Task<bool> IsPublicHostAsync(string host, CancellationToken ct)
    {
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host, ct);
            return addresses.Length > 0 && addresses.All(a =>
            {
                if (IPAddress.IsLoopback(a) || a.IsIPv6LinkLocal || a.IsIPv6SiteLocal) return false;
                if (a.AddressFamily != AddressFamily.InterNetwork) return true;
                var b = a.GetAddressBytes();
                return !(b[0] == 10 || b[0] == 127 || b[0] == 0 || (b[0] == 172 && b[1] is >= 16 and <= 31) ||
                         (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254));
            });
        }
        catch (SocketException)
        {
            return false;
        }
    }

    [GeneratedRegex(@"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"access denied|security check|just a moment|captcha|are you a robot|verifica|unusual traffic|blocked|datadome", RegexOptions.IgnoreCase)]
    private static partial Regex BlockWords();
}
