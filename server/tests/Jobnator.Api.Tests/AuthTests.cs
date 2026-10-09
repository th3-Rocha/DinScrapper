using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Jobnator.Api.Tests;

/// <summary>Runs without a database: none of these endpoints touch it.</summary>
public class AuthTests(AuthTests.Factory factory) : IClassFixture<AuthTests.Factory>
{
    public const string Token = "test-token-0123456789abcdef0123456789";

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("JOBNATOR_API_TOKEN", Token);
            builder.UseSetting("DATABASE_URL", "Host=unused;Database=unused");
            builder.UseSetting("MIGRATE_ON_STARTUP", "false");
            builder.UseSetting("SCRAPER_ENABLED", "false");
            builder.UseSetting("PUBLIC_URL", "https://jobnator.example.com");
        }
    }

    [Fact]
    public async Task Health_is_public()
    {
        var res = await factory.CreateClient().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Api_rejects_missing_token()
    {
        var res = await factory.CreateClient().GetAsync("/api/v1/ping");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Api_rejects_wrong_token()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "wrong-token-0123456789abcdef");

        var res = await client.GetAsync("/api/v1/ping");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Api_accepts_valid_token()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);

        var res = await client.GetAsync("/api/v1/ping");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("\"ok\": true", (await res.Content.ReadAsStringAsync()).Replace("\"ok\":true", "\"ok\": true"));
    }

    [Fact]
    public async Task Unknown_routes_also_require_token()
    {
        var res = await factory.CreateClient().GetAsync("/api/v1/does-not-exist");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Theory]
    [InlineData("/pair")]
    [InlineData("/pair?key=wrong")]
    public async Task Pair_requires_key(string url)
    {
        var res = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Pair_shows_qr_with_public_url_and_no_cache()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pt-BR");

        var res = await client.GetAsync($"/pair?key={Token}");
        var html = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("no-store", res.Headers.CacheControl?.ToString());
        Assert.Contains("data:image/png;base64,", html);
        Assert.Contains("https://jobnator.example.com", html);
        Assert.Contains("Parear o celular", html);
        Assert.DoesNotContain(Token, html);
    }
}
