using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Disciplines;

public sealed class DisciplineCatalog(AthenaDbContext db) : IDisciplineCatalog
{
    public async Task<IReadOnlyList<DisciplineInfo>> ListActiveAsync(CancellationToken cancellationToken) =>
        await db.Disciplines
            .AsNoTracking()
            .Where(d => d.IsActive)
            .OrderBy(d => d.SortOrder)
            .Select(d => new DisciplineInfo(d.Slug, d.NameKey))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DisciplineInfo>> GetForProfileAsync(Guid profileId, CancellationToken cancellationToken) =>
        await db.ArtistDisciplines
            .AsNoTracking()
            .Where(a => a.ProfileId == profileId)
            .Join(db.Disciplines, a => a.DisciplineId, d => d.Id, (a, d) => new { a.SortOrder, d.Slug, d.NameKey })
            .OrderBy(x => x.SortOrder)
            .Select(x => new DisciplineInfo(x.Slug, x.NameKey))
            .ToListAsync(cancellationToken);

    public async Task<SetDisciplinesResult> SetForProfileAsync(
        Guid profileId, IReadOnlyCollection<string> slugs, CancellationToken cancellationToken)
    {
        var requested = slugs.Distinct(StringComparer.Ordinal).ToList();

        var found = await db.Disciplines
            .Where(d => d.IsActive && requested.Contains(d.Slug))
            .ToDictionaryAsync(d => d.Slug, cancellationToken);

        var unknown = requested.Where(s => !found.ContainsKey(s)).ToList();
        if (unknown.Count > 0)
        {
            return new SetDisciplinesResult(false, unknown);
        }

        var existing = await db.ArtistDisciplines.Where(a => a.ProfileId == profileId).ToListAsync(cancellationToken);
        db.ArtistDisciplines.RemoveRange(existing);

        for (var i = 0; i < requested.Count; i++)
        {
            db.ArtistDisciplines.Add(new ArtistDiscipline
            {
                ProfileId = profileId,
                DisciplineId = found[requested[i]].Id,
                SortOrder = i,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return new SetDisciplinesResult(true, []);
    }
}
