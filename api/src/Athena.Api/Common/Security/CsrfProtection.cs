using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;

namespace Athena.Api.Common.Security;

public static class CsrfProtection
{
    public const string HeaderName = "X-XSRF-TOKEN";

    public static IServiceCollection AddAthenaCsrf(this IServiceCollection services)
    {
        services.AddAntiforgery();
        services.AddOptions<AntiforgeryOptions>().Configure<IOptions<AthenaOptions>>((options, athena) =>
        {
            var secure = athena.Value.Auth.CookieSecure;
            options.HeaderName = HeaderName;
            options.Cookie.Name = secure ? "__Host-athena_csrf" : "athena_csrf";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
            options.Cookie.SecurePolicy = secure ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        });

        return services;
    }

    /// <summary>Delivers the request token for the header X-XSRF-TOKEN (and sets the matching cookie).</summary>
    public static IEndpointRouteBuilder MapCsrfEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/csrf", (HttpContext context, IAntiforgery antiforgery) =>
            Results.Ok(new CsrfResponse(antiforgery.GetAndStoreTokens(context).RequestToken!)))
            .WithTags("Auth");

        return app;
    }

    public static IApplicationBuilder UseAthenaCsrf(this IApplicationBuilder app) =>
        app.UseMiddleware<CsrfProtectionMiddleware>();
}

public sealed record CsrfResponse(string Token);

/// <summary>
/// Protects all state-changing requests under /api (POST, PUT, PATCH, DELETE):
/// 1) An existing Origin header must be on the allowlist.
/// 2) A valid anti-forgery token in the header X-XSRF-TOKEN is mandatory (also for login).
/// The token is bound to the signed-in user and must be fetched again after login/logout.
/// </summary>
public sealed class CsrfProtectionMiddleware(
    RequestDelegate next,
    IAntiforgery antiforgery,
    IOptions<AthenaOptions> options,
    ILogger<CsrfProtectionMiddleware> logger)
{
    private static bool IsUnsafe(string method) =>
        HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsUnsafe(context.Request.Method) && context.Request.Path.StartsWithSegments("/api"))
        {
            var origin = context.Request.Headers.Origin.ToString();
            if (origin.Length > 0 && !IsAllowedOrigin(origin))
            {
                logger.LogWarning("Request with disallowed origin {Origin} rejected", origin);
                await Reject(context, StatusCodes.Status403Forbidden, "Invalid origin.", ProblemCodes.OriginForbidden);
                return;
            }

            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                await Reject(context, StatusCodes.Status400BadRequest, "Invalid or missing CSRF token.", ProblemCodes.CsrfInvalid);
                return;
            }
        }

        await next(context);
    }

    private bool IsAllowedOrigin(string origin)
    {
        var athena = options.Value;
        var normalized = origin.TrimEnd('/');
        return string.Equals(normalized, athena.PublicOrigin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
            || athena.AllowedOrigins.Any(o => string.Equals(o.TrimEnd('/'), normalized, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task Reject(HttpContext context, int statusCode, string title, string code)
    {
        context.Response.StatusCode = statusCode;
        await ProblemCodes.Problem(title, statusCode, code).ExecuteAsync(context);
    }
}
