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
/// Gemeinsamer Datenbankkontext. Entitaeten und ihre Konfiguration liegen in den Feature-Modulen
/// (IEntityTypeConfiguration). Beziehungen ZWISCHEN Modulen werden hier konfiguriert, damit sich
/// die Module nicht gegenseitig referenzieren muessen.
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

    /// <summary>Schluessel fuer Token (E-Mail-Bestaetigung, Passwort-Reset), damit sie Neustarts ueberleben.</summary>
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

        // Feste Rollen (mit konstanten Ids, damit die Migration stabil bleibt).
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

        // Modulübergreifend: ein Benutzer hat genau ein Kuenstlerprofil; Loeschen des Benutzers loescht das Profil.
        builder.Entity<ArtistProfile>()
            .HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<ArtistProfile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Disziplinen und Bilder gehoeren zu einem Profil und verschwinden mit ihm.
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

        // Avatar und Banner verweisen auf Bilder; fehlt ein Bild, bleibt das Profil bestehen.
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

        // Werke gehoeren zu einem Profil und verschwinden mit ihm; Werkbilder verweisen auf Bilder im Media-Modul.
        builder.Entity<CreativeWork>()
            .HasOne<ArtistProfile>()
            .WithMany()
            .HasForeignKey(w => w.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Die Audiodatei eines Werks ist ein Bild-aehnliches Medium im Media-Modul; fehlt sie, bleibt das Werk bestehen.
        builder.Entity<CreativeWork>()
            .HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(w => w.AudioAssetId)
            .OnDelete(DeleteBehavior.SetNull);

        // Favoriten und Folgen gehoeren dem Nutzer und verschwinden mit seinem Konto; ein gefolgtes Profil kann verschwinden.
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

        // Sammlungen und Serien gehoeren zu einem Profil und verschwinden mit ihm.
        builder.Entity<WorkCollection>()
            .HasOne<ArtistProfile>()
            .WithMany()
            .HasForeignKey(c => c.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Kommentare werden bei der Kontoloeschung des Autors anonymisiert (Autor leer) und verschwinden mit Profil und Werk; Meldungen mit dem Melder.
        builder.Entity<Comment>().HasOne<AppUser>().WithMany().HasForeignKey(c => c.AuthorUserId).OnDelete(DeleteBehavior.SetNull);
        builder.Entity<Comment>().HasOne<ArtistProfile>().WithMany().HasForeignKey(c => c.ProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Comment>().HasOne<CreativeWork>().WithMany().HasForeignKey(c => c.WorkId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<CommentReport>().HasOne<AppUser>().WithMany().HasForeignKey(r => r.ReporterUserId).OnDelete(DeleteBehavior.Cascade);

        // Anfragen gehoeren zum Profil des Kuenstlers; das Werk darf verschwinden, die Anfrage bleibt.
        builder.Entity<Inquiry>().HasOne<ArtistProfile>().WithMany().HasForeignKey(i => i.ProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Inquiry>().HasOne<CreativeWork>().WithMany().HasForeignKey(i => i.WorkId).OnDelete(DeleteBehavior.SetNull);

        builder.Entity<WorkImage>()
            .HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(i => i.AssetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
