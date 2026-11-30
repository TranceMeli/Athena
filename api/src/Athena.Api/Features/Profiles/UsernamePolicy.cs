using System.Text.RegularExpressions;

namespace Athena.Api.Features.Profiles;

/// <summary>Regeln fuer Benutzernamen und Kuenstlernamen.</summary>
public static partial class UsernamePolicy
{
    public const int MinLength = 3;
    public const int MaxLength = 30;
    public const int DisplayNameMaxLength = 60;

    /// <summary>Namen, die als Routen oder fuer die Plattform reserviert sind.</summary>
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "admin", "administrator", "api", "studio", "konto", "account", "login", "logout", "register",
        "registrierung", "anmelden", "abmelden", "discover", "entdecken", "explore", "search", "suche",
        "settings", "einstellungen", "help", "hilfe", "support", "about", "impressum", "datenschutz",
        "privacy", "terms", "nutzungsbedingungen", "athena", "root", "system", "www", "mail", "static",
        "assets", "media", "public", "collections", "sammlungen", "works", "werke", "me", "null",
        "undefined", "new", "edit", "bestaetigen", "passwort", "password",
    };

    public static string Normalize(string username) => username.Trim().ToLowerInvariant();

    public static bool IsReserved(string normalizedUsername) => Reserved.Contains(normalizedUsername);

    public static string[] ValidateUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return ["Bitte einen Benutzernamen angeben."];
        }

        var normalized = Normalize(username);

        if (normalized.Length is < MinLength or > MaxLength)
        {
            return [$"Der Benutzername muss {MinLength} bis {MaxLength} Zeichen lang sein."];
        }

        if (!AllowedPattern().IsMatch(normalized))
        {
            return ["Erlaubt sind Buchstaben, Ziffern, Unterstrich und Bindestrich."];
        }

        if (IsReserved(normalized))
        {
            return ["Dieser Benutzername ist reserviert."];
        }

        return [];
    }

    public static string[] ValidateDisplayName(string? displayName)
    {
        var trimmed = displayName?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return ["Bitte einen Künstlernamen angeben."];
        }

        if (trimmed.Length > DisplayNameMaxLength)
        {
            return [$"Der Künstlername darf höchstens {DisplayNameMaxLength} Zeichen lang sein."];
        }

        if (trimmed.Any(char.IsControl))
        {
            return ["Der Künstlername enthält ungültige Zeichen."];
        }

        return [];
    }

    // Nur ASCII: a-z, 0-9, "_" und "-"
    [GeneratedRegex("^[a-z0-9_-]+$")]
    private static partial Regex AllowedPattern();
}
