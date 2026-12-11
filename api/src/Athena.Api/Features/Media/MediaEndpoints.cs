using System.Text.RegularExpressions;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;

namespace Athena.Api.Features.Media;

public static partial class MediaEndpoints
{
    // profiles/<profileId>/<assetId>/<variant>.webp or audio.mp3|wav: nothing else is served
    // (no path traversal, no foreign files).
    [GeneratedRegex("^profiles/[0-9a-f-]{36}/[0-9a-f-]{36}/(?:[a-z]{1,8}\\.webp|audio\\.(?:mp3|wav))$")]
    private static partial Regex KeyPattern();

    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder app)
    {
        // Development (and small installations): serve media through the API. With PublicBaseUrl (CDN/R2) this is dropped.
        app.MapGet("/api/media/{**key}", async (string key, HttpContext context, IMediaStorage storage, CancellationToken cancellationToken) =>
        {
            if (!KeyPattern().IsMatch(key))
            {
                return Results.NotFound();
            }

            var stream = await storage.OpenReadAsync(key, cancellationToken);
            if (stream is null)
            {
                return Results.NotFound();
            }

            // The keys contain a unique id: contents never change, hence permanently cacheable.
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            var contentType = key.EndsWith(".mp3", StringComparison.Ordinal) ? "audio/mpeg"
                : key.EndsWith(".wav", StringComparison.Ordinal) ? "audio/wav"
                : "image/webp";

            // Audio needs range requests (seeking forward and back, loading on); for images it does no harm.
            return Results.Stream(stream, contentType, enableRangeProcessing: true);
        }).WithTags("Media");

        app.MapGet("/api/me/media/usage", async (System.Security.Claims.ClaimsPrincipal user, IProfileLookup profiles, IMediaCleanup media, CancellationToken cancellationToken) =>
        {
            var userId = user.GetUserId()!.Value;
            var profile = await profiles.FindRefByUserIdAsync(userId, cancellationToken);
            return Results.Ok(profile is null ? new MediaUsage(0, 0) : await media.GetUsageAsync(profile.ProfileId, cancellationToken));
        }).WithTags("Media").RequireAuthorization();

        return app;
    }
}
