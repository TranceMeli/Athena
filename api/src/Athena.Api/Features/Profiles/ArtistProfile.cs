namespace Athena.Api.Features.Profiles;

/// <summary>
/// Public artist profile. Relationships to other modules (user, images, disciplines) are configured in
/// AthenaDbContext, so that the modules do not reference each other.
/// </summary>
public sealed class ArtistProfile
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>Lowercase letters, digits, underscore and hyphen (part of the profile address).</summary>
    public string Username { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>Plain text (no HTML, no Markdown), line breaks allowed.</summary>
    public string? Bio { get; set; }

    public Guid? AvatarAssetId { get; set; }

    public Guid? BannerAssetId { get; set; }

    public bool CommentsEnabled { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>External link on the profile (website, Instagram, Bandcamp, ...). Works will get links as well later.</summary>
public sealed class ExternalLink
{
    public Guid Id { get; set; }

    public Guid ProfileId { get; set; }

    public string Label { get; set; } = "";

    public string Url { get; set; } = "";

    public int SortOrder { get; set; }
}
