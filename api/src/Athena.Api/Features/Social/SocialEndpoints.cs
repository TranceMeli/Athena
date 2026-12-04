using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Social;

public sealed record FavoritesResponse(IReadOnlyList<Guid> WorkIds, IReadOnlyList<Guid> CollectionIds);

public sealed record FollowedArtist(string Username, string DisplayName);

public static class SocialEndpoints
{
    private const int MaxFavorites = 500;
    private const int MaxFollows = 500;

    public static IEndpointRouteBuilder MapSocialEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me").WithTags("Social").RequireAuthorization();

        group.MapGet("/favorites", ListFavorites);
        group.MapPut("/favorites/works/{id:guid}", (Guid id, ClaimsPrincipal user, AthenaDbContext db, IPortfolio portfolio, TimeProvider time, CancellationToken ct) =>
            AddFavorite(FavoriteKind.Work, id, user, db, portfolio, time, ct));
        group.MapDelete("/favorites/works/{id:guid}", (Guid id, ClaimsPrincipal user, AthenaDbContext db, CancellationToken ct) =>
            RemoveFavorite(FavoriteKind.Work, id, user, db, ct));
        group.MapPut("/favorites/collections/{id:guid}", (Guid id, ClaimsPrincipal user, AthenaDbContext db, IPortfolio portfolio, TimeProvider time, CancellationToken ct) =>
            AddFavorite(FavoriteKind.Collection, id, user, db, portfolio, time, ct));
        group.MapDelete("/favorites/collections/{id:guid}", (Guid id, ClaimsPrincipal user, AthenaDbContext db, CancellationToken ct) =>
            RemoveFavorite(FavoriteKind.Collection, id, user, db, ct));

        group.MapGet("/following", ListFollowing);
        group.MapPut("/following/{username}", Follow);
        group.MapDelete("/following/{username}", Unfollow);
        return app;
    }

    private static async Task<IResult> ListFavorites(ClaimsPrincipal user, AthenaDbContext db, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId()!.Value;
        var favorites = await db.Favorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync(cancellationToken);

        return Results.Ok(new FavoritesResponse(
            favorites.Where(f => f.Kind == FavoriteKind.Work).Select(f => f.TargetId).ToList(),
            favorites.Where(f => f.Kind == FavoriteKind.Collection).Select(f => f.TargetId).ToList()));
    }

    private static async Task<IResult> AddFavorite(
        FavoriteKind kind, Guid id, ClaimsPrincipal user, AthenaDbContext db, IPortfolio portfolio, TimeProvider time, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId()!.Value;
        var visible = kind == FavoriteKind.Work
            ? await portfolio.IsPublicWorkAsync(id, cancellationToken)
            : await portfolio.IsPublicCollectionAsync(id, cancellationToken);
        if (!visible)
        {
            return Results.NotFound(); // nicht oeffentlich (oder weg): es gibt nichts zu merken
        }

        if (await db.Favorites.AnyAsync(f => f.UserId == userId && f.Kind == kind && f.TargetId == id, cancellationToken))
        {
            return Results.NoContent(); // schon vorhanden: nichts zu tun
        }

        if (await db.Favorites.CountAsync(f => f.UserId == userId, cancellationToken) >= MaxFavorites)
        {
            return ProblemCodes.Problem("You have reached the limit of favorites.", StatusCodes.Status422UnprocessableEntity, ProblemCodes.LimitReached);
        }

        db.Favorites.Add(new Favorite { UserId = userId, Kind = kind, TargetId = id, CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> RemoveFavorite(FavoriteKind kind, Guid id, ClaimsPrincipal user, AthenaDbContext db, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId()!.Value;
        await db.Favorites.Where(f => f.UserId == userId && f.Kind == kind && f.TargetId == id).ExecuteDeleteAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ListFollowing(
        ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId()!.Value;
        var follows = await db.Follows.AsNoTracking().Where(f => f.UserId == userId).OrderByDescending(f => f.CreatedAt).ToListAsync(cancellationToken);
        var refs = await profiles.FindRefsByProfileIdsAsync(follows.Select(f => f.ProfileId).ToList(), cancellationToken);
        var active = await accounts.FilterActiveAsync(refs.Values.Select(r => r.UserId).ToList(), cancellationToken);

        return Results.Ok(follows
            .Where(f => refs.TryGetValue(f.ProfileId, out var r) && active.Contains(r.UserId))
            .Select(f => new FollowedArtist(refs[f.ProfileId].Username, refs[f.ProfileId].DisplayName))
            .ToList());
    }

    private static async Task<IResult> Follow(
        string username, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts, TimeProvider time, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId()!.Value;
        var target = await profiles.FindRefByUsernameAsync(username, cancellationToken);
        if (target is null || !await accounts.IsActiveAsync(target.UserId, cancellationToken))
        {
            return Results.NotFound();
        }

        if (target.UserId == userId)
        {
            return ProblemCodes.Problem("You cannot follow yourself.", StatusCodes.Status422UnprocessableEntity, ProblemCodes.CannotFollowSelf);
        }

        if (await db.Follows.AnyAsync(f => f.UserId == userId && f.ProfileId == target.ProfileId, cancellationToken))
        {
            return Results.NoContent();
        }

        if (await db.Follows.CountAsync(f => f.UserId == userId, cancellationToken) >= MaxFollows)
        {
            return ProblemCodes.Problem("You have reached the limit of followed artists.", StatusCodes.Status422UnprocessableEntity, ProblemCodes.LimitReached);
        }

        db.Follows.Add(new Follow { UserId = userId, ProfileId = target.ProfileId, CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> Unfollow(
        string username, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId()!.Value;
        var target = await profiles.FindRefByUsernameAsync(username, cancellationToken);
        if (target is not null)
        {
            await db.Follows.Where(f => f.UserId == userId && f.ProfileId == target.ProfileId).ExecuteDeleteAsync(cancellationToken);
        }

        return Results.NoContent();
    }
}
