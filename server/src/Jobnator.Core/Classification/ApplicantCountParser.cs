using System.Text.RegularExpressions;
using Jobnator.Core.Text;

namespace Jobnator.Core.Classification;

public static partial class ApplicantCountParser
{
    /// <summary>
    /// "Over 200 applicants" / "Mais de 200 candidaturas" / "Oltre 200 candidati" → 201,
    /// "Be among the first 25 applicants" → 25, "31 candidati" → 31, empty → null.
    /// </summary>
    public static int? Parse(string? text)
    {
        var t = TextNormalizer.Normalize(text);
        if (t.Length == 0) return null;

        var number = NumberRegex().Match(t);
        if (!number.Success) return null;
        var n = int.Parse(number.Value.Replace(".", "").Replace(",", ""));

        if (t.Contains("over") || t.Contains("mais de") || t.Contains("oltre") || t.Contains("more than"))
            return n + 1;
        return n;
    }

    [GeneratedRegex(@"\d[\d.,]*")]
    private static partial Regex NumberRegex();
}
