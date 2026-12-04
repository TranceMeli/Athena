using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Works;

/// <summary>
/// Sammlung: freie Zusammenstellung von Werken. Serie: eine geordnete Reihe zusammengehoeriger Werke
/// (ein Werk gehoert hoechstens zu einer Serie); Werke einer Serie zeigen "vorheriges" und "naechstes".
/// </summary>
public enum CollectionKind
{
    Collection,
    Series,
}

public sealed class WorkCollection
{
    public Guid Id { get; set; }

    public Guid ProfileId { get; set; }

    public CollectionKind Kind { get; set; }

    public string Title { get; set; } = "";

    /// <summary>Adresse unter /@name/c/&lt;slug&gt;, je Profil eindeutig und stabil.</summary>
    public string Slug { get; set; } = "";

    public string? Description { get; set; }

    public WorkVisibility Visibility { get; set; } = WorkVisibility.Draft;

    public DateTimeOffset? PublishAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public List<CollectionItem> Items { get; set; } = [];

    public bool IsLive(DateTimeOffset now) =>
        DeletedAt is null
        && (Visibility == WorkVisibility.Public
            || (Visibility == WorkVisibility.Draft && PublishAt is { } at && at <= now));
}

public sealed class CollectionItem
{
    public Guid CollectionId { get; set; }

    public Guid WorkId { get; set; }

    public int Position { get; set; }

    public CreativeWork Work { get; set; } = null!;
}

/// <summary>Freundes-Link fuer eine Sammlung oder Serie (nur ansehen). Gespeichert wird nur der Hash des Tokens.</summary>
public sealed class CollectionShareLink
{
    public Guid Id { get; set; }

    public Guid CollectionId { get; set; }

    public string TokenHash { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && (ExpiresAt is null || ExpiresAt > now);
}

public sealed class WorkCollectionConfiguration : IEntityTypeConfiguration<WorkCollection>
{
    public void Configure(EntityTypeBuilder<WorkCollection> builder)
    {
        builder.ToTable("work_collections", t =>
        {
            t.HasCheckConstraint("ck_work_collections_slug_lowercase", "slug = lower(slug)");
            t.HasCheckConstraint("ck_work_collections_publish_at_draft_only", "publish_at IS NULL OR visibility = 'Draft'");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(c => c.Title).HasMaxLength(CollectionValidation.TitleMaxLength).IsRequired();
        builder.Property(c => c.Slug).HasMaxLength(SlugGenerator.MaxLength + 8).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(CollectionValidation.DescriptionMaxLength);
        builder.Property(c => c.Visibility).HasConversion<string>().HasMaxLength(16).IsRequired();

        builder.HasIndex(c => new { c.ProfileId, c.Slug }).IsUnique();
        builder.HasIndex(c => new { c.ProfileId, c.Kind });

        builder.HasMany(c => c.Items).WithOne().HasForeignKey(i => i.CollectionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CollectionItemConfiguration : IEntityTypeConfiguration<CollectionItem>
{
    public void Configure(EntityTypeBuilder<CollectionItem> builder)
    {
        builder.ToTable("collection_items");
        builder.HasKey(i => new { i.CollectionId, i.WorkId });
        builder.HasIndex(i => new { i.CollectionId, i.Position });
        builder.HasIndex(i => i.WorkId);

        // Wird ein Werk endgueltig entfernt, verschwindet es aus allen Sammlungen.
        builder.HasOne(i => i.Work).WithMany().HasForeignKey(i => i.WorkId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CollectionShareLinkConfiguration : IEntityTypeConfiguration<CollectionShareLink>
{
    public void Configure(EntityTypeBuilder<CollectionShareLink> builder)
    {
        builder.ToTable("collection_share_links");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(l => l.TokenHash).IsUnique();
        builder.HasIndex(l => l.CollectionId);

        builder.HasOne<WorkCollection>().WithMany().HasForeignKey(l => l.CollectionId).OnDelete(DeleteBehavior.Cascade);
    }
}
