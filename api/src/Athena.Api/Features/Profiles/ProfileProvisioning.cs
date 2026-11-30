using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Athena.Api.Features.Profiles;

public sealed class ProfileProvisioning(AthenaDbContext db, TimeProvider timeProvider) : IProfileProvisioning
{
    public IReadOnlyDictionary<string, string[]> Validate(string? username, string? displayName)
    {
        var errors = new Dictionary<string, string[]>();

        var usernameErrors = UsernamePolicy.ValidateUsername(username);
        if (usernameErrors.Length > 0)
        {
            errors["username"] = usernameErrors;
        }

        var displayNameErrors = UsernamePolicy.ValidateDisplayName(displayName);
        if (displayNameErrors.Length > 0)
        {
            errors["displayName"] = displayNameErrors;
        }

        return errors;
    }

    public async Task<ProvisionOutcome> CreateAsync(
        Guid userId, string username, string displayName, CancellationToken cancellationToken)
    {
        var normalized = UsernamePolicy.Normalize(username);

        if (await db.ArtistProfiles.AnyAsync(p => p.Username == normalized, cancellationToken))
        {
            return ProvisionOutcome.UsernameTaken;
        }

        var now = timeProvider.GetUtcNow();
        db.ArtistProfiles.Add(new ArtistProfile
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Username = normalized,
            DisplayName = displayName.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return ProvisionOutcome.Created;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ArtistProfileConfiguration.UsernameIndexName,
        })
        {
            // Zwei Registrierungen mit demselben Namen gleichzeitig: der Unique-Index entscheidet.
            return ProvisionOutcome.UsernameTaken;
        }
    }
}
