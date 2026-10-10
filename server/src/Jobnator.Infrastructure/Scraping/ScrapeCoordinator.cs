using System.Threading.Channels;

namespace Jobnator.Infrastructure.Scraping;

/// <summary>Singleton shared by the API and the background worker: manual triggers, pause flag, wake-up signal.</summary>
public sealed class ScrapeCoordinator
{
    private readonly Channel<int?> _triggers = Channel.CreateBounded<int?>(
        new BoundedChannelOptions(10) { FullMode = BoundedChannelFullMode.DropOldest });
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });

    private volatile int _runningProfileId;
    private volatile bool _isRunning;
    private volatile bool _paused;
    private long _nextRunTicks;

    public bool IsRunning => _isRunning;
    public int? RunningProfileId => _isRunning ? _runningProfileId : null;

    /// <summary>Mirror of <c>AppSettings.ScraperPaused</c>, kept in memory so a paused worker never queries the database.</summary>
    public bool Paused { get => _paused; set => _paused = value; }

    /// <summary>When the next scheduled search is expected (null while paused or unknown).</summary>
    public DateTimeOffset? NextRunAt
    {
        get => Interlocked.Read(ref _nextRunTicks) is var t and > 0 ? new DateTimeOffset(t, TimeSpan.Zero) : null;
        internal set => Interlocked.Exchange(ref _nextRunTicks, value?.UtcTicks ?? 0);
    }

    public ChannelReader<int?> Triggers => _triggers.Reader;
    public ChannelReader<bool> WakeSignals => _wake.Reader;

    /// <summary>Queue a run now. Null = every enabled profile.</summary>
    public bool Trigger(int? profileId) => _triggers.Writer.TryWrite(profileId);

    /// <summary>Makes the worker re-read profiles and settings now (after they change).</summary>
    public void Wake() => _wake.Writer.TryWrite(true);

    internal void SetRunning(int profileId) { _runningProfileId = profileId; _isRunning = true; }
    internal void SetIdle() => _isRunning = false;
}
