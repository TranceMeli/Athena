using System.Text.RegularExpressions;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;

namespace Athena.Api.Features.Media;

public static partial class MediaEndpoints
{
    // profiles/<profileId>/<assetId>/<variant>.webp oder audio.mp3|wav: nichts anderes wird ausgeliefert
    // (kein Path Traversal, keine fremden Dateien).
    [GeneratedRegex("^profiles/[0-9a-f-]{36}/[0-9a-f-]{36}/(?:[a-z]{1,8}\\.webp|audio\\.(?:mp3|wav))$")]
    private static partial Regex KeyPattern();

    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder app)
    {
        // Entwicklung (und kleine Installationen): Medien ueber die API ausliefern. Mit PublicBaseUrl (CDN/R2) entfaellt das.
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

            // Die Schluessel enthalten eine eindeutige Id: Inhalte aendern sich nie, daher dauerhaft cachebar.
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            var contentType = key.EndsWith(".mp3", StringComparison.Ordinal) ? "audio/mpeg"
                : key.EndsWith(".wav", StringComparison.Ordinal) ? "audio/wav"
                : "image/webp";

            // Audio braucht Range-Anfragen (Vor- und Zurueckspulen, Weiterladen); fuer Bilder schadet es nicht.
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
