namespace Jobnator.Core.Domain;

/// <summary>UI / notification languages, as BCP 47 tags shared with the apps.</summary>
public static class SupportedLanguages
{
    public const string English = "en";
    public const string PortugueseBrazil = "pt-BR";
    public const string Italian = "it";

    public static readonly IReadOnlyList<string> All = [English, PortugueseBrazil, Italian];

    public static bool IsSupported(string? tag) =>
        tag is not null && All.Contains(tag, StringComparer.OrdinalIgnoreCase);
}
