using Athena.Api.Common.Authorization;

namespace Athena.Api.Features.Identity;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        // Basis for the admin area; shows the frontend and the tests that the role check works.
        app.MapGet("/api/admin/ping", () => Results.Ok(new { status = "ok" }))
            .WithTags("Admin")
            .RequireAuthorization(AuthPolicies.Admin);

        return app;
    }
}
