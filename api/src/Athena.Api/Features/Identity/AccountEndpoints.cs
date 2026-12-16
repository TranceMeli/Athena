using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Athena.Api.Common.Email;
using Athena.Api.Common.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Identity;

/// <summary>Forgot/change password and change email address. Sensitive changes require the current password.</summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth")
            .WithTags("Auth")
            .RequireRateLimiting(RateLimitingExtensions.AuthPolicy);

        group.MapPost("/forgot-password", ForgotPassword);
        group.MapPost("/reset-password", ResetPassword);
        group.MapPost("/change-password", ChangePassword).RequireAuthorization();
        group.MapPost("/change-email", ChangeEmail).RequireAuthorization();
        group.MapPost("/confirm-email-change", ConfirmEmailChange);

        return app;
    }

    /// <summary>Always answers 202, whether or not an account exists.</summary>
    private static async Task<IResult> ForgotPassword(
        ForgotPasswordRequest request,
        UserManager<AppUser> users,
        IEmailSender mail,
        IOptions<AthenaOptions> options,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim();
        if (!AuthValidation.IsValidEmail(email))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["email"] = ["Enter a valid email address."],
            });
        }

        var user = await users.FindByEmailAsync(email!);
        if (user is { EmailConfirmed: true })
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var link = AuthLinks.Create(
                options.Value.PublicOrigin, "reset-password",
                ("userId", user.Id.ToString()), ("token", AuthLinks.EncodeToken(token)));

            await AuthEndpoints.TrySendAsync(
                mail, AuthEmails.ResetPassword(user.Email!, link), loggerFactory.CreateLogger("Athena.Auth"), cancellationToken);
        }

        return Results.Accepted();
    }

    private static async Task<IResult> ResetPassword(
        ResetPasswordRequest request,
        UserManager<AppUser> users,
        SessionService sessions,
        IEmailSender mail,
        IAuditLog audit,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var passwordErrors = AuthValidation.ValidateNewPassword(request.NewPassword);
        if (passwordErrors.Length > 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["newPassword"] = passwordErrors });
        }

        if (request.UserId is null || !AuthLinks.TryDecodeToken(request.Token, out var token))
        {
            return AuthEndpoints.InvalidLink();
        }

        var user = await users.FindByIdAsync(request.UserId.Value.ToString());
        if (user is null)
        {
            return AuthEndpoints.InvalidLink();
        }

        var result = await users.ResetPasswordAsync(user, token, request.NewPassword!);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == "InvalidToken")
                ? AuthEndpoints.InvalidLink()
                : Results.ValidationProblem(IdentityErrorMapper.ToErrors(result.Errors, "newPassword"));
        }

        // A reset password ends all sessions and lifts a lockout.
        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        await sessions.RevokeAllAsync(user.Id, exceptSessionId: null, cancellationToken);

        await audit.RecordAsync(user.Id, "password_reset", null, cancellationToken);
        await AuthEndpoints.TrySendAsync(
            mail, AuthEmails.PasswordChanged(user.Email!), loggerFactory.CreateLogger("Athena.Auth"), cancellationToken);

        return Results.NoContent();
    }

    private static async Task<IResult> ChangePassword(
        ChangePasswordRequest request,
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        SessionService sessions,
        AuthCookies cookies,
        HttpContext http,
        IEmailSender mail,
        IAuditLog audit,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var passwordErrors = AuthValidation.ValidateNewPassword(request.NewPassword);
        if (passwordErrors.Length > 0 || string.IsNullOrEmpty(request.CurrentPassword))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [passwordErrors.Length > 0 ? "newPassword" : "currentPassword"] =
                    passwordErrors.Length > 0 ? passwordErrors : ["Enter your current password."],
            });
        }

        var user = await users.FindByIdAsync(principal.GetUserId()!.Value.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (!await VerifyCurrentPasswordAsync(users, user, request.CurrentPassword))
        {
            return WrongCurrentPassword();
        }

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword!);
        if (!result.Succeeded)
        {
            return Results.ValidationProblem(IdentityErrorMapper.ToErrors(result.Errors, "newPassword"));
        }

        // Sign out all devices; this device gets a new session (so a token copied earlier no longer works).
        var issued = await sessions.RenewAllAsync(user, http.Request.Headers.UserAgent.ToString(), cancellationToken);
        SessionEndpoints.SetCookies(cookies, http.Response, issued);

        await audit.RecordAsync(user.Id, "password_changed", null, cancellationToken);
        await AuthEndpoints.TrySendAsync(
            mail, AuthEmails.PasswordChanged(user.Email!), loggerFactory.CreateLogger("Athena.Auth"), cancellationToken);

        return Results.NoContent();
    }

    /// <summary>
    /// Starts the change of the email address. The link goes to the NEW address; only the confirmation
    /// changes the account. Always answers 202, even if the address is already taken.
    /// </summary>
    private static async Task<IResult> ChangeEmail(
        ChangeEmailRequest request,
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        IEmailSender mail,
        IOptions<AthenaOptions> options,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var newEmail = request.NewEmail?.Trim();
        if (!AuthValidation.IsValidEmail(newEmail))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["newEmail"] = ["Enter a valid email address."],
            });
        }

        if (string.IsNullOrEmpty(request.CurrentPassword))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["currentPassword"] = ["Enter your current password."],
            });
        }

        var user = await users.FindByIdAsync(principal.GetUserId()!.Value.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (!await VerifyCurrentPasswordAsync(users, user, request.CurrentPassword))
        {
            return WrongCurrentPassword();
        }

        if (string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["newEmail"] = ["This is already your current email address."],
            });
        }

        var logger = loggerFactory.CreateLogger("Athena.Auth");
        if (await users.FindByEmailAsync(newEmail!) is not null)
        {
            await AuthEndpoints.TrySendAsync(mail, AuthEmails.AlreadyRegistered(newEmail!), logger, cancellationToken);
            return Results.Accepted();
        }

        var token = await users.GenerateChangeEmailTokenAsync(user, newEmail!);
        var link = AuthLinks.Create(
            options.Value.PublicOrigin, "change-email",
            ("userId", user.Id.ToString()), ("newEmail", newEmail!), ("token", AuthLinks.EncodeToken(token)));

        await AuthEndpoints.TrySendAsync(mail, AuthEmails.ConfirmNewEmail(newEmail!, link), logger, cancellationToken);
        return Results.Accepted();
    }

    private static async Task<IResult> ConfirmEmailChange(
        ConfirmEmailChangeRequest request,
        UserManager<AppUser> users,
        SessionService sessions,
        IEmailSender mail,
        IAuditLog audit,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var newEmail = request.NewEmail?.Trim();
        if (request.UserId is null || !AuthValidation.IsValidEmail(newEmail) || !AuthLinks.TryDecodeToken(request.Token, out var token))
        {
            return AuthEndpoints.InvalidLink();
        }

        var user = await users.FindByIdAsync(request.UserId.Value.ToString());
        if (user is null)
        {
            return AuthEndpoints.InvalidLink();
        }

        var oldEmail = user.Email!;
        var result = await users.ChangeEmailAsync(user, newEmail!, token);
        if (!result.Succeeded)
        {
            return AuthEndpoints.InvalidLink();
        }

        // Login name and email address stay identical.
        await users.SetUserNameAsync(user, newEmail);

        // The email address is the key to the account (password reset): all devices must sign in again.
        await sessions.RevokeAllAsync(user.Id, exceptSessionId: null, cancellationToken);

        await audit.RecordAsync(user.Id, "email_changed", null, cancellationToken);
        await AuthEndpoints.TrySendAsync(
            mail, AuthEmails.EmailChanged(oldEmail, newEmail!), loggerFactory.CreateLogger("Athena.Auth"), cancellationToken);

        return Results.NoContent();
    }

    /// <summary>Checks the current password. Wrong input counts as a failed attempt (lockout after too many).</summary>
    internal static async Task<bool> VerifyCurrentPasswordAsync(UserManager<AppUser> users, AppUser user, string password)
    {
        if (await users.IsLockedOutAsync(user))
        {
            return false;
        }

        if (await users.CheckPasswordAsync(user, password))
        {
            await users.ResetAccessFailedCountAsync(user);
            return true;
        }

        await users.AccessFailedAsync(user);
        return false;
    }

    internal static IResult WrongCurrentPassword() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["currentPassword"] = ["Your current password is incorrect."],
        });
}
