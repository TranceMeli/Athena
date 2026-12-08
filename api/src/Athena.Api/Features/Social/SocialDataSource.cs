using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Social;

/// <summary>Datenexport: eigene Favoriten und gefolgte Kuenstler.</summary>
public sealed class SocialDataSource(AthenaDbContext db, IProfileLookup profiles) : IUserDataSource
{
    public string Section => "social";

    public async Task<object?> ExportAsync(Guid userId, CancellationToken cancellationToken)
    {
        var favorites = await db.Favorites.AsNoTracking().Where(f => f.UserId == userId).OrderBy(f => f.CreatedAt)
            .Select(f => new { Kind = f.Kind.ToString(), Id = f.TargetId, f.CreatedAt }).ToListAsync(cancellationToken);
        var follows = await db.Follows.AsNoTracking().Where(f => f.UserId == userId).OrderBy(f => f.CreatedAt).ToListAsync(cancellationToken);
        var refs = await profiles.FindRefsByProfileIdsAsync(follows.Select(f => f.ProfileId).ToList(), cancellationToken);

        return new
        {
            Favorites = favorites,
            Following = follows.Where(f => refs.ContainsKey(f.ProfileId)).Select(f => new { refs[f.ProfileId].Username, f.CreatedAt }).ToList(),
        };
    }
}
