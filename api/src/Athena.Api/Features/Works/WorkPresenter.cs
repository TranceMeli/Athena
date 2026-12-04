using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Works;

public sealed record AuthorDto(string Username, string DisplayName);

public sealed record WorkImageDto(Guid Id, string? AltText, ImageInfo Image);

public sealed record WorkSummary(Guid Id, string Slug, string Title, DisciplineInfo Discipline, int? Year, WorkImageDto? Cover);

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
    IReadOnlyList<string> Tags,
    IReadOnlyList<WorkImageDto> Images,
    AuthorDto Author,
    DateTimeOffset PublishedAt);

public sealed record ShareLinkInfo(DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);

public sealed record OwnerWorkResponse(
    WorkResponse Work, string Visibility, DateTimeOffset? PublishAt, bool IsLive, ShareLinkInfo? ShareLink, DateTimeOffset UpdatedAt);

public sealed record OwnerWorkListItem(WorkSummary Work, string Visibility, DateTimeOffset? PublishAt, bool IsLive, DateTimeOffset UpdatedAt);

/// <summary>Ein Werk in der Entdecken-Liste: Kurzangaben mit Titelbild und Autor.</summary>
public sealed record DiscoverWork(
    Guid Id, string Slug, string Title, DisciplineInfo Discipline, int? Year, WorkImageDto? Cover, AuthorDto Author);

public sealed record DiscoverPage(IReadOnlyList<DiscoverWork> Items, bool HasMore);

public sealed record CreatedShareLink(string Token, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);

/// <summary>Baut die API-Antworten aus Werken, Bildern (Media-Modul) und Disziplinen (Disciplines-Modul).</summary>
public sealed class WorkPresenter(AthenaDbContext db, IProfileImages images, IDisciplineCatalog disciplines)
{
    public async Task<IReadOnlyList<WorkSummary>> SummariesAsync(IReadOnlyList<CreativeWork> works, CancellationToken cancellationToken)
    {
        var imageMap = await LoadImagesAsync(works, cancellationToken);
        var catalog = await LoadCatalogAsync(cancellationToken);
        return works.Select(w => ToSummary(w, imageMap, catalog)).ToList();
    }

    public async Task<IReadOnlyList<OwnerWorkListItem>> OwnerListAsync(
        IReadOnlyList<CreativeWork> works, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var imageMap = await LoadImagesAsync(works, cancellationToken);
        var catalog = await LoadCatalogAsync(cancellationToken);
        return works
            .Select(w => new OwnerWorkListItem(ToSummary(w, imageMap, catalog), w.Visibility.ToString(), w.PublishAt, w.IsLive(now), w.UpdatedAt))
            .ToList();
    }

    public async Task<IReadOnlyList<DiscoverWork>> DiscoverAsync(
        IReadOnlyList<CreativeWork> works, IReadOnlyDictionary<Guid, ProfileRef> authors, CancellationToken cancellationToken)
    {
        var imageMap = await LoadImagesAsync(works, cancellationToken);
        var catalog = await LoadCatalogAsync(cancellationToken);
        return works
            .Where(w => authors.ContainsKey(w.ProfileId))
            .Select(w =>
            {
                var summary = ToSummary(w, imageMap, catalog);
                var author = authors[w.ProfileId];
                return new DiscoverWork(
                    summary.Id, summary.Slug, summary.Title, summary.Discipline, summary.Year, summary.Cover,
                    new AuthorDto(author.Username, author.DisplayName));
            })
            .ToList();
    }

    public async Task<WorkResponse> DetailAsync(CreativeWork work, ProfileRef author, CancellationToken cancellationToken)
    {
        var imageMap = await LoadImagesAsync([work], cancellationToken);
        var catalog = await LoadCatalogAsync(cancellationToken);
        return ToDetail(work, author, imageMap, catalog);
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

        return new OwnerWorkResponse(detail, work.Visibility.ToString(), work.PublishAt, work.IsLive(now), link, work.UpdatedAt);
    }

    private async Task<IReadOnlyDictionary<Guid, ImageInfo>> LoadImagesAsync(
        IEnumerable<CreativeWork> works, CancellationToken cancellationToken)
    {
        var assetIds = works.SelectMany(w => w.Images).Select(i => i.AssetId).Distinct().ToList();
        return await images.GetAsync(assetIds, cancellationToken);
    }

    private async Task<IReadOnlyDictionary<string, DisciplineInfo>> LoadCatalogAsync(CancellationToken cancellationToken) =>
        (await disciplines.ListActiveAsync(cancellationToken)).ToDictionary(d => d.Slug);

    private static DisciplineInfo DisciplineOf(CreativeWork work, IReadOnlyDictionary<string, DisciplineInfo> catalog) =>
        // Ist die Disziplin inzwischen deaktiviert, bleibt das Werk lesbar (Namensschluessel folgt der Konvention).
        catalog.TryGetValue(work.DisciplineSlug, out var info) ? info : new DisciplineInfo(work.DisciplineSlug, $"disciplines.{work.DisciplineSlug}");

    private static List<WorkImageDto> ImagesOf(CreativeWork work, IReadOnlyDictionary<Guid, ImageInfo> imageMap) =>
        work.Images
            .OrderBy(i => i.Position)
            .Where(i => imageMap.ContainsKey(i.AssetId))
            .Select(i => new WorkImageDto(i.Id, i.AltText, imageMap[i.AssetId]))
            .ToList();

    private static WorkSummary ToSummary(
        CreativeWork work, IReadOnlyDictionary<Guid, ImageInfo> imageMap, IReadOnlyDictionary<string, DisciplineInfo> catalog) =>
        new(work.Id, work.Slug, work.Title, DisciplineOf(work, catalog), work.Year, ImagesOf(work, imageMap).FirstOrDefault());

    private static WorkResponse ToDetail(
        CreativeWork work,
        ProfileRef author,
        IReadOnlyDictionary<Guid, ImageInfo> imageMap,
        IReadOnlyDictionary<string, DisciplineInfo> catalog) =>
        new(
            work.Id,
            work.Slug,
            work.Title,
            work.Description,
            DisciplineOf(work, catalog),
            work.Year,
            work.Medium,
            work.Dimensions,
            work.License,
            work.Tags,
            ImagesOf(work, imageMap),
            new AuthorDto(author.Username, author.DisplayName),
            work.PublishAt ?? work.CreatedAt);
}
