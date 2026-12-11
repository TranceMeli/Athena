namespace Athena.Api.Common.Contracts;

// ---------- Disziplinen ----------

public sealed record DisciplineInfo(string Slug, string NameKey);

public sealed record SetDisciplinesResult(bool Success, IReadOnlyList<string> UnknownSlugs);

/// <summary>Contract of the Disciplines module: catalog and assignment to profiles. Disciplines are data, not constants.</summary>
public interface IDisciplineCatalog
{
    Task<IReadOnlyList<DisciplineInfo>> ListActiveAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DisciplineInfo>> GetForProfileAsync(Guid profileId, CancellationToken cancellationToken);

    /// <summary>Replaces the disciplines of the profile. Unknown or inactive slugs result in an error without a change.</summary>
    Task<SetDisciplinesResult> SetForProfileAsync(
        Guid profileId, IReadOnlyCollection<string> slugs, CancellationToken cancellationToken);
}

// ---------- Bilder ----------

public enum ProfileImageKind
{
    Avatar,
    Banner,

    /// <summary>Work image: the aspect ratio is preserved, the size is limited on the longer side.</summary>
    Work,
}

public sealed record ImageVariantInfo(string Url, int Width, int Height);

/// <summary>A stored image with its variants (e.g. "s", "m", "l"), each with URL and dimensions.</summary>
public sealed record ImageInfo(Guid Id, IReadOnlyDictionary<string, ImageVariantInfo> Variants);

public enum ImageError
{
    None,
    Unsupported,
    TooLarge,
    TooSmall,
    DimensionsTooLarge,
    Corrupt,

    /// <summary>The storage of the profile is full.</summary>
    QuotaExceeded,
}

public sealed record ImageSaveResult(ImageInfo? Image, ImageError Error)
{
    public bool Succeeded => Image is not null;
}

/// <summary>Contract of the Media module for profile images (avatar, banner).</summary>
public interface IProfileImages
{
    /// <summary>Checks, resizes, crops and stores the image. Metadata (EXIF, GPS) is lost in the process.</summary>
    Task<ImageSaveResult> SaveAsync(
        Guid ownerProfileId, ProfileImageKind kind, Stream content, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, ImageInfo>> GetAsync(
        IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken);

    Task DeleteAsync(Guid assetId, CancellationToken cancellationToken);
}

// ---------- Audio ----------

/// <summary>A stored audio file: address, format, duration and size.</summary>
public sealed record AudioInfo(Guid Id, string Url, string ContentType, int DurationSeconds, long SizeBytes);

public enum AudioError
{
    None,
    Unsupported,
    TooLarge,
    Corrupt,
    TooShort,
    QuotaExceeded,
}

public sealed record AudioSaveResult(AudioInfo? Audio, AudioError Error)
{
    public bool Succeeded => Audio is not null;
}

/// <summary>Contract of the Media module for audio (MP3, WAV). Tags and metadata are removed on saving.</summary>
public interface IProfileAudio
{
    Task<AudioSaveResult> SaveAsync(Guid ownerProfileId, Stream content, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, AudioInfo>> GetAsync(
        IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken);

    Task DeleteAsync(Guid assetId, CancellationToken cancellationToken);
}

// ---------- Account status ----------

/// <summary>Contract of the Identity module: is the account active (email confirmed)? Only then is a profile public.</summary>
public interface IAccountStatus
{
    Task<bool> IsActiveAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Email address of the account (for system mails, e.g. inquiries to the artist).</summary>
    Task<string?> GetEmailAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Returns the active ones among the given users (one query instead of one per user).</summary>
    Task<IReadOnlySet<Guid>> FilterActiveAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
