using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Profiles;

public sealed class ArtistProfileConfiguration : IEntityTypeConfiguration<ArtistProfile>
{
    public const string UsernameIndexName = "ux_artist_profiles_username";

    public void Configure(EntityTypeBuilder<ArtistProfile> builder)
    {
        builder.ToTable("artist_profiles");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Username).HasMaxLength(UsernamePolicy.MaxLength).IsRequired();
        builder.Property(p => p.DisplayName).HasMaxLength(UsernamePolicy.DisplayNameMaxLength).IsRequired();
        builder.Property(p => p.Bio).HasMaxLength(ProfileValidation.BioMaxLength);

        builder.HasIndex(p => p.Username).IsUnique().HasDatabaseName(UsernameIndexName);
        builder.HasIndex(p => p.UserId).IsUnique();

        // Username ist immer klein geschrieben, damit "Mira" und "mira" nicht beide existieren.
        builder.ToTable(t => t.HasCheckConstraint("ck_artist_profiles_username_lowercase", "username = lower(username)"));
    }
}

public sealed class ExternalLinkConfiguration : IEntityTypeConfiguration<ExternalLink>
{
    public void Configure(EntityTypeBuilder<ExternalLink> builder)
    {
        builder.ToTable("external_links");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Label).HasMaxLength(ProfileValidation.LinkLabelMaxLength).IsRequired();
        builder.Property(l => l.Url).HasMaxLength(ProfileValidation.LinkUrlMaxLength).IsRequired();
        builder.HasIndex(l => l.ProfileId);

        builder.HasOne<ArtistProfile>().WithMany().HasForeignKey(l => l.ProfileId).OnDelete(DeleteBehavior.Cascade);
    }
}
