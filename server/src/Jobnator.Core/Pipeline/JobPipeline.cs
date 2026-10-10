using Jobnator.Core.Classification;
using Jobnator.Core.Domain;
using Jobnator.Core.Rules;
using Jobnator.Core.Text;

namespace Jobnator.Core.Pipeline;

public static class FilterReasons
{
    public const string Title = "title";
    public const string Language = "language";
    public const string Workplace = "workplace";
    public const string Applicants = "applicants";
    public const string Location = "location";
    public static string Rule(int id) => $"rule:{id}";
}

public sealed record PipelineResult(Job? Job, string? DroppedReason, FilterRule? MatchedRule)
{
    public bool Accepted => Job is not null;
}

/// <summary>Turns a <see cref="RawJob"/> into a classified <see cref="Job"/>, or explains why it was dropped.</summary>
public static class JobPipeline
{
    public static PipelineResult Process(
        RawJob raw, SearchProfile profile, AppSettings settings, IReadOnlyList<FilterRule> rules, DateTimeOffset now)
    {
        var subject = new RuleSubject(raw.Title, raw.Company, raw.Location, raw.Description);
        var outcome = RuleEngine.Evaluate(subject, rules, profile.Id);
        var allowed = outcome.Action == RuleAction.Allow;

        if (outcome.Action == RuleAction.Drop)
            return Dropped(FilterReasons.Rule(outcome.Rule!.Id), outcome.Rule);

        var language = LanguageDetector.Detect(raw.Description);
        // LinkedIn applies the profile's workplace filter itself; other boards report it explicitly.
        var searchWorkplace = raw.Source == JobSource.LinkedIn && profile.WorkplaceTypes.Count == 1 ? profile.WorkplaceTypes[0] : WorkplaceType.Unknown;
        var workplace = raw.KnownWorkplace != WorkplaceType.Unknown
            ? raw.KnownWorkplace
            : WorkplaceClassifier.Classify(raw.Title, raw.Location, raw.Description, searchWorkplace);
        var applicants = ApplicantCountParser.Parse(raw.ApplicantsText);

        if (!allowed)
        {
            if (!TitleMatches(profile, raw.Title)) return Dropped(FilterReasons.Title);

            if (profile.AcceptedLanguages.Count > 0 && language != JobLanguage.Unknown && !profile.AcceptedLanguages.Contains(language))
                return Dropped(FilterReasons.Language);

            // Unknown workplace is kept: LinkedIn already filtered by workplace in the search.
            if (profile.WorkplaceTypes.Count > 0 && workplace != WorkplaceType.Unknown && !profile.WorkplaceTypes.Contains(workplace))
                return Dropped(FilterReasons.Workplace);

            if (profile.MaxApplicants is { } max && applicants > max)
                return Dropped(FilterReasons.Applicants);

            if (raw.LocationRestrictions.Count > 0 && !LocationAllowed(raw.LocationRestrictions, profile.Location))
                return Dropped(FilterReasons.Location);
        }

        var hidden = outcome.Action == RuleAction.Hide;
        var job = new Job
        {
            Source = raw.Source,
            ExternalId = raw.ExternalId,
            ProfileId = profile.Id,
            Title = Truncate(raw.Title.Length > 0 ? raw.Title : "(untitled)", 500),
            Company = Truncate(raw.Company, 300),
            Location = Truncate(raw.Location, 300),
            WorkplaceType = workplace,
            EmploymentType = Truncate(raw.EmploymentType, 100),
            Language = language,
            IsEasyApply = raw.IsEasyApply,
            ApplicantCount = applicants,
            ApplicantCountRaw = Truncate(raw.ApplicantsText, 100),
            PostedAt = PostedAtParser.Parse(raw.PostedText, now)
                       ?? (raw.ListedDate is { } d ? new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null),
            Description = raw.Description,
            Url = Truncate(raw.Url, 1000),
            MatchScore = MatchScorer.Score(raw.Title, raw.Description, settings.HighlightKeywords),
            ScrapedAt = now,
            Status = hidden ? JobStatus.Hidden : JobStatus.New,
            StatusChangedAt = now,
            HiddenByRuleId = hidden ? outcome.Rule!.Id : null,
        };
        return new PipelineResult(job, null, outcome.Rule);

        static PipelineResult Dropped(string reason, FilterRule? rule = null) => new(null, reason, rule);
    }

    /// <summary>True when the profile has no title terms, or the title contains at least one of them.</summary>
    public static bool TitleMatches(SearchProfile profile, string rawTitle)
    {
        if (profile.TitleMustContain.Count == 0) return true;
        var title = TextNormalizer.Normalize(rawTitle);
        return profile.TitleMustContain.Any(term => title.Contains(TextNormalizer.Normalize(term)) ||
                                                    (term.Equals("c#", StringComparison.OrdinalIgnoreCase) && title.Contains("c sharp")));
    }

    /// <summary>Key used to spot reposts: same company and title, ignoring case/accents/punctuation.</summary>
    public static string DuplicateKey(string company, string title) =>
        string.Join(' ', TextNormalizer.Words(TextNormalizer.Normalize(company))) + "|" +
        string.Join(' ', TextNormalizer.Words(TextNormalizer.Normalize(title)));

    /// <summary>A remote job restricted to some countries is kept if the profile location mentions one of them.</summary>
    public static bool LocationAllowed(IReadOnlyList<string> restrictions, string profileLocation)
    {
        var location = TextNormalizer.Normalize(profileLocation);
        if (location.Length == 0) return true;
        return restrictions.Select(TextNormalizer.Normalize).Any(r =>
            r.Length > 0 && (location.Contains(r) || r.Contains(location) || r is "worldwide" or "anywhere" ||
                             (r == "europe" && EuropeanCountries.Any(location.Contains))));
    }

    private static readonly string[] EuropeanCountries = ["italy", "italia", "europe", "european union", "eu", "portugal", "spain", "germany", "france"];

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
