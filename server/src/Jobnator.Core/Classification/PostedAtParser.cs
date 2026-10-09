using System.Text.RegularExpressions;
using Jobnator.Core.Text;

namespace Jobnator.Core.Classification;

public static partial class PostedAtParser
{
    /// <summary>"6 hours ago" / "Há 6 horas" / "2 giorni fa" → absolute time relative to <paramref name="now"/>.</summary>
    public static DateTimeOffset? Parse(string? text, DateTimeOffset now)
    {
        var t = TextNormalizer.Normalize(text);
        if (t.Length == 0) return null;

        var m = NumberRegex().Match(t);
        var n = m.Success ? int.Parse(m.Value) : 1; // "an hour ago", "um dia"

        TimeSpan unit;
        if (Has(t, "second", "segundo", "second")) unit = TimeSpan.FromSeconds(1);
        else if (Has(t, "minute", "minuto")) unit = TimeSpan.FromMinutes(1);
        else if (Has(t, "hour", "hora", "ora", "ore")) unit = TimeSpan.FromHours(1);
        else if (Has(t, "day", "dia", "giorn")) unit = TimeSpan.FromDays(1);
        else if (Has(t, "week", "semana", "settiman")) unit = TimeSpan.FromDays(7);
        else if (Has(t, "month", "mes", "mese", "mesi")) unit = TimeSpan.FromDays(30);
        else return null;

        return now - unit * n;
    }

    private static bool Has(string t, params string[] words) =>
        TextNormalizer.Words(t).Any(w => words.Any(w.StartsWith));

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberRegex();
}
