namespace Jobnator.Core.Domain;

/// <summary>
/// HTML of a page that could not be parsed, kept for debugging LinkedIn layout changes.
/// Stored in the database because Heroku's filesystem is ephemeral.
/// </summary>
public class FailedPageSnapshot
{
    public int Id { get; set; }
    public int? ScrapeRunId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Html { get; set; } = string.Empty;
    public DateTimeOffset CapturedAt { get; set; } = DateTimeOffset.UtcNow;
}
