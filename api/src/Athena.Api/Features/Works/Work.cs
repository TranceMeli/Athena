using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Works;

public enum WorkVisibility
{
    /// <summary>Nur der Besitzer. Mit gesetztem PublishAt wird das Werk ab diesem Zeitpunkt oeffentlich.</summary>
    Draft,

    Public,

    /// <summary>Nur der Besitzer und Personen mit einem Freundes-Link.</summary>
    Private,
}

/// <summary>Art des Werks: Bilder (Betrachter) oder Audio (Player, Cover als Bild).</summary>
public enum WorkMediaKind
{
    Image,
    Audio,
}

/// <summary>Ein Werk eines Kuenstlers. Die Beziehung zum Profil wird in AthenaDbContext konfiguriert (modulübergreifend).</summary>
public sealed class CreativeWork
{
    public Guid Id { get; set; }

    public Guid ProfileId { get; set; }

    public string Title { get; set; } = "";

    /// <summary>Aus dem Titel erzeugt, je Profil eindeutig und danach stabil (aendert sich beim Umbenennen nicht).</summary>
    public string Slug { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>Slug einer Disziplin (Disziplinen sind Daten im Disciplines-Modul; hier nur der Verweis ueber den Slug).</summary>
    public string DisciplineSlug { get; set; } = "";

    public int? Year { get; set; }

    /// <summary>Freitext zu Material oder Technik, z. B. "Oil on canvas".</summary>
    public string? Medium { get; set; }

    /// <summary>Freitext zu den Massen, z. B. "80 x 60 cm" oder "6000 x 4000 px".</summary>
    public string? Dimensions { get; set; }

    /// <summary>Lizenz als Kennung (siehe WorkLicenses), Standard: alle Rechte vorbehalten.</summary>
    public string License { get; set; } = WorkLicenses.AllRightsReserved;

    public WorkMediaKind MediaKind { get; set; } = WorkMediaKind.Image;

    /// <summary>Nur Audio: Genre als Freitext, z. B. "Ambient".</summary>
    public string? Genre { get; set; }

    /// <summary>Nur Audio: Mitwirkende, je Eintrag eine Zeile wie "Produced by: Ada Okonkwo".</summary>
    public List<string> Credits { get; set; } = [];

    /// <summary>Nur Audio: Transkript oder Textbeschreibung des Klangs (reiner Text).</summary>
    public string? Transcript { get; set; }

    /// <summary>Nur Audio: die Audiodatei (Verweis auf das Media-Modul).</summary>
    public Guid? AudioAssetId { get; set; }

    public List<string> Tags { get; set; } = [];

    public WorkVisibility Visibility { get; set; } = WorkVisibility.Draft;

    /// <summary>Nur bei Draft: ab diesem Zeitpunkt oeffentlich. Wird bei jeder Abfrage ausgewertet, es gibt keinen Hintergrundjob.</summary>
    public DateTimeOffset? PublishAt { get; set; }

    /// <summary>
    /// War das Werk je oeffentlich oder fuer ein Datum geplant? Bis dahin folgt der Slug dem Titel
    /// (der Upload-Assistent legt den Entwurf vor der Titel-Eingabe an); danach bleibt die Adresse stabil.
    /// </summary>
    public bool HasBeenPublic { get; set; }

    /// <summary>Highlight auf dem Profil: 1 bis 3 (je Profil eindeutig), sonst null.</summary>
    public int? FeaturedOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Weiches Loeschen. Endgueltig entfernt wird nach der Aufbewahrungsfrist (Phase 6).</summary>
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

    /// <summary>Verweis auf das Bild im Media-Modul.</summary>
    public Guid AssetId { get; set; }

    /// <summary>Das erste Bild (kleinste Position) ist das Titelbild.</summary>
    public int Position { get; set; }

    public string? AltText { get; set; }
}

/// <summary>Freundes-Link: Wer den Link kennt, sieht das Werk (nur ansehen). Gespeichert wird nur der Hash des Tokens.</summary>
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
