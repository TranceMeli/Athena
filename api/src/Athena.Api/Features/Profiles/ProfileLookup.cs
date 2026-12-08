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

    public Task<ProfileRef?> FindRefByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        db.ArtistProfiles
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new ProfileRef(p.Id, p.UserId, p.Username, p.DisplayName))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<ProfileRef?> FindRefByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        var normalized = UsernamePolicy.Normalize(username);
        return db.ArtistProfiles
            .AsNoTracking()
            .Where(p => p.Username == normalized)
            .Select(p => new ProfileRef(p.Id, p.UserId, p.Username, p.DisplayName))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> AreCommentsEnabledAsync(Guid profileId, CancellationToken cancellationToken) =>
        db.ArtistProfiles.AsNoTracking().AnyAsync(p => p.Id == profileId && p.CommentsEnabled, cancellationToken);

    public Task<ProfileRef?> FindRefByProfileIdAsync(Guid profileId, CancellationToken cancellationToken) =>
        db.ArtistProfiles
            .AsNoTracking()
            .Where(p => p.Id == profileId)
            .Select(p => new ProfileRef(p.Id, p.UserId, p.Username, p.DisplayName))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, ProfileRef>> FindRefsByProfileIdsAsync(
        IReadOnlyCollection<Guid> profileIds, CancellationToken cancellationToken) =>
        await db.ArtistProfiles
            .AsNoTracking()
            .Where(p => profileIds.Contains(p.Id))
            .Select(p => new ProfileRef(p.Id, p.UserId, p.Username, p.DisplayName))
            .ToDictionaryAsync(p => p.ProfileId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, ProfileRef>> FindRefsByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        await db.ArtistProfiles
            .AsNoTracking()
            .Where(p => userIds.Contains(p.UserId))
            .Select(p => new ProfileRef(p.Id, p.UserId, p.Username, p.DisplayName))
            .ToDictionaryAsync(p => p.UserId, cancellationToken);

    public async Task<IReadOnlyList<ProfileRef>> FindRefsByUsernamesAsync(
        IReadOnlyCollection<string> usernames, CancellationToken cancellationToken)
    {
        var normalized = usernames.Select(UsernamePolicy.Normalize).Distinct().ToList();
        return await db.ArtistProfiles
            .AsNoTracking()
            .Where(p => normalized.Contains(p.Username))
            .Select(p => new ProfileRef(p.Id, p.UserId, p.Username, p.DisplayName))
            .ToListAsync(cancellationToken);
    }
}
