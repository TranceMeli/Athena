namespace Athena.Api.Common.Contracts;

// ---------- Disziplinen ----------

public sealed record DisciplineInfo(string Slug, string NameKey);

public sealed record SetDisciplinesResult(bool Success, IReadOnlyList<string> UnknownSlugs);

/// <summary>Vertrag des Disciplines-Moduls: Katalog und Zuordnung zu Profilen. Disziplinen sind Daten, keine Konstanten.</summary>
public interface IDisciplineCatalog
{
    Task<IReadOnlyList<DisciplineInfo>> ListActiveAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DisciplineInfo>> GetForProfileAsync(Guid profileId, CancellationToken cancellationToken);

    /// <summary>Ersetzt die Disziplinen des Profils. Unbekannte oder inaktive Slugs ergeben einen Fehler ohne Aenderung.</summary>
    Task<SetDisciplinesResult> SetForProfileAsync(
        Guid profileId, IReadOnlyCollection<string> slugs, CancellationToken cancellationToken);
}

// ---------- Bilder ----------

public enum ProfileImageKind
{
    Avatar,
    Banner,

    /// <summary>Werkbild: Seitenverhaeltnis bleibt erhalten, Groesse wird auf die laengere Seite begrenzt.</summary>
    Work,
}

public sealed record ImageVariantInfo(string Url, int Width, int Height);

/// <summary>Ein gespeichertes Bild mit seinen Varianten (z. B. "s", "m", "l"), jeweils mit URL und Abmessungen.</summary>
public sealed record ImageInfo(Guid Id, IReadOnlyDictionary<string, ImageVariantInfo> Variants);

public enum ImageError
{
    None,
    Unsupported,
    TooLarge,
    TooSmall,
    DimensionsTooLarge,
    Corrupt,

    /// <summary>Der Speicher des Profils ist voll.</summary>
    QuotaExceeded,
}

public sealed record ImageSaveResult(ImageInfo? Image, ImageError Error)
{
    public bool Succeeded => Image is not null;
}

/// <summary>Vertrag des Media-Moduls fuer Profilbilder (Avatar, Banner).</summary>
public interface IProfileImages
{
    /// <summary>Prueft, verkleinert, schneidet zu und speichert das Bild. Metadaten (EXIF, GPS) gehen dabei verloren.</summary>
    Task<ImageSaveResult> SaveAsync(
        Guid ownerProfileId, ProfileImageKind kind, Stream content, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, ImageInfo>> GetAsync(
        IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken);

    Task DeleteAsync(Guid assetId, CancellationToken cancellationToken);
}

// ---------- Audio ----------

/// <summary>Eine gespeicherte Audiodatei: Adresse, Format, Dauer und Groesse.</summary>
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

/// <summary>Vertrag des Media-Moduls fuer Audio (MP3, WAV). Tags und Metadaten werden beim Speichern entfernt.</summary>
public interface IProfileAudio
{
    Task<AudioSaveResult> SaveAsync(Guid ownerProfileId, Stream content, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, AudioInfo>> GetAsync(
        IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken);

    Task DeleteAsync(Guid assetId, CancellationToken cancellationToken);
}

// ---------- Konto-Status ----------

/// <summary>Vertrag des Identity-Moduls: Ist das Konto aktiv (E-Mail bestaetigt)? Nur dann ist ein Profil oeffentlich.</summary>
public interface IAccountStatus
{
    Task<bool> IsActiveAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>E-Mail-Adresse des Kontos (fuer Systemmails, z. B. Anfragen an den Kuenstler).</summary>
    Task<string?> GetEmailAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Gibt aus den uebergebenen Benutzern die aktiven zurueck (eine Abfrage statt einer je Benutzer).</summary>
    Task<IReadOnlySet<Guid>> FilterActiveAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
