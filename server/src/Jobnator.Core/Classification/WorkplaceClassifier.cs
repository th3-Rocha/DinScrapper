using Jobnator.Core.Domain;
using Jobnator.Core.Text;

namespace Jobnator.Core.Classification;

/// <summary>
/// Classifies a job as remote / hybrid / on-site from its text in English, Portuguese or Italian.
/// Order of evidence: title, then location line, then description. Hybrid wins over remote because
/// hybrid posts usually also mention "remote" days.
/// </summary>
public static class WorkplaceClassifier
{
    private static readonly string[] Hybrid = ["hybrid", "hibrido", "ibrido", "modalita ibrida", "lavoro ibrido"];
    private static readonly string[] Remote =
        ["remote", "remoto", "remota", "home office", "home-office", "trabalho remoto", "100% remoto",
         "anywhere", "work from home", "smart working", "full remote", "lavoro da remoto", "teletrabalho"];
    private static readonly string[] OnSite =
        ["on-site", "onsite", "on site", "presencial", "in sede", "in presenza", "in ufficio", "office-based"];

    /// <param name="linkedInWorkplace">Workplace type from the search filter that returned the job, if known.</param>
    public static WorkplaceType Classify(string title, string location, string description, WorkplaceType linkedInWorkplace = WorkplaceType.Unknown)
    {
        foreach (var text in new[] { title, location })
        {
            var found = Find(TextNormalizer.Normalize(text));
            if (found != WorkplaceType.Unknown) return found;
        }

        var fromDescription = Find(TextNormalizer.Normalize(description));
        if (fromDescription != WorkplaceType.Unknown) return fromDescription;

        return linkedInWorkplace;
    }

    private static WorkplaceType Find(string normalized)
    {
        if (normalized.Length == 0) return WorkplaceType.Unknown;
        if (Hybrid.Any(normalized.Contains)) return WorkplaceType.Hybrid;
        if (Remote.Any(normalized.Contains)) return WorkplaceType.Remote;
        if (OnSite.Any(normalized.Contains)) return WorkplaceType.OnSite;
        return WorkplaceType.Unknown;
    }
}
