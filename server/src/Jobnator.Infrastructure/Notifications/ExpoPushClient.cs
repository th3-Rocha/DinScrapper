using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Jobnator.Infrastructure.Notifications;

public sealed record PushMessage(
    [property: JsonPropertyName("to")] string To,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("body")] string Body,
    [property: JsonPropertyName("data")] object? Data = null,
    [property: JsonPropertyName("categoryId")] string? CategoryId = null)
{
    [JsonPropertyName("sound")] public string Sound { get; init; } = "default";
    [JsonPropertyName("channelId")] public string ChannelId { get; init; } = "default";
    [JsonPropertyName("priority")] public string Priority { get; init; } = "high";
}

public interface IPushClient
{
    /// <summary>Sends the messages and returns the tokens Expo reported as no longer registered.</summary>
    Task<IReadOnlyCollection<string>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken ct);
}

public sealed class ExpoPushClient(HttpClient http, IConfiguration config, ILogger<ExpoPushClient> logger) : IPushClient
{
    private const int BatchSize = 100; // Expo's limit per request

    public async Task<IReadOnlyCollection<string>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken ct)
    {
        var unregistered = new List<string>();
        foreach (var batch in messages.Chunk(BatchSize))
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://exp.host/--/api/v2/push/send")
            {
                Content = JsonContent.Create(batch),
            };
            if (config["EXPO_ACCESS_TOKEN"] is { Length: > 0 } token)
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            try
            {
                using var res = await http.SendAsync(req, ct);
                var body = await res.Content.ReadAsStringAsync(ct);
                if (!res.IsSuccessStatusCode)
                {
                    logger.LogError("Expo push failed with {Status}: {Body}", (int)res.StatusCode, body);
                    continue;
                }

                // Tickets come back in the same order as the messages.
                using var json = JsonDocument.Parse(body);
                var tickets = json.RootElement.GetProperty("data").EnumerateArray().ToList();
                for (var i = 0; i < tickets.Count && i < batch.Length; i++)
                {
                    if (tickets[i].TryGetProperty("status", out var s) && s.GetString() == "error" &&
                        tickets[i].TryGetProperty("details", out var d) && d.TryGetProperty("error", out var e) &&
                        e.GetString() == "DeviceNotRegistered")
                    {
                        unregistered.Add(batch[i].To);
                    }
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
            {
                logger.LogError(ex, "Expo push request failed");
            }
        }
        return unregistered;
    }
}
