namespace Athena.Api.Common.Contracts;

/// <summary>Storage used by a profile: number of files and total size.</summary>
public sealed record MediaUsage(int Files, long Bytes);

/// <summary>Contract of the Media module for cleanup: remove files and entries for good, read storage usage.</summary>
public interface IMediaCleanup
{
    /// <summary>Deletes the given media including files. Unknown ids are ignored.</summary>
    Task DeleteAssetsAsync(IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken);

    /// <summary>Deletes all media of a profile (on account deletion).</summary>
    Task DeleteAllForProfileAsync(Guid profileId, CancellationToken cancellationToken);

    Task<MediaUsage> GetUsageAsync(Guid profileId, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes media that is used nowhere (no avatar, banner, work image or audio) and older than the given time,
    /// e.g. after aborted uploads. Returns the count.
    /// </summary>
    Task<int> DeleteUnreferencedAsync(DateTimeOffset olderThan, CancellationToken cancellationToken);
}

/// <summary>
/// A module contributes a section to the data export (Art. 15 and 20 GDPR). The Identity endpoint collects all sections
/// into one JSON file, without knowing the modules. Returning null = nothing to export.
/// </summary>
public interface IUserDataSource
{
    string Section { get; }

    Task<object?> ExportAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>Contract of the Media module: write all files of a profile as a ZIP (data export).</summary>
public interface IMediaArchive
{
    Task WriteZipAsync(Guid profileId, Stream output, CancellationToken cancellationToken);
}

/// <summary>
/// Log of security-relevant events (password and email change, MFA, admin actions, account deletion).
/// It stores only the event name, time, triggering account id and a short note without personal data.
/// </summary>
public interface IAuditLog
{
    Task RecordAsync(Guid? actorUserId, string name, string? detail, CancellationToken cancellationToken);
}
