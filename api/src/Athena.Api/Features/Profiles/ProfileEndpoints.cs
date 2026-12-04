using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Profiles;

public sealed record ProfileResponse(
    string Username,
    string DisplayName,
    string? Bio,
    ImageInfo? Avatar,
    ImageInfo? Banner,
    IReadOnlyList<DisciplineInfo> Disciplines,
    IReadOnlyList<ProfileLinkDto> Links,
    bool CommentsEnabled);

public static class ProfileEndpoints
{
    // Grobe Obergrenze auf HTTP-Ebene; die genauen Grenzen je Bildart prueft ProfileImages (StorageOptions).
    private const long UploadRequestLimit = 50 * 1024 * 1024;

    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/profiles/{username}", GetPublic).WithTags("Profiles");

        var own = app.MapGroup("/api/me/profile").WithTags("Profiles").RequireAuthorization();
        own.MapGet("", GetOwn);
        own.MapPut("", Update);

        // Upload: Anti-Forgery der Minimal-API aus, weil die eigene CSRF-Middleware (Header-Token) bereits schuetzt.
        own.MapPost("/avatar", (IFormFile file, ClaimsPrincipal user, AthenaDbContext db, IProfileImages images, CancellationToken ct) =>
                UploadImage(ProfileImageKind.Avatar, file, user, db, images, ct))
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitMetadata(UploadRequestLimit));
        own.MapPost("/banner", (IFormFile file, ClaimsPrincipal user, AthenaDbContext db, IProfileImages images, CancellationToken ct) =>
                UploadImage(ProfileImageKind.Banner, file, user, db, images, ct))
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitMetadata(UploadRequestLimit));

        own.MapDelete("/avatar", (ClaimsPrincipal user, AthenaDbContext db, IProfileImages images, CancellationToken ct) =>
            RemoveImage(ProfileImageKind.Avatar, user, db, images, ct));
        own.MapDelete("/banner", (ClaimsPrincipal user, AthenaDbContext db, IProfileImages images, CancellationToken ct) =>
            RemoveImage(ProfileImageKind.Banner, user, db, images, ct));

        return app;
    }

    private sealed class RequestSizeLimitMetadata(long maxRequestBodySize) : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize { get; } = maxRequestBodySize;
    }

    /// <summary>Oeffentliche Profilseite. Profile unbestaetigter Konten sind nicht sichtbar (404).</summary>
    private static async Task<IResult> GetPublic(
        string username,
        AthenaDbContext db,
        IAccountStatus accounts,
        IDisciplineCatalog disciplines,
        IProfileImages images,
        CancellationToken cancellationToken)
    {
        var profile = await db.ArtistProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Username == UsernamePolicy.Normalize(username), cancellationToken);

        if (profile is null || !await accounts.IsActiveAsync(profile.UserId, cancellationToken))
        {
            return Results.NotFound();
        }

        return Results.Ok(await BuildResponseAsync(profile, db, disciplines, images, cancellationToken));
    }

    private static async Task<IResult> GetOwn(
        ClaimsPrincipal user,
        AthenaDbContext db,
        IDisciplineCatalog disciplines,
        IProfileImages images,
        CancellationToken cancellationToken)
    {
        var profile = await FindOwnProfileAsync(user, db, tracking: false, cancellationToken);
        return profile is null
            ? NoProfile()
            : Results.Ok(await BuildResponseAsync(profile, db, disciplines, images, cancellationToken));
    }

    private static async Task<IResult> Update(
        UpdateProfileRequest request,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IDisciplineCatalog disciplines,
        IProfileImages images,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var (value, errors) = ProfileValidation.Validate(request);
        if (value is null)
        {
            return Results.ValidationProblem(errors);
        }

        var profile = await FindOwnProfileAsync(user, db, tracking: true, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        // Disziplinen, Links und Profilfelder gehoeren zusammen: alles oder nichts.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var setResult = await disciplines.SetForProfileAsync(profile.Id, value.Disciplines, cancellationToken);
        if (!setResult.Success)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["disciplines"] = [$"Unknown discipline: {string.Join(", ", setResult.UnknownSlugs)}."],
            });
        }

        var existingLinks = await db.ExternalLinks.Where(l => l.ProfileId == profile.Id).ToListAsync(cancellationToken);
        db.ExternalLinks.RemoveRange(existingLinks);
        for (var i = 0; i < value.Links.Count; i++)
        {
            db.ExternalLinks.Add(new ExternalLink
            {
                Id = Guid.CreateVersion7(),
                ProfileId = profile.Id,
                Label = value.Links[i].Label!,
                Url = value.Links[i].Url!,
                SortOrder = i,
            });
        }

        profile.DisplayName = value.DisplayName;
        profile.Bio = value.Bio;
        profile.CommentsEnabled = value.CommentsEnabled ?? profile.CommentsEnabled;
        profile.UpdatedAt = time.GetUtcNow();

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Results.Ok(await BuildResponseAsync(profile, db, disciplines, images, cancellationToken));
    }

    private static async Task<IResult> UploadImage(
        ProfileImageKind kind,
        IFormFile? file,
        ClaimsPrincipal user,
        AthenaDbContext db,
        IProfileImages images,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return ImageProblem(ImageError.Corrupt, "Choose an image file.");
        }

        var profile = await FindOwnProfileAsync(user, db, tracking: true, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        await using var stream = file.OpenReadStream();
        var saved = await images.SaveAsync(profile.Id, kind, stream, cancellationToken);
        if (!saved.Succeeded)
        {
            return ImageProblem(saved.Error);
        }

        var previous = kind == ProfileImageKind.Avatar ? profile.AvatarAssetId : profile.BannerAssetId;
        if (kind == ProfileImageKind.Avatar)
        {
            profile.AvatarAssetId = saved.Image!.Id;
        }
        else
        {
            profile.BannerAssetId = saved.Image!.Id;
        }

        await db.SaveChangesAsync(cancellationToken);

        if (previous is { } oldId)
        {
            await images.DeleteAsync(oldId, cancellationToken);
        }

        return Results.Ok(saved.Image);
    }

    private static async Task<IResult> RemoveImage(
        ProfileImageKind kind, ClaimsPrincipal user, AthenaDbContext db, IProfileImages images, CancellationToken cancellationToken)
    {
        var profile = await FindOwnProfileAsync(user, db, tracking: true, cancellationToken);
        if (profile is null)
        {
            return NoProfile();
        }

        var previous = kind == ProfileImageKind.Avatar ? profile.AvatarAssetId : profile.BannerAssetId;
        if (kind == ProfileImageKind.Avatar)
        {
            profile.AvatarAssetId = null;
        }
        else
        {
            profile.BannerAssetId = null;
        }

        await db.SaveChangesAsync(cancellationToken);

        if (previous is { } oldId)
        {
            await images.DeleteAsync(oldId, cancellationToken);
        }

        return Results.NoContent();
    }

    private static async Task<ArtistProfile?> FindOwnProfileAsync(
        ClaimsPrincipal user, AthenaDbContext db, bool tracking, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        if (userId is null)
        {
            return null;
        }

        var query = tracking ? db.ArtistProfiles : db.ArtistProfiles.AsNoTracking();
        return await query.FirstOrDefaultAsync(p => p.UserId == userId.Value, cancellationToken);
    }

    private static async Task<ProfileResponse> BuildResponseAsync(
        ArtistProfile profile,
        AthenaDbContext db,
        IDisciplineCatalog disciplines,
        IProfileImages images,
        CancellationToken cancellationToken)
    {
        var assetIds = new[] { profile.AvatarAssetId, profile.BannerAssetId }.OfType<Guid>().ToList();
        var imageMap = await images.GetAsync(assetIds, cancellationToken);
        var profileDisciplines = await disciplines.GetForProfileAsync(profile.Id, cancellationToken);
        var links = await db.ExternalLinks
            .AsNoTracking()
            .Where(l => l.ProfileId == profile.Id)
            .OrderBy(l => l.SortOrder)
            .Select(l => new ProfileLinkDto(l.Label, l.Url))
            .ToListAsync(cancellationToken);

        return new ProfileResponse(
            profile.Username,
            profile.DisplayName,
            profile.Bio,
            profile.AvatarAssetId is { } a && imageMap.TryGetValue(a, out var avatar) ? avatar : null,
            profile.BannerAssetId is { } b && imageMap.TryGetValue(b, out var banner) ? banner : null,
            profileDisciplines,
            links,
            profile.CommentsEnabled);
    }

    private static IResult NoProfile() =>
        ProblemCodes.Problem("No profile found for this account.", StatusCodes.Status404NotFound, ProblemCodes.NoProfile);

    private static IResult ImageProblem(ImageError error, string? message = null)
    {
        var (code, text) = error switch
        {
            ImageError.Unsupported => (ProblemCodes.ImageUnsupported, "Only JPEG, PNG and WebP images are supported."),
            ImageError.TooLarge => (ProblemCodes.ImageTooLarge, "The image file is too large."),
            ImageError.TooSmall => (ProblemCodes.ImageTooSmall, "The image is too small."),
            ImageError.DimensionsTooLarge => (ProblemCodes.ImageDimensionsTooLarge, "The image has too many pixels."),
            _ => (ProblemCodes.ImageCorrupt, "The image could not be read."),
        };

        return Results.ValidationProblem(
            new Dictionary<string, string[]> { ["file"] = [message ?? text] },
            extensions: new Dictionary<string, object?> { ["code"] = code });
    }
}
