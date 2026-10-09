using Jobnator.Api.Contracts;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Notifications;
using Jobnator.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Api.Endpoints;

public static class DeviceEndpoints
{
    public static void MapDeviceEndpoints(this IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/devices").WithTags("Devices");

        g.MapGet("/", async (JobnatorDbContext db, CancellationToken ct) =>
            Results.Ok((await db.Devices.AsNoTracking().OrderBy(d => d.Id).ToListAsync(ct)).Select(d => d.ToDto())));

        // Register or refresh a device; the push token identifies it.
        g.MapPost("/", async (RegisterDeviceRequest req, JobnatorDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.PushToken) || !req.PushToken.StartsWith("ExponentPushToken[", StringComparison.Ordinal) || req.PushToken.Length > 200)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["pushToken"] = ["Expected an Expo push token."] });

            var now = clock.GetUtcNow();
            var device = await db.Devices.FirstOrDefaultAsync(d => d.PushToken == req.PushToken, ct);
            if (device is null)
            {
                device = new Device { PushToken = req.PushToken, CreatedAt = now };
                db.Devices.Add(device);
            }
            device.Name = (req.Name ?? device.Name).Trim() is { Length: > 0 } n ? n[..Math.Min(100, n.Length)] : "Phone";
            device.Platform = (req.Platform ?? device.Platform)[..Math.Min(20, (req.Platform ?? device.Platform).Length)];
            if (SupportedLanguages.IsSupported(req.Language))
                device.Language = SupportedLanguages.All.First(l => l.Equals(req.Language, StringComparison.OrdinalIgnoreCase));
            device.NotificationsEnabled = req.NotificationsEnabled;
            device.LastSeenAt = now;

            await db.SaveChangesAsync(ct);
            return Results.Ok(device.ToDto());
        });

        g.MapPut("/{id:int}", async (int id, UpdateDeviceRequest req, JobnatorDbContext db, CancellationToken ct) =>
        {
            var device = await db.Devices.FindAsync([id], ct);
            if (device is null) return Results.NotFound();
            if (!string.IsNullOrWhiteSpace(req.Name)) device.Name = req.Name.Trim()[..Math.Min(100, req.Name.Trim().Length)];
            if (SupportedLanguages.IsSupported(req.Language))
                device.Language = SupportedLanguages.All.First(l => l.Equals(req.Language, StringComparison.OrdinalIgnoreCase));
            if (req.NotificationsEnabled is { } enabled) device.NotificationsEnabled = enabled;
            await db.SaveChangesAsync(ct);
            return Results.Ok(device.ToDto());
        });

        g.MapDelete("/{id:int}", async (int id, JobnatorDbContext db, CancellationToken ct) =>
            await db.Devices.Where(d => d.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());

        g.MapPost("/{id:int}/test", async (int id, JobnatorDbContext db, NotificationService notifications, CancellationToken ct) =>
        {
            var device = await db.Devices.FindAsync([id], ct);
            if (device is null) return Results.NotFound();
            await notifications.SendTestAsync(device, ct);
            return Results.Ok(new { sent = true });
        });
    }
}
