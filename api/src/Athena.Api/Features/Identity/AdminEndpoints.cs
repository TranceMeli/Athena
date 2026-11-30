using Athena.Api.Common.Authorization;

namespace Athena.Api.Features.Identity;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        // Grundlage fuer den Admin-Bereich; zeigt dem Frontend und den Tests, dass die Rollenpruefung greift.
        app.MapGet("/api/admin/ping", () => Results.Ok(new { status = "ok" }))
            .WithTags("Admin")
            .RequireAuthorization(AuthPolicies.Admin);

        return app;
    }
}
