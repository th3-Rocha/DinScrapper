using Jobnator.Infrastructure.Notifications;
using Jobnator.Infrastructure.Persistence;
using Jobnator.Infrastructure.Scraping;
using Jobnator.Infrastructure.Sources;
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

        services.AddSingleton(TimeProvider.System);
        // Boards are read anonymously: no cookies (Jobrapido blocks clients that return its bot cookie
        // without running its JavaScript) and compressed responses to save bandwidth.
        static SocketsHttpHandler Anonymous() => new()
        {
            UseCookies = false,
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        services.AddHttpClient<LinkedInGuestClient>(LinkedInGuestClient.Configure).ConfigurePrimaryHttpMessageHandler(Anonymous);
        services.AddScoped<IJobSource, LinkedInSource>();
        services.AddHttpClient<GupySource>(GupySource.Configure).ConfigurePrimaryHttpMessageHandler(Anonymous);
        services.AddScoped<IJobSource>(sp => sp.GetRequiredService<GupySource>());
        services.AddHttpClient<JobrapidoSource>(JobrapidoSource.Configure).ConfigurePrimaryHttpMessageHandler(Anonymous);
        services.AddScoped<IJobSource>(sp => sp.GetRequiredService<JobrapidoSource>());
        services.AddHttpClient<TalentSource>(TalentSource.Configure).ConfigurePrimaryHttpMessageHandler(Anonymous);
        services.AddScoped<IJobSource>(sp => sp.GetRequiredService<TalentSource>());
        services.AddHttpClient<HimalayasSource>(HimalayasSource.Configure).ConfigurePrimaryHttpMessageHandler(Anonymous);
        services.AddScoped<IJobSource>(sp => sp.GetRequiredService<HimalayasSource>());
        services.AddHttpClient<IPushClient, ExpoPushClient>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddScoped<ScrapeService>();
        services.AddScoped<NotificationService>();
        services.AddSingleton<ScrapeCoordinator>();

        return services;
    }

    /// <summary>The background scraper. Separate so tests can run the API without it.</summary>
    public static IServiceCollection AddScraperWorker(this IServiceCollection services)
    {
        services.AddHostedService<ScraperWorker>();
        return services;
    }
}
