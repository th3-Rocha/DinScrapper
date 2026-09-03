using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.API.Endpoints;

public record PushTokenRequest(string ExpoPushToken);

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this WebApplication app)
    {
        app.MapGet("/api/settings", async (AppDbContext db) =>
        {
            var settings = await db.SearchSettings.FirstOrDefaultAsync();
            if (settings == null)
            {
                settings = new SearchSettings();
                db.SearchSettings.Add(settings);
                await db.SaveChangesAsync();
            }
            return Results.Ok(settings);
        });

        app.MapPost("/api/settings", async (AppDbContext db, SearchSettings newSettings) =>
        {
            var settings = await db.SearchSettings.FirstOrDefaultAsync();

            if (settings == null)
            {
                db.SearchSettings.Add(newSettings);
            }
            else
            {
                settings.Keywords = newSettings.Keywords;
                settings.Location = newSettings.Location;
                settings.WorkplaceType = newSettings.WorkplaceType;
                if (newSettings.ScrapeIntervalMinutes > 0)
                    settings.ScrapeIntervalMinutes = newSettings.ScrapeIntervalMinutes;
                if (!string.IsNullOrEmpty(newSettings.ExpoPushToken))
                    settings.ExpoPushToken = newSettings.ExpoPushToken;
            }

            await db.SaveChangesAsync();
            return Results.Ok(settings);
        });

        app.MapPost("/api/settings/push-token", async (AppDbContext db, PushTokenRequest req) =>
        {
            if (string.IsNullOrEmpty(req.ExpoPushToken) || !req.ExpoPushToken.StartsWith("ExponentPushToken"))
                return Results.BadRequest(new { error = "Invalid or missing push token." });

            var settings = await db.SearchSettings.FirstOrDefaultAsync();
            if (settings == null)
            {
                settings = new SearchSettings { ExpoPushToken = req.ExpoPushToken };
                db.SearchSettings.Add(settings);
            }
            else
            {
                settings.ExpoPushToken = req.ExpoPushToken;
            }

            await db.SaveChangesAsync();
            return Results.Ok(new
            {
                message = "Push token updated successfully.",
                tokenPreview = req.ExpoPushToken[..Math.Min(30, req.ExpoPushToken.Length)] + "..."
            });
        });
    }
}
