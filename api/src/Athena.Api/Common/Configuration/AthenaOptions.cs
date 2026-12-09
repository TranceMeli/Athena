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

    public RetentionOptions Retention { get; set; } = new();

    public StorageOptions Storage { get; set; } = new();
}

public sealed class StorageOptions
{
    /// <summary>Ordner fuer Medien in der Entwicklung (relativ zum Content-Root). Spaeter ersetzt durch S3/R2.</summary>
    public string LocalPath { get; set; } = ".media";

    /// <summary>Oeffentliche Basis-URL der Medien. Leer = ueber die API ausliefern (/api/media/...).</summary>
    public string PublicBaseUrl { get; set; } = "";

    public int MaxAvatarBytes { get; set; } = 5 * 1024 * 1024;

    public int MaxBannerBytes { get; set; } = 10 * 1024 * 1024;

    public int MaxWorkImageBytes { get; set; } = 15 * 1024 * 1024;

    public int MaxAudioBytes { get; set; } = 100 * 1024 * 1024;

    /// <summary>Gesamtspeicher je Profil in Bytes. Ist er erreicht, werden keine neuen Dateien mehr angenommen.</summary>
    public long MaxBytesPerProfile { get; set; } = 2L * 1024 * 1024 * 1024;
}

public sealed class MailOptions
{
    public string From { get; set; } = "noreply@athena.local";

    /// <summary>Ordner (relativ zum Content-Root) fuer den Entwicklungsversand als Dateien.</summary>
    public string DevPickupDirectory { get; set; } = ".dev-mail";
}

public sealed class RetentionOptions
{
    /// <summary>Tage, die als geloescht markierte Werke und Sammlungen aufbewahrt werden, bevor sie endgueltig verschwinden.</summary>
    public int DeletedDays { get; set; } = 30;

    /// <summary>Tage, nach denen ein leerer Entwurf "Untitled work" ohne Inhalt entfernt wird.</summary>
    public int AbandonedDraftDays { get; set; } = 30;

    /// <summary>Tage, die Eintraege des Sicherheitsprotokolls aufbewahrt werden.</summary>
    public int AuditDays { get; set; } = 365;
}

public sealed class RateLimitOptions
{
    /// <summary>Erlaubte Anfragen pro Minute und IP an Auth-Endpunkte.</summary>
    public int AuthPerMinute { get; set; } = 10;

    /// <summary>Erlaubte Kommentare pro Minute und Nutzer.</summary>
    public int CommentsPerMinute { get; set; } = 10;

    /// <summary>Erlaubte Anfragen an Kuenstler pro 10 Minuten und IP.</summary>
    public int InquiriesPer10Minutes { get; set; } = 5;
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
            failures.Add("The development signing key must not be used in production.");
        }

        if (isProduction && !auth.CookieSecure)
        {
            failures.Add("In Produktion muss Athena:Auth:CookieSecure (COOKIE_SECURE) true sein.");
        }

        if (auth.AccessTokenMinutes is < 1 or > 60)
        {
            failures.Add("Athena:Auth:AccessTokenMinutes must be between 1 and 60.");
        }

        if (auth.RefreshTokenDays is < 1 or > 90)
        {
            failures.Add("Athena:Auth:RefreshTokenDays must be between 1 and 90.");
        }

        if (auth.AbsoluteSessionDays < auth.RefreshTokenDays || auth.AbsoluteSessionDays > 365)
        {
            failures.Add("Athena:Auth:AbsoluteSessionDays must be at least RefreshTokenDays and at most 365.");
        }

        if (auth.RefreshGraceSeconds is < 0 or > 60)
        {
            failures.Add("Athena:Auth:RefreshGraceSeconds must be between 0 and 60.");
        }

        foreach (var allowed in options.AllowedOrigins)
        {
            if (!Uri.TryCreate(allowed, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                failures.Add($"Athena:AllowedOrigins contains an invalid http(s) address: {allowed}");
            }
            else if (isProduction && uri.Scheme != Uri.UriSchemeHttps)
            {
                failures.Add($"In Produktion muss jeder Eintrag in Athena:AllowedOrigins https verwenden: {allowed}");
            }
        }

        if (string.IsNullOrWhiteSpace(auth.Issuer) || string.IsNullOrWhiteSpace(auth.Audience))
        {
            failures.Add("Athena:Auth:Issuer and Athena:Auth:Audience must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(options.Mail.From) || !options.Mail.From.Contains('@'))
        {
            failures.Add("Athena:Mail:From (MAIL_FROM) must be an email address.");
        }

        if (string.IsNullOrWhiteSpace(options.Storage.LocalPath))
        {
            failures.Add("Athena:Storage:LocalPath must not be empty.");
        }

        if (options.Storage.MaxAvatarBytes is < 100_000 or > 50_000_000
            || options.Storage.MaxBannerBytes is < 100_000 or > 50_000_000
            || options.Storage.MaxWorkImageBytes is < 100_000 or > 50_000_000)
        {
            failures.Add("Athena:Storage:MaxAvatarBytes, MaxBannerBytes and MaxWorkImageBytes must be between 100000 and 50000000.");
        }

        if (options.Storage.MaxAudioBytes is < 100_000 or > 500_000_000)
        {
            failures.Add("Athena:Storage:MaxAudioBytes must be between 100000 and 500000000.");
        }

        if (options.Storage.MaxBytesPerProfile is < 1_000_000 or > 1_000_000_000_000)
        {
            failures.Add("Athena:Storage:MaxBytesPerProfile must be between 1000000 and 1000000000000.");
        }

        if (options.RateLimits.AuthPerMinute is < 1 or > 100_000)
        {
            failures.Add("Athena:RateLimits:AuthPerMinute must be between 1 and 100000.");
        }

        if (options.RateLimits.CommentsPerMinute is < 1 or > 100_000 || options.RateLimits.InquiriesPer10Minutes is < 1 or > 100_000)
        {
            failures.Add("Athena:RateLimits:CommentsPerMinute and InquiriesPer10Minutes must be between 1 and 100000.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
