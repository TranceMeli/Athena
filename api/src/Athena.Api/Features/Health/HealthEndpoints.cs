using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Health;

public sealed record LiveResponse(string Status);

public sealed record ReadyResponse(string Status, string Database, string Version);

public static class HealthEndpoints
{
    private static readonly string Version =
        typeof(HealthEndpoints).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/health").WithTags("Health");

        // Process is running (without dependencies).
        group.MapGet("/live", () => Results.Ok(new LiveResponse("ok")));

        // Ready for requests: checks the database connection.
        group.MapGet("/ready", async (AthenaDbContext db, CancellationToken cancellationToken) =>
        {
            var databaseReachable = await db.Database.CanConnectAsync(cancellationToken);
            var body = new ReadyResponse(
                databaseReachable ? "ok" : "degraded",
                databaseReachable ? "ok" : "unreachable",
                Version);

            return databaseReachable
                ? Results.Ok(body)
                : Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
        });

        return app;
    }
}
