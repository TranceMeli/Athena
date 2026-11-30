using Athena.Api.Features.Identity;

namespace Athena.UnitTests;

public class AuthValidationTests
{
    [Theory]
    [InlineData("mira@example.com")]
    [InlineData("mira.valen+athena@example.co.uk")]
    public void Plain_email_addresses_are_valid(string email)
    {
        Assert.True(AuthValidation.IsValidEmail(email));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("keine-mail")]
    [InlineData("a@")]
    [InlineData("Name <mira@example.com>")]
    public void Malformed_email_addresses_are_invalid(string? email)
    {
        Assert.False(AuthValidation.IsValidEmail(email));
    }

    [Fact]
    public void Overlong_email_is_invalid()
    {
        var email = new string('a', 250) + "@example.com";
        Assert.False(AuthValidation.IsValidEmail(email));
    }

    [Fact]
    public void Registration_without_terms_or_password_reports_both()
    {
        var errors = AuthValidation.ValidateRegistration(
            new RegisterRequest("mira@example.com", "", "mira", "Mira", AcceptTerms: false));

        Assert.Contains("password", errors.Keys);
        Assert.Contains("acceptTerms", errors.Keys);
        Assert.DoesNotContain("email", errors.Keys);
    }

    [Fact]
    public void Overlong_password_is_rejected_to_limit_hashing_cost()
    {
        var errors = AuthValidation.ValidateRegistration(new RegisterRequest(
            "mira@example.com", new string('x', AuthValidation.PasswordMaxLength + 1), "mira", "Mira", true));

        Assert.Contains("password", errors.Keys);
    }

    [Fact]
    public void Complete_valid_registration_has_no_errors()
    {
        var errors = AuthValidation.ValidateRegistration(new RegisterRequest(
            "mira@example.com", "ein-langes-passwort-123", "mira", "Mira", true));

        Assert.Empty(errors);
    }
}
