using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

/// <summary>Translates Identity errors into validation errors for the API response (English texts).</summary>
public static class IdentityErrorMapper
{
    public static Dictionary<string, string[]> ToErrors(IEnumerable<IdentityError> identityErrors, string passwordField = "password") =>
        identityErrors
            .GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? passwordField : "general")
            .ToDictionary(g => g.Key, g => g.Select(Translate).ToArray());

    private static string Translate(IdentityError error) => error.Code switch
    {
        "PasswordTooShort" => "The password must be at least 12 characters long.",
        "PasswordRequiresUniqueChars" => "The password contains too few different characters.",
        "PasswordTooCommon" => "This password is too easy to guess. Choose a longer or less common one.",
        "PasswordMismatch" => "Your current password is incorrect.",
        _ => error.Description,
    };
}
