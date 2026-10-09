namespace Jobnator.Core.Domain;

public class Job
{
    public int Id { get; set; }
    public JobSource Source { get; set; }

    /// <summary>Id of the job on its source board (LinkedIn posting id, Gupy id, Himalayas guid…).</summary>
    public string ExternalId { get; set; } = string.Empty;

    public int? ProfileId { get; set; }
    public SearchProfile? Profile { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public WorkplaceType WorkplaceType { get; set; }
    public string EmploymentType { get; set; } = string.Empty;
    public JobLanguage Language { get; set; }
    public bool IsEasyApply { get; set; }

    /// <summary>Parsed applicant count; null when LinkedIn doesn't show it.</summary>
    public int? ApplicantCount { get; set; }
    /// <summary>Text as shown by LinkedIn, e.g. "Over 200 applicants".</summary>
    public string ApplicantCountRaw { get; set; } = string.Empty;

    public DateTimeOffset? PostedAt { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public int MatchScore { get; set; }
    public DateTimeOffset ScrapedAt { get; set; } = DateTimeOffset.UtcNow;

    public JobStatus Status { get; set; } = JobStatus.New;
    public DateTimeOffset StatusChangedAt { get; set; } = DateTimeOffset.UtcNow;
    public int? HiddenByRuleId { get; set; }
    public string? Note { get; set; }

    /// <summary>Normalized "company|title", used to detect reposts.</summary>
    public string DuplicateKey { get; set; } = string.Empty;

    /// <summary>When the push for this job was handled (sent, digested or skipped). Null = pending.</summary>
    public DateTimeOffset? NotifiedAt { get; set; }

    /// <summary>Set when this job looks like a repost of an earlier one.</summary>
    public int? DuplicateOfJobId { get; set; }

    /// <summary>Saved and applied jobs survive retention cleanup.</summary>
    public bool IsKept => Status is JobStatus.Saved or JobStatus.Applied;
}
