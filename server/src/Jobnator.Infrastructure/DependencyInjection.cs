using Jobnator.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Jobnator.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var databaseUrl =
            configuration["DATABASE_URL"]
            ?? configuration.GetConnectionString("Jobnator")
            ?? throw new InvalidOperationException(
                "No database configured. Set DATABASE_URL (Neon/Heroku URL or Npgsql connection string).");

        var connectionString = DatabaseUrl.ToNpgsqlConnectionString(databaseUrl);

        services.AddDbContext<JobnatorDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql
                .EnableRetryOnFailure(maxRetryCount: 5)
                .MigrationsHistoryTable(JobnatorDbContext.MigrationsHistoryTable))
            .UseSnakeCaseNamingConvention());

        return services;
    }
}
