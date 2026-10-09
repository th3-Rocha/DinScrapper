namespace Jobnator.Infrastructure;

public sealed class JobnatorOptions
{
    /// <summary>Bearer token required by every API call. Env: <c>JOBNATOR_API_TOKEN</c>.</summary>
    public string ApiToken { get; set; } = string.Empty;

    /// <summary>Public base URL of the server, used in the pairing QR. Env: <c>PUBLIC_URL</c>.</summary>
    public string? PublicUrl { get; set; }

    /// <summary>Apply migrations and seed on startup. Env: <c>MIGRATE_ON_STARTUP</c>.</summary>
    public bool MigrateOnStartup { get; set; } = true;
}
