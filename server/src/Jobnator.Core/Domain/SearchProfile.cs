namespace Jobnator.Core.Domain;

/// <summary>One LinkedIn search that is scraped on its own schedule.</summary>
public class SearchProfile
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>LinkedIn keyword query, e.g. <c>C# OR .NET</c>.</summary>
    public string Keywords { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public List<WorkplaceType> WorkplaceTypes { get; set; } = [];

    /// <summary>Job boards searched by this profile.</summary>
    public List<JobSource> Sources { get; set; } = [JobSource.LinkedIn];

    /// <summary>If not empty, the job title must contain at least one of these terms.</summary>
    public List<string> TitleMustContain { get; set; } = [];

    /// <summary>Languages that are stored; jobs in other languages are dropped. Empty = all.</summary>
    public List<JobLanguage> AcceptedLanguages { get; set; } = [];

    /// <summary>Jobs with more applicants than this are dropped. Null = no limit.</summary>
    public int? MaxApplicants { get; set; }

    /// <summary>How many result pages (25 jobs each) to read per run.</summary>
    public int MaxPages { get; set; } = 2;
    public int IntervalMinutes { get; set; } = 30;
    public bool Enabled { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
