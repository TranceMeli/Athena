using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Media;

public sealed class ProfileImages(
    AthenaDbContext db,
    IMediaStorage storage,
    IOptions<AthenaOptions> options,
    TimeProvider timeProvider,
    ILogger<ProfileImages> logger) : IProfileImages
{
    private StorageOptions Storage => options.Value.Storage;

    public async Task<ImageSaveResult> SaveAsync(
        Guid ownerProfileId, ProfileImageKind kind, Stream content, CancellationToken cancellationToken)
    {
        // Werkbilder zaehlen gegen den Speicher des Profils; Avatar und Banner werden ersetzt und sind klein.
        if (kind == ProfileImageKind.Work && await IsStorageFullAsync(ownerProfileId, cancellationToken))
        {
            return new ImageSaveResult(null, ImageError.QuotaExceeded);
        }

        var maxBytes = kind switch
        {
            ProfileImageKind.Avatar => Storage.MaxAvatarBytes,
            ProfileImageKind.Banner => Storage.MaxBannerBytes,
            _ => Storage.MaxWorkImageBytes,
        };
        var data = await ReadLimitedAsync(content, maxBytes, cancellationToken);
        if (data is null)
        {
            return new ImageSaveResult(null, ImageError.TooLarge);
        }

        // Dekodieren und Kodieren sind rechenintensiv: nicht auf dem Request-Thread.
        var processed = await Task.Run(() => ImageProcessor.Process(data, kind), cancellationToken);
        if (processed.Variants is null)
        {
            return new ImageSaveResult(null, processed.Error);
        }

        var assetId = Guid.CreateVersion7();
        var asset = new MediaAsset
        {
            Id = assetId,
            OwnerProfileId = ownerProfileId,
            Role = kind.ToString(),
            CreatedAt = timeProvider.GetUtcNow(),
        };

        var savedKeys = new List<string>();
        try
        {
            foreach (var variant in processed.Variants)
            {
                var key = $"profiles/{ownerProfileId}/{assetId}/{variant.Name}.webp";
                await storage.SaveAsync(key, variant.Data, cancellationToken);
                savedKeys.Add(key);

                asset.Variants.Add(new MediaVariant
                {
                    Id = Guid.CreateVersion7(),
                    AssetId = assetId,
                    Name = variant.Name,
                    StorageKey = key,
                    Width = variant.Width,
                    Height = variant.Height,
                    SizeBytes = variant.Data.LongLength,
                });
            }

            db.MediaAssets.Add(asset);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Nichts halb gespeichert zuruecklassen.
            foreach (var key in savedKeys)
            {
                await TryDeleteFileAsync(key);
            }

            throw;
        }

        return new ImageSaveResult(ToInfo(asset.Id, asset.Variants), ImageError.None);
    }

    public async Task<IReadOnlyDictionary<Guid, ImageInfo>> GetAsync(
        IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken)
    {
        if (assetIds.Count == 0)
        {
            return new Dictionary<Guid, ImageInfo>();
        }

        var variants = await db.MediaVariants
            .AsNoTracking()
            .Where(v => assetIds.Contains(v.AssetId))
            .ToListAsync(cancellationToken);

        return variants
            .GroupBy(v => v.AssetId)
            .ToDictionary(g => g.Key, g => ToInfo(g.Key, g));
    }

    private async Task<bool> IsStorageFullAsync(Guid profileId, CancellationToken cancellationToken) =>
        await db.MediaVariants.AsNoTracking()
            .Where(v => db.MediaAssets.Any(a => a.Id == v.AssetId && a.OwnerProfileId == profileId))
            .SumAsync(v => (long?)v.SizeBytes, cancellationToken) >= Storage.MaxBytesPerProfile;

    public async Task DeleteAsync(Guid assetId, CancellationToken cancellationToken)
    {
        var asset = await db.MediaAssets.Include(a => a.Variants).FirstOrDefaultAsync(a => a.Id == assetId, cancellationToken);
        if (asset is null)
        {
            return;
        }

        db.MediaAssets.Remove(asset);
        await db.SaveChangesAsync(cancellationToken);

        // Dateien erst nach dem Datenbankeintrag loeschen: schlimmstenfalls bleibt eine verwaiste Datei, nie ein toter Verweis.
        foreach (var variant in asset.Variants)
        {
            await TryDeleteFileAsync(variant.StorageKey);
        }
    }

    private ImageInfo ToInfo(Guid assetId, IEnumerable<MediaVariant> variants) =>
        new(assetId, variants.ToDictionary(v => v.Name, v => new ImageVariantInfo(UrlFor(v.StorageKey), v.Width, v.Height)));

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

    /// <summary>Liest hoechstens maxBytes. Ist der Inhalt groesser, wird null zurueckgegeben (statt alles in den Speicher zu laden).</summary>
    private static async Task<byte[]?> ReadLimitedAsync(Stream content, int maxBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
