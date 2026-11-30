using Athena.Api.Common.Configuration;

namespace Athena.UnitTests;

public class FlatEnvironmentMappingTests
{
    [Fact]
    public void Maps_known_variables_to_configuration_keys()
    {
        var variables = new Dictionary<string, string?>
        {
            ["JWT_SIGNING_KEY"] = "secret",
            ["DB_CONNECTION"] = "Host=x",
            ["COOKIE_SECURE"] = "true",
        };

        var result = FlatEnvironmentMapping.Collect(name => variables.GetValueOrDefault(name));

        Assert.Equal("secret", result["Athena:Auth:SigningKey"]);
        Assert.Equal("Host=x", result["ConnectionStrings:Default"]);
        Assert.Equal("true", result["Athena:Auth:CookieSecure"]);
    }

    [Fact]
    public void Skips_unset_and_blank_variables()
    {
        var variables = new Dictionary<string, string?> { ["PUBLIC_ORIGIN"] = "  " };

        var result = FlatEnvironmentMapping.Collect(name => variables.GetValueOrDefault(name));

        Assert.Empty(result);
    }
}
