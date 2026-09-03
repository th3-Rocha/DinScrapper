using Microsoft.Playwright;

namespace Backend.Scraper;

public class BrowserOrchestrator : IAsyncDisposable
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private readonly ILogger<BrowserOrchestrator> _logger;

    public BrowserOrchestrator(ILogger<BrowserOrchestrator> logger)
    {
        _logger = logger;
    }

    public async Task<IBrowser> GetBrowserAsync()
    {
        if (_browser is { IsConnected: true })
            return _browser;

        await DisposeAsync();

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true,
            Args = new[]
            {
                "--no-sandbox",
                "--disable-dev-shm-usage",
                "--disable-gpu",                   
                "--disable-extensions",
                "--disable-blink-features=AutomationControlled",
                "--disable-images",                          
                "--blink-settings=imagesEnabled=false",
                "--js-flags=--max-old-space-size=128",       
                "--window-size=1280,800",
            }
        });

        _logger.LogInformation("🌐 Browser Chromium iniciado pelo Orchestrator.");
        return _browser;
    }

    public async Task<IBrowserContext> CreateContextAsync()
    {
        var browser = await GetBrowserAsync();
        return await browser.NewContextAsync(new BrowserNewContextOptions
        {
            UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36",
            ViewportSize = new ViewportSize { Width = 1280, Height = 800 },
            Locale = "en-US",
            ExtraHTTPHeaders = new Dictionary<string, string>
            {
                ["Accept-Language"] = "en-US,en;q=0.9",
            }
        });
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser != null)
        {
            try { await _browser.DisposeAsync(); } catch { }
            _browser = null;
        }
        if (_playwright != null)
        {
            try { _playwright.Dispose(); } catch { }
            _playwright = null;
        }
    }
}
