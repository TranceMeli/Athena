using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Profiles;

public sealed class ArtistProfileConfiguration : IEntityTypeConfiguration<ArtistProfile>
{
    public void Configure(EntityTypeBuilder<ArtistProfile> builder)
    {
        builder.ToTable("artist_profiles");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Username).HasMaxLength(UsernamePolicy.MaxLength).IsRequired();
        builder.Property(p => p.DisplayName).HasMaxLength(UsernamePolicy.DisplayNameMaxLength).IsRequired();

        builder.HasIndex(p => p.Username).IsUnique().HasDatabaseName(UsernameIndexName);
        builder.HasIndex(p => p.UserId).IsUnique();

        // Username ist immer klein geschrieben, damit "Mira" und "mira" nicht beide existieren.
        builder.ToTable(t => t.HasCheckConstraint("ck_artist_profiles_username_lowercase", "username = lower(username)"));
    }

    public const string UsernameIndexName = "ux_artist_profiles_username";
}
