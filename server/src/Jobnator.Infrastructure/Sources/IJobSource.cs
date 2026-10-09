using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;

namespace Jobnator.Infrastructure.Sources;

/// <summary>A job found on a board's result list. <see cref="Details"/> is filled when the list already has everything.</summary>
public sealed record Listing(string ExternalId, string Url, string Title, string Company, string Location, DateOnly? ListedDate, RawJob? Details = null);

/// <summary>The board refused or rate-limited us (CAPTCHA, 429, 403…).</summary>
public sealed class SourceBlockedException(JobSource source, string reason) : Exception($"{source} refused the request ({reason}).")
{
    public JobSource Board { get; } = source;
}

/// <summary>A job board. Implementations must be cheap to construct (they're resolved per run).</summary>
public interface IJobSource
{
    JobSource Source { get; }

    /// <summary>Recent listings for the profile (newest first, already de-duplicated).</summary>
    Task<IReadOnlyList<Listing>> SearchAsync(SearchProfile profile, CancellationToken ct);

    /// <summary>Full job for a listing without <see cref="Listing.Details"/>. Null = gone or unparseable (see <paramref name="html"/>).</summary>
    Task<(RawJob? Job, string? Html)> FetchAsync(Listing listing, CancellationToken ct);
}
