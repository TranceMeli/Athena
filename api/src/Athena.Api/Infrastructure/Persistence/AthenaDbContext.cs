using Athena.Api.Features.Identity;
using Athena.Api.Features.Profiles;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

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

        // Modulübergreifend: ein Benutzer hat genau ein Kuenstlerprofil; Loeschen des Benutzers loescht das Profil.
        builder.Entity<ArtistProfile>()
            .HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<ArtistProfile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
