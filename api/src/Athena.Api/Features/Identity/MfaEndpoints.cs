using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Common.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

public sealed record MfaCodeRequest(string? Code);

public sealed record MfaDisableRequest(string? Password, string? Code);

public sealed record MfaStatusResponse(bool Enabled, int RecoveryCodesLeft, bool IsAdmin);

public sealed record MfaSetupResponse(string Key, string Uri);

public sealed record MfaEnabledResponse(IReadOnlyList<string> RecoveryCodes);

/// <summary>Anforderung fuer Admin-Endpunkte: Das Konto hat die Zwei-Faktor-Anmeldung (TOTP) eingeschaltet.</summary>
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

/// <summary>Zwei-Faktor-Anmeldung mit einer Authenticator-App (TOTP). Fuer Admin-Konten Pflicht, fuer alle anderen freiwillig.</summary>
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

    /// <summary>Entfernt Leerzeichen und Bindestriche aus einem App-Code ("123 456").</summary>
    internal static string NormalizeCode(string? code) => (code ?? "").Replace(" ", "").Replace("-", "");

    /// <summary>Prueft einen Code aus der App oder einen Wiederherstellungscode (der dabei verbraucht wird).</summary>
    internal static async Task<bool> VerifyAsync(UserManager<AppUser> users, AppUser user, string? code)
    {
        var normalized = NormalizeCode(code);
        if (normalized.Length == 0)
        {
            return false;
        }

        // Wiederherstellungscodes enthalten einen Bindestrich und werden unveraendert (nur getrimmt) geprueft.
        return await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, normalized)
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

    /// <summary>Erzeugt (oder liefert) den geheimen Schluessel. Eingeschaltet wird erst, wenn der Nutzer einen gueltigen Code zurueckgibt.</summary>
    private static async Task<IResult> Setup(ClaimsPrincipal principal, UserManager<AppUser> users)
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

        await users.ResetAuthenticatorKeyAsync(user);
        var key = (await users.GetAuthenticatorKeyAsync(user))!;
        var uri = $"otpauth://totp/ATHENA:{Uri.EscapeDataString(user.Email!)}?secret={key}&issuer=ATHENA&digits=6";
        return Results.Ok(new MfaSetupResponse(string.Join(' ', Enumerable.Range(0, (key.Length + 3) / 4).Select(i => key.Substring(i * 4, Math.Min(4, key.Length - i * 4)))), uri));
    }

    private static async Task<IResult> Enable(
        MfaCodeRequest request, ClaimsPrincipal principal, UserManager<AppUser> users, IAuditLog audit, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(principal.GetUserId()!.Value.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        var code = NormalizeCode(request.Code);
        if (user.TwoFactorEnabled || code.Length == 0
            || !await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code))
        {
            return InvalidCode();
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        var codes = (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount))!.ToList();
        await audit.RecordAsync(user.Id, "mfa_enabled", null, cancellationToken);
        return Results.Ok(new MfaEnabledResponse(codes));
    }

    private static async Task<IResult> Disable(
        MfaDisableRequest request, ClaimsPrincipal principal, UserManager<AppUser> users, IAuditLog audit, CancellationToken cancellationToken)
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

        if (!await VerifyAsync(users, user, request.Code))
        {
            return InvalidCode();
        }

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await audit.RecordAsync(user.Id, "mfa_disabled", null, cancellationToken);
        return Results.NoContent();
    }

    internal static IResult InvalidCode() =>
        Results.ValidationProblem(
            new Dictionary<string, string[]> { ["code"] = ["The code is not correct. Please try again."] },
            extensions: new Dictionary<string, object?> { ["code"] = ProblemCodes.InvalidMfaCode });
}
