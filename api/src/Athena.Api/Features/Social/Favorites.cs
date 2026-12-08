using Athena.Api.Common.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Social;

public enum FavoriteKind
{
    Work,
    Collection,
}

/// <summary>
/// Ein Favorit eines angemeldeten Nutzers: ein oeffentliches Werk oder eine oeffentliche Sammlung.
/// Nur der Nutzer selbst sieht seine Favoriten; die Kuenstler erfahren nicht, wer ihr Werk gemerkt hat, und es gibt keine Zaehler.
/// </summary>
public sealed class Favorite
{
    public Guid UserId { get; set; }

    public FavoriteKind Kind { get; set; }

    /// <summary>Id des Werks oder der Sammlung. Kein Fremdschluessel (zwei Ziele); veraltete Eintraege werden beim Lesen ignoriert.</summary>
    public Guid TargetId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Ein Nutzer folgt einem Kuenstler (privat, nur fuer den Nutzer sichtbar).</summary>
public sealed class Follow
{
    public Guid UserId { get; set; }

    public Guid ProfileId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public static class SocialFeature
{
    public static IServiceCollection AddSocialFeature(this IServiceCollection services) =>
        services.AddScoped<IUserDataSource, SocialDataSource>();
}

public sealed class FavoriteConfiguration : IEntityTypeConfiguration<Favorite>
{
    public void Configure(EntityTypeBuilder<Favorite> builder)
    {
        builder.ToTable("favorites");
        builder.HasKey(f => new { f.UserId, f.Kind, f.TargetId });
        builder.Property(f => f.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.HasIndex(f => new { f.UserId, f.CreatedAt });
    }
}

public sealed class FollowConfiguration : IEntityTypeConfiguration<Follow>
{
    public void Configure(EntityTypeBuilder<Follow> builder)
    {
        builder.ToTable("follows");
        builder.HasKey(f => new { f.UserId, f.ProfileId });
        builder.HasIndex(f => new { f.UserId, f.CreatedAt });
    }
}
