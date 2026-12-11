using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Works;

public sealed record AuthorDto(string Username, string DisplayName);

public sealed record WorkImageDto(Guid Id, string? AltText, ImageInfo Image);

public sealed record WorkSummary(
    Guid Id,
    string Slug,
    string Title,
    DisciplineInfo Discipline,
    int? Year,
    WorkImageDto? Cover,
    string MediaKind,
    AudioInfo? Audio,
    int? FeaturedOrder = null);

public sealed record WorkResponse(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    DisciplineInfo Discipline,
    int? Year,
    string? Medium,
    string? Dimensions,
    string License,
    string MediaKind,
    string? Genre,
    IReadOnlyList<string> Credits,
    string? Transcript,
    AudioInfo? Audio,
    IReadOnlyList<string> Tags,
    IReadOnlyList<WorkImageDto> Images,
    AuthorDto Author,
    DateTimeOffset PublishedAt,
    SeriesRef? Series = null);

public sealed record ShareLinkInfo(DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);

public sealed record OwnerWorkResponse(
    WorkResponse Work,
    string Visibility,
    DateTimeOffset? PublishAt,
    bool IsLive,
    ShareLinkInfo? ShareLink,
    DateTimeOffset UpdatedAt,
    int? FeaturedOrder = null);

public sealed record OwnerWorkListItem(WorkSummary Work, string Visibility, DateTimeOffset? PublishAt, bool IsLive, DateTimeOffset UpdatedAt);

/// <summary>A work in the Discover list: short details with cover image, audio (for the preview) and author.</summary>
public sealed record DiscoverWork(
    Guid Id,
    string Slug,
    string Title,
    DisciplineInfo Discipline,
    int? Year,
    WorkImageDto? Cover,
    string MediaKind,
    AudioInfo? Audio,
    AuthorDto Author);

public sealed record DiscoverPage(IReadOnlyList<DiscoverWork> Items, bool HasMore);

public sealed record CreatedShareLink(string Token, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);

/// <summary>Builds the API responses from works, images and audio (Media module) and disciplines (Disciplines module).</summary>
public sealed class WorkPresenter(AthenaDbContext db, IProfileImages images, IProfileAudio audio, IDisciplineCatalog disciplines)
{
    private sealed record Lookups(
        IReadOnlyDictionary<Guid, ImageInfo> Images,
        IReadOnlyDictionary<Guid, AudioInfo> Audio,
        IReadOnlyDictionary<string, DisciplineInfo> Catalog);

    public async Task<IReadOnlyList<WorkSummary>> SummariesAsync(IReadOnlyList<CreativeWork> works, CancellationToken cancellationToken)
    {
        var lookups = await LoadAsync(works, cancellationToken);
        return works.Select(w => ToSummary(w, lookups)).ToList();
    }

    public async Task<IReadOnlyList<OwnerWorkListItem>> OwnerListAsync(
        IReadOnlyList<CreativeWork> works, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var lookups = await LoadAsync(works, cancellationToken);
        return works
            .Select(w => new OwnerWorkListItem(ToSummary(w, lookups), w.Visibility.ToString(), w.PublishAt, w.IsLive(now), w.UpdatedAt))
            .ToList();
    }

    public async Task<IReadOnlyList<DiscoverWork>> DiscoverAsync(
        IReadOnlyList<CreativeWork> works, IReadOnlyDictionary<Guid, ProfileRef> authors, CancellationToken cancellationToken)
    {
        var lookups = await LoadAsync(works, cancellationToken);
        return works
            .Where(w => authors.ContainsKey(w.ProfileId))
            .Select(w =>
            {
                var summary = ToSummary(w, lookups);
                var author = authors[w.ProfileId];
                return new DiscoverWork(
                    summary.Id, summary.Slug, summary.Title, summary.Discipline, summary.Year, summary.Cover,
                    summary.MediaKind, summary.Audio, new AuthorDto(author.Username, author.DisplayName));
            })
            .ToList();
    }

    public async Task<WorkResponse> DetailAsync(
        CreativeWork work, ProfileRef author, CancellationToken cancellationToken, SeriesRef? series = null)
    {
        var lookups = await LoadAsync([work], cancellationToken);
        return ToDetail(work, author, lookups) with { Series = series };
    }

    public async Task<OwnerWorkResponse> OwnerDetailAsync(
        CreativeWork work, ProfileRef author, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var detail = await DetailAsync(work, author, cancellationToken);
        var link = await db.WorkShareLinks
            .AsNoTracking()
            .Where(l => l.WorkId == work.Id && l.RevokedAt == null && (l.ExpiresAt == null || l.ExpiresAt > now))
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => new ShareLinkInfo(l.CreatedAt, l.ExpiresAt))
            .FirstOrDefaultAsync(cancellationToken);

        return new OwnerWorkResponse(detail, work.Visibility.ToString(), work.PublishAt, work.IsLive(now), link, work.UpdatedAt, work.FeaturedOrder);
    }

    private async Task<Lookups> LoadAsync(IReadOnlyCollection<CreativeWork> works, CancellationToken cancellationToken)
    {
        var imageIds = works.SelectMany(w => w.Images).Select(i => i.AssetId).Distinct().ToList();
        var audioIds = works.Select(w => w.AudioAssetId).OfType<Guid>().Distinct().ToList();
        var imageMap = await images.GetAsync(imageIds, cancellationToken);
        var audioMap = await audio.GetAsync(audioIds, cancellationToken);
        var catalog = (await disciplines.ListActiveAsync(cancellationToken)).ToDictionary(d => d.Slug);
        return new Lookups(imageMap, audioMap, catalog);
    }

    private static DisciplineInfo DisciplineOf(CreativeWork work, IReadOnlyDictionary<string, DisciplineInfo> catalog) =>
        // If the discipline has been deactivated in the meantime, the work stays readable (name key follows the convention).
        catalog.TryGetValue(work.DisciplineSlug, out var info) ? info : new DisciplineInfo(work.DisciplineSlug, $"disciplines.{work.DisciplineSlug}");

    private static List<WorkImageDto> ImagesOf(CreativeWork work, IReadOnlyDictionary<Guid, ImageInfo> imageMap) =>
        work.Images
            .OrderBy(i => i.Position)
            .Where(i => imageMap.ContainsKey(i.AssetId))
            .Select(i => new WorkImageDto(i.Id, i.AltText, imageMap[i.AssetId]))
            .ToList();

    private static AudioInfo? AudioOf(CreativeWork work, IReadOnlyDictionary<Guid, AudioInfo> audioMap) =>
        work.AudioAssetId is { } id && audioMap.TryGetValue(id, out var info) ? info : null;

    private static WorkSummary ToSummary(CreativeWork work, Lookups lookups) =>
        new(
            work.Id,
            work.Slug,
            work.Title,
            DisciplineOf(work, lookups.Catalog),
            work.Year,
            ImagesOf(work, lookups.Images).FirstOrDefault(),
            work.MediaKind.ToString(),
            AudioOf(work, lookups.Audio),
            work.FeaturedOrder);

    private static WorkResponse ToDetail(CreativeWork work, ProfileRef author, Lookups lookups) =>
        new(
            work.Id,
            work.Slug,
            work.Title,
            work.Description,
            DisciplineOf(work, lookups.Catalog),
            work.Year,
            work.Medium,
            work.Dimensions,
            work.License,
            work.MediaKind.ToString(),
            work.Genre,
            work.Credits,
            work.Transcript,
            AudioOf(work, lookups.Audio),
            work.Tags,
            ImagesOf(work, lookups.Images),
            new AuthorDto(author.Username, author.DisplayName),
            work.PublishAt ?? work.CreatedAt);
}
