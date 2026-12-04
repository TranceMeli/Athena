using System.Threading.RateLimiting;
using Athena.Api.Common.Contracts;
using Microsoft.AspNetCore.RateLimiting;

namespace Athena.Api.Common.RateLimiting;

public static class RateLimitingExtensions
{
    public const string AuthPolicy = "auth";

    /// <summary>
    /// Begrenzt Anfragen an Auth-Endpunkte je Absender-IP. Hinter einem Proxy muss spaeter die
    /// Weiterleitung der Client-IP (Forwarded Headers) konfiguriert werden, sonst zaehlt die Proxy-IP.
    /// </summary>
    public static IServiceCollection AddAthenaRateLimiting(this IServiceCollection services, int authPerMinute)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, _) =>
                await ProblemCodes.Problem(
                    "Too many requests. Please try again later.",
                    StatusCodes.Status429TooManyRequests,
                    ProblemCodes.RateLimited).ExecuteAsync(context.HttpContext);
            options.AddPolicy(AuthPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = authPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        return services;
    }
}
