using Backend.Data;
using Backend.Services;
using Backend.API.Endpoints;
using Backend.Infrastructure.Notifications;
using Backend.Infrastructure.Utilities;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.WriteIndented = true;
});

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString =
        Environment.GetEnvironmentVariable("DATABASE_URL")
        ?? builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException(
            "No database connection string found. " +
            "Set the DATABASE_URL environment variable or add DefaultConnection to appsettings.json.");

    options.UseNpgsql(connectionString);
});

builder.Services.AddHttpClient();
builder.Services.AddSingleton<ExpoPushService>();
builder.Services.AddSingleton<ScraperTriggerService>();
builder.Services.AddSingleton<Backend.Scraper.BrowserOrchestrator>();
builder.Services.AddHostedService<LinkedInScraperService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
             .AllowAnyMethod()
             .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseCors("AllowAll");

var port = Environment.GetEnvironmentVariable("PORT") ?? "5056";
app.Urls.Add($"http://0.0.0.0:{port}");

// Generate QR Code on startup
var (qrImage, qrAscii) = QrCodeGenerator.GenerateQrCode();

// Map Endpoints
app.MapJobEndpoints();
app.MapSettingsEndpoints();
app.MapScraperEndpoints();
app.MapSystemEndpoints(qrImage);

app.Run();
