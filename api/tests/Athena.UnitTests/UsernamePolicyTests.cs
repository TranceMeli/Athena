using Athena.Api.Features.Profiles;

namespace Athena.UnitTests;

public class UsernamePolicyTests
{
    [Theory]
    [InlineData("mira")]
    [InlineData("mira-valen")]
    [InlineData("mira_valen_2")]
    [InlineData("abc")]
    [InlineData("Mira")] // wird zu "mira" normalisiert
    public void Valid_usernames_are_accepted(string username)
    {
        Assert.Empty(UsernamePolicy.ValidateUsername(username));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    [InlineData("hat leerzeichen")]
    [InlineData("umlaut-ä")]
    [InlineData("punkt.name")]
    [InlineData("slash/name")]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("studio")]
    public void Invalid_or_reserved_usernames_are_rejected(string? username)
    {
        Assert.NotEmpty(UsernamePolicy.ValidateUsername(username));
    }

    [Fact]
    public void Username_longer_than_maximum_is_rejected()
    {
        Assert.NotEmpty(UsernamePolicy.ValidateUsername(new string('a', UsernamePolicy.MaxLength + 1)));
        Assert.Empty(UsernamePolicy.ValidateUsername(new string('a', UsernamePolicy.MaxLength)));
    }

    [Fact]
    public void Normalize_trims_and_lowercases()
    {
        Assert.Equal("mira-valen", UsernamePolicy.Normalize("  Mira-Valen "));
    }

    [Theory]
    [InlineData("Mira Valen")]
    [InlineData("Jörg Müller-Lüdenscheidt")]
    public void Valid_display_names_are_accepted(string name)
    {
        Assert.Empty(UsernamePolicy.ValidateDisplayName(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("Zeilen\numbruch")]
    public void Invalid_display_names_are_rejected(string? name)
    {
        Assert.NotEmpty(UsernamePolicy.ValidateDisplayName(name));
    }

    [Fact]
    public void Display_name_longer_than_maximum_is_rejected()
    {
        Assert.NotEmpty(UsernamePolicy.ValidateDisplayName(new string('x', UsernamePolicy.DisplayNameMaxLength + 1)));
    }
}
