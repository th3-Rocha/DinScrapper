using Jobnator.Core.Domain;
using Jobnator.Core.Text;

namespace Jobnator.Core.Classification;

/// <summary>
/// Detects whether a job description is English, Portuguese or Italian by counting
/// language-specific stopwords. Cheap, deterministic and good enough for job posts.
/// </summary>
public static class LanguageDetector
{
    // Words that are frequent in one language and rare in the other two (accents stripped).
    private static readonly HashSet<string> English =
    [
        "the", "and", "of", "to", "with", "for", "you", "your", "we", "our", "will", "are", "is",
        "be", "that", "this", "have", "has", "experience", "skills", "team", "work", "about", "from",
        "or", "an", "as", "at", "by", "who", "what", "requirements", "knowledge", "strong", "years",
    ];

    private static readonly HashSet<string> Portuguese =
    [
        "e", "de", "do", "da", "dos", "das", "em", "para", "com", "uma", "um", "que", "nao", "voce",
        "sua", "seu", "nosso", "nossa", "experiencia", "conhecimento", "conhecimentos", "requisitos",
        "atividades", "vaga", "empresa", "trabalho", "desenvolvimento", "sao", "como", "mais", "ao",
        "pelo", "pela", "beneficios", "desejavel", "responsabilidades",
    ];

    private static readonly HashSet<string> Italian =
    [
        "il", "lo", "la", "gli", "le", "di", "del", "della", "dei", "delle", "e", "per", "con", "un",
        "una", "che", "non", "sono", "siamo", "nostro", "nostra", "esperienza", "conoscenza",
        "requisiti", "lavoro", "azienda", "sviluppo", "anni", "ricerchiamo", "cerchiamo", "offriamo",
        "competenze", "nel", "nella", "alla", "candidato", "ruolo",
    ];

    private const int MinimumHits = 8;

    public static JobLanguage Detect(string? text)
    {
        var words = TextNormalizer.Words(TextNormalizer.Normalize(text)).ToList();
        if (words.Count < 15) return JobLanguage.Unknown;

        int en = 0, pt = 0, it = 0;
        foreach (var w in words)
        {
            if (English.Contains(w)) en++;
            if (Portuguese.Contains(w)) pt++;
            if (Italian.Contains(w)) it++;
        }

        var best = new[] { (JobLanguage.En, en), (JobLanguage.Pt, pt), (JobLanguage.It, it) }
            .OrderByDescending(x => x.Item2)
            .ToArray();

        // Need enough evidence and a clear winner (descriptions often mix English tech terms).
        if (best[0].Item2 < MinimumHits) return JobLanguage.Unknown;
        if (best[0].Item2 < best[1].Item2 * 1.3) return JobLanguage.Unknown;
        return best[0].Item1;
    }
}
