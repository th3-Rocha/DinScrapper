using Jobnator.Core.Domain;

namespace Jobnator.Infrastructure.Persistence.Seeding;

/// <summary>Initial data for a fresh database. Mirrors v1's defaults and hardcoded filters.</summary>
internal static class DefaultData
{
    public static AppSettings Settings() => new()
    {
        Language = SupportedLanguages.PortugueseBrazil,
        RetentionDays = 1,
        // v1 only notified for jobs that were neither English nor undefined.
        NotifyLanguages = [JobLanguage.Pt, JobLanguage.It],
        HighlightKeywords = ["C#", ".NET", "ASP.NET", "SQL", "PostgreSQL", "Docker"],
    };

    public static SearchProfile Profile() => new()
    {
        Name = ".NET Brazil (remote)",
        Keywords = "C# OR .NET OR Backend",
        Location = "Brazil",
        WorkplaceTypes = [WorkplaceType.Remote],
        Sources = [JobSource.LinkedIn, JobSource.Gupy],
        TitleMustContain = ["c#", ".net", "backend", "dotnet"],
        MaxApplicants = 200,
        IntervalMinutes = 30,
    };

    public static IEnumerable<FilterRule> Rules()
    {
        yield return new FilterRule
        {
            Target = RuleTarget.Company,
            MatchType = RuleMatchType.Contains,
            Value = "BairesDev",
            Action = RuleAction.Drop,
        };

        string[] titleWords = ["suporte", "help desk", "vendas", "atendimento", "professor", "tutor"];
        foreach (var word in titleWords)
        {
            yield return new FilterRule
            {
                Target = RuleTarget.Title,
                MatchType = RuleMatchType.WholeWord,
                Value = word,
                Action = RuleAction.Drop,
            };
        }
    }
}
