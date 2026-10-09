using Jobnator.Core.Domain;
using Jobnator.Core.Rules;

namespace Jobnator.Api.Contracts;

/// <summary>Request validation. Each method returns field → messages; empty means valid.</summary>
public static class Validation
{
    public static Dictionary<string, string[]> Profile(ProfileRequest r)
    {
        var e = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 100) e["name"] = ["Required, up to 100 characters."];
        if (string.IsNullOrWhiteSpace(r.Keywords) || r.Keywords.Length > 500) e["keywords"] = ["Required, up to 500 characters."];
        if (r.Location is null || r.Location.Length > 200) e["location"] = ["Up to 200 characters."];
        if (r.IntervalMinutes is < 10 or > 1440) e["intervalMinutes"] = ["Between 10 and 1440."];
        if (r.MaxPages is < 1 or > 10) e["maxPages"] = ["Between 1 and 10."];
        if (r.MaxApplicants is < 1) e["maxApplicants"] = ["Must be positive."];
        return e;
    }

    public static Dictionary<string, string[]> Rule(RuleTarget target, RuleMatchType matchType, string? value)
    {
        var e = new Dictionary<string, string[]>();
        if (!Enum.IsDefined(target)) e["target"] = ["Invalid target."];
        if (!Enum.IsDefined(matchType)) e["matchType"] = ["Invalid match type."];
        if (string.IsNullOrWhiteSpace(value) || value.Length > 500) e["value"] = ["Required, up to 500 characters."];
        else if (matchType == RuleMatchType.Regex && !RuleEngine.IsValidRegex(value)) e["value"] = ["Invalid regular expression."];
        return e;
    }

    public static Dictionary<string, string[]> Settings(SettingsDto s)
    {
        var e = new Dictionary<string, string[]>();
        if (!SupportedLanguages.IsSupported(s.Language)) e["language"] = [$"One of: {string.Join(", ", SupportedLanguages.All)}."];
        if (s.RetentionDays is < 1 or > 90) e["retentionDays"] = ["Between 1 and 90."];
        if (s.NotifyMinMatchScore is < 0 or > 100) e["notifyMinMatchScore"] = ["Between 0 and 100."];
        if (s.NotifyMaxApplicants is < 1) e["notifyMaxApplicants"] = ["Must be positive."];
        if (s.HealthAlertThreshold is < 1 or > 20) e["healthAlertThreshold"] = ["Between 1 and 20."];
        if (!IsTime(s.QuietHoursStart)) e["quietHoursStart"] = ["Format HH:mm."];
        if (!IsTime(s.QuietHoursEnd)) e["quietHoursEnd"] = ["Format HH:mm."];
        try { TimeZoneInfo.FindSystemTimeZoneById(s.TimeZone); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException) { e["timeZone"] = ["Unknown time zone."]; }
        return e;
    }

    private static bool IsTime(string? value) => string.IsNullOrEmpty(value) || TimeOnly.TryParseExact(value, "HH:mm", out _);
}
