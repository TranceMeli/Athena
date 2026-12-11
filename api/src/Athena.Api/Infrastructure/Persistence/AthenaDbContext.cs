using Athena.Api.Features.Conversations;
using Athena.Api.Features.Disciplines;
using Athena.Api.Features.Identity;
using Athena.Api.Features.Media;
using Athena.Api.Features.Profiles;
using Athena.Api.Features.Social;
using Athena.Api.Features.Works;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using AppRoles = Athena.Api.Common.Authorization.Roles;

namespace Athena.Api.Infrastructure.Persistence;

/// <summary>
/// Shared database context. Entities and their configuration live in the feature modules
/// (IEntityTypeConfiguration). Relationships BETWEEN modules are configured here, so that
/// the modules do not have to reference each other.
/// </summary>
public sealed class AthenaDbContext(DbContextOptions<AthenaDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<ArtistProfile> ArtistProfiles => Set<ArtistProfile>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<ExternalLink> ExternalLinks => Set<ExternalLink>();

    public DbSet<Discipline> Disciplines => Set<Discipline>();

    public DbSet<ArtistDiscipline> ArtistDisciplines => Set<ArtistDiscipline>();

    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    public DbSet<MediaVariant> MediaVariants => Set<MediaVariant>();

    public DbSet<CreativeWork> CreativeWorks => Set<CreativeWork>();

    public DbSet<WorkImage> WorkImages => Set<WorkImage>();

    public DbSet<WorkShareLink> WorkShareLinks => Set<WorkShareLink>();

    public DbSet<Favorite> Favorites => Set<Favorite>();

    public DbSet<Follow> Follows => Set<Follow>();

    public DbSet<WorkCollection> WorkCollections => Set<WorkCollection>();

    public DbSet<CollectionItem> CollectionItems => Set<CollectionItem>();

    public DbSet<CollectionShareLink> CollectionShareLinks => Set<CollectionShareLink>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<CommentReport> CommentReports => Set<CommentReport>();

    public DbSet<Inquiry> Inquiries => Set<Inquiry>();

    /// <summary>Key for tokens (email confirmation, password reset), so that they survive restarts.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>().ToTable("users");
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");

        builder.ApplyConfigurationsFromAssembly(typeof(AthenaDbContext).Assembly);

        // Fixed roles (with constant ids, so that the migration stays stable).
        builder.Entity<IdentityRole<Guid>>().HasData(
            new IdentityRole<Guid>
            {
                Id = new Guid("0194a6f0-0000-7000-8000-000000000001"),
                Name = AppRoles.Admin,
                NormalizedName = "ADMIN",
                ConcurrencyStamp = "role-admin-v1",
            },
            new IdentityRole<Guid>
            {
                Id = new Guid("0194a6f0-0000-7000-8000-000000000002"),
                Name = AppRoles.User,
                NormalizedName = "USER",
                ConcurrencyStamp = "role-user-v1",
            });

        // Across modules: a user has exactly one artist profile; deleting the user deletes the profile.
        builder.Entity<ArtistProfile>()
            .HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<ArtistProfile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Disciplines and images belong to a profile and disappear with it.
        builder.Entity<ArtistDiscipline>()
            .HasOne<ArtistProfile>()
            .WithMany()
            .HasForeignKey(d => d.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<MediaAsset>()
            .HasOne<ArtistProfile>()
            .WithMany()
            .HasForeignKey(a => a.OwnerProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Avatar and banner refer to images; if an image is missing, the profile stays.
        builder.Entity<ArtistProfile>()
            .HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(p => p.AvatarAssetId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Entity<ArtistProfile>()
            .HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(p => p.BannerAssetId)
            .OnDelete(DeleteBehavior.SetNull);

        // Works belong to a profile and disappear with it; work images refer to images in the Media module.
        builder.Entity<CreativeWork>()
            .HasOne<ArtistProfile>()
            .WithMany()
            .HasForeignKey(w => w.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // The audio file of a work is an image-like medium in the Media module; if it is missing, the work stays.
        builder.Entity<CreativeWork>()
            .HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(w => w.AudioAssetId)
            .OnDelete(DeleteBehavior.SetNull);

        // Favorites and follows belong to the user and disappear with their account; a followed profile can disappear.
        builder.Entity<Favorite>()
            .HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(f => f.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Follow>()
            .HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(f => f.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Follow>()
            .HasOne<ArtistProfile>()
            .WithMany()
            .HasForeignKey(f => f.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Collections and series belong to a profile and disappear with them.
        builder.Entity<WorkCollection>()
            .HasOne<ArtistProfile>()
            .WithMany()
            .HasForeignKey(c => c.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Comments are anonymized on the author's account deletion (author empty) and disappear with profile and work; reports with the reporter.
        builder.Entity<Comment>().HasOne<AppUser>().WithMany().HasForeignKey(c => c.AuthorUserId).OnDelete(DeleteBehavior.SetNull);
        builder.Entity<Comment>().HasOne<ArtistProfile>().WithMany().HasForeignKey(c => c.ProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Comment>().HasOne<CreativeWork>().WithMany().HasForeignKey(c => c.WorkId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<CommentReport>().HasOne<AppUser>().WithMany().HasForeignKey(r => r.ReporterUserId).OnDelete(DeleteBehavior.Cascade);

        // Inquiries belong to the artist's profile; the work may disappear, the inquiry stays.
        builder.Entity<Inquiry>().HasOne<ArtistProfile>().WithMany().HasForeignKey(i => i.ProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Inquiry>().HasOne<CreativeWork>().WithMany().HasForeignKey(i => i.WorkId).OnDelete(DeleteBehavior.SetNull);

        builder.Entity<WorkImage>()
            .HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(i => i.AssetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
