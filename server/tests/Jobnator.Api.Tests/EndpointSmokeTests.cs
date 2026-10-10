using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Jobnator.Api.Tests;

/// <summary>Every read endpoint against a real Postgres with data, so untranslatable LINQ shows up here and not in production.</summary>
public class EndpointSmokeTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private async Task<HttpClient> ClientWithDataAsync()
    {
        Skip.If(postgres.ConnectionString is null, postgres.UnavailableReason);
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("JOBNATOR_API_TOKEN", AuthTests.Token);
            b.UseSetting("DATABASE_URL", postgres.ConnectionString);
            b.UseSetting("SCRAPER_ENABLED", "false");
        });
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthTests.Token);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();
        if (!db.Jobs.Any())
        {
            var now = DateTimeOffset.UtcNow;
            db.Jobs.AddRange(
                new Job { Source = JobSource.LinkedIn, ExternalId = "1", Title = "Dev .NET", Company = "Acme", Description = "C# and SQL", Language = JobLanguage.Pt, WorkplaceType = WorkplaceType.Remote, ScrapedAt = now, PostedAt = now, ApplicantCount = 10 },
                new Job { Source = JobSource.Gupy, ExternalId = "2", Title = "Backend C#", Company = "Acme", Description = "x", Status = JobStatus.Saved, ScrapedAt = now },
                new Job { Source = JobSource.Himalayas, ExternalId = "3", Title = "Senior .NET", Company = "Globex", Description = "x", Language = JobLanguage.En, ScrapedAt = now });
            db.ScrapeRuns.Add(new ScrapeRun { ProfileId = db.Profiles.First().Id, Status = ScrapeRunStatus.Ok, CardsFound = 3, New = 3, FilteredByReason = { ["title"] = 2 } });
            await db.SaveChangesAsync();
        }
        return client;
    }

    [SkippableTheory]
    [InlineData("/api/v1/jobs")]
    [InlineData("/api/v1/jobs?status=new,saved&language=pt,en&workplace=remote&source=linkedIn,gupy&q=net&sort=posted")]
    [InlineData("/api/v1/jobs?sort=applicants&limit=1&cursor=1")]
    [InlineData("/api/v1/jobs?sort=score")]
    [InlineData("/api/v1/jobs/counts")]
    [InlineData("/api/v1/profiles")]
    [InlineData("/api/v1/rules")]
    [InlineData("/api/v1/scrape-runs")]
    [InlineData("/api/v1/scrape-runs/current")]
    [InlineData("/api/v1/snapshots")]
    [InlineData("/api/v1/settings")]
    [InlineData("/api/v1/devices")]
    [InlineData("/api/v1/stats")]
    [InlineData("/api/v1/export")]
    public async Task Read_endpoints_return_200(string url)
    {
        var client = await ClientWithDataAsync();
        var res = await client.GetAsync(url);
        Assert.True(res.StatusCode == HttpStatusCode.OK, $"{url} → {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
    }

    // Runs last in this class's shared database (xUnit orders by name within a class is not guaranteed,
    // so it only asserts on its own effects).
    [SkippableFact]
    public async Task Deleting_jobs_keeps_saved_by_default_and_remembers_what_was_deleted()
    {
        var client = await ClientWithDataAsync();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("JOBNATOR_API_TOKEN", AuthTests.Token);
            b.UseSetting("DATABASE_URL", postgres.ConnectionString);
            b.UseSetting("SCRAPER_ENABLED", "false");
        });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobnatorDbContext>();
        db.Jobs.AddRange(
            new Job { Source = JobSource.Talent, ExternalId = "del-new", Title = "x", Company = "DelCo", Description = "x" },
            new Job { Source = JobSource.Talent, ExternalId = "del-saved", Title = "x", Company = "DelCo", Description = "x", Status = JobStatus.Saved });
        await db.SaveChangesAsync();

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/v1/jobs")).StatusCode);
        Assert.False(db.Jobs.Any(j => j.ExternalId == "del-new"));
        Assert.True(db.Jobs.Any(j => j.ExternalId == "del-saved"));
        Assert.True(db.SeenPostings.Any(s => s.Source == JobSource.Talent && s.ExternalId == "del-new"));

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/v1/jobs?all=true")).StatusCode);
        Assert.False(db.Jobs.Any());
        Assert.True(db.SeenPostings.Any(s => s.ExternalId == "del-saved"));
    }

    [SkippableFact]
    public async Task Pausing_the_scraper_is_saved_and_reported()
    {
        var client = await ClientWithDataAsync();
        var settings = await client.GetFromJsonAsync<System.Text.Json.Nodes.JsonObject>("/api/v1/settings");
        Assert.False(settings!["scraperPaused"]!.GetValue<bool>());

        settings["scraperPaused"] = true;
        var put = await client.PutAsJsonAsync("/api/v1/settings", settings);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var status = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/scrape-runs/current");
        Assert.True(status.GetProperty("isPaused").GetBoolean());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, status.GetProperty("nextRunAt").ValueKind);

        settings["scraperPaused"] = false;
        await client.PutAsJsonAsync("/api/v1/settings", settings);
        status = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/scrape-runs/current");
        Assert.False(status.GetProperty("isPaused").GetBoolean());
    }

    [SkippableFact]
    public async Task Rule_dry_run_and_block_flow_work()
    {
        var client = await ClientWithDataAsync();

        var test = await client.PostAsJsonAsync("/api/v1/rules/test", new { target = "company", matchType = "exact", value = "Globex" });
        Assert.Equal(HttpStatusCode.OK, test.StatusCode);

        var page = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/jobs?status=new");
        var id = page.GetProperty("items").EnumerateArray().First().GetProperty("id").GetInt32();
        var block = await client.PostAsJsonAsync($"/api/v1/jobs/{id}/block", new { target = "company" });
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);

        var patch = await client.PatchAsJsonAsync($"/api/v1/jobs/{id}", new { status = "applied", note = "called" });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
    }
}
