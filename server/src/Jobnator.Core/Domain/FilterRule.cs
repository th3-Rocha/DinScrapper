namespace Jobnator.Core.Domain;

public class FilterRule
{
    public int Id { get; set; }

    /// <summary>Null = applies to every profile.</summary>
    public int? ProfileId { get; set; }
    public SearchProfile? Profile { get; set; }

    public RuleTarget Target { get; set; }
    public RuleMatchType MatchType { get; set; }
    public string Value { get; set; } = string.Empty;
    public RuleAction Action { get; set; }
    public bool Enabled { get; set; } = true;

    public int HitCount { get; set; }
    public DateTimeOffset? LastHitAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
