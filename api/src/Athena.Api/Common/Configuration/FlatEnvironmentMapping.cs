namespace Athena.Api.Common.Configuration;

/// <summary>
/// Bildet die flachen Umgebungsvariablen aus deploy/.env.example auf die
/// hierarchischen Konfigurationsschluessel der Anwendung ab.
/// Gesetzte Variablen haben Vorrang vor appsettings*.json.
/// </summary>
public static class FlatEnvironmentMapping
{
    private static readonly (string Variable, string Key)[] Map =
    [
        ("PUBLIC_ORIGIN", "Athena:PublicOrigin"),
        ("DB_CONNECTION", "ConnectionStrings:Default"),
        ("JWT_ISSUER", "Athena:Auth:Issuer"),
        ("JWT_AUDIENCE", "Athena:Auth:Audience"),
        ("JWT_SIGNING_KEY", "Athena:Auth:SigningKey"),
        ("ACCESS_TOKEN_MINUTES", "Athena:Auth:AccessTokenMinutes"),
        ("REFRESH_TOKEN_DAYS", "Athena:Auth:RefreshTokenDays"),
        ("COOKIE_SECURE", "Athena:Auth:CookieSecure"),
        ("MAIL_FROM", "Athena:Mail:From"),
    ];

    public static IDictionary<string, string?> Collect(Func<string, string?> getVariable)
    {
        var result = new Dictionary<string, string?>();
        foreach (var (variable, key) in Map)
        {
            var value = getVariable(variable);
            if (!string.IsNullOrWhiteSpace(value))
            {
                result[key] = value;
            }
        }

        return result;
    }

    public static IConfigurationBuilder AddFlatEnvironmentVariables(this IConfigurationBuilder builder) =>
        builder.AddInMemoryCollection(Collect(Environment.GetEnvironmentVariable));
}
