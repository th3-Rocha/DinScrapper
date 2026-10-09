namespace Jobnator.Core.Domain;

/// <summary>
/// A LinkedIn posting that was already fetched and dropped by the filters, so the next runs
/// don't download it again (fewer requests = less chance of being rate-limited).
/// </summary>
public class SeenPosting
{
    public long LinkedInId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset SeenAt { get; set; } = DateTimeOffset.UtcNow;
}
