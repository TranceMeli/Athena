using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Media;

public sealed class ProfileAudio(
    AthenaDbContext db,
    IMediaStorage storage,
    IOptions<AthenaOptions> options,
    TimeProvider timeProvider,
    ILogger<ProfileAudio> logger) : IProfileAudio
{
    private StorageOptions Storage => options.Value.Storage;

    public async Task<AudioSaveResult> SaveAsync(Guid ownerProfileId, Stream content, CancellationToken cancellationToken)
    {
        var used = await db.MediaVariants.AsNoTracking()
            .Where(v => db.MediaAssets.Any(a => a.Id == v.AssetId && a.OwnerProfileId == ownerProfileId))
            .SumAsync(v => (long?)v.SizeBytes, cancellationToken) ?? 0;
        if (used >= Storage.MaxBytesPerProfile)
        {
            return new AudioSaveResult(null, AudioError.QuotaExceeded);
        }

        var upload = Path.Combine(Path.GetTempPath(), "athena-upload-" + Guid.NewGuid().ToString("N"));
        var cleaned = upload + ".clean";
        try
        {
            // Der Upload landet zuerst in einer Temp-Datei (mit Obergrenze), nie komplett im Speicher.
            if (!await CopyLimitedAsync(content, upload, Storage.MaxAudioBytes, cancellationToken))
            {
                return new AudioSaveResult(null, AudioError.TooLarge);
            }

            AudioProcessResult processed;
            await using (var output = new FileStream(cleaned, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16))
            {
                processed = await Task.Run(() => AudioProcessor.Process(upload, output), cancellationToken);
            }

            if (processed.Error != AudioError.None)
            {
                return new AudioSaveResult(null, processed.Error);
            }

            var assetId = Guid.CreateVersion7();
            var key = $"profiles/{ownerProfileId}/{assetId}/audio.{processed.Extension}";
            var size = new FileInfo(cleaned).Length;

            await using (var source = new FileStream(cleaned, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true))
            {
                await storage.SaveAsync(key, source, cancellationToken);
            }

            try
            {
                db.MediaAssets.Add(new MediaAsset
                {
                    Id = assetId,
                    OwnerProfileId = ownerProfileId,
                    Role = "Audio",
                    ContentType = processed.ContentType,
                    DurationSeconds = processed.DurationSeconds,
                    CreatedAt = timeProvider.GetUtcNow(),
                    Variants =
                    [
                        new MediaVariant
                        {
                            Id = Guid.CreateVersion7(),
                            AssetId = assetId,
                            Name = "audio",
                            StorageKey = key,
                            Width = 0,
                            Height = 0,
                            SizeBytes = size,
                        },
                    ],
                });
                await db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await TryDeleteFileAsync(key);
                throw;
            }

            return new AudioSaveResult(new AudioInfo(assetId, UrlFor(key), processed.ContentType, processed.DurationSeconds, size), AudioError.None);
        }
        finally
        {
            TryDeleteTemp(upload);
            TryDeleteTemp(cleaned);
        }
    }

    public async Task<IReadOnlyDictionary<Guid, AudioInfo>> GetAsync(
        IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken)
    {
        if (assetIds.Count == 0)
        {
            return new Dictionary<Guid, AudioInfo>();
        }

        var assets = await db.MediaAssets
            .AsNoTracking()
            .Include(a => a.Variants)
            .Where(a => assetIds.Contains(a.Id) && a.Role == "Audio")
            .ToListAsync(cancellationToken);

        return assets
            .Where(a => a.Variants.Count > 0 && a.DurationSeconds is not null)
            .ToDictionary(
                a => a.Id,
                a =>
                {
                    var variant = a.Variants[0];
                    return new AudioInfo(a.Id, UrlFor(variant.StorageKey), a.ContentType, a.DurationSeconds!.Value, variant.SizeBytes);
                });
    }

    public async Task DeleteAsync(Guid assetId, CancellationToken cancellationToken)
    {
        var asset = await db.MediaAssets.Include(a => a.Variants).FirstOrDefaultAsync(a => a.Id == assetId, cancellationToken);
        if (asset is null)
        {
            return;
        }

        db.MediaAssets.Remove(asset);
        await db.SaveChangesAsync(cancellationToken);

        // Datei erst nach dem Datenbankeintrag loeschen: schlimmstenfalls bleibt eine verwaiste Datei, nie ein toter Verweis.
        foreach (var variant in asset.Variants)
        {
            await TryDeleteFileAsync(variant.StorageKey);
        }
    }

    private string UrlFor(string key) =>
        string.IsNullOrWhiteSpace(Storage.PublicBaseUrl)
            ? $"/api/media/{key}"
            : $"{Storage.PublicBaseUrl.TrimEnd('/')}/{key}";

    private async Task TryDeleteFileAsync(string key)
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

    private static void TryDeleteTemp(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Temp-Dateien raeumt das Betriebssystem spaeter weg.
        }
    }

    /// <summary>Kopiert in eine Datei, hoechstens maxBytes. Ist der Inhalt groesser, wird false zurueckgegeben.</summary>
    private static async Task<bool> CopyLimitedAsync(Stream content, string path, long maxBytes, CancellationToken cancellationToken)
    {
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                return false;
            }

            await file.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return true;
    }
}
