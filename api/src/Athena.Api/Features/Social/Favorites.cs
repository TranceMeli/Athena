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
/// A favorite of a signed-in user: a public work or a public collection.
/// Only the user sees their own favorites; artists do not learn who saved their work, and there are no counters.
/// </summary>
public sealed class Favorite
{
    public Guid UserId { get; set; }

    public FavoriteKind Kind { get; set; }

    /// <summary>Id of the work or collection. No foreign key (two targets); stale entries are ignored when reading.</summary>
    public Guid TargetId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A user follows an artist (private, visible only to the user).</summary>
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
