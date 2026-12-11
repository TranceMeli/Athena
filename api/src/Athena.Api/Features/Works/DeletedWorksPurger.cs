using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Works;

public sealed record PurgeResult(int Works, int Collections, int Drafts, int Media);

/// <summary>
/// Cleans up: works and collections marked as deleted disappear for good after the retention period (including media files),
/// as do empty, abandoned drafts "Untitled work" without any content and media that is used nowhere.
/// </summary>
public sealed class DeletedWorksPurger(AthenaDbContext db, IMediaCleanup media, TimeProvider time, IOptions<AthenaOptions> options)
{
    public const string UntitledTitle = "Untitled work";

    public async Task<PurgeResult> PurgeAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var cutoff = now.AddDays(-options.Value.Retention.DeletedDays);
        var draftCutoff = now.AddDays(-options.Value.Retention.AbandonedDraftDays);

        var deleted = await db.CreativeWorks.Include(w => w.Images)
            .Where(w => w.DeletedAt != null && w.DeletedAt < cutoff).ToListAsync(cancellationToken);
        var abandoned = await db.CreativeWorks.Include(w => w.Images)
            .Where(w => w.DeletedAt == null && w.Title == UntitledTitle && w.Visibility == WorkVisibility.Draft
                && !w.HasBeenPublic && w.Description == null && w.AudioAssetId == null && !w.Images.Any()
                && w.UpdatedAt < draftCutoff)
            .ToListAsync(cancellationToken);

        var assetIds = deleted.SelectMany(w => w.Images).Select(i => i.AssetId)
            .Concat(deleted.Where(w => w.AudioAssetId != null).Select(w => w.AudioAssetId!.Value))
            .ToList();

        var collections = await db.WorkCollections.Where(c => c.DeletedAt != null && c.DeletedAt < cutoff).ToListAsync(cancellationToken);

        db.CreativeWorks.RemoveRange(deleted);
        db.CreativeWorks.RemoveRange(abandoned);
        db.WorkCollections.RemoveRange(collections);
        await db.SaveChangesAsync(cancellationToken);

        // Files only after the database entries (see MediaCleanup): at worst an orphaned file remains.
        await media.DeleteAssetsAsync(assetIds, cancellationToken);

        // Uploads that were never assigned to a work or profile (abort, error); one day of grace for uploads in progress.
        var orphans = await media.DeleteUnreferencedAsync(now.AddDays(-1), cancellationToken);
        return new PurgeResult(deleted.Count, collections.Count, abandoned.Count, orphans);
    }
}

/// <summary>Starts the cleanup once a day (and shortly after startup).</summary>
public sealed class PurgeBackgroundService(IServiceScopeFactory scopes, ILogger<PurgeBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var result = await scope.ServiceProvider.GetRequiredService<DeletedWorksPurger>().PurgeAsync(stoppingToken);
                    if (result.Works + result.Collections + result.Drafts + result.Media > 0)
                    {
                        logger.LogInformation("Purged {Works} works, {Collections} collections, {Drafts} abandoned drafts and {Media} unused media.", result.Works, result.Collections, result.Drafts, result.Media);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "The nightly purge failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Herunterfahren
        }
    }
}
