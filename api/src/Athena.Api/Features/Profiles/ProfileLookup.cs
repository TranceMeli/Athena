using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Profiles;

public sealed class ProfileLookup(AthenaDbContext db) : IProfileLookup
{
    public Task<ProfileSummary?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        db.ArtistProfiles
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new ProfileSummary(p.Username, p.DisplayName))
            .FirstOrDefaultAsync(cancellationToken);
}
