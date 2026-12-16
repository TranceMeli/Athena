using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Common.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

public sealed record MfaCodeRequest(string? Code);

public sealed record MfaSetupRequest(string? Password);

public sealed record MfaDisableRequest(string? Password, string? Code);

public sealed record MfaStatusResponse(bool Enabled, int RecoveryCodesLeft, bool IsAdmin);

public sealed record MfaSetupResponse(string Key, string Uri);

public sealed record MfaEnabledResponse(IReadOnlyList<string> RecoveryCodes);

/// <summary>Requirement for admin endpoints: the account has switched on two-step verification (TOTP).</summary>
public sealed class AdminMfaRequirement : IAuthorizationRequirement
{
}

public sealed class AdminMfaHandler(UserManager<AppUser> users) : AuthorizationHandler<AdminMfaRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminMfaRequirement requirement)
    {
        if (context.User.GetUserId() is { } id && await users.FindByIdAsync(id.ToString()) is { TwoFactorEnabled: true })
        {
            context.Succeed(requirement);
        }
    }
}

/// <summary>Two-step verification with an authenticator app (TOTP). Required for admin accounts, optional for everyone else.</summary>
public static class MfaEndpoints
{
    private const int RecoveryCodeCount = 10;

    public static IEndpointRouteBuilder MapMfaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me/mfa")
            .WithTags("Auth")
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitingExtensions.AuthPolicy);

        group.MapGet("/status", Status);
        group.MapPost("/setup", Setup);
        group.MapPost("/enable", Enable);
        group.MapPost("/disable", Disable);
        return app;
    }

    /// <summary>Removes spaces and hyphens from an app code ("123 456").</summary>
    internal static string NormalizeCode(string? code) => (code ?? "").Replace(" ", "").Replace("-", "");

    /// <summary>Checks a code from the app or a recovery code (which is consumed in the process).</summary>
    internal static async Task<bool> VerifyAsync(UserManager<AppUser> users, TotpVerifier totp, AppUser user, string? code)
    {
        var normalized = NormalizeCode(code);
        if (normalized.Length == 0)
        {
            return false;
        }

        // Recovery codes contain a hyphen and are checked unchanged (only trimmed).
        return await totp.VerifyAsync(user, normalized)
            || (await users.RedeemTwoFactorRecoveryCodeAsync(user, (code ?? "").Trim())).Succeeded;
    }

    private static async Task<IResult> Status(ClaimsPrincipal principal, UserManager<AppUser> users)
    {
        var user = await users.FindByIdAsync(principal.GetUserId()!.Value.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        return Results.Ok(new MfaStatusResponse(
            user.TwoFactorEnabled,
            user.TwoFactorEnabled ? await users.CountRecoveryCodesAsync(user) : 0,
            principal.IsInRole(Roles.Admin)));
    }

    /// <summary>
    /// Generates the secret key. It is switched on only when the user returns a valid code. Like the other
    /// security settings, setting it up needs the current password: whoever sets up the second factor
    /// decides who can sign in, so an open session alone must not be enough.
    /// </summary>
    private static async Task<IResult> Setup(
        MfaSetupRequest request, ClaimsPrincipal principal, UserManager<AppUser> users, TotpVerifier totp)
    {
        var user = await users.FindByIdAsync(principal.GetUserId()!.Value.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (user.TwoFactorEnabled)
        {
            return ProblemCodes.Problem("Two-step verification is already on.", StatusCodes.Status409Conflict, ProblemCodes.Conflict);
        }

        if (string.IsNullOrEmpty(request.Password) || !await AccountEndpoints.VerifyCurrentPasswordAsync(users, user, request.Password))
        {
            return AccountEndpoints.WrongCurrentPassword();
        }

        await users.ResetAuthenticatorKeyAsync(user);
        await totp.ResetAsync(user);
        var key = (await users.GetAuthenticatorKeyAsync(user))!;
        var uri = $"otpauth://totp/ATHENA:{Uri.EscapeDataString(user.Email!)}?secret={key}&issuer=ATHENA&digits=6";
        return Results.Ok(new MfaSetupResponse(string.Join(' ', Enumerable.Range(0, (key.Length + 3) / 4).Select(i => key.Substring(i * 4, Math.Min(4, key.Length - i * 4)))), uri));
    }

    private static async Task<IResult> Enable(
        MfaCodeRequest request,
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        TotpVerifier totp,
        SessionService sessions,
        AuthCookies cookies,
        HttpContext http,
        IAuditLog audit,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(principal.GetUserId()!.Value.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        var code = NormalizeCode(request.Code);
        if (user.TwoFactorEnabled || code.Length == 0 || !await totp.VerifyAsync(user, code, cancellationToken))
        {
            return InvalidCode();
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        var codes = (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount))!.ToList();
        await audit.RecordAsync(user.Id, "mfa_enabled", null, cancellationToken);

        // Security setting changed: all devices are signed out, this one gets a fresh session.
        var issued = await sessions.RenewAllAsync(user, http.Request.Headers.UserAgent.ToString(), cancellationToken);
        SessionEndpoints.SetCookies(cookies, http.Response, issued);

        return Results.Ok(new MfaEnabledResponse(codes));
    }

    private static async Task<IResult> Disable(
        MfaDisableRequest request,
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        TotpVerifier totp,
        SessionService sessions,
        AuthCookies cookies,
        HttpContext http,
        IAuditLog audit,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(principal.GetUserId()!.Value.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (!user.TwoFactorEnabled)
        {
            return Results.NoContent();
        }

        if (string.IsNullOrEmpty(request.Password) || !await AccountEndpoints.VerifyCurrentPasswordAsync(users, user, request.Password))
        {
            return AccountEndpoints.WrongCurrentPassword();
        }

        if (!await VerifyAsync(users, totp, user, request.Code))
        {
            return InvalidCode();
        }

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await totp.ResetAsync(user, cancellationToken);
        await audit.RecordAsync(user.Id, "mfa_disabled", null, cancellationToken);

        var issued = await sessions.RenewAllAsync(user, http.Request.Headers.UserAgent.ToString(), cancellationToken);
        SessionEndpoints.SetCookies(cookies, http.Response, issued);

        return Results.NoContent();
    }

    internal static IResult InvalidCode() =>
        Results.ValidationProblem(
            new Dictionary<string, string[]> { ["code"] = ["The code is not correct. Please try again."] },
            extensions: new Dictionary<string, object?> { ["code"] = ProblemCodes.InvalidMfaCode });
}
