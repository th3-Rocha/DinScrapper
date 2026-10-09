using System.Text.RegularExpressions;

namespace Jobnator.Infrastructure.Sources;

public static partial class SearchTerms
{
    /// <summary>
    /// Boards other than LinkedIn don't understand boolean queries, so "title:(C# OR .NET) OR \"Backend\""
    /// becomes ["C#", ".NET", "Backend"], searched one by one.
    /// </summary>
    public static IReadOnlyList<string> Split(string keywords, int max = 4) =>
        OrRegex().Split(keywords.Replace("title:", "", StringComparison.OrdinalIgnoreCase))
            .Select(t => t.Trim().Trim('(', ')', '"', ' '))
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .ToList();

    [GeneratedRegex(@"\s+OR\s+|\s*\|\s*|,", RegexOptions.IgnoreCase)]
    private static partial Regex OrRegex();
}
