using System.Threading.Channels;

namespace Backend.Services;

public sealed class ScrapeResult
{
    public DateTime RunAt { get; init; } = DateTime.UtcNow;
    public bool Success { get; set; }
    public string Status { get; set; } = "unknown";
    public string PageTitle { get; set; } = "";
    public int JobsFound { get; set; }
    public int JobsNew { get; set; }
    public int JobsFiltered { get; set; }
    public int JobsSkipped { get; set; }
    public int JobsDeleted { get; set; }
    public string? ErrorMessage { get; set; }
    public double DurationSeconds { get; set; }
}

public class ScraperTriggerService
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });

    private volatile bool _isScraping;
    private ScrapeResult? _lastResult;

    public bool IsScraping => _isScraping;
    public ScrapeResult? LastResult => _lastResult;

    public void SetScraping(bool value) => _isScraping = value;
    public void SetLastResult(ScrapeResult result) => _lastResult = result;

    public ChannelReader<bool> Reader => _channel.Reader;

    public ValueTask TriggerAsync(CancellationToken ct = default)
        => _channel.Writer.WriteAsync(true, ct);
}
