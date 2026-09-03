using Backend.Services;

namespace Backend.API.Endpoints;

public static class ScraperEndpoints
{
    public static void MapScraperEndpoints(this WebApplication app)
    {
        app.MapPost("/api/scraper/run", async (ScraperTriggerService trigger) =>
        {
            if (trigger.IsScraping)
            {
                return Results.Ok(new
                {
                    message = "Scraper already running. Check server logs for progress.",
                    alreadyRunning = true
                });
            }

            await trigger.TriggerAsync();
            return Results.Ok(new
            {
                message = "Scrape triggered! Jobs will appear in a few minutes.",
                alreadyRunning = false
            });
        });

        app.MapGet("/api/scraper/status", (ScraperTriggerService trigger) =>
            Results.Ok(new
            {
                isScraping = trigger.IsScraping,
                lastResult = trigger.LastResult
            }));
    }
}
