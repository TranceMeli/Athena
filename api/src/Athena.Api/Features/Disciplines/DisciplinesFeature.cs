using Athena.Api.Common.Contracts;

namespace Athena.Api.Features.Disciplines;

public static class DisciplinesFeature
{
    public static IServiceCollection AddDisciplinesFeature(this IServiceCollection services)
    {
        services.AddScoped<IDisciplineCatalog, DisciplineCatalog>();
        return services;
    }

    public static IEndpointRouteBuilder MapDisciplineEndpoints(this IEndpointRouteBuilder app)
    {
        // Public: the frontend builds the selection and filters from it. Changes rarely, hence briefly cacheable.
        app.MapGet("/api/disciplines", async (IDisciplineCatalog catalog, HttpContext context, CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "public, max-age=300";
            return Results.Ok(await catalog.ListActiveAsync(cancellationToken));
        }).WithTags("Disciplines");

        return app;
    }
}
