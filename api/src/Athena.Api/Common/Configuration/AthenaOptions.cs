using Microsoft.Extensions.Options;

namespace Athena.Api.Common.Configuration;

public sealed class AthenaOptions
{
    public const string SectionName = "Athena";

    public string PublicOrigin { get; set; } = "http://localhost:8080";

    /// <summary>Weitere erlaubte Origins fuer zustandsaendernde Anfragen (z. B. der Nuxt-Dev-Server). PublicOrigin ist immer erlaubt.</summary>
    public string[] AllowedOrigins { get; set; } = [];

    public AuthOptions Auth { get; set; } = new();

    public MailOptions Mail { get; set; } = new();

    public RateLimitOptions RateLimits { get; set; } = new();
}

public sealed class MailOptions
{
    public string From { get; set; } = "noreply@athena.local";

    /// <summary>Ordner (relativ zum Content-Root) fuer den Entwicklungsversand als Dateien.</summary>
    public string DevPickupDirectory { get; set; } = ".dev-mail";
}

public sealed class RateLimitOptions
{
    /// <summary>Erlaubte Anfragen pro Minute und IP an Auth-Endpunkte.</summary>
    public int AuthPerMinute { get; set; } = 10;
}

public sealed class AuthOptions
{
    public string Issuer { get; set; } = "athena";
    public string Audience { get; set; } = "athena-web";
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;

    /// <summary>Hoechstdauer einer Sitzung seit dem Login, auch bei laufender Erneuerung.</summary>
    public int AbsoluteSessionDays { get; set; } = 90;

    /// <summary>Gnadenfrist, in der ein bereits benutztes Refresh Token (parallele Tabs) nicht als Diebstahl gilt.</summary>
    public int RefreshGraceSeconds { get; set; } = 10;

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

        if (auth.AbsoluteSessionDays < auth.RefreshTokenDays || auth.AbsoluteSessionDays > 365)
        {
            failures.Add("Athena:Auth:AbsoluteSessionDays muss mindestens RefreshTokenDays und höchstens 365 sein.");
        }

        if (auth.RefreshGraceSeconds is < 0 or > 60)
        {
            failures.Add("Athena:Auth:RefreshGraceSeconds muss zwischen 0 und 60 liegen.");
        }

        foreach (var allowed in options.AllowedOrigins)
        {
            if (!Uri.TryCreate(allowed, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                failures.Add($"Athena:AllowedOrigins enthält keine gültige http(s)-Adresse: {allowed}");
            }
            else if (isProduction && uri.Scheme != Uri.UriSchemeHttps)
            {
                failures.Add($"In Produktion muss jeder Eintrag in Athena:AllowedOrigins https verwenden: {allowed}");
            }
        }

        if (string.IsNullOrWhiteSpace(auth.Issuer) || string.IsNullOrWhiteSpace(auth.Audience))
        {
            failures.Add("Athena:Auth:Issuer und Athena:Auth:Audience duerfen nicht leer sein.");
        }

        if (string.IsNullOrWhiteSpace(options.Mail.From) || !options.Mail.From.Contains('@'))
        {
            failures.Add("Athena:Mail:From (MAIL_FROM) muss eine E-Mail-Adresse sein.");
        }

        if (options.RateLimits.AuthPerMinute is < 1 or > 100_000)
        {
            failures.Add("Athena:RateLimits:AuthPerMinute muss zwischen 1 und 100000 liegen.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
