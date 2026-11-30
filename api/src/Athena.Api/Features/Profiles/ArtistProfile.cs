namespace Athena.Api.Features.Profiles;

/// <summary>
/// Oeffentliches Kuenstlerprofil. Phase 1 legt nur die Kernfelder an; Bilder, Bio, Links
/// und Disziplinen folgen in Phase 2. Die Beziehung zum Benutzer wird in AthenaDbContext
/// konfiguriert, damit sich die Module nicht gegenseitig referenzieren.
/// </summary>
public sealed class ArtistProfile
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>Kleinbuchstaben, Ziffern, Unterstrich und Bindestrich (Teil der Profil-Adresse).</summary>
    public string Username { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public bool CommentsEnabled { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
