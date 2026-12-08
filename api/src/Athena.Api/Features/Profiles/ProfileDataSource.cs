using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Profiles;

/// <summary>Datenexport: das eigene Profil mit Links und Disziplinen.</summary>
public sealed class ProfileDataSource(AthenaDbContext db, IDisciplineCatalog disciplines) : IUserDataSource
{
    public string Section => "profile";

    public async Task<object?> ExportAsync(Guid userId, CancellationToken cancellationToken)
    {
        var profile = await db.ArtistProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (profile is null)
        {
            return null;
        }

        var links = await db.ExternalLinks.AsNoTracking().Where(l => l.ProfileId == profile.Id).OrderBy(l => l.SortOrder)
            .Select(l => new { l.Label, l.Url }).ToListAsync(cancellationToken);
        var picked = await disciplines.GetForProfileAsync(profile.Id, cancellationToken);

        return new
        {
            profile.Username,
            profile.DisplayName,
            profile.Bio,
            profile.CommentsEnabled,
            profile.CreatedAt,
            profile.UpdatedAt,
            Links = links,
            Disciplines = picked.Select(d => d.Slug).ToList(),
        };
    }
}
