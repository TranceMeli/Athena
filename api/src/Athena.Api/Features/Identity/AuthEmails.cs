using Athena.Api.Common.Email;

namespace Athena.Api.Features.Identity;

/// <summary>Texte der Systemmails. Bleiben bewusst einfach (reiner Text).</summary>
public static class AuthEmails
{
    public static EmailMessage ConfirmEmail(string to, string? displayName, string link) => new(
        to,
        "Bitte bestätige deine E-Mail-Adresse",
        $"""
        {(string.IsNullOrWhiteSpace(displayName) ? "Hallo," : $"Hallo {displayName},")}

        willkommen bei ATHENA. Bitte bestätige deine E-Mail-Adresse über diesen Link:

        {link}

        Der Link ist 24 Stunden gültig. Wenn du dich nicht registriert hast, kannst du diese Nachricht ignorieren.
        """);

    public static EmailMessage AlreadyRegistered(string to) => new(
        to,
        "Registrierung bei ATHENA",
        """
        Hallo,

        für diese E-Mail-Adresse gibt es bereits ein Konto bei ATHENA. Du kannst dich direkt anmelden
        oder dein Passwort zurücksetzen, falls du es vergessen hast.

        Wenn du dich nicht registrieren wolltest, kannst du diese Nachricht ignorieren.
        """);
}
