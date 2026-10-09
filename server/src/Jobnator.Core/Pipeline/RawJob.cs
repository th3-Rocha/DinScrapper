namespace Jobnator.Core.Pipeline;

/// <summary>A job as read from LinkedIn, before any classification.</summary>
public sealed record RawJob
{
    public required long LinkedInId { get; init; }
    public required string Url { get; init; }
    public string Title { get; init; } = "";
    public string Company { get; init; } = "";
    public string Location { get; init; } = "";
    public string PostedText { get; init; } = "";
    public DateOnly? ListedDate { get; init; }
    public string ApplicantsText { get; init; } = "";
    public string Description { get; init; } = "";
    public string EmploymentType { get; init; } = "";
    public string Seniority { get; init; } = "";
    public bool IsEasyApply { get; init; }
}
