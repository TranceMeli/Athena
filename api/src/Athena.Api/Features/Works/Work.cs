using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Works;

public enum WorkVisibility
{
    /// <summary>Only the owner. With PublishAt set, the work becomes public from that time on.</summary>
    Draft,

    Public,

    /// <summary>Only the owner and people with a friend link.</summary>
    Private,
}

/// <summary>Kind of work: images (viewer) or audio (player, cover as an image).</summary>
public enum WorkMediaKind
{
    Image,
    Audio,
}

/// <summary>A work of an artist. The relationship to the profile is configured in AthenaDbContext (across modules).</summary>
public sealed class CreativeWork
{
    public Guid Id { get; set; }

    public Guid ProfileId { get; set; }

    public string Title { get; set; } = "";

    /// <summary>Created from the title, unique per profile and stable afterwards (does not change when renamed).</summary>
    public string Slug { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>Slug of a discipline (disciplines are data in the Disciplines module; here only the reference through the slug).</summary>
    public string DisciplineSlug { get; set; } = "";

    public int? Year { get; set; }

    /// <summary>Free text about material or technique, e.g. "Oil on canvas".</summary>
    public string? Medium { get; set; }

    /// <summary>Free text about the dimensions, e.g. "80 x 60 cm" or "6000 x 4000 px".</summary>
    public string? Dimensions { get; set; }

    /// <summary>License as an identifier (see WorkLicenses), default: all rights reserved.</summary>
    public string License { get; set; } = WorkLicenses.AllRightsReserved;

    public WorkMediaKind MediaKind { get; set; } = WorkMediaKind.Image;

    /// <summary>Audio only: genre as free text, e.g. "Ambient".</summary>
    public string? Genre { get; set; }

    /// <summary>Audio only: contributors, one line per entry like "Produced by: Ada Okonkwo".</summary>
    public List<string> Credits { get; set; } = [];

    /// <summary>Audio only: transcript or text description of the sound (plain text).</summary>
    public string? Transcript { get; set; }

    /// <summary>Audio only: the audio file (reference to the Media module).</summary>
    public Guid? AudioAssetId { get; set; }

    public List<string> Tags { get; set; } = [];

    public WorkVisibility Visibility { get; set; } = WorkVisibility.Draft;

    /// <summary>Draft only: public from this time on. Evaluated on every query, there is no background job.</summary>
    public DateTimeOffset? PublishAt { get; set; }

    /// <summary>
    /// Was the work ever public or scheduled for a date? Until then the slug follows the title
    /// (the upload wizard creates the draft before the title is entered); afterwards the address stays stable.
    /// </summary>
    public bool HasBeenPublic { get; set; }

    /// <summary>Highlight on the profile: 1 to 3 (unique per profile), otherwise null.</summary>
    public int? FeaturedOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Soft delete. Removed for good after the retention period (Phase 6).</summary>
    public DateTimeOffset? DeletedAt { get; set; }

    public List<WorkImage> Images { get; set; } = [];

    public bool IsLive(DateTimeOffset now) =>
        DeletedAt is null
        && (Visibility == WorkVisibility.Public
            || (Visibility == WorkVisibility.Draft && PublishAt is { } at && at <= now));
}

public sealed class WorkImage
{
    public Guid Id { get; set; }

    public Guid WorkId { get; set; }

    /// <summary>Reference to the image in the Media module.</summary>
    public Guid AssetId { get; set; }

    /// <summary>The first image (smallest position) is the cover.</summary>
    public int Position { get; set; }

    public string? AltText { get; set; }
}

/// <summary>Friend link: whoever knows the link sees the work (view only). Only the hash of the token is stored.</summary>
public sealed class WorkShareLink
{
    public Guid Id { get; set; }

    public Guid WorkId { get; set; }

    public string TokenHash { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && (ExpiresAt is null || ExpiresAt > now);
}

public sealed class CreativeWorkConfiguration : IEntityTypeConfiguration<CreativeWork>
{
    public void Configure(EntityTypeBuilder<CreativeWork> builder)
    {
        builder.ToTable("creative_works", t =>
        {
            t.HasCheckConstraint("ck_creative_works_slug_lowercase", "slug = lower(slug)");
            t.HasCheckConstraint("ck_creative_works_publish_at_draft_only", "publish_at IS NULL OR visibility = 'Draft'");
            t.HasCheckConstraint("ck_creative_works_featured_order_range", "featured_order IS NULL OR featured_order BETWEEN 1 AND 3");
        });
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.Property(w => w.Title).HasMaxLength(WorkValidation.TitleMaxLength).IsRequired();
        builder.Property(w => w.Slug).HasMaxLength(SlugGenerator.MaxLength + 8).IsRequired();
        builder.Property(w => w.Description).HasMaxLength(WorkValidation.DescriptionMaxLength);
        builder.Property(w => w.DisciplineSlug).HasMaxLength(40).IsRequired();
        builder.Property(w => w.Medium).HasMaxLength(WorkValidation.MediumMaxLength);
        builder.Property(w => w.Dimensions).HasMaxLength(WorkValidation.DimensionsMaxLength);
        builder.Property(w => w.License).HasMaxLength(32).IsRequired().HasDefaultValue(WorkLicenses.AllRightsReserved);
        builder.Property(w => w.Tags).HasColumnType("text[]");
        builder.Property(w => w.MediaKind).HasConversion<string>().HasMaxLength(16).IsRequired().HasDefaultValue(WorkMediaKind.Image);
        builder.Property(w => w.Genre).HasMaxLength(WorkValidation.GenreMaxLength);
        builder.Property(w => w.Credits).HasColumnType("text[]");
        builder.Property(w => w.Transcript).HasMaxLength(WorkValidation.TranscriptMaxLength);
        builder.Property(w => w.HasBeenPublic).HasDefaultValue(false);
        builder.Property(w => w.Visibility).HasConversion<string>().HasMaxLength(16).IsRequired();

        builder.HasIndex(w => new { w.ProfileId, w.Slug }).IsUnique();
        builder.HasIndex(w => new { w.ProfileId, w.Visibility });
        builder.HasIndex(w => new { w.ProfileId, w.FeaturedOrder }).IsUnique().HasFilter("featured_order IS NOT NULL");

        builder.HasMany(w => w.Images).WithOne().HasForeignKey(i => i.WorkId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class WorkImageConfiguration : IEntityTypeConfiguration<WorkImage>
{
    public void Configure(EntityTypeBuilder<WorkImage> builder)
    {
        builder.ToTable("work_images");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.AltText).HasMaxLength(WorkValidation.AltTextMaxLength);
        builder.HasIndex(i => new { i.WorkId, i.Position });
        builder.HasIndex(i => i.AssetId).IsUnique();
    }
}

public sealed class WorkShareLinkConfiguration : IEntityTypeConfiguration<WorkShareLink>
{
    public void Configure(EntityTypeBuilder<WorkShareLink> builder)
    {
        builder.ToTable("work_share_links");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(l => l.TokenHash).IsUnique();
        builder.HasIndex(l => l.WorkId);

        builder.HasOne<CreativeWork>().WithMany().HasForeignKey(l => l.WorkId).OnDelete(DeleteBehavior.Cascade);
    }
}
