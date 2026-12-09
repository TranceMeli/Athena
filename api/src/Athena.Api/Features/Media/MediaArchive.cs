using System.IO.Compression;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Media;

/// <summary>Schreibt alle Dateien eines Profils in ein ZIP, Ordner nach Rolle (Avatar, Banner, Work, Audio).</summary>
public sealed class MediaArchive(AthenaDbContext db, IMediaStorage storage) : IMediaArchive
{
    public async Task WriteZipAsync(Guid profileId, Stream output, CancellationToken cancellationToken)
    {
        var assets = await db.MediaAssets.AsNoTracking().Include(a => a.Variants)
            .Where(a => a.OwnerProfileId == profileId).OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);

        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        foreach (var asset in assets)
        {
            foreach (var variant in asset.Variants)
            {
                await using var source = await storage.OpenReadAsync(variant.StorageKey, cancellationToken);
                if (source is null)
                {
                    continue;
                }

                var extension = Path.GetExtension(variant.StorageKey);
                var entry = zip.CreateEntry($"{asset.Role.ToLowerInvariant()}/{asset.Id:N}-{variant.Name}{extension}", CompressionLevel.NoCompression);
                await using var target = entry.Open();
                await source.CopyToAsync(target, cancellationToken);
            }
        }
    }
}
