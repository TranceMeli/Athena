using Athena.Api.Features.Identity;

namespace Athena.UnitTests;

public class WeakPasswordValidatorTests
{
    [Theory]
    [InlineData("passwordpassword")]
    [InlineData("Password123456")]
    [InlineData("Passw0rd!2024")]
    [InlineData("123456789012")]
    [InlineData("987654321098")]
    [InlineData("111111111111")]
    [InlineData("abcdefghijkl")]
    [InlineData("zyxwvutsrqponm")]
    [InlineData("qwertyuiopas")]
    [InlineData("1q2w3e4r5t6y")]
    [InlineData("abcabcabcabc")]
    [InlineData("Welcome12345")]
    [InlineData("iloveyou2024")]
    [InlineData("passwort12345")]
    [InlineData("athenaathena")]
    public void Common_or_patterned_passwords_are_too_weak(string password)
    {
        Assert.True(WeakPasswordValidator.IsTooWeak(password, "someone@example.com"));
    }

    [Theory]
    [InlineData("a-long-password-123")]
    [InlineData("Athena-Dev-7k2Qm9xP")]
    [InlineData("correct horse battery")]
    [InlineData("my dog barks at the moon")]
    [InlineData("7k2Qm9xPv4Rt8nB1")]
    [InlineData("another-password-456")]
    public void Ordinary_strong_passwords_are_accepted(string password)
    {
        Assert.False(WeakPasswordValidator.IsTooWeak(password, "someone@example.com"));
    }

    [Fact]
    public void A_password_that_contains_the_local_part_of_the_own_email_is_too_weak()
    {
        Assert.True(WeakPasswordValidator.IsTooWeak("maria.beispiel-2024!x", "maria.beispiel@example.com"));
        Assert.False(WeakPasswordValidator.IsTooWeak("maria.beispiel-2024!x", "someone.else@example.com"));
    }

    [Fact]
    public void Short_email_parts_do_not_trigger_the_rule()
    {
        Assert.False(WeakPasswordValidator.IsTooWeak("a-long-password-123", "a@example.com"));
        Assert.False(WeakPasswordValidator.IsTooWeak("a-long-password-123", "lon@example.com"));
    }

    [Fact]
    public void An_empty_password_is_left_to_the_other_rules()
    {
        Assert.False(WeakPasswordValidator.IsTooWeak("", "someone@example.com"));
        Assert.False(WeakPasswordValidator.IsTooWeak(null, "someone@example.com"));
    }
}
