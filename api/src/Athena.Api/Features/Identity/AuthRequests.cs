using System.Net.Mail;

namespace Athena.Api.Features.Identity;

public sealed record RegisterRequest(
    string? Email,
    string? Password,
    string? Username,
    string? DisplayName,
    bool AcceptTerms);

public sealed record ConfirmEmailRequest(Guid? UserId, string? Token);

public sealed record ResendConfirmationRequest(string? Email);

public sealed record LoginRequest(string? Email, string? Password, string? Code = null);

public sealed record ForgotPasswordRequest(string? Email);

public sealed record ResetPasswordRequest(Guid? UserId, string? Token, string? NewPassword);

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

public sealed record ChangeEmailRequest(string? NewEmail, string? CurrentPassword);

public sealed record ConfirmEmailChangeRequest(Guid? UserId, string? NewEmail, string? Token);

public sealed record MeProfile(string Username, string DisplayName);

/// <summary>Angemeldeter Benutzer, wie ihn das Frontend braucht (Antwort auf Login, Refresh und /api/me).</summary>
public sealed record MeResponse(Guid Id, string Email, string[] Roles, MeProfile? Profile);

public sealed record SessionResponse(Guid Id, DateTimeOffset StartedAt, DateTimeOffset LastSeenAt, string? UserAgent, bool IsCurrent);

public static class AuthValidation
{
    public const int PasswordMaxLength = 128;
    public const int EmailMaxLength = 254;

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > EmailMaxLength)
        {
            return false;
        }

        // Nur die nackte Adresse zulassen, keine Anzeigenamen wie "Name <a@b.de>".
        return MailAddress.TryCreate(email, out var parsed) && parsed.Address == email;
    }

    /// <summary>Laengenpruefung eines neuen Passworts (Staerke prueft Identity). Gibt Fehlertexte zurueck, leer = ok.</summary>
    public static string[] ValidateNewPassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return ["Enter a password."];
        }

        return password.Length > PasswordMaxLength
            ? [$"The password must be at most {PasswordMaxLength} characters long."]
            : [];
    }

    /// <summary>Prueft die Felder der Registrierung, die nicht das Profil betreffen.</summary>
    public static Dictionary<string, string[]> ValidateRegistration(RegisterRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (!IsValidEmail(request.Email?.Trim()))
        {
            errors["email"] = ["Enter a valid email address."];
        }

        var password = request.Password ?? "";
        if (password.Length > PasswordMaxLength)
        {
            errors["password"] = [$"The password must be at most {PasswordMaxLength} characters long."];
        }
        else if (password.Length == 0)
        {
            errors["password"] = ["Enter a password."];
        }

        if (!request.AcceptTerms)
        {
            errors["acceptTerms"] = ["Please accept the terms of use."];
        }

        return errors;
    }
}
