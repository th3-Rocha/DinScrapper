using System.Net;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Jobnator.Api.Tests;

/// <summary>Starts a real Postgres in Docker. Skipped locally when Docker isn't available.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public string? ConnectionString { get; private set; }
    public string? UnavailableReason { get; private set; }

    public async Task InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }
        // On CI (GitHub sets CI=true) Docker is expected: fail instead of silently skipping.
        catch (Exception ex) when (Environment.GetEnvironmentVariable("CI") != "true")
        {
            UnavailableReason = $"Docker unavailable: {ex.Message}";
        }
    }

    public async Task DisposeAsync()
    {
        if (_container is null || ConnectionString is null) return;
        await _container.DisposeAsync();
    }
}

public class DatabaseTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private WebApplicationFactory<Program> CreateFactory()
    {
        Skip.If(postgres.ConnectionString is null, postgres.UnavailableReason);

        return new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("JOBNATOR_API_TOKEN", AuthTests.Token);
            b.UseSetting("DATABASE_URL", postgres.ConnectionString);
            b.UseSetting("SCRAPER_ENABLED", "false");
        });
    }

    [SkippableFact]
    public async Task Startup_migrates_and_seeds_once()
    {
        // Two boots against the same database: seeding must be idempotent.
        await using (var first = CreateFactory()) first.CreateClient();
        await using var factory = CreateFactory();
        factory.CreateClient();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(1, await db.Settings.CountAsync());
        Assert.Equal(1, await db.Profiles.CountAsync());
        Assert.Equal(7, await db.Rules.CountAsync());

        // v1's history table must stay untouched when both share the database.
        var historyTables = await db.Database
            .SqlQueryRaw<string>("select table_name as \"Value\" from information_schema.tables where table_name like '%migrations%'")
            .ToListAsync();
        Assert.Equal([JobnatorDbContext.MigrationsHistoryTable], historyTables);

        var profile = await db.Profiles.SingleAsync();
        Assert.Equal([WorkplaceType.Remote], profile.WorkplaceTypes);
    }

    [SkippableFact]
    public async Task Ready_check_reports_database_ok()
    {
        await using var factory = CreateFactory();
        var res = await factory.CreateClient().GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [SkippableFact]
    public async Task Scrape_run_reason_counts_round_trip_as_jsonb()
    {
        await using var factory = CreateFactory();
        factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();

        var run = new ScrapeRun { FilteredByReason = { ["applicants"] = 2, ["rule:1"] = 5 } };
        db.ScrapeRuns.Add(run);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var loaded = await db.ScrapeRuns.SingleAsync(r => r.Id == run.Id);
        Assert.Equal(5, loaded.FilteredByReason["rule:1"]);
    }
}
