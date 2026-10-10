using Jobnator.Core.Domain;
using Jobnator.Core.Text;

namespace Jobnator.Core.Classification;

/// <summary>
/// Classifies a job as remote / hybrid / on-site from its text in English, Portuguese or Italian.
/// Title and location are short, so single words are trusted there. Descriptions are long and mention
/// "hybrid cloud" or "remote team", so only explicit phrases count. Hybrid wins over remote because
/// hybrid posts usually also mention remote days.
/// </summary>
public static class WorkplaceClassifier
{
    private static readonly string[] HybridWords = ["hybrid", "hibrido", "hibrida", "ibrido", "ibrida"];
    private static readonly string[] RemoteWords = ["remote", "remoto", "remota", "home office", "home-office", "anywhere", "smart working", "teletrabalho"];
    private static readonly string[] OnSiteWords = ["on-site", "onsite", "on site", "presencial", "in sede", "in presenza"];

    private static readonly string[] HybridPhrases =
    [
        "hybrid work", "hybrid model", "hybrid role", "hybrid position", "hybrid schedule", "hybrid setup", "(hybrid)",
        "modelo hibrido", "regime hibrido", "formato hibrido", "trabalho hibrido", "modalidade hibrida", "atuacao hibrida",
        "modalita ibrida", "lavoro ibrido", "lavoro ibrida", "modello ibrido", "formula ibrida", "in modalita ibrida",
        "modelo de trabalho hibrido", "trabalho em formato hibrido",
        "days in the office", "days per week in the office", "dias no escritorio", "dias presenciais", "giorni in ufficio",
    ];
    private static readonly string[] RemotePhrases =
    [
        "fully remote", "100% remote", "remote position", "remote role", "work from home", "remote-first", "remote first",
        "trabalho remoto", "100% remoto", "modelo remoto", "regime remoto", "vaga remota", "atuacao remota", "home office",
        "full remote", "lavoro da remoto", "completamente da remoto", "smart working", "da remoto", "lavoro agile",
        "modelo de trabalho remoto",
    ];
    private static readonly string[] OnSitePhrases =
    [
        "on-site role", "onsite role", "on-site position", "work on-site", "office-based", "100% on-site",
        "100% presencial", "trabalho presencial", "modelo presencial", "regime presencial", "atuacao presencial", "vaga presencial",
        "lavoro in sede", "in presenza", "presso la sede", "modelo de trabalho presencial",
    ];

    /// <param name="searchWorkplace">Workplace type guaranteed by the search filter, if any.</param>
    public static WorkplaceType Classify(string title, string location, string description, WorkplaceType searchWorkplace = WorkplaceType.Unknown)
    {
        foreach (var text in new[] { title, location })
        {
            var found = Find(TextNormalizer.Normalize(text), HybridWords, RemoteWords, OnSiteWords);
            if (found != WorkplaceType.Unknown) return found;
        }

        var fromDescription = Find(TextNormalizer.Normalize(description), HybridPhrases, RemotePhrases, OnSitePhrases);
        if (fromDescription != WorkplaceType.Unknown) return fromDescription;

        return searchWorkplace;
    }

    private static WorkplaceType Find(string normalized, string[] hybrid, string[] remote, string[] onSite)
    {
        if (normalized.Length == 0) return WorkplaceType.Unknown;
        if (hybrid.Any(normalized.Contains)) return WorkplaceType.Hybrid;
        if (remote.Any(normalized.Contains)) return WorkplaceType.Remote;
        if (onSite.Any(normalized.Contains)) return WorkplaceType.OnSite;
        return WorkplaceType.Unknown;
    }
}
