namespace Jobnator.Core.Domain;

// Explicit values: these are persisted, so reordering must never change their meaning.

/// <summary>Workplace type. Values match LinkedIn's <c>f_WT</c> search filter.</summary>
public enum WorkplaceType
{
    Unknown = 0,
    OnSite = 1,
    Remote = 2,
    Hybrid = 3,
}

public enum JobLanguage
{
    Unknown = 0,
    En = 1,
    Pt = 2,
    It = 3,
}

public enum JobStatus
{
    New = 0,
    Seen = 1,
    Saved = 2,
    Applied = 3,
    Dismissed = 4,
    /// <summary>Stored but hidden by a filter rule with <see cref="RuleAction.Hide"/>.</summary>
    Hidden = 5,
}

public enum RuleTarget
{
    Company = 0,
    Title = 1,
    Description = 2,
    Location = 3,
}

public enum RuleMatchType
{
    Contains = 0,
    WholeWord = 1,
    Exact = 2,
    Regex = 3,
}

public enum RuleAction
{
    /// <summary>The job is never stored.</summary>
    Drop = 0,
    /// <summary>The job is stored with <see cref="JobStatus.Hidden"/>.</summary>
    Hide = 1,
    /// <summary>The job bypasses every Drop/Hide rule.</summary>
    Allow = 2,
}

public enum ScrapeRunStatus
{
    Running = 0,
    Ok = 1,
    Empty = 2,
    Captcha = 3,
    AuthWall = 4,
    Timeout = 5,
    Error = 6,
}

/// <summary>Job board a job comes from.</summary>
public enum JobSource
{
    LinkedIn = 0,
    /// <summary>gupy.io — the largest job board in Brazil.</summary>
    Gupy = 1,
    /// <summary>himalayas.app — remote jobs worldwide, mostly in English.</summary>
    Himalayas = 2,
    /// <summary>it.jobrapido.com — Italian job aggregator.</summary>
    Jobrapido = 3,
    /// <summary>talent.com — job aggregator with country sites (Italy, Brazil…).</summary>
    Talent = 4,
}

public enum NotificationMode
{
    PerJob = 0,
    Digest = 1,
}
