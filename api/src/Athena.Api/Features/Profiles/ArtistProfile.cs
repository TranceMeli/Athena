namespace Athena.Api.Features.Profiles;

/// <summary>
/// Oeffentliches Kuenstlerprofil. Beziehungen zu anderen Modulen (Benutzer, Bilder, Disziplinen) werden in
/// AthenaDbContext konfiguriert, damit sich die Module nicht gegenseitig referenzieren.
/// </summary>
public sealed class ArtistProfile
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>Kleinbuchstaben, Ziffern, Unterstrich und Bindestrich (Teil der Profil-Adresse).</summary>
    public string Username { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>Reiner Text (kein HTML, kein Markdown), Zeilenumbrueche erlaubt.</summary>
    public string? Bio { get; set; }

    public Guid? AvatarAssetId { get; set; }

    public Guid? BannerAssetId { get; set; }

    public bool CommentsEnabled { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Externer Link am Profil (Website, Instagram, Bandcamp, ...). Werke bekommen spaeter ebenfalls Links.</summary>
public sealed class ExternalLink
{
    public Guid Id { get; set; }

    public Guid ProfileId { get; set; }

    public string Label { get; set; } = "";

    public string Url { get; set; } = "";

    public int SortOrder { get; set; }
}
