using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Media;

public sealed class MediaCleanup(AthenaDbContext db, IMediaStorage storage, ILogger<MediaCleanup> logger) : IMediaCleanup
{
    public async Task DeleteAssetsAsync(IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken)
    {
        if (assetIds.Count == 0)
        {
            return;
        }

        var assets = await db.MediaAssets.Include(a => a.Variants).Where(a => assetIds.Contains(a.Id)).ToListAsync(cancellationToken);
        await RemoveAsync(assets, cancellationToken);
    }

    public async Task DeleteAllForProfileAsync(Guid profileId, CancellationToken cancellationToken)
    {
        var assets = await db.MediaAssets.Include(a => a.Variants).Where(a => a.OwnerProfileId == profileId).ToListAsync(cancellationToken);
        await RemoveAsync(assets, cancellationToken);
    }

    public async Task<MediaUsage> GetUsageAsync(Guid profileId, CancellationToken cancellationToken)
    {
        var variants = db.MediaVariants.AsNoTracking().Where(v => db.MediaAssets.Any(a => a.Id == v.AssetId && a.OwnerProfileId == profileId));
        var files = await variants.CountAsync(cancellationToken);
        var bytes = await variants.SumAsync(v => (long?)v.SizeBytes, cancellationToken) ?? 0;
        return new MediaUsage(files, bytes);
    }

    public async Task<int> DeleteUnreferencedAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
    {
        // Usage is in other modules: the check runs through the tables, so that Media does not need to know them.
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT a.id AS "Value" FROM media_assets a
            WHERE a.created_at < {olderThan}
              AND NOT EXISTS (SELECT 1 FROM artist_profiles p WHERE p.avatar_asset_id = a.id OR p.banner_asset_id = a.id)
              AND NOT EXISTS (SELECT 1 FROM work_images i WHERE i.asset_id = a.id)
              AND NOT EXISTS (SELECT 1 FROM creative_works w WHERE w.audio_asset_id = a.id)
            """).ToListAsync(cancellationToken);
        await DeleteAssetsAsync(ids, cancellationToken);
        return ids.Count;
    }

    private async Task RemoveAsync(List<MediaAsset> assets, CancellationToken cancellationToken)
    {
        if (assets.Count == 0)
        {
            return;
        }

        // Profiles refer to avatar and banner with SetNull, works to audio: the database cleans up the references itself.
        db.MediaAssets.RemoveRange(assets);
        await db.SaveChangesAsync(cancellationToken);

        // Delete files only after the database entry: at worst an orphaned file remains, never a dead reference.
        foreach (var key in assets.SelectMany(a => a.Variants).Select(v => v.StorageKey))
        {
            try
            {
                await storage.DeleteAsync(key, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not delete media file {Key}", key);
            }
        }
    }
}
