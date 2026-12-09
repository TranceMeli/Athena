namespace Athena.Api.Common.Contracts;

/// <summary>Belegter Speicher eines Profils: Anzahl Dateien und Gesamtgroesse.</summary>
public sealed record MediaUsage(int Files, long Bytes);

/// <summary>Vertrag des Media-Moduls zum Aufraeumen: Dateien und Eintraege endgueltig entfernen, Speicherverbrauch lesen.</summary>
public interface IMediaCleanup
{
    /// <summary>Loescht die genannten Medien samt Dateien. Unbekannte Ids werden ignoriert.</summary>
    Task DeleteAssetsAsync(IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken);

    /// <summary>Loescht alle Medien eines Profils (bei der Kontoloeschung).</summary>
    Task DeleteAllForProfileAsync(Guid profileId, CancellationToken cancellationToken);

    Task<MediaUsage> GetUsageAsync(Guid profileId, CancellationToken cancellationToken);
}

/// <summary>
/// Ein Modul steuert einen Abschnitt zum Datenexport bei (Art. 15 und 20 DSGVO). Der Identity-Endpunkt sammelt alle Abschnitte
/// in einer JSON-Datei, ohne die Module zu kennen. Rueckgabe null = nichts zu exportieren.
/// </summary>
public interface IUserDataSource
{
    string Section { get; }

    Task<object?> ExportAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>Vertrag des Media-Moduls: alle Dateien eines Profils als ZIP schreiben (Datenexport).</summary>
public interface IMediaArchive
{
    Task WriteZipAsync(Guid profileId, Stream output, CancellationToken cancellationToken);
}

/// <summary>
/// Protokoll sicherheitsrelevanter Ereignisse (Passwort- und E-Mail-Aenderung, MFA, Admin-Aktionen, Kontoloeschung).
/// Es speichert nur Ereignisname, Zeit, auslosende Konto-Id und eine kurze Angabe ohne personenbezogene Daten.
/// </summary>
public interface IAuditLog
{
    Task RecordAsync(Guid? actorUserId, string name, string? detail, CancellationToken cancellationToken);
}
