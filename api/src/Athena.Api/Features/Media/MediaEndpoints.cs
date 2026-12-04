using System.Text.RegularExpressions;

namespace Athena.Api.Features.Media;

public static partial class MediaEndpoints
{
    // profiles/<profileId>/<assetId>/<variant>.webp: nichts anderes wird ausgeliefert (kein Path Traversal, keine fremden Dateien).
    [GeneratedRegex("^profiles/[0-9a-f-]{36}/[0-9a-f-]{36}/[a-z]{1,8}\\.webp$")]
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
            return Results.Stream(stream, "image/webp");
        }).WithTags("Media");

        return app;
    }
}
