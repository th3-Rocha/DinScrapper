using Jobnator.Core.Text;

namespace Jobnator.Core.Classification;

public static class MatchScorer
{
    /// <summary>Percentage (0–100) of highlight keywords found in the title or description. Title hits count double.</summary>
    public static int Score(string title, string description, IReadOnlyCollection<string> keywords)
    {
        if (keywords.Count == 0) return 0;

        var t = TextNormalizer.Normalize(title);
        var d = TextNormalizer.Normalize(description);
        double points = 0;
        foreach (var k in keywords.Select(TextNormalizer.Normalize).Where(k => k.Length > 0))
        {
            if (t.Contains(k)) points += 2;
            else if (d.Contains(k)) points += 1;
        }
        return (int)Math.Min(100, Math.Round(points / keywords.Count * 100));
    }
}
