using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Media;

/// <summary>Ein hochgeladenes Bild. Das Original wird nicht gespeichert, nur die erzeugten Varianten (WebP ohne Metadaten).</summary>
public sealed class MediaAsset
{
    public Guid Id { get; set; }

    /// <summary>Profil, dem das Bild gehoert. Die Beziehung wird in AthenaDbContext konfiguriert (modulübergreifend).</summary>
    public Guid OwnerProfileId { get; set; }

    /// <summary>Avatar oder Banner (spaeter weitere Rollen, z. B. Werkbilder).</summary>
    public string Role { get; set; } = "";

    public string ContentType { get; set; } = "image/webp";

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Nur bei Audio: Dauer in Sekunden.</summary>
    public int? DurationSeconds { get; set; }

    public List<MediaVariant> Variants { get; set; } = [];
}

public sealed class MediaVariant
{
    public Guid Id { get; set; }

    public Guid AssetId { get; set; }

    /// <summary>Name der Variante: s, m, l.</summary>
    public string Name { get; set; } = "";

    public string StorageKey { get; set; } = "";

    public int Width { get; set; }

    public int Height { get; set; }

    public long SizeBytes { get; set; }
}

public sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("media_assets");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Role).HasMaxLength(32).IsRequired();
        builder.Property(a => a.ContentType).HasMaxLength(64).IsRequired();
        builder.HasIndex(a => a.OwnerProfileId);

        builder.HasMany(a => a.Variants).WithOne().HasForeignKey(v => v.AssetId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class MediaVariantConfiguration : IEntityTypeConfiguration<MediaVariant>
{
    public void Configure(EntityTypeBuilder<MediaVariant> builder)
    {
        builder.ToTable("media_variants");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Name).HasMaxLength(16).IsRequired();
        builder.Property(v => v.StorageKey).HasMaxLength(256).IsRequired();
        builder.HasIndex(v => v.StorageKey).IsUnique();
        builder.HasIndex(v => new { v.AssetId, v.Name }).IsUnique();
    }
}
