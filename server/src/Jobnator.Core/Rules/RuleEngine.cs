using System.Text.RegularExpressions;
using Jobnator.Core.Domain;
using Jobnator.Core.Text;

namespace Jobnator.Core.Rules;

public sealed record RuleSubject(string Title, string Company, string Location, string Description);

public sealed record RuleOutcome(RuleAction? Action, FilterRule? Rule)
{
    public static readonly RuleOutcome None = new(null, null);
}

public static class RuleEngine
{
    /// <summary>
    /// Allow rules win over everything; otherwise the first Drop, then the first Hide.
    /// Rules scoped to another profile are ignored.
    /// </summary>
    public static RuleOutcome Evaluate(RuleSubject subject, IEnumerable<FilterRule> rules, int? profileId)
    {
        FilterRule? drop = null, hide = null;
        foreach (var rule in rules)
        {
            if (!rule.Enabled) continue;
            if (rule.ProfileId is not null && rule.ProfileId != profileId) continue;
            if (!Matches(rule, subject)) continue;

            switch (rule.Action)
            {
                case RuleAction.Allow: return new(RuleAction.Allow, rule);
                case RuleAction.Drop: drop ??= rule; break;
                case RuleAction.Hide: hide ??= rule; break;
            }
        }

        if (drop is not null) return new(RuleAction.Drop, drop);
        if (hide is not null) return new(RuleAction.Hide, hide);
        return RuleOutcome.None;
    }

    public static bool Matches(FilterRule rule, RuleSubject subject)
    {
        var raw = rule.Target switch
        {
            RuleTarget.Company => subject.Company,
            RuleTarget.Title => subject.Title,
            RuleTarget.Location => subject.Location,
            RuleTarget.Description => subject.Description,
            _ => "",
        };
        if (string.IsNullOrWhiteSpace(rule.Value)) return false;

        if (rule.MatchType == RuleMatchType.Regex)
        {
            try
            {
                return Regex.IsMatch(raw, rule.Value, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
            }
            catch (Exception e) when (e is ArgumentException or RegexMatchTimeoutException)
            {
                return false;
            }
        }

        var text = TextNormalizer.Normalize(raw);
        var value = TextNormalizer.Normalize(rule.Value).Trim();

        return rule.MatchType switch
        {
            RuleMatchType.Contains => text.Contains(value),
            RuleMatchType.Exact => text.Trim() == value,
            RuleMatchType.WholeWord => Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(value)}(?![\p{{L}}\p{{N}}])"),
            _ => false,
        };
    }

    public static bool IsValidRegex(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(100));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
