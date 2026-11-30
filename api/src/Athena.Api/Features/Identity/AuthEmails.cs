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

    public static EmailMessage ResetPassword(string to, string link) => new(
        to,
        "Passwort zurücksetzen",
        $"""
        Hallo,

        du hast ein neues Passwort für ATHENA angefordert. Über diesen Link kannst du es festlegen:

        {link}

        Der Link ist 24 Stunden gültig und kann nur einmal verwendet werden. Wenn du das nicht warst,
        kannst du diese Nachricht ignorieren, dein Passwort bleibt unverändert.
        """);

    public static EmailMessage PasswordChanged(string to) => new(
        to,
        "Dein Passwort wurde geändert",
        """
        Hallo,

        das Passwort deines ATHENA-Kontos wurde soeben geändert. Alle anderen Geräte wurden abgemeldet.

        Warst du das nicht, setze dein Passwort bitte sofort über „Passwort vergessen" zurück.
        """);

    public static EmailMessage ConfirmNewEmail(string to, string link) => new(
        to,
        "Bitte bestätige deine neue E-Mail-Adresse",
        $"""
        Hallo,

        für dein ATHENA-Konto wurde diese E-Mail-Adresse als neue Adresse angegeben. Bitte bestätige sie über diesen Link:

        {link}

        Der Link ist 24 Stunden gültig. Wenn du das nicht warst, kannst du diese Nachricht ignorieren.
        """);

    public static EmailMessage EmailChanged(string toOldAddress, string newAddress) => new(
        toOldAddress,
        "Deine E-Mail-Adresse wurde geändert",
        $"""
        Hallo,

        die E-Mail-Adresse deines ATHENA-Kontos wurde auf {newAddress} geändert.

        Warst du das nicht, setze dein Passwort bitte sofort zurück und wende dich an den Support.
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
