using Jobnator.Core.Domain;

namespace Jobnator.Api.Contracts;

// Shapes returned by / accepted by the API. Enums are serialized as camelCase strings.

public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);

public record JobSummaryDto(
    int Id, JobSource Source, string ExternalId, int? ProfileId, string Title, string Company, string Location,
    WorkplaceType WorkplaceType, string EmploymentType, JobLanguage Language, bool IsEasyApply,
    int? ApplicantCount, string ApplicantCountRaw, DateTimeOffset? PostedAt, string Url, int MatchScore,
    DateTimeOffset ScrapedAt, JobStatus Status, DateTimeOffset StatusChangedAt, string? Note,
    int? DuplicateOfJobId, int? HiddenByRuleId, string Snippet);

public sealed record JobDetailDto(JobSummaryDto Job, string Description);

public sealed record JobCountsDto(int New, int Seen, int Saved, int Applied, int Dismissed, int Hidden);

public sealed record UpdateJobRequest(JobStatus? Status, string? Note);

public sealed record BlockJobRequest(RuleTarget Target, string? Value, RuleAction Action = RuleAction.Hide);

public sealed record BlockJobResponse(RuleDto Rule, int HiddenCount);

public sealed record ProfileDto(
    int Id, string Name, string Keywords, string Location, List<WorkplaceType> WorkplaceTypes, List<JobSource> Sources,
    List<string> TitleMustContain, List<JobLanguage> AcceptedLanguages, int? MaxApplicants,
    int MaxPages, int IntervalMinutes, bool Enabled, DateTimeOffset CreatedAt);

public sealed record ProfileRequest(
    string Name, string Keywords, string Location, List<WorkplaceType>? WorkplaceTypes, List<JobSource>? Sources,
    List<string>? TitleMustContain, List<JobLanguage>? AcceptedLanguages, int? MaxApplicants,
    int MaxPages = 2, int IntervalMinutes = 30, bool Enabled = true);

public sealed record RuleDto(
    int Id, int? ProfileId, RuleTarget Target, RuleMatchType MatchType, string Value, RuleAction Action,
    bool Enabled, int HitCount, DateTimeOffset? LastHitAt, DateTimeOffset CreatedAt);

public sealed record RuleRequest(
    RuleTarget Target, RuleMatchType MatchType, string Value, RuleAction Action, int? ProfileId = null, bool Enabled = true);

public sealed record RuleTestRequest(RuleTarget Target, RuleMatchType MatchType, string Value);

public sealed record RuleTestResponse(int Checked, int Matches, IReadOnlyList<string> Examples);

public sealed record ScrapeRunDto(
    int Id, int? ProfileId, string? ProfileName, JobSource Source, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt,
    ScrapeRunStatus Status, int CardsFound, int New, int Skipped, int ParseErrors,
    Dictionary<string, int> FilteredByReason, string? ErrorMessage);

public sealed record TriggerScrapeRequest(int? ProfileId);

public sealed record ScraperStatusDto(bool IsRunning, int? ProfileId, ScrapeRunDto? LastRun, bool IsPaused, DateTimeOffset? NextRunAt);

public sealed record SnapshotDto(int Id, int? ScrapeRunId, string Url, string Reason, DateTimeOffset CapturedAt);

public sealed record SettingsDto(
    string Language, bool ScraperPaused, int RetentionDays, NotificationMode NotificationMode, List<JobLanguage> NotifyLanguages,
    List<WorkplaceType> NotifyWorkplaceTypes, List<JobSource> NotifySources, int NotifyMinMatchScore, int? NotifyMaxApplicants,
    bool NotifyEasyApplyOnly, string TimeZone, string? QuietHoursStart, string? QuietHoursEnd, List<string> HighlightKeywords,
    int HealthAlertThreshold);

public sealed record DeviceDto(
    int Id, string Name, string Platform, string Language, bool NotificationsEnabled,
    DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt);

public sealed record RegisterDeviceRequest(string PushToken, string? Name, string? Platform, string? Language, bool NotificationsEnabled = true);

public sealed record UpdateDeviceRequest(string? Name, string? Language, bool? NotificationsEnabled);

public sealed record StatsDto(
    IReadOnlyList<DayCount> JobsPerDay, IReadOnlyList<CompanyCount> TopCompanies,
    Dictionary<string, int> FilterReasons, JobCountsDto StatusCounts, int RunsLast24h,
    int NewLast24h, ScrapeRunDto? LastRun);

public sealed record DayCount(DateOnly Date, int Count);

public sealed record CompanyCount(string Company, int Count);

public sealed record BackupDto(int Version, SettingsDto Settings, List<ProfileRequest> Profiles, List<BackupRule> Rules);

/// <summary>Rule in a backup; profile referenced by name since ids differ between databases.</summary>
public sealed record BackupRule(RuleTarget Target, RuleMatchType MatchType, string Value, RuleAction Action, bool Enabled, string? ProfileName);

public static class Mapping
{
    public static JobSummaryDto ToSummary(this Job j) => new(
        j.Id, j.Source, j.ExternalId, j.ProfileId, j.Title, j.Company, j.Location, j.WorkplaceType, j.EmploymentType,
        j.Language, j.IsEasyApply, j.ApplicantCount, j.ApplicantCountRaw, j.PostedAt, j.Url, j.MatchScore,
        j.ScrapedAt, j.Status, j.StatusChangedAt, j.Note, j.DuplicateOfJobId, j.HiddenByRuleId, Snippet(j.Description));

    public static string Snippet(string description)
    {
        var flat = string.Join(' ', description.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return flat.Length <= 200 ? flat : flat[..200] + "…";
    }

    public static ProfileDto ToDto(this SearchProfile p) => new(
        p.Id, p.Name, p.Keywords, p.Location, p.WorkplaceTypes, p.Sources, p.TitleMustContain, p.AcceptedLanguages,
        p.MaxApplicants, p.MaxPages, p.IntervalMinutes, p.Enabled, p.CreatedAt);

    public static void Apply(this SearchProfile p, ProfileRequest r)
    {
        p.Name = r.Name.Trim();
        p.Keywords = r.Keywords.Trim();
        p.Location = r.Location.Trim();
        p.WorkplaceTypes = (r.WorkplaceTypes ?? []).Where(w => w != WorkplaceType.Unknown).Distinct().ToList();
        p.Sources = (r.Sources is { Count: > 0 } s ? s : [JobSource.LinkedIn]).Where(Enum.IsDefined).Distinct().ToList();
        p.TitleMustContain = (r.TitleMustContain ?? []).Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().ToList();
        p.AcceptedLanguages = (r.AcceptedLanguages ?? []).Where(l => l != JobLanguage.Unknown).Distinct().ToList();
        p.MaxApplicants = r.MaxApplicants;
        p.MaxPages = r.MaxPages;
        p.IntervalMinutes = r.IntervalMinutes;
        p.Enabled = r.Enabled;
    }

    public static ProfileRequest ToRequest(this SearchProfile p) => new(
        p.Name, p.Keywords, p.Location, p.WorkplaceTypes, p.Sources, p.TitleMustContain, p.AcceptedLanguages,
        p.MaxApplicants, p.MaxPages, p.IntervalMinutes, p.Enabled);

    public static RuleDto ToDto(this FilterRule r) => new(
        r.Id, r.ProfileId, r.Target, r.MatchType, r.Value, r.Action, r.Enabled, r.HitCount, r.LastHitAt, r.CreatedAt);

    public static ScrapeRunDto ToDto(this ScrapeRun r) => new(
        r.Id, r.ProfileId, r.Profile?.Name, r.Source, r.StartedAt, r.FinishedAt, r.Status, r.CardsFound, r.New, r.Skipped,
        r.ParseErrors, r.FilteredByReason, r.ErrorMessage);

    public static SettingsDto ToDto(this AppSettings s) => new(
        s.Language, s.ScraperPaused, s.RetentionDays, s.NotificationMode, s.NotifyLanguages, s.NotifyWorkplaceTypes, s.NotifySources,
        s.NotifyMinMatchScore, s.NotifyMaxApplicants, s.NotifyEasyApplyOnly, s.TimeZone,
        s.QuietHoursStart?.ToString("HH:mm"), s.QuietHoursEnd?.ToString("HH:mm"), s.HighlightKeywords, s.HealthAlertThreshold);

    public static DeviceDto ToDto(this Device d) => new(d.Id, d.Name, d.Platform, d.Language, d.NotificationsEnabled, d.CreatedAt, d.LastSeenAt);
}
