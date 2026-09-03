using Backend.Data;
using Backend.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Backend.API.Endpoints;

public static class SystemEndpoints
{
    public static void MapSystemEndpoints(this WebApplication app, byte[] qrCodeImageGlobal)
    {
        app.MapGet("/api/qrcode", () =>
        {
            if (qrCodeImageGlobal.Length == 0)
                return Results.Problem("Could not generate QR Code (URL not defined).");

            return Results.File(qrCodeImageGlobal, "image/png");
        });

        app.MapPost("/api/notifications/test", async (AppDbContext db, ExpoPushService pushService) =>
        {
            var settings = await db.SearchSettings.FirstOrDefaultAsync();

            if (settings == null || string.IsNullOrEmpty(settings.ExpoPushToken))
                return Results.BadRequest(new { error = "No push token registered. Open the app and save settings first." });

            if (!settings.ExpoPushToken.StartsWith("ExponentPushToken"))
                return Results.BadRequest(new { error = "Invalid push token in database." });

            var result = await pushService.SendPushNotificationAsync(
                settings.ExpoPushToken,
                "🔔 Test Notification",
                "JobNator connected successfully! Push notifications are working.",
                new { test = true });

            if (result.Success)
            {
                return Results.Ok(new
                {
                    message = "Test notification sent successfully!",
                    tokenPreview = settings.ExpoPushToken[..Math.Min(30, settings.ExpoPushToken.Length)] + "...",
                    expoResponse = result.ResponseBody
                });
            }

            return Results.Problem($"Expo API returned an error: {result.ResponseBody}");
        });
    }
}
