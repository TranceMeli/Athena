using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Works;

/// <summary>Data export: all own works and collections with addresses of the media files (without friend link tokens, nobody knows them in plain text).</summary>
public sealed class WorkDataSource(AthenaDbContext db, IProfileLookup profiles, IProfileImages images, IProfileAudio audio) : IUserDataSource
{
    public string Section => "works";

    public async Task<object?> ExportAsync(Guid userId, CancellationToken cancellationToken)
    {
        var profile = await profiles.FindRefByUserIdAsync(userId, cancellationToken);
        if (profile is null)
        {
            return null;
        }

        var works = await db.CreativeWorks.AsNoTracking().Include(w => w.Images)
            .Where(w => w.ProfileId == profile.ProfileId).OrderBy(w => w.CreatedAt).ToListAsync(cancellationToken);
        var imageInfo = await images.GetAsync(works.SelectMany(w => w.Images).Select(i => i.AssetId).Distinct().ToList(), cancellationToken);
        var audioInfo = await audio.GetAsync(works.Where(w => w.AudioAssetId != null).Select(w => w.AudioAssetId!.Value).Distinct().ToList(), cancellationToken);
        var slugs = works.ToDictionary(w => w.Id, w => w.Slug);

        var collections = await db.WorkCollections.AsNoTracking().Include(c => c.Items)
            .Where(c => c.ProfileId == profile.ProfileId).OrderBy(c => c.CreatedAt).ToListAsync(cancellationToken);

        return new
        {
            Works = works.Select(w => new
            {
                w.Title,
                w.Slug,
                w.Description,
                Discipline = w.DisciplineSlug,
                w.Year,
                w.Medium,
                w.Dimensions,
                w.License,
                MediaKind = w.MediaKind.ToString(),
                w.Genre,
                w.Credits,
                w.Transcript,
                w.Tags,
                Visibility = w.Visibility.ToString(),
                w.PublishAt,
                Highlight = w.FeaturedOrder,
                w.CreatedAt,
                w.UpdatedAt,
                w.DeletedAt,
                Images = w.Images.OrderBy(i => i.Position).Select(i => new
                {
                    i.AltText,
                    File = imageInfo.TryGetValue(i.AssetId, out var info) ? info.Variants.GetValueOrDefault("l")?.Url ?? info.Variants.Values.FirstOrDefault()?.Url : null,
                }).ToList(),
                Audio = w.AudioAssetId is { } a && audioInfo.TryGetValue(a, out var file) ? file.Url : null,
            }).ToList(),
            Collections = collections.Select(c => new
            {
                Kind = c.Kind.ToString(),
                c.Title,
                c.Slug,
                c.Description,
                Visibility = c.Visibility.ToString(),
                c.PublishAt,
                c.CreatedAt,
                c.DeletedAt,
                Works = c.Items.OrderBy(i => i.Position).Select(i => slugs.GetValueOrDefault(i.WorkId)).ToList(),
            }).ToList(),
        };
    }
}
