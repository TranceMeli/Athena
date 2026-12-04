using Athena.Api.Common.Configuration;

namespace Athena.UnitTests;

public class AthenaOptionsValidatorTests
{
    private static AthenaOptions ValidOptions() => new()
    {
        PublicOrigin = "http://localhost:8080",
        Auth = new AuthOptions
        {
            SigningKey = "dev-only-signing-key-change-me-0123456789",
            CookieSecure = false,
        },
    };

    [Fact]
    public void Development_with_valid_options_succeeds()
    {
        var result = new AthenaOptionsValidator("Development").Validate(null, ValidOptions());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Short_signing_key_fails()
    {
        var options = ValidOptions();
        options.Auth.SigningKey = "too-short";

        var result = new AthenaOptionsValidator("Development").Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("SigningKey"));
    }

    [Fact]
    public void Missing_signing_key_fails()
    {
        var options = ValidOptions();
        options.Auth.SigningKey = "";

        var result = new AthenaOptionsValidator("Development").Validate(null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Production_rejects_the_development_key()
    {
        var options = ValidOptions();
        options.PublicOrigin = "https://athena.example";
        options.Auth.CookieSecure = true;

        var result = new AthenaOptionsValidator("Production").Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("development signing key"));
    }

    [Fact]
    public void Production_requires_secure_cookies_and_https()
    {
        var options = ValidOptions();
        options.Auth.SigningKey = new string('x', 48);

        var result = new AthenaOptionsValidator("Production").Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("https"));
        Assert.Contains(result.Failures!, f => f.Contains("CookieSecure"));
    }

    [Fact]
    public void Production_with_safe_options_succeeds()
    {
        var options = ValidOptions();
        options.PublicOrigin = "https://athena.example";
        options.Auth.SigningKey = new string('x', 48);
        options.Auth.CookieSecure = true;

        var result = new AthenaOptionsValidator("Production").Validate(null, options);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public void Access_token_lifetime_outside_range_fails(int minutes)
    {
        var options = ValidOptions();
        options.Auth.AccessTokenMinutes = minutes;

        var result = new AthenaOptionsValidator("Development").Validate(null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Relative_public_origin_fails()
    {
        var options = ValidOptions();
        options.PublicOrigin = "/relative";

        var result = new AthenaOptionsValidator("Development").Validate(null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Storage_settings_are_validated()
    {
        var options = ValidOptions();
        options.Storage.LocalPath = " ";
        options.Storage.MaxAvatarBytes = 10;

        var result = new AthenaOptionsValidator("Development").Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("LocalPath"));
        Assert.Contains(result.Failures!, f => f.Contains("MaxAvatarBytes"));
    }
}
