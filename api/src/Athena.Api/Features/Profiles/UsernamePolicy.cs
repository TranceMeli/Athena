using System.Text.RegularExpressions;

namespace Athena.Api.Features.Profiles;

/// <summary>Rules for usernames and artist names.</summary>
public static partial class UsernamePolicy
{
    public const int MinLength = 3;
    public const int MaxLength = 30;
    public const int DisplayNameMaxLength = 60;

    /// <summary>Names reserved as routes or for the platform (including the former German route names).</summary>
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "admin", "administrator", "api", "studio", "konto", "account", "login", "logout", "register",
        "registrierung", "anmelden", "abmelden", "discover", "entdecken", "explore", "search", "suche",
        "settings", "einstellungen", "help", "hilfe", "support", "about", "impressum", "datenschutz",
        "privacy", "terms", "nutzungsbedingungen", "athena", "root", "system", "www", "mail", "static",
        "assets", "media", "public", "collections", "sammlungen", "works", "werke", "me", "null",
        "undefined", "new", "edit", "bestaetigen", "passwort", "password",
        "forgot-password", "reset-password", "confirm-email", "change-email", "imprint", "profile", "profiles",
        "artists", "users", "user", "de", "en",
    };

    public static string Normalize(string username) => username.Trim().ToLowerInvariant();

    public static bool IsReserved(string normalizedUsername) => Reserved.Contains(normalizedUsername);

    public static string[] ValidateUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return ["Enter a username."];
        }

        var normalized = Normalize(username);

        if (normalized.Length is < MinLength or > MaxLength)
        {
            return [$"The username must be {MinLength} to {MaxLength} characters long."];
        }

        if (!AllowedPattern().IsMatch(normalized))
        {
            return ["Use only letters (a-z), digits, underscores and hyphens."];
        }

        if (IsReserved(normalized))
        {
            return ["This username is reserved."];
        }

        return [];
    }

    public static string[] ValidateDisplayName(string? displayName)
    {
        var trimmed = displayName?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return ["Enter an artist name."];
        }

        if (trimmed.Length > DisplayNameMaxLength)
        {
            return [$"The artist name must be at most {DisplayNameMaxLength} characters long."];
        }

        if (trimmed.Any(char.IsControl))
        {
            return ["The artist name contains invalid characters."];
        }

        return [];
    }

    // ASCII only: a-z, 0-9, "_" and "-"
    [GeneratedRegex("^[a-z0-9_-]+$")]
    private static partial Regex AllowedPattern();
}
