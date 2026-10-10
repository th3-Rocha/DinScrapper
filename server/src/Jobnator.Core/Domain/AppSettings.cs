namespace Jobnator.Core.Domain;

/// <summary>Global settings. There is always exactly one row, with <see cref="SingletonId"/>.</summary>
public class AppSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string Language { get; set; } = SupportedLanguages.English;

    /// <summary>
    /// When true, scheduled searches stop and the server leaves the database alone, so a serverless
    /// database (Neon) can suspend. "Search now" still works.
    /// </summary>
    public bool ScraperPaused { get; set; }

    /// <summary>Jobs older than this are deleted, except saved/applied ones.</summary>
    public int RetentionDays { get; set; } = 1;

    public NotificationMode NotificationMode { get; set; } = NotificationMode.PerJob;
    // Which jobs trigger a push. Empty lists = no restriction.
    public List<JobLanguage> NotifyLanguages { get; set; } = [];
    public List<WorkplaceType> NotifyWorkplaceTypes { get; set; } = [];
    public List<JobSource> NotifySources { get; set; } = [];
    public int NotifyMinMatchScore { get; set; }
    public int? NotifyMaxApplicants { get; set; }
    public bool NotifyEasyApplyOnly { get; set; }
    /// <summary>IANA time zone used for quiet hours, e.g. America/Sao_Paulo.</summary>
    public string TimeZone { get; set; } = "America/Sao_Paulo";
    public TimeOnly? QuietHoursStart { get; set; }
    public TimeOnly? QuietHoursEnd { get; set; }

    /// <summary>Skills highlighted in descriptions and used for the match score.</summary>
    public List<string> HighlightKeywords { get; set; } = [];

    /// <summary>Consecutive failed/empty runs before a health alert is pushed.</summary>
    public int HealthAlertThreshold { get; set; } = 3;
    public DateTimeOffset? LastHealthAlertAt { get; set; }
}
