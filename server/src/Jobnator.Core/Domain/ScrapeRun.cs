namespace Jobnator.Core.Domain;

public class ScrapeRun
{
    public int Id { get; set; }

    public int? ProfileId { get; set; }
    public SearchProfile? Profile { get; set; }

    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAt { get; set; }
    public ScrapeRunStatus Status { get; set; } = ScrapeRunStatus.Running;
    public ScrapeSource Source { get; set; }

    public int CardsFound { get; set; }
    public int New { get; set; }
    public int Skipped { get; set; }
    public int ParseErrors { get; set; }

    /// <summary>How many jobs each filter reason removed, e.g. { "rule:12": 3, "applicants": 2 }.</summary>
    public Dictionary<string, int> FilteredByReason { get; set; } = [];

    public string? ErrorMessage { get; set; }
}
