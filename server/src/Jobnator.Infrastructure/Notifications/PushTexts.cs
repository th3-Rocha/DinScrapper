using Jobnator.Core.Domain;

namespace Jobnator.Infrastructure.Notifications;

/// <summary>Server-side push texts in the three supported languages.</summary>
public sealed record PushTexts(
    string NewJobTitle,
    string NewJobsTitle,
    string AndMore,
    string Remote,
    string Hybrid,
    string OnSite,
    string Applicants,
    string HealthTitle,
    string HealthBody,
    string TestTitle,
    string TestBody)
{
    private static readonly PushTexts En = new(
        "New job: {0}", "{0} new jobs", "and {0} more",
        "Remote", "Hybrid", "On-site", "{0} applicants",
        "Jobnator needs attention",
        "The last {0} searches failed ({1}). LinkedIn may have changed its pages or is blocking requests.",
        "🔔 Test notification", "Jobnator is connected. Push notifications are working!");

    private static readonly PushTexts Pt = new(
        "Nova vaga: {0}", "{0} novas vagas", "e mais {0}",
        "Remoto", "Híbrido", "Presencial", "{0} candidatos",
        "O Jobnator precisa de atenção",
        "As últimas {0} buscas falharam ({1}). O LinkedIn pode ter mudado as páginas ou está bloqueando.",
        "🔔 Notificação de teste", "O Jobnator está conectado. As notificações estão funcionando!");

    private static readonly PushTexts It = new(
        "Nuova offerta: {0}", "{0} nuove offerte", "e altre {0}",
        "Da remoto", "Ibrido", "In sede", "{0} candidati",
        "Jobnator richiede attenzione",
        "Le ultime {0} ricerche sono fallite ({1}). LinkedIn potrebbe aver cambiato le pagine o bloccare le richieste.",
        "🔔 Notifica di prova", "Jobnator è connesso. Le notifiche funzionano!");

    public static PushTexts For(string? language) => language?.ToLowerInvariant() switch
    {
        "pt-br" or "pt" => Pt,
        "it" => It,
        _ => En,
    };

    public string Workplace(WorkplaceType type) => type switch
    {
        WorkplaceType.Remote => Remote,
        WorkplaceType.Hybrid => Hybrid,
        WorkplaceType.OnSite => OnSite,
        _ => "",
    };
}
