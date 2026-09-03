using System.Net.Http.Json;

namespace Backend.Infrastructure.Notifications;

public class ExpoPushService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ExpoPushService> _logger;

    public ExpoPushService(IHttpClientFactory httpClientFactory, ILogger<ExpoPushService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<(bool Success, string ResponseBody)> SendPushNotificationAsync(string token, string title, string body, object? data = null)
    {
        if (string.IsNullOrEmpty(token) || !token.StartsWith("ExponentPushToken"))
        {
            _logger.LogWarning("Token push inválido ou vazio: {Token}", token);
            return (false, "Token push inválido ou vazio.");
        }

        var pushMessage = new
        {
            to = token,
            title = title,
            body = body,
            data = data ?? new { }
        };

        try
        {
            var httpClient = _httpClientFactory.CreateClient();
            var response = await httpClient.PostAsJsonAsync("https://exp.host/--/api/v2/push/send", pushMessage);
            var responseBody = await response.Content.ReadAsStringAsync();
            
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Erro da API do Expo: {Response}", responseBody);
                return (false, responseBody);
            }
            
            return (true, responseBody);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao enviar notificação push");
            return (false, ex.Message);
        }
    }
}
