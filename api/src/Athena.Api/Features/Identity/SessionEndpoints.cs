using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Common.RateLimiting;
using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

public static class SessionEndpoints
{
    // Fixed hash, so that a login with an unknown address takes as long as with a known one.
    private static readonly string DummyHash =
        new PasswordHasher<AppUser>().HashPassword(new AppUser(), "timing-equalizer-password");

    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth")
            .WithTags("Auth")
            .RequireRateLimiting(RateLimitingExtensions.AuthPolicy);

        group.MapPost("/login", Login);
        group.MapPost("/refresh", Refresh);
        group.MapPost("/logout", Logout);
        group.MapPost("/logout-all", LogoutAll).RequireAuthorization();
        group.MapGet("/sessions", ListSessions).RequireAuthorization();
        group.MapDelete("/sessions/{id:guid}", RevokeSession).RequireAuthorization();

        app.MapGet("/api/me", GetMe).WithTags("Auth").RequireAuthorization();

        return app;
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        UserManager<AppUser> users,
        TotpVerifier totp,
        SessionService sessions,
        AuthCookies cookies,
        IProfileLookup profiles,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim();
        var password = request.Password;
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password) || password.Length > AuthValidation.PasswordMaxLength)
        {
            return InvalidCredentials();
        }

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(new AppUser(), DummyHash, password);
            return InvalidCredentials();
        }

        // Locked accounts answer like wrong credentials (no hint of the lockout).
        if (await users.IsLockedOutAsync(user))
        {
            return InvalidCredentials();
        }

        if (!await users.CheckPasswordAsync(user, password))
        {
            await users.AccessFailedAsync(user);
            return InvalidCredentials();
        }

        // Two-step: the password is right. Without a code the API says so, so that the form shows the field; a wrong code counts as a failed attempt.
        if (user.TwoFactorEnabled && user.EmailConfirmed)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
            {
                return ProblemCodes.Problem("Enter the code from your authenticator app.", StatusCodes.Status401Unauthorized, ProblemCodes.MfaRequired);
            }

            if (!await MfaEndpoints.VerifyAsync(users, totp, user, request.Code))
            {
                await users.AccessFailedAsync(user);
                return ProblemCodes.Problem("The code is not correct.", StatusCodes.Status401Unauthorized, ProblemCodes.InvalidMfaCode);
            }
        }

        await users.ResetAccessFailedCountAsync(user);

        if (!user.EmailConfirmed)
        {
            return ProblemCodes.Problem(
                "Please confirm your email address first.",
                StatusCodes.Status403Forbidden,
                ProblemCodes.EmailNotConfirmed);
        }

        var issued = await sessions.StartAsync(user, http.Request.Headers.UserAgent.ToString(), cancellationToken);
        SetCookies(cookies, http.Response, issued);

        return Results.Ok(await BuildMeAsync(user, users, profiles, cancellationToken));
    }

    private static async Task<IResult> Refresh(
        HttpContext http,
        SessionService sessions,
        AuthCookies cookies,
        UserManager<AppUser> users,
        IProfileLookup profiles,
        CancellationToken cancellationToken)
    {
        var raw = cookies.ReadRefresh(http.Request);
        if (raw is null)
        {
            return NoSession();
        }

        var result = await sessions.RotateAsync(raw, http.Request.Headers.UserAgent.ToString(), cancellationToken);
        if (result.Status != RotationStatus.Rotated)
        {
            cookies.Clear(http.Response);
            return NoSession();
        }

        SetCookies(cookies, http.Response, result.Session!);
        return Results.Ok(await BuildMeAsync(result.User!, users, profiles, cancellationToken));
    }

    private static async Task<IResult> Logout(
        HttpContext http,
        ClaimsPrincipal principal,
        SessionService sessions,
        AuthCookies cookies,
        CancellationToken cancellationToken)
    {
        if (cookies.ReadRefresh(http.Request) is { } raw)
        {
            await sessions.RevokeByTokenAsync(raw, cancellationToken);
        }

        if (principal.GetUserId() is { } userId && principal.GetSessionId() is { } sessionId)
        {
            await sessions.RevokeSessionAsync(userId, sessionId, cancellationToken);
        }

        cookies.Clear(http.Response);
        return Results.NoContent();
    }

    private static async Task<IResult> LogoutAll(
        HttpContext http,
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        SessionService sessions,
        AuthCookies cookies,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId()!.Value;
        await sessions.RevokeAllAsync(userId, exceptSessionId: null, cancellationToken);

        if (await users.FindByIdAsync(userId.ToString()) is { } user)
        {
            await users.UpdateSecurityStampAsync(user);
        }

        cookies.Clear(http.Response);
        return Results.NoContent();
    }

    private static async Task<IResult> ListSessions(
        ClaimsPrincipal principal, SessionService sessions, CancellationToken cancellationToken)
    {
        var list = await sessions.ListAsync(principal.GetUserId()!.Value, principal.GetSessionId(), cancellationToken);
        return Results.Ok(list.Select(s => new SessionResponse(s.Id, s.StartedAt, s.LastSeenAt, s.UserAgent, s.IsCurrent)));
    }

    private static async Task<IResult> RevokeSession(
        Guid id,
        HttpContext http,
        ClaimsPrincipal principal,
        SessionService sessions,
        AuthCookies cookies,
        CancellationToken cancellationToken)
    {
        var revoked = await sessions.RevokeSessionAsync(principal.GetUserId()!.Value, id, cancellationToken);
        if (revoked == 0)
        {
            return Results.NotFound();
        }

        if (id == principal.GetSessionId())
        {
            cookies.Clear(http.Response);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> GetMe(
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        IProfileLookup profiles,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(principal.GetUserId()!.Value.ToString());
        return user is null
            ? Results.Unauthorized()
            : Results.Ok(await BuildMeAsync(user, users, profiles, cancellationToken));
    }

    internal static async Task<MeResponse> BuildMeAsync(
        AppUser user, UserManager<AppUser> users, IProfileLookup profiles, CancellationToken cancellationToken)
    {
        var roles = await users.GetRolesAsync(user);
        var profile = await profiles.FindByUserIdAsync(user.Id, cancellationToken);

        return new MeResponse(
            user.Id,
            user.Email!,
            roles.ToArray(),
            profile is null ? null : new MeProfile(profile.Username, profile.DisplayName));
    }

    internal static void SetCookies(AuthCookies cookies, HttpResponse response, IssuedSession session)
    {
        cookies.SetAccess(response, session.AccessToken, session.AccessExpiresAt);
        cookies.SetRefresh(response, session.RefreshToken, session.RefreshExpiresAt);
    }

    private static IResult InvalidCredentials() =>
        ProblemCodes.Problem(
            "Sign-in failed. Check your email and password.",
            StatusCodes.Status401Unauthorized,
            ProblemCodes.InvalidCredentials);

    private static IResult NoSession() =>
        ProblemCodes.Problem("No valid session.", StatusCodes.Status401Unauthorized, ProblemCodes.NoSession);
}
