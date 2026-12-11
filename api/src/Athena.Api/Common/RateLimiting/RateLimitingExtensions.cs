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
    /// Limits requests to auth endpoints per sender IP. Behind a proxy the
    /// forwarding of the client IP (forwarded headers) must be configured later, otherwise the proxy IP counts.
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
            // Comments: per signed-in user (otherwise per IP) at most CommentsPerMinute (default 10) per minute.
            options.AddPolicy(CommentPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    "c:" + (context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = commentsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            // Inquiries to artists: per IP at most InquiriesPer10Minutes (default 5) in 10 minutes.
            options.AddPolicy(InquiryPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    "i:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = inquiriesPer10Minutes, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
        });

        return services;
    }
}
