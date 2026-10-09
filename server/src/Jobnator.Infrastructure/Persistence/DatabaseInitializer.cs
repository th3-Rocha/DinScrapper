using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jobnator.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// Applies pending migrations (EF Core takes a database lock, so concurrent dynos are safe)
    /// and seeds default data into empty tables.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        if (pending.Count > 0)
        {
            logger.LogInformation("Applying {Count} migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
            await db.Database.MigrateAsync(ct);
        }

        await SeedAsync(db, logger, ct);
    }

    private static async Task SeedAsync(JobnatorDbContext db, ILogger logger, CancellationToken ct)
    {
        if (!await db.Settings.AnyAsync(ct))
        {
            db.Settings.Add(DefaultData.Settings());
            logger.LogInformation("Seeded default settings");
        }

        // Profiles and rules are only seeded together on a brand-new database, so deleting
        // them later in the app doesn't make them come back on the next restart.
        if (!await db.Profiles.AnyAsync(ct) && !await db.Rules.AnyAsync(ct))
        {
            db.Profiles.Add(DefaultData.Profile());
            db.Rules.AddRange(DefaultData.Rules());
            logger.LogInformation("Seeded default search profile and filter rules");
        }

        await db.SaveChangesAsync(ct);
    }
}
