using Microsoft.Extensions.Options;

namespace Athena.Api.Common.Configuration;

public sealed class AthenaOptions
{
    public const string SectionName = "Athena";

    public string PublicOrigin { get; set; } = "http://localhost:8080";

    public AuthOptions Auth { get; set; } = new();
}

public sealed class AuthOptions
{
    public string Issuer { get; set; } = "athena";
    public string Audience { get; set; } = "athena-web";
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
    public bool CookieSecure { get; set; }
}

public sealed class AthenaOptionsValidator(string environmentName) : IValidateOptions<AthenaOptions>
{
    private const int MinimumSigningKeyLength = 32;
    private const string DevKeyMarker = "dev-only";

    public ValidateOptionsResult Validate(string? name, AthenaOptions options)
    {
        var failures = new List<string>();
        var isProduction = string.Equals(environmentName, "Production", StringComparison.OrdinalIgnoreCase);

        if (!Uri.TryCreate(options.PublicOrigin, UriKind.Absolute, out var origin)
            || (origin.Scheme != Uri.UriSchemeHttp && origin.Scheme != Uri.UriSchemeHttps))
        {
            failures.Add("Athena:PublicOrigin muss eine absolute http(s)-Adresse sein.");
        }
        else if (isProduction && origin.Scheme != Uri.UriSchemeHttps)
        {
            failures.Add("In Produktion muss Athena:PublicOrigin https verwenden.");
        }

        var auth = options.Auth;

        if (string.IsNullOrWhiteSpace(auth.SigningKey) || auth.SigningKey.Length < MinimumSigningKeyLength)
        {
            failures.Add($"Athena:Auth:SigningKey (JWT_SIGNING_KEY) muss mindestens {MinimumSigningKeyLength} Zeichen lang sein.");
        }
        else if (isProduction && auth.SigningKey.Contains(DevKeyMarker, StringComparison.OrdinalIgnoreCase))
        {
            failures.Add("In Produktion darf der Entwicklungs-Signierschluessel nicht verwendet werden.");
        }

        if (isProduction && !auth.CookieSecure)
        {
            failures.Add("In Produktion muss Athena:Auth:CookieSecure (COOKIE_SECURE) true sein.");
        }

        if (auth.AccessTokenMinutes is < 1 or > 60)
        {
            failures.Add("Athena:Auth:AccessTokenMinutes muss zwischen 1 und 60 liegen.");
        }

        if (auth.RefreshTokenDays is < 1 or > 90)
        {
            failures.Add("Athena:Auth:RefreshTokenDays muss zwischen 1 und 90 liegen.");
        }

        if (string.IsNullOrWhiteSpace(auth.Issuer) || string.IsNullOrWhiteSpace(auth.Audience))
        {
            failures.Add("Athena:Auth:Issuer und Athena:Auth:Audience duerfen nicht leer sein.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
