using System.Threading.RateLimiting;
using Athena.Api.Common.Contracts;
using Microsoft.AspNetCore.RateLimiting;

namespace Athena.Api.Common.RateLimiting;

public static class RateLimitingExtensions
{
    public const string AuthPolicy = "auth";
    public const string CommentPolicy = "comment";
    public const string InquiryPolicy = "inquiry";

    /// <summary>
    /// Begrenzt Anfragen an Auth-Endpunkte je Absender-IP. Hinter einem Proxy muss spaeter die
    /// Weiterleitung der Client-IP (Forwarded Headers) konfiguriert werden, sonst zaehlt die Proxy-IP.
    /// </summary>
    public static IServiceCollection AddAthenaRateLimiting(this IServiceCollection services, int authPerMinute, int commentsPerMinute = 10, int inquiriesPer10Minutes = 5)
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
            // Kommentare: je angemeldetem Nutzer (sonst je IP) hoechstens CommentsPerMinute (Standard 10) pro Minute.
            options.AddPolicy(CommentPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    "c:" + (context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = commentsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            // Anfragen an Kuenstler: je IP hoechstens InquiriesPer10Minutes (Standard 5) in 10 Minuten.
            options.AddPolicy(InquiryPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    "i:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = inquiriesPer10Minutes, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
        });

        return services;
    }
}
