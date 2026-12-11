using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Disciplines;

/// <summary>Creative discipline (music, painting, photography, ...). Data instead of code: new disciplines appear without frontend changes.</summary>
public sealed class Discipline
{
    public Guid Id { get; set; }

    /// <summary>Stable identifier (usable in URL and API), e.g. "music-audio".</summary>
    public string Slug { get; set; } = "";

    /// <summary>Translation key of the display name, e.g. "disciplines.music-audio".</summary>
    public string NameKey { get; set; } = "";

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Assignment of profile and discipline. The relationship to the profile is configured in AthenaDbContext.</summary>
public sealed class ArtistDiscipline
{
    public Guid ProfileId { get; set; }

    public Guid DisciplineId { get; set; }

    public int SortOrder { get; set; }
}

public sealed class DisciplineConfiguration : IEntityTypeConfiguration<Discipline>
{
    public void Configure(EntityTypeBuilder<Discipline> builder)
    {
        builder.ToTable("disciplines");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Slug).HasMaxLength(40).IsRequired();
        builder.Property(d => d.NameKey).HasMaxLength(80).IsRequired();
        builder.HasIndex(d => d.Slug).IsUnique();

        // Seed data. Further disciplines come through migrations or later through administration.
        builder.HasData(
            Seed(1, "music-audio", 10),
            Seed(2, "traditional-art", 20),
            Seed(3, "digital-art", 30),
            Seed(4, "photography", 40),
            Seed(5, "cgi-3d", 50),
            Seed(6, "motion-video", 60),
            Seed(7, "graphic-design", 70),
            // Hidden for now: architectural photography belongs to Photography (tag), see decision of 2026-12-11.
            Seed(8, "architecture", 80, isActive: false),
            Seed(9, "writing", 90));
    }

    private static Discipline Seed(int number, string slug, int sortOrder, bool isActive = true) => new()
    {
        Id = new Guid($"0194a6f1-0000-7000-8000-{number:D12}"),
        Slug = slug,
        NameKey = $"disciplines.{slug}",
        SortOrder = sortOrder,
        IsActive = isActive,
    };
}

public sealed class ArtistDisciplineConfiguration : IEntityTypeConfiguration<ArtistDiscipline>
{
    public void Configure(EntityTypeBuilder<ArtistDiscipline> builder)
    {
        builder.ToTable("artist_disciplines");
        builder.HasKey(d => new { d.ProfileId, d.DisciplineId });
        builder.HasOne<Discipline>().WithMany().HasForeignKey(d => d.DisciplineId).OnDelete(DeleteBehavior.Restrict);
    }
}
