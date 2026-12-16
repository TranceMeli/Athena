using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

/// <summary>
/// Rejects passwords that meet the length rule but are among the first an attacker tries
/// (OWASP: check passwords against lists of common ones). The check is local, so no password
/// or part of one leaves the server. It rejects:
/// common words and keyboard patterns (also with digits at the end), repeated short units
/// ("passwordpassword", "abcabcabcabc"), runs such as "123456789012" or "abcdefghijkl",
/// purely numeric passwords and passwords that contain the local part of the own email address.
/// </summary>
public sealed class WeakPasswordValidator : IPasswordValidator<AppUser>
{
    public const string ErrorCode = "PasswordTooCommon";

    private const int MaxRepeatedUnitLength = 6;
    private const int MinEmailPartLength = 4;
    private const int NumericOnlyMinSafeLength = 16;

    // Compared after removing everything except letters and digits and cutting trailing digits,
    // so "Password!2024" and "password1" both match "password".
    private static readonly HashSet<string> Common = new(StringComparer.Ordinal)
    {
        // English
        "password", "passw0rd", "p4ssword", "passphrase", "letmein", "welcome", "admin", "administrator",
        "qwerty", "qwertyuiop", "qwertyuiopasdfghjkl", "qwertyuiopasdf", "qwertyuiopas", "asdfghjkl", "asdfghjklzxcvbnm",
        "zxcvbnm", "zxcvbnmasdfgh", "iloveyou", "monkey", "dragon", "football", "baseball", "basketball", "master",
        "sunshine", "princess", "shadow", "superman", "batman", "trustno", "whatever", "freedom", "michael", "charlie",
        "jordan", "hello", "helloworld", "hunter", "starwars", "login", "secret", "changeme", "default", "test",
        "testing", "guest", "root", "access", "mustang", "ninja", "flower", "loveme", "lovely", "cheese", "summer",
        "spring", "autumn", "computer", "internet", "service", "system", "maintenance", "pass",
        "mypassword", "yourpassword", "newpassword", "temppassword", "correcthorsebatterystaple",
        "1qaz2wsx", "1qaz2wsx3edc", "qazwsx", "qazwsxedc", "qazwsxedcrfv", "1q2w3e4r", "1q2w3e4r5t", "1q2w3e4r5t6y", "zaq12wsx",
        // German
        "passwort", "kennwort", "hallo", "hallowelt", "willkommen", "geheim", "schatz", "sommer", "winter",
        "fussball", "ichliebedich", "deutschland", "berlin", "karlsruhe", "sonnenschein", "schmetterling",
        // This platform
        "athena", "artheart", "athenaathena",
    };

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
    {
        return Task.FromResult(IsTooWeak(password, user.Email) ? IdentityResult.Failed(Describe()) : IdentityResult.Success);
    }

    public static bool IsTooWeak(string? password, string? email)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        var normalized = Normalize(password);
        if (normalized.Length == 0)
        {
            return false;
        }

        var allDigits = normalized.All(char.IsAsciiDigit);
        if (allDigits && normalized.Length < NumericOnlyMinSafeLength)
        {
            return true;
        }

        return IsCommon(normalized)
            || IsRepeatedUnit(normalized)
            || IsRun(normalized)
            || ContainsEmailPart(normalized, email);
    }

    private static IdentityError Describe() => new()
    {
        Code = ErrorCode,
        Description = "This password is too easy to guess. Choose a longer or less common one.",
    };

    private static string Normalize(string password)
    {
        var chars = password.Where(char.IsAsciiLetterOrDigit).Select(char.ToLowerInvariant);
        return new string(chars.ToArray());
    }

    private static bool IsCommon(string normalized) =>
        Common.Contains(normalized) || Common.Contains(normalized.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'));

    /// <summary>The password consists of a short unit that is repeated ("abcabcabcabc", "passwordpassword").</summary>
    private static bool IsRepeatedUnit(string normalized)
    {
        for (var length = 1; length <= normalized.Length / 2; length++)
        {
            if (normalized.Length % length != 0)
            {
                continue;
            }

            var unit = normalized[..length];
            if (!string.Concat(Enumerable.Repeat(unit, normalized.Length / length)).Equals(normalized, StringComparison.Ordinal))
            {
                continue;
            }

            return length <= MaxRepeatedUnitLength || IsCommon(unit);
        }

        return false;
    }

    /// <summary>Mostly consecutive characters, up or down ("123456789012", "abcdefghijkl", "zyxwvutsrqpo").</summary>
    private static bool IsRun(string normalized)
    {
        if (normalized.Length < 8)
        {
            return false;
        }

        var steps = 0;
        for (var i = 1; i < normalized.Length; i++)
        {
            if (Math.Abs(normalized[i] - normalized[i - 1]) == 1)
            {
                steps++;
            }
        }

        return steps >= (normalized.Length - 1) * 3 / 4;
    }

    private static bool ContainsEmailPart(string normalized, string? email)
    {
        var at = email?.IndexOf('@') ?? -1;
        if (at <= 0)
        {
            return false;
        }

        var local = Normalize(email![..at]);
        return local.Length >= MinEmailPartLength && normalized.Contains(local, StringComparison.Ordinal);
    }
}
