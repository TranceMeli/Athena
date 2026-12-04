using System.Security.Claims;
using System.Security.Cryptography;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Works;

public sealed record CollectionSummary(Guid Id, string Slug, string Kind, string Title, int WorkCount, WorkImageDto? Cover);

/// <summary>Eine Sammlung in einer Liste ueber mehrere Kuenstler (z. B. Favoriten).</summary>
public sealed record DiscoverCollection(
    Guid Id, string Slug, string Kind, string Title, int WorkCount, WorkImageDto? Cover, AuthorDto Author);

public sealed record CollectionResponse(
    Guid Id,
    string Slug,
    string Kind,
    string Title,
    string? Description,
    AuthorDto Author,
    IReadOnlyList<WorkSummary> Works,
    DateTimeOffset PublishedAt);

public sealed record OwnerCollectionResponse(
    CollectionResponse Collection,
    string Visibility,
    DateTimeOffset? PublishAt,
    bool IsLive,
    ShareLinkInfo? ShareLink,
    DateTimeOffset UpdatedAt);

public sealed record OwnerCollectionListItem(
    CollectionSummary Collection, string Visibility, DateTimeOffset? PublishAt, bool IsLive, DateTimeOffset UpdatedAt);

public sealed record WorkRef(string Slug, string Title);

/// <summary>Stellung eines Werks in seiner Serie (nur oeffentliche Werke der Serie zaehlen).</summary>
public sealed record SeriesRef(string Title, string Slug, int Position, int Total, WorkRef? Previous, WorkRef? Next);

public static class CollectionEndpoints
{
    private const int MaxListed = 60;
    private const int TokenLength = 43;

    public static IEndpointRouteBuilder MapCollectionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/collections", DiscoverCollections).WithTags("Collections");
        app.MapGet("/api/profiles/{username}/collections", ListPublic).WithTags("Collections");
        app.MapGet("/api/profiles/{username}/collections/{slug}", GetPublic).WithTags("Collections");
        app.MapGet("/api/shared/collections/{token}", GetShared).WithTags("Collections");
        app.MapGet("/api/shared/collections/{token}/works/{slug}", GetSharedWork).WithTags("Collections");

        var own = app.MapGroup("/api/me/collections").WithTags("Collections").RequireAuthorization();
        own.MapGet("", ListOwn);
        own.MapPost("", Create);
        own.MapGet("/{id:guid}", GetOwn);
        own.MapPut("/{id:guid}", Update);
        own.MapDelete("/{id:guid}", Delete);
        own.MapPut("/{id:guid}/works", SetWorks);
        own.MapPost("/{id:guid}/share-link", CreateShareLink);
        own.MapDelete("/{id:guid}/share-link", RevokeShareLink);

        app.MapPut("/api/me/featured", SetFeatured).WithTags("Works").RequireAuthorization();
        return app;
    }

    // ---------- Hilfen ----------

    private static IQueryable<WorkCollection> WithWorks(AthenaDbContext db, bool tracking) =>
        (tracking ? db.WorkCollections : db.WorkCollections.AsNoTracking())
            .Include(c => c.Items)
            .ThenInclude(i => i.Work)
            .ThenInclude(w => w.Images);

    private static List<CreativeWork> OrderedWorks(WorkCollection collection) =>
        collection.Items.OrderBy(i => i.Position).Select(i => i.Work).Where(w => w.DeletedAt is null).ToList();

    /// <summary>Im Freundes-Link sichtbar: alles ausser nicht freigegebenen Entwuerfen und geloeschten Werken.</summary>
    private static bool ShareVisible(CreativeWork work, DateTimeOffset now) =>
        work.DeletedAt is null && (work.Visibility != WorkVisibility.Draft || work.IsLive(now));

    private static CollectionSummary ToSummary(WorkCollection collection, IReadOnlyList<WorkSummary> works) =>
        new(collection.Id, collection.Slug, collection.Kind.ToString(), collection.Title, works.Count, works.Select(w => w.Cover).FirstOrDefault(c => c is not null));

    private static async Task<CollectionResponse> ToResponseAsync(
        WorkCollection collection, IReadOnlyList<CreativeWork> works, ProfileRef author, WorkPresenter presenter, CancellationToken cancellationToken)
    {
        var summaries = await presenter.SummariesAsync(works, cancellationToken);
        return new CollectionResponse(
            collection.Id,
            collection.Slug,
            collection.Kind.ToString(),
            collection.Title,
            collection.Description,
            new AuthorDto(author.Username, author.DisplayName),
            summaries,
            collection.PublishAt ?? collection.CreatedAt);
    }

    // ---------- Oeffentlich ----------

    private static async Task<IResult> ListPublic(
        string username,
        string? kind,
        AthenaDbContext db,
        IProfileLookup profiles,
        IAccountStatus accounts,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.FindPublicProfileAsync(username, profiles, accounts, cancellationToken);
        if (profile is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        var query = WithWorks(db, tracking: false).Where(c => c.ProfileId == profile.ProfileId && c.DeletedAt == null);
        if (Enum.TryParse<CollectionKind>(kind, ignoreCase: true, out var parsedKind))
        {
            query = query.Where(c => c.Kind == parsedKind);
        }

        var collections = (await query.OrderByDescending(c => c.PublishAt ?? c.CreatedAt).Take(MaxListed).ToListAsync(cancellationToken))
            .Where(c => c.IsLive(now))
            .ToList();

        var result = new List<CollectionSummary>();
        foreach (var collection in collections)
        {
            var live = OrderedWorks(collection).Where(w => w.IsLive(now)).ToList();
            if (live.Count == 0)
            {
                continue; // leere Sammlungen sind oeffentlich nicht sichtbar
            }

            result.Add(ToSummary(collection, await presenter.SummariesAsync(live, cancellationToken)));
        }

        return Results.Ok(result);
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
        var profile = await WorkEndpoints.FindPublicProfileAsync(username, profiles, accounts, cancellationToken);
        if (profile is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        var normalized = slug.ToLowerInvariant();
        var collection = await WithWorks(db, tracking: false)
            .FirstOrDefaultAsync(c => c.ProfileId == profile.ProfileId && c.Slug == normalized && c.DeletedAt == null, cancellationToken);
        if (collection is null || !collection.IsLive(now))
        {
            return Results.NotFound();
        }

        var works = OrderedWorks(collection).Where(w => w.IsLive(now)).ToList();
        return Results.Ok(await ToResponseAsync(collection, works, profile, presenter, cancellationToken));
    }

    /// <summary>Sammlungen mehrerer Kuenstler nach Ids (fuer Favoriten). Nur oeffentliche, nicht leere Sammlungen.</summary>
    private static async Task<IResult> DiscoverCollections(
        string? ids,
        AthenaDbContext db,
        IProfileLookup profiles,
        IAccountStatus accounts,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var wanted = (ids ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => Guid.TryParse(s, out var g) ? g : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .Take(50)
            .ToList();
        if (wanted.Count == 0)
        {
            return Results.Ok(new List<DiscoverCollection>());
        }

        var now = time.GetUtcNow();
        var collections = (await WithWorks(db, tracking: false).Where(c => wanted.Contains(c.Id) && c.DeletedAt == null).ToListAsync(cancellationToken))
            .Where(c => c.IsLive(now))
            .ToList();
        var authors = await profiles.FindRefsByProfileIdsAsync(collections.Select(c => c.ProfileId).Distinct().ToList(), cancellationToken);
        var active = await accounts.FilterActiveAsync(authors.Values.Select(a => a.UserId).Distinct().ToList(), cancellationToken);

        var result = new List<DiscoverCollection>();
        foreach (var collection in collections)
        {
            if (!authors.TryGetValue(collection.ProfileId, out var author) || !active.Contains(author.UserId))
            {
                continue;
            }

            var live = OrderedWorks(collection).Where(w => w.IsLive(now)).ToList();
            if (live.Count == 0)
            {
                continue;
            }

            var summary = ToSummary(collection, await presenter.SummariesAsync(live, cancellationToken));
            result.Add(new DiscoverCollection(summary.Id, summary.Slug, summary.Kind, summary.Title, summary.WorkCount, summary.Cover, new AuthorDto(author.Username, author.DisplayName)));
        }

        return Results.Ok(result);
    }

    // ---------- Freundes-Link ----------

    private static void NoIndex(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
    }

    private static async Task<(WorkCollection? Collection, ProfileRef? Author)> FindSharedAsync(
        string token, AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (token.Length != TokenLength)
        {
            return (null, null);
        }

        var hash = WorkEndpoints.HashToken(token);
        var link = await db.CollectionShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.TokenHash == hash, cancellationToken);
        if (link is null || !link.IsActive(now))
        {
            return (null, null);
        }

        var collection = await WithWorks(db, tracking: false).FirstOrDefaultAsync(c => c.Id == link.CollectionId && c.DeletedAt == null, cancellationToken);
        if (collection is null)
        {
            return (null, null);
        }

        var author = await profiles.FindRefByProfileIdAsync(collection.ProfileId, cancellationToken);
        return author is not null && await accounts.IsActiveAsync(author.UserId, cancellationToken) ? (collection, author) : (null, null);
    }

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
        NoIndex(context);
        var now = time.GetUtcNow();
        var (collection, author) = await FindSharedAsync(token, db, profiles, accounts, now, cancellationToken);
        if (collection is null || author is null)
        {
            return Results.NotFound();
        }

        var works = OrderedWorks(collection).Where(w => ShareVisible(w, now)).ToList();
        return Results.Ok(await ToResponseAsync(collection, works, author, presenter, cancellationToken));
    }

    /// <summary>Ein Werk der Sammlung ueber den Freundes-Link der Sammlung ansehen (auch wenn das Werk privat ist).</summary>
    private static async Task<IResult> GetSharedWork(
        string token,
        string slug,
        HttpContext context,
        AthenaDbContext db,
        IProfileLookup profiles,
        IAccountStatus accounts,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        NoIndex(context);
        var now = time.GetUtcNow();
        var (collection, author) = await FindSharedAsync(token, db, profiles, accounts, now, cancellationToken);
        if (collection is null || author is null)
        {
            return Results.NotFound();
        }

        var normalized = slug.ToLowerInvariant();
        var work = OrderedWorks(collection).FirstOrDefault(w => w.Slug == normalized && ShareVisible(w, now));
        return work is null ? Results.NotFound() : Results.Ok(await presenter.DetailAsync(work, author, cancellationToken));
    }

    // ---------- Eigene Sammlungen ----------

    private static async Task<IResult> ListOwn(
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var now = time.GetUtcNow();
        var collections = await WithWorks(db, tracking: false)
            .Where(c => c.ProfileId == profile.ProfileId && c.DeletedAt == null)
            .OrderByDescending(c => c.UpdatedAt)
            .ToListAsync(cancellationToken);

        var result = new List<OwnerCollectionListItem>();
        foreach (var collection in collections)
        {
            var summary = ToSummary(collection, await presenter.SummariesAsync(OrderedWorks(collection), cancellationToken));
            result.Add(new OwnerCollectionListItem(summary, collection.Visibility.ToString(), collection.PublishAt, collection.IsLive(now), collection.UpdatedAt));
        }

        return Results.Ok(result);
    }

    private static async Task<OwnerCollectionResponse> OwnerResponseAsync(
        WorkCollection collection, ProfileRef profile, AthenaDbContext db, WorkPresenter presenter, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var response = await ToResponseAsync(collection, OrderedWorks(collection), profile, presenter, cancellationToken);
        var link = await db.CollectionShareLinks
            .AsNoTracking()
            .Where(l => l.CollectionId == collection.Id && l.RevokedAt == null && (l.ExpiresAt == null || l.ExpiresAt > now))
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => new ShareLinkInfo(l.CreatedAt, l.ExpiresAt))
            .FirstOrDefaultAsync(cancellationToken);
        return new OwnerCollectionResponse(response, collection.Visibility.ToString(), collection.PublishAt, collection.IsLive(now), link, collection.UpdatedAt);
    }

    private static Task<WorkCollection?> FindOwnAsync(AthenaDbContext db, ProfileRef profile, Guid id, bool tracking, CancellationToken cancellationToken) =>
        WithWorks(db, tracking).FirstOrDefaultAsync(c => c.Id == id && c.ProfileId == profile.ProfileId && c.DeletedAt == null, cancellationToken);

    private static async Task<IResult> GetOwn(
        Guid id,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var collection = await FindOwnAsync(db, profile, id, tracking: false, cancellationToken);
        return collection is null
            ? Results.NotFound()
            : Results.Ok(await OwnerResponseAsync(collection, profile, db, presenter, time.GetUtcNow(), cancellationToken));
    }

    private static async Task<IResult> Create(
        CollectionRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var now = time.GetUtcNow();
        var (value, errors) = CollectionValidation.Validate(request, now);
        if (value is null)
        {
            return Results.ValidationProblem(errors);
        }

        var baseSlug = SlugGenerator.Create(value.Title);
        var taken = (await db.WorkCollections
                .Where(c => c.ProfileId == profile.ProfileId && c.Slug.StartsWith(baseSlug))
                .Select(c => c.Slug)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var collection = new WorkCollection
        {
            Id = Guid.CreateVersion7(),
            ProfileId = profile.ProfileId,
            Slug = SlugGenerator.MakeUnique(baseSlug, taken),
            Kind = value.Kind,
            Title = value.Title,
            Description = value.Description,
            Visibility = value.Visibility,
            PublishAt = value.PublishAt,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.WorkCollections.Add(collection);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            return ProblemCodes.Problem("Please try again.", StatusCodes.Status409Conflict, ProblemCodes.Conflict);
        }

        var created = await FindOwnAsync(db, profile, collection.Id, tracking: false, cancellationToken);
        return Results.Created($"/api/me/collections/{collection.Id}", await OwnerResponseAsync(created!, profile, db, presenter, now, cancellationToken));
    }

    private static async Task<IResult> Update(
        Guid id,
        CollectionRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var collection = await FindOwnAsync(db, profile, id, tracking: true, cancellationToken);
        if (collection is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        var (value, errors) = CollectionValidation.Validate(request, now, collection.PublishAt);
        if (value is null)
        {
            return Results.ValidationProblem(errors);
        }

        if (value.Kind != collection.Kind)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["kind"] = ["The kind cannot be changed."] });
        }

        collection.Title = value.Title;
        collection.Description = value.Description;
        collection.Visibility = value.Visibility;
        collection.PublishAt = value.PublishAt;
        collection.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(await OwnerResponseAsync(collection, profile, db, presenter, now, cancellationToken));
    }

    private static async Task<IResult> Delete(
        Guid id,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var collection = await FindOwnAsync(db, profile, id, tracking: true, cancellationToken);
        if (collection is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        collection.DeletedAt = now;
        collection.UpdatedAt = now;
        await RevokeLinksAsync(db, collection.Id, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    /// <summary>Ersetzt die Werke und ihre Reihenfolge. Eine Serie darf kein Werk enthalten, das schon in einer anderen Serie steht.</summary>
    private static async Task<IResult> SetWorks(
        Guid id,
        CollectionWorksRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        WorkPresenter presenter,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var collection = await FindOwnAsync(db, profile, id, tracking: true, cancellationToken);
        if (collection is null)
        {
            return Results.NotFound();
        }

        var ids = request.WorkIds ?? [];
        if (ids.Length > CollectionValidation.MaxWorks || ids.Distinct().Count() != ids.Length)
        {
            return Fail($"Add each work once, at most {CollectionValidation.MaxWorks}.");
        }

        var owned = await db.CreativeWorks
            .Where(w => w.ProfileId == profile.ProfileId && w.DeletedAt == null && ids.Contains(w.Id))
            .Select(w => w.Id)
            .ToListAsync(cancellationToken);
        if (owned.Count != ids.Length)
        {
            return Fail("One of the works does not exist.");
        }

        if (collection.Kind == CollectionKind.Series)
        {
            var clash = await db.CollectionItems
                .Where(i => ids.Contains(i.WorkId))
                .Join(db.WorkCollections.Where(c => c.Kind == CollectionKind.Series && c.DeletedAt == null && c.Id != collection.Id && c.ProfileId == profile.ProfileId),
                    i => i.CollectionId, c => c.Id, (i, c) => new { i.WorkId, c.Title })
                .FirstOrDefaultAsync(cancellationToken);
            if (clash is not null)
            {
                return Fail($"A work can be part of one series only. It is already in \"{clash.Title}\".");
            }
        }

        // Vorhandene Eintraege anpassen statt ersetzen (gleicher Schluessel waere sonst doppelt im Kontext).
        var existing = collection.Items.ToDictionary(i => i.WorkId);
        foreach (var item in collection.Items.Where(i => !ids.Contains(i.WorkId)).ToList())
        {
            db.CollectionItems.Remove(item);
        }

        for (var position = 0; position < ids.Length; position++)
        {
            if (existing.TryGetValue(ids[position], out var item))
            {
                item.Position = position;
            }
            else
            {
                db.CollectionItems.Add(new CollectionItem { CollectionId = collection.Id, WorkId = ids[position], Position = position });
            }
        }

        collection.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);

        var fresh = await FindOwnAsync(db, profile, id, tracking: false, cancellationToken);
        return Results.Ok(await OwnerResponseAsync(fresh!, profile, db, presenter, time.GetUtcNow(), cancellationToken));

        static IResult Fail(string message) =>
            Results.ValidationProblem(new Dictionary<string, string[]> { ["workIds"] = [message] });
    }

    private static async Task<IResult> CreateShareLink(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ShareLinkRequest? request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var collection = await FindOwnAsync(db, profile, id, tracking: false, cancellationToken);
        if (collection is null)
        {
            return Results.NotFound();
        }

        if (request?.ExpiresInDays is { } days && days is < 1 or > 365)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["expiresInDays"] = ["Choose between 1 and 365 days."] });
        }

        var now = time.GetUtcNow();
        await RevokeLinksAsync(db, collection.Id, now, cancellationToken);

        var token = WorkEndpoints.Base64Url(RandomNumberGenerator.GetBytes(32));
        var link = new CollectionShareLink
        {
            Id = Guid.CreateVersion7(),
            CollectionId = collection.Id,
            TokenHash = WorkEndpoints.HashToken(token),
            CreatedAt = now,
            ExpiresAt = request?.ExpiresInDays is { } d ? now.AddDays(d) : null,
        };
        db.CollectionShareLinks.Add(link);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Created($"/api/me/collections/{collection.Id}", new CreatedShareLink(token, link.CreatedAt, link.ExpiresAt));
    }

    private static async Task<IResult> RevokeShareLink(
        Guid id,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var collection = await FindOwnAsync(db, profile, id, tracking: false, cancellationToken);
        if (collection is null)
        {
            return Results.NotFound();
        }

        await RevokeLinksAsync(db, collection.Id, time.GetUtcNow(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task RevokeLinksAsync(AthenaDbContext db, Guid collectionId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await db.CollectionShareLinks.Where(l => l.CollectionId == collectionId && l.RevokedAt == null).ToListAsync(cancellationToken);
        foreach (var link in active)
        {
            link.RevokedAt = now;
        }
    }

    // ---------- Serie eines Werks ----------

    /// <summary>
    /// Ist das Werk Teil einer oeffentlichen Serie, gibt es seine Stellung und die Nachbarn zurueck
    /// (nur oeffentliche Werke der Serie zaehlen), sonst null.
    /// </summary>
    public static async Task<SeriesRef?> SeriesOfAsync(AthenaDbContext db, CreativeWork work, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var candidates = await db.WorkCollections
            .AsNoTracking()
            .Include(c => c.Items)
            .ThenInclude(i => i.Work)
            .Where(c => c.Kind == CollectionKind.Series && c.DeletedAt == null && c.ProfileId == work.ProfileId && c.Items.Any(i => i.WorkId == work.Id))
            .ToListAsync(cancellationToken);

        var series = candidates.FirstOrDefault(c => c.IsLive(now));
        if (series is null)
        {
            return null;
        }

        var works = series.Items.OrderBy(i => i.Position).Select(i => i.Work).Where(w => w.IsLive(now)).ToList();
        var index = works.FindIndex(w => w.Id == work.Id);
        if (index < 0)
        {
            return null;
        }

        return new SeriesRef(
            series.Title,
            series.Slug,
            index + 1,
            works.Count,
            index > 0 ? new WorkRef(works[index - 1].Slug, works[index - 1].Title) : null,
            index < works.Count - 1 ? new WorkRef(works[index + 1].Slug, works[index + 1].Title) : null);
    }

    // ---------- Highlights ----------

    public sealed record FeaturedRequest(Guid[]? WorkIds);

    /// <summary>Setzt die Highlights des Profils (bis zu drei, in dieser Reihenfolge). Alle anderen Werke sind keine Highlights mehr.</summary>
    private static async Task<IResult> SetFeatured(
        FeaturedRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileLookup profiles,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var profile = await WorkEndpoints.OwnProfileAsync(user, profiles, cancellationToken);
        if (profile is null)
        {
            return WorkEndpoints.NoProfile();
        }

        var ids = request.WorkIds ?? [];
        if (ids.Length > 3 || ids.Distinct().Count() != ids.Length)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["workIds"] = ["Choose up to three different works."] });
        }

        var works = await db.CreativeWorks
            .Where(w => w.ProfileId == profile.ProfileId && w.DeletedAt == null && (w.FeaturedOrder != null || ids.Contains(w.Id)))
            .ToListAsync(cancellationToken);
        if (ids.Any(id => works.All(w => w.Id != id)))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["workIds"] = ["One of the works does not exist."] });
        }

        // Zuerst alles freigeben, dann neu vergeben: der Index auf (Profil, Platz) verbietet doppelte Plaetze auch zwischendurch.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var work in works.Where(w => w.FeaturedOrder is not null))
        {
            work.FeaturedOrder = null;
        }

        await db.SaveChangesAsync(cancellationToken);

        var now = time.GetUtcNow();
        for (var i = 0; i < ids.Length; i++)
        {
            var work = works.First(w => w.Id == ids[i]);
            work.FeaturedOrder = i + 1;
            work.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }
}
