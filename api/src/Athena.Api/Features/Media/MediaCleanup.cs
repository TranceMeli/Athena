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

    private async Task RemoveAsync(List<MediaAsset> assets, CancellationToken cancellationToken)
    {
        if (assets.Count == 0)
        {
            return;
        }

        // Profile verweisen mit SetNull auf Avatar und Banner, Werke auf Audio: die Datenbank raeumt die Verweise selbst auf.
        db.MediaAssets.RemoveRange(assets);
        await db.SaveChangesAsync(cancellationToken);

        // Dateien erst nach dem Datenbankeintrag loeschen: schlimmstenfalls bleibt eine verwaiste Datei, nie ein toter Verweis.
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
