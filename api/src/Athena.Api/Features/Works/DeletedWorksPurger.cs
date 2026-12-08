using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Works;

public sealed record PurgeResult(int Works, int Collections, int Drafts);

/// <summary>
/// Raeumt auf: als geloescht markierte Werke und Sammlungen verschwinden nach der Aufbewahrungsfrist endgueltig (samt Mediendateien),
/// ebenso leere, liegengebliebene Entwuerfe "Untitled work" ohne jeden Inhalt.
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

        // Dateien erst nach den Datenbankeintraegen (siehe MediaCleanup): schlimmstenfalls bleibt eine verwaiste Datei.
        await media.DeleteAssetsAsync(assetIds, cancellationToken);
        return new PurgeResult(deleted.Count, collections.Count, abandoned.Count);
    }
}

/// <summary>Startet das Aufraeumen einmal am Tag (und kurz nach dem Start).</summary>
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
                    if (result.Works + result.Collections + result.Drafts > 0)
                    {
                        logger.LogInformation("Purged {Works} works, {Collections} collections and {Drafts} abandoned drafts.", result.Works, result.Collections, result.Drafts);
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
