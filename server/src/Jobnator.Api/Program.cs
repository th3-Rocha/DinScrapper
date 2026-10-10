using System.Text.Json;
using System.Text.Json.Serialization;
using Jobnator.Api.Auth;
using Jobnator.Api.Endpoints;
using Jobnator.Infrastructure;
using Jobnator.Infrastructure.Pairing;
using Jobnator.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Heroku assigns the port through $PORT.
var port = config["PORT"] ?? "5056";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var apiToken = ApiTokenSetup.Resolve(config["JOBNATOR_API_TOKEN"], builder.Environment, out var tokenGenerated);
builder.Services.Configure<JobnatorOptions>(o =>
{
    o.ApiToken = apiToken;
    o.PublicUrl = config["PUBLIC_URL"];
    o.MigrateOnStartup = config.GetValue("MIGRATE_ON_STARTUP", true);
});

builder.Services.AddInfrastructure(config);
if (config.GetValue("SCRAPER_ENABLED", true))
    builder.Services.AddScraperWorker();

builder.Services
    .AddAuthentication(ApiTokenAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, ApiTokenAuthenticationHandler>(ApiTokenAuthenticationHandler.SchemeName, null);

// Everything requires the token unless an endpoint opts out with AllowAnonymous().
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddProblemDetails();

// Browser-like anonymous client for /diagnostics/probe.
builder.Services.AddHttpClient(DiagnosticsEndpoints.ClientName, c =>
    {
        c.Timeout = TimeSpan.FromSeconds(20);
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36");
        c.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
        c.DefaultRequestHeaders.AcceptLanguage.ParseAdd("it-IT,it;q=0.9,en;q=0.8");
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false, AutomaticDecompression = System.Net.DecompressionMethods.All });
builder.Services.AddOpenApi();

// Heroku's router terminates TLS and forwards the original scheme/client IP.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
    app.MapOpenApi().AllowAnonymous();

app.MapSystemEndpoints();
app.MapPairingEndpoints();

var api = app.MapGroup("/api/v1");
api.MapJobEndpoints();
api.MapProfileEndpoints();
api.MapRuleEndpoints();
api.MapScrapeEndpoints();
api.MapSettingsEndpoints();
api.MapDeviceEndpoints();
api.MapStatsEndpoints();
api.MapBackupEndpoints();
api.MapDiagnosticsEndpoints();

var options = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobnatorOptions>>().Value;
if (options.MigrateOnStartup)
    await app.Services.InitializeDatabaseAsync();

LogPairingHint(app, options, tokenGenerated, port);

await app.RunAsync();

static void LogPairingHint(WebApplication app, JobnatorOptions options, bool tokenGenerated, string port)
{
    if (app.Environment.IsDevelopment())
    {
        // Dev only: production logs (heroku logs, log drains) must never contain the token.
        var serverUrl = options.PublicUrl ?? $"http://{LocalNetwork.FindLanIPv4() ?? "localhost"}:{port}";
        if (tokenGenerated)
            app.Logger.LogWarning("JOBNATOR_API_TOKEN not set; using a temporary token for this run: {Token}", options.ApiToken);
        Console.WriteLine(PairingLink.ToAscii(PairingLink.Build(serverUrl, options.ApiToken)));
        app.Logger.LogInformation("Scan the QR above, or open {Url}/pair?key=<token>", serverUrl);
    }
    else
    {
        app.Logger.LogInformation("To pair your phone open {Url}/pair?key=<JOBNATOR_API_TOKEN>", options.PublicUrl ?? "<server url>");
    }
}

public partial class Program;
