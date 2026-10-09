using System.Reflection;
using Jobnator.Infrastructure.Persistence;

namespace Jobnator.Api.Endpoints;

public static class SystemEndpoints
{
    public static readonly string Version =
        typeof(SystemEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "unknown";

    public static void MapSystemEndpoints(this IEndpointRouteBuilder app)
    {
        // Liveness: never touches the database, so an uptime pinger doesn't keep Neon awake.
        app.MapGet("/health", () => Results.Ok(new HealthResponse("ok", Version)))
            .AllowAnonymous()
            .WithTags("System");

        app.MapGet("/health/ready", async (JobnatorDbContext db, CancellationToken ct) =>
                await db.Database.CanConnectAsync(ct)
                    ? Results.Ok(new HealthResponse("ok", Version))
                    : Results.Json(new HealthResponse("database unavailable", Version), statusCode: StatusCodes.Status503ServiceUnavailable))
            .AllowAnonymous()
            .WithTags("System");

        // Lets the apps check that the URL + token pair works.
        app.MapGet("/api/v1/ping", () => Results.Ok(new PingResponse(true, DateTimeOffset.UtcNow, Version)))
            .WithTags("System");
    }

    public sealed record HealthResponse(string Status, string Version);

    public sealed record PingResponse(bool Ok, DateTimeOffset ServerTime, string Version);
}
