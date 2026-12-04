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
        // Oeffentlich: das Frontend baut daraus Auswahl und Filter. Aendert sich selten, daher kurz cachebar.
        app.MapGet("/api/disciplines", async (IDisciplineCatalog catalog, HttpContext context, CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "public, max-age=300";
            return Results.Ok(await catalog.ListActiveAsync(cancellationToken));
        }).WithTags("Disciplines");

        return app;
    }
}
