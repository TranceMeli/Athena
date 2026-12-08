using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Works;

public sealed record ImageOrderRequest(Guid[]? ImageIds);

public sealed record UpdateImageRequest(string? AltText);

public sealed record ShareLinkRequest(int? ExpiresInDays);

public static class WorkEndpoints
{
    private const long UploadRequestLimit = 50 * 1024 * 1024;
    private const long AudioRequestLimit = 110 * 1024 * 1024;
    private const int MaxListed = 60;
    private const int DiscoverDefaultPage = 24;
    private const int DiscoverMaxPage = 48;
    private const int TokenLength = 43; // 32 Zufallsbytes, base64url ohne Auffuellung

    public static IEndpointRouteBuilder MapWorkEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/works", Discover).WithTags("Works");
        app.MapGet("/api/profiles/{username}/works", ListPublic).WithTags("Works");
        app.MapGet("/api/profiles/{username}/works/{slug}", GetPublic).WithTags("Works");
        app.MapGet("/api/shared/{token}", GetShared).WithTags("Works");

        var own = app.MapGroup("/api/me/works").WithTags("Works").RequireAuthorization();
        own.MapGet("", ListOwn);
        own.MapPost("", Create);
        own.MapGet("/{id:guid}", GetOwn);
        own.MapPut("/{id:guid}", Update);
        own.MapDelete("/{id:guid}", Delete);

        own.MapPost("/{id:guid}/images", UploadImage)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitMetadata(UploadRequestLimit));
        own.MapPost("/{id:guid}/audio", UploadAudio)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitMetadata(AudioRequestLimit));
        own.MapDelete("/{id:guid}/audio", DeleteAudio);
        own.MapPut("/{id:guid}/images/order", ReorderImages);
        own.MapPut("/{id:guid}/images/{imageId:guid}", UpdateImage);
        own.MapDelete("/{id:guid}/images/{imageId:guid}", DeleteImage);

        own.MapPost("/{id:guid}/share-link", CreateShareLink);
        own.MapDelete("/{id:guid}/share-link", RevokeShareLink);

        return app;
    }

    private sealed class RequestSizeLimitMetadata(long maxRequestBodySize) : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize { get; } = maxRequestBodySize;
    }

    // ---------- Oeffentlich ----------

    /// <summary>
    /// Entdecken: oeffentliche Werke aller Kuenstler, filterbar nach Disziplin, Jahr und Text, sortierbar.
    /// Nur wirklich oeffentliche Werke aktiver Konten, keine personalisierte Auswertung.
    /// </summary>
    private static async Task<IResult> Discover(
        string? discipline,
        int? year,
        string? q,
        string? sort,
        int? offset,
        int? limit,
        string? ids,
        [FromQuery(Name = "authors")] string? authorNames,
        AthenaDbContext db,
        IProfileLookup profiles,
        IAccountStatus accounts,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var take = Math.Clamp(limit ?? DiscoverDefaultPage, 1, DiscoverMaxPage);
        var skip = Math.Max(offset ?? 0, 0);
        var now = time.GetUtcNow();

        var query = db.CreativeWorks
            .AsNoTracking()
            .Include(w => w.Images)
            .Where(w => w.DeletedAt == null
                && (w.Visibility == WorkVisibility.Public
                    || (w.Visibility == WorkVisibility.Draft && w.PublishAt != null && w.PublishAt <= now)));

        // Auswahl nach Ids (Favoriten) oder Kuenstlern (Neues von Gefolgten); bleibt auf oeffentliche Werke beschraenkt.
        var idList = (ids ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => Guid.TryParse(s, out var g) ? g : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .Take(50)
            .ToList();
        if (ids is not null)
        {
            query = query.Where(w => idList.Contains(w.Id));
        }

        if (authorNames is not null)
        {
            var names = authorNames.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(50).ToList();
            var wanted = (await profiles.FindRefsByUsernamesAsync(names, cancellationToken)).Select(p => p.ProfileId).ToList();
            query = query.Where(w => wanted.Contains(w.ProfileId));
        }

        if (!string.IsNullOrWhiteSpace(discipline))
        {
            var slug = discipline.Trim().ToLowerInvariant();
            query = query.Where(w => w.DisciplineSlug == slug);
        }

        if (year is { } y)
        {
            query = query.Where(w => w.Year == y);
        }

        var text = q?.Trim();
        if (!string.IsNullOrEmpty(text))
        {
            var pattern = $"%{EscapeLike(text.Length > 100 ? text[..100] : text)}%";
            query = query.Where(w =>
                EF.Functions.ILike(w.Title, pattern, "\\")
                || (w.Medium != null && EF.Functions.ILike(w.Medium, pattern, "\\"))
                || (w.Description != null && EF.Functions.ILike(w.Description, pattern, "\\")));
        }

        query = string.Equals(sort, "oldest", StringComparison.OrdinalIgnoreCase)
            ? query.OrderBy(w => w.PublishAt ?? w.CreatedAt).ThenBy(w => w.Id)
            : query.OrderByDescending(w => w.PublishAt ?? w.CreatedAt).ThenByDescending(w => w.Id);

        var works = await query.Skip(skip).Take(take + 1).ToListAsync(cancellationToken);
        var hasMore = works.Count > take;
        works = works.Take(take).ToList();

        var authors = await profiles.FindRefsByProfileIdsAsync(works.Select(w => w.ProfileId).Distinct().ToList(), cancellationToken);
        var active = await accounts.FilterActiveAsync(authors.Values.Select(a => a.UserId).Distinct().ToList(), cancellationToken);
        var visibleAuthors = authors.Where(a => active.Contains(a.Value.UserId)).ToDictionary(a => a.Key, a => a.Value);

        var items = await presenter.DiscoverAsync(works, visibleAuthors, cancellationToken);
        return Results.Ok(new DiscoverPage(items, hasMore));
    }

    /// <summary>Macht aus Benutzereingaben ein LIKE-Muster ohne Platzhalter (% _ und der Escape-Backslash selbst).</summary>
    internal static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static async Task<IResult> ListPublic(
        string username,
        AthenaDbContext db,
        IProfileLookup profiles,
        IAccountStatus accounts,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await FindPublicProfileAsync(username, profiles, accounts, cancellationToken);
        if (profile is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        var works = await db.CreativeWorks
            .AsNoTracking()
            .Include(w => w.Images)
            .Where(w => w.ProfileId == profile.ProfileId && w.DeletedAt == null
                && (w.Visibility == WorkVisibility.Public
                    || (w.Visibility == WorkVisibility.Draft && w.PublishAt != null && w.PublishAt <= now)))
            .OrderByDescending(w => w.PublishAt ?? w.CreatedAt)
            .Take(MaxListed)
            .ToListAsync(cancellationToken);

        return Results.Ok(await presenter.SummariesAsync(works, cancellationToken));
    }

    private static async Task<IResult> GetPublic(
        string username,
        string slug,
        AthenaDbContext db,
        IProfileLookup profiles,
        IAccountStatus accounts,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await FindPublicProfileAsync(username, profiles, accounts, cancellationToken);
        if (profile is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        var normalizedSlug = slug.ToLowerInvariant();
        var work = await db.CreativeWorks
            .AsNoTracking()
            .Include(w => w.Images)
            .FirstOrDefaultAsync(
                w => w.ProfileId == profile.ProfileId && w.Slug == normalizedSlug && w.DeletedAt == null
                    && (w.Visibility == WorkVisibility.Public
                        || (w.Visibility == WorkVisibility.Draft && w.PublishAt != null && w.PublishAt <= now)),
                cancellationToken);

        if (work is null)
        {
            return Results.NotFound();
        }

        var series = await CollectionEndpoints.SeriesOfAsync(db, work, now, cancellationToken);
        return Results.Ok(await presenter.DetailAsync(work, profile, cancellationToken, series));
    }

    /// <summary>Freundes-Link: nur ansehen. Antwort ist nicht cachebar und nicht indexierbar, das Token geht nicht in Referrer.</summary>
    private static async Task<IResult> GetShared(
        string token,
        HttpContext context,
        AthenaDbContext db,
        IProfileLookup profiles,
        IAccountStatus accounts,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";

        if (token.Length != TokenLength)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        var hash = HashToken(token);
        var link = await db.WorkShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.TokenHash == hash, cancellationToken);
        if (link is null || !link.IsActive(now))
        {
            return Results.NotFound();
        }

        var work = await db.CreativeWorks
            .AsNoTracking()
            .Include(w => w.Images)
            .FirstOrDefaultAsync(w => w.Id == link.WorkId && w.DeletedAt == null, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        var author = await profiles.FindRefByProfileIdAsync(work.ProfileId, cancellationToken);
        if (author is null || !await accounts.IsActiveAsync(author.UserId, cancellationToken))
        {
            return Results.NotFound();
        }

        return Results.Ok(await presenter.DetailAsync(work, author, cancellationToken));
    }

    internal static async Task<ProfileRef?> FindPublicProfileAsync(
        string username, IProfileLookup profiles, IAccountStatus accounts, CancellationToken cancellationToken)
    {
        var profile = await profiles.FindRefByUsernameAsync(username, cancellationToken);
        return profile is not null && await accounts.IsActiveAsync(profile.UserId, cancellationToken) ? profile : null;
    }

    // ---------- Eigene Werke ----------

    private static async Task<IResult> ListOwn(
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var works = await db.CreativeWorks
            .AsNoTracking()
            .Include(w => w.Images)
            .Where(w => w.ProfileId == profile.ProfileId && w.DeletedAt == null)
            .OrderByDescending(w => w.UpdatedAt)
            .ToListAsync(cancellationToken);

        return Results.Ok(await presenter.OwnerListAsync(works, time.GetUtcNow(), cancellationToken));
    }

    private static async Task<IResult> GetOwn(
        Guid id,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: false, cancellationToken);
        return work is null
            ? Results.NotFound()
            : Results.Ok(await presenter.OwnerDetailAsync(work, profile, time.GetUtcNow(), cancellationToken));
    }

    private static async Task<IResult> Create(
        WorkRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        IDisciplineCatalog disciplines,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var now = time.GetUtcNow();
        var (value, errors) = WorkValidation.Validate(request, now);
        if (value is null)
        {
            return Results.ValidationProblem(errors);
        }

        if (await CheckDisciplineAsync(value.Discipline, disciplines, cancellationToken) is { } disciplineError)
        {
            return disciplineError;
        }

        if (value.MediaKind == WorkMediaKind.Audio && value.Visibility == WorkVisibility.Public)
        {
            return AudioRequired();
        }

        var baseSlug = SlugGenerator.Create(value.Title);
        var taken = (await db.CreativeWorks
                .Where(w => w.ProfileId == profile.ProfileId && w.Slug.StartsWith(baseSlug))
                .Select(w => w.Slug)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var work = new CreativeWork
        {
            Id = Guid.CreateVersion7(),
            ProfileId = profile.ProfileId,
            Slug = SlugGenerator.MakeUnique(baseSlug, taken),
            CreatedAt = now,
            UpdatedAt = now,
        };
        Apply(work, value);

        db.CreativeWorks.Add(work);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            // Zwei gleichzeitige Anfragen mit demselben Titel: der Client versucht es einfach nochmals.
            return ProblemCodes.Problem("Please try again.", StatusCodes.Status409Conflict, ProblemCodes.Conflict);
        }

        var response = await presenter.OwnerDetailAsync(work, profile, now, cancellationToken);
        return Results.Created($"/api/me/works/{work.Id}", response);
    }

    private static async Task<IResult> Update(
        Guid id,
        WorkRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        IDisciplineCatalog disciplines,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: true, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        var (value, errors) = WorkValidation.Validate(request, now, work.PublishAt);
        if (value is null)
        {
            return Results.ValidationProblem(errors);
        }

        if (value.Discipline != work.DisciplineSlug
            && await CheckDisciplineAsync(value.Discipline, disciplines, cancellationToken) is { } disciplineError)
        {
            return disciplineError;
        }

        if (value.MediaKind != work.MediaKind)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["mediaKind"] = ["The kind of a work cannot be changed."] });
        }

        if (value.MediaKind == WorkMediaKind.Audio && value.Visibility == WorkVisibility.Public && work.AudioAssetId is null)
        {
            return AudioRequired();
        }

        // Solange das Werk nie veroeffentlicht war, folgt der Slug dem Titel.
        if (!work.HasBeenPublic && !string.Equals(value.Title, work.Title, StringComparison.Ordinal))
        {
            var baseSlug = SlugGenerator.Create(value.Title);
            var taken = (await db.CreativeWorks
                    .Where(w => w.ProfileId == profile.ProfileId && w.Id != work.Id && w.Slug.StartsWith(baseSlug))
                    .Select(w => w.Slug)
                    .ToListAsync(cancellationToken))
                .ToHashSet();
            work.Slug = SlugGenerator.MakeUnique(baseSlug, taken);
        }

        Apply(work, value);
        work.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(await presenter.OwnerDetailAsync(work, profile, now, cancellationToken));
    }

    /// <summary>Weiches Loeschen: das Werk verschwindet sofort, Freundes-Links werden widerrufen. Endgueltig nach der Aufbewahrungsfrist (Phase 6).</summary>
    private static async Task<IResult> Delete(
        Guid id,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: true, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        work.DeletedAt = now;
        work.UpdatedAt = now;
        work.FeaturedOrder = null;
        await RevokeLinksAsync(db, work.Id, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    // ---------- Bilder ----------

    private static IResult AudioRequired() =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["audio"] = ["Upload the audio file before publishing."] });

    // ---------- Audio ----------

    private static async Task<IResult> UploadAudio(
        Guid id,
        IFormFile? file,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        IProfileAudio audio,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return ProblemCodes.AudioProblem(AudioError.Corrupt);
        }

        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: true, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        if (work.MediaKind != WorkMediaKind.Audio)
        {
            return ProblemCodes.Problem("This is not an audio work.", StatusCodes.Status422UnprocessableEntity, ProblemCodes.WrongMediaKind);
        }

        await using var stream = file.OpenReadStream();
        var saved = await audio.SaveAsync(profile.ProfileId, stream, cancellationToken);
        if (!saved.Succeeded)
        {
            return ProblemCodes.AudioProblem(saved.Error);
        }

        var previous = work.AudioAssetId;
        work.AudioAssetId = saved.Audio!.Id;
        work.UpdatedAt = time.GetUtcNow();
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await audio.DeleteAsync(saved.Audio.Id, CancellationToken.None);
            throw;
        }

        if (previous is { } oldId)
        {
            await audio.DeleteAsync(oldId, cancellationToken);
        }

        return Results.Ok(saved.Audio);
    }

    /// <summary>Entfernt die Audiodatei. Ein oeffentliches Werk ohne Datei waere leer: es wird wieder zum Entwurf.</summary>
    private static async Task<IResult> DeleteAudio(
        Guid id,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        IProfileAudio audio,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: true, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        var previous = work.AudioAssetId;
        work.AudioAssetId = null;
        work.UpdatedAt = time.GetUtcNow();
        if (work.Visibility == WorkVisibility.Public)
        {
            work.Visibility = WorkVisibility.Draft;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (previous is { } oldId)
        {
            await audio.DeleteAsync(oldId, cancellationToken);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> UploadImage(
        Guid id,
        IFormFile? file,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        IProfileImages images,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return ProblemCodes.ImageProblem(ImageError.Corrupt, "Choose an image file.");
        }

        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: true, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        if (work.Images.Count >= WorkValidation.MaxImages)
        {
            return ProblemCodes.Problem(
                $"A work can have at most {WorkValidation.MaxImages} images.", StatusCodes.Status422UnprocessableEntity, ProblemCodes.TooManyImages);
        }

        await using var stream = file.OpenReadStream();
        var saved = await images.SaveAsync(profile.ProfileId, ProfileImageKind.Work, stream, cancellationToken);
        if (!saved.Succeeded)
        {
            return ProblemCodes.ImageProblem(saved.Error);
        }

        var image = new WorkImage
        {
            Id = Guid.CreateVersion7(),
            WorkId = work.Id,
            AssetId = saved.Image!.Id,
            Position = work.Images.Count == 0 ? 0 : work.Images.Max(i => i.Position) + 1,
        };

        try
        {
            db.WorkImages.Add(image);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await images.DeleteAsync(saved.Image.Id, CancellationToken.None);
            throw;
        }

        return Results.Created($"/api/me/works/{work.Id}", new WorkImageDto(image.Id, null, saved.Image));
    }

    private static async Task<IResult> UpdateImage(
        Guid id,
        Guid imageId,
        UpdateImageRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: true, cancellationToken);
        var image = work?.Images.FirstOrDefault(i => i.Id == imageId);
        if (work is null || image is null)
        {
            return Results.NotFound();
        }

        var altText = WorkValidation.NormalizeAltText(request.AltText, out var error);
        if (error is not null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["altText"] = [error] });
        }

        image.AltText = altText;
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ReorderImages(
        Guid id,
        ImageOrderRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: true, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        // Die Liste muss genau die vorhandenen Bilder enthalten (jedes einmal).
        var ids = request.ImageIds ?? [];
        if (ids.Length != work.Images.Count
            || ids.Distinct().Count() != ids.Length
            || !work.Images.All(i => ids.Contains(i.Id)))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["imageIds"] = ["List every image of the work exactly once."] });
        }

        for (var position = 0; position < ids.Length; position++)
        {
            work.Images.First(i => i.Id == ids[position]).Position = position;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> DeleteImage(
        Guid id,
        Guid imageId,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        IProfileImages images,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: true, cancellationToken);
        var image = work?.Images.FirstOrDefault(i => i.Id == imageId);
        if (work is null || image is null)
        {
            return Results.NotFound();
        }

        db.WorkImages.Remove(image);
        await db.SaveChangesAsync(cancellationToken);
        await images.DeleteAsync(image.AssetId, cancellationToken);
        return Results.NoContent();
    }

    // ---------- Freundes-Link ----------

    /// <summary>Erzeugt einen neuen Link und widerruft den bisherigen. Das Token wird nur hier ausgegeben, gespeichert ist nur sein Hash.</summary>
    private static async Task<IResult> CreateShareLink(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ShareLinkRequest? request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: false, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        if (request?.ExpiresInDays is { } days && days is < 1 or > 365)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["expiresInDays"] = ["Choose between 1 and 365 days."] });
        }

        var now = time.GetUtcNow();
        await RevokeLinksAsync(db, work.Id, now, cancellationToken);

        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        var link = new WorkShareLink
        {
            Id = Guid.CreateVersion7(),
            WorkId = work.Id,
            TokenHash = HashToken(token),
            CreatedAt = now,
            ExpiresAt = request?.ExpiresInDays is { } d ? now.AddDays(d) : null,
        };
        db.WorkShareLinks.Add(link);
        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/me/works/{work.Id}", new CreatedShareLink(token, link.CreatedAt, link.ExpiresAt));
    }

    private static async Task<IResult> RevokeShareLink(
        Guid id,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var work = await FindOwnWorkAsync(db, profile, id, tracking: false, cancellationToken);
        if (work is null)
        {
            return Results.NotFound();
        }

        await RevokeLinksAsync(db, work.Id, time.GetUtcNow(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task RevokeLinksAsync(AthenaDbContext db, Guid workId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await db.WorkShareLinks
            .Where(l => l.WorkId == workId && l.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var link in active)
        {
            link.RevokedAt = now;
        }
    }

    // ---------- Hilfen ----------

    private static void Apply(CreativeWork work, ValidatedWork value)
    {
        work.Title = value.Title;
        work.Description = value.Description;
        work.DisciplineSlug = value.Discipline;
        work.Year = value.Year;
        work.Medium = value.Medium;
        work.Dimensions = value.Dimensions;
        work.License = value.License;
        work.MediaKind = value.MediaKind;
        work.Genre = value.Genre;
        work.Credits = value.Credits.ToList();
        work.Transcript = value.Transcript;
        work.Tags = value.Tags.ToList();
        work.Visibility = value.Visibility;
        work.PublishAt = value.PublishAt;
        if (value.Visibility == WorkVisibility.Public || value.PublishAt is not null)
        {
            work.HasBeenPublic = true;
        }
    }

    private static async Task<IResult?> CheckDisciplineAsync(
        string slug, IDisciplineCatalog disciplines, CancellationToken cancellationToken)
    {
        var active = await disciplines.ListActiveAsync(cancellationToken);
        return active.Any(d => d.Slug == slug)
            ? null
            : Results.ValidationProblem(new Dictionary<string, string[]> { ["discipline"] = ["Choose a discipline from the list."] });
    }

    internal static async Task<ProfileRef?> OwnProfileAsync(ClaimsPrincipal user, IProfileLookup profiles, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        return userId is null ? null : await profiles.FindRefByUserIdAsync(userId.Value, cancellationToken);
    }

    /// <summary>Nur Werke des eigenen Profils: fremde Werke sind "nicht gefunden" (kein Hinweis, dass es sie gibt).</summary>
    private static Task<CreativeWork?> FindOwnWorkAsync(
        AthenaDbContext db, ProfileRef profile, Guid id, bool tracking, CancellationToken cancellationToken)
    {
        var query = tracking ? db.CreativeWorks : db.CreativeWorks.AsNoTracking();
        return query
            .Include(w => w.Images)
            .FirstOrDefaultAsync(w => w.Id == id && w.ProfileId == profile.ProfileId && w.DeletedAt == null, cancellationToken);
    }

    public static string HashToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    internal static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal static IResult NoProfile() =>
        ProblemCodes.Problem("No profile found for this account.", StatusCodes.Status404NotFound, ProblemCodes.NoProfile);
}

public static class WorksFeature
{
    public static IServiceCollection AddWorksFeature(this IServiceCollection services)
    {
        services.AddScoped<WorkPresenter>();
        services.AddScoped<IPortfolio, Portfolio>();
        services.AddScoped<IUserDataSource, WorkDataSource>();
        services.AddScoped<DeletedWorksPurger>();
        services.AddHostedService<PurgeBackgroundService>();
        return services;
    }
}
