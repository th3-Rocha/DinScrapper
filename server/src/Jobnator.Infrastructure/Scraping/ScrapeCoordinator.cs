using System.Threading.Channels;

namespace Jobnator.Infrastructure.Scraping;

/// <summary>Singleton: manual trigger queue + "is a run in progress" flag.</summary>
public sealed class ScrapeCoordinator
{
    private readonly Channel<int?> _triggers = Channel.CreateBounded<int?>(
        new BoundedChannelOptions(10) { FullMode = BoundedChannelFullMode.DropOldest });

    private volatile int _runningProfileId;
    private volatile bool _isRunning;

    public bool IsRunning => _isRunning;
    public int? RunningProfileId => _isRunning ? _runningProfileId : null;

    public ChannelReader<int?> Triggers => _triggers.Reader;

    /// <summary>Queue a run now. Null = every enabled profile.</summary>
    public bool Trigger(int? profileId) => _triggers.Writer.TryWrite(profileId);

    internal void SetRunning(int profileId) { _runningProfileId = profileId; _isRunning = true; }
    internal void SetIdle() => _isRunning = false;
}
