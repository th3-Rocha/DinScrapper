using System.Security.Cryptography;

namespace Jobnator.Api.Auth;

public static class ApiTokenSetup
{
    public const int MinimumLength = 24;

    /// <summary>
    /// Returns the configured token. In Development a random one is generated when missing;
    /// anywhere else a missing or short token stops the server, so it is never exposed unprotected.
    /// </summary>
    public static string Resolve(string? configured, IHostEnvironment env, out bool generated)
    {
        generated = false;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (configured.Trim().Length < MinimumLength)
                throw new InvalidOperationException($"JOBNATOR_API_TOKEN must be at least {MinimumLength} characters.");
            return configured.Trim();
        }

        if (!env.IsDevelopment())
            throw new InvalidOperationException(
                "JOBNATOR_API_TOKEN is not set. Generate one with `openssl rand -hex 32` and set it as a config var.");

        generated = true;
        return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    }
}
