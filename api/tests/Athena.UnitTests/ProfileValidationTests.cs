using Athena.Api.Features.Profiles;

namespace Athena.UnitTests;

public class ProfileValidationTests
{
    private static UpdateProfileRequest Valid(
        string? bio = "Hello", string[]? disciplines = null, ProfileLinkDto[]? links = null) =>
        new("Mira Valen", bio, disciplines ?? ["photography"], links ?? [new ProfileLinkDto("Website", "https://example.com")], true);

    [Fact]
    public void Valid_input_is_accepted_and_normalized()
    {
        var (value, errors) = ProfileValidation.Validate(Valid(bio: "  Line one\r\nLine two  "));

        Assert.Empty(errors);
        Assert.Equal("Line one\nLine two", value!.Bio);
        Assert.Equal("https://example.com/", value.Links.Single().Url); // kanonische Form
    }

    [Fact]
    public void Empty_collections_and_bio_are_allowed()
    {
        var (value, errors) = ProfileValidation.Validate(new UpdateProfileRequest("Mira", "   ", [], [], null));

        Assert.Empty(errors);
        Assert.Null(value!.Bio);
        Assert.Empty(value.Disciplines);
        Assert.Empty(value.Links);
    }

    [Fact]
    public void Display_name_follows_the_username_policy_rules()
    {
        var (value, errors) = ProfileValidation.Validate(Valid() with { DisplayName = " " });

        Assert.Null(value);
        Assert.Contains("displayName", errors.Keys);
    }

    [Fact]
    public void Bio_over_the_limit_is_rejected()
    {
        var (_, errors) = ProfileValidation.Validate(Valid(bio: new string('x', ProfileValidation.BioMaxLength + 1)));

        Assert.Contains("bio", errors.Keys);
    }

    [Fact]
    public void Bio_may_contain_newlines_but_no_other_control_characters()
    {
        Assert.Empty(ProfileValidation.Validate(Valid(bio: "a\nb\tc")).Errors);
        Assert.Contains("bio", ProfileValidation.Validate(Valid(bio: "a\u0007b")).Errors.Keys);
    }

    [Fact]
    public void Disciplines_are_deduplicated_and_limited()
    {
        var (value, _) = ProfileValidation.Validate(Valid(disciplines: ["music-audio", "music-audio", "writing"]));
        Assert.Equal(["music-audio", "writing"], value!.Disciplines);

        var tooMany = Enumerable.Range(0, ProfileValidation.MaxDisciplines + 1).Select(i => $"d-{i}").ToArray();
        Assert.Contains("disciplines", ProfileValidation.Validate(Valid(disciplines: tooMany)).Errors.Keys);
    }

    [Theory]
    [InlineData("Music")]
    [InlineData("music audio")]
    [InlineData("../etc")]
    [InlineData("")]
    public void Invalid_discipline_slugs_are_rejected(string slug)
    {
        Assert.Contains("disciplines", ProfileValidation.Validate(Valid(disciplines: [slug])).Errors.Keys);
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("https://sub.example.com/path?x=1#top", true)]
    [InlineData("http://example.com", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=", false)]
    [InlineData("//example.com", false)]
    [InlineData("example.com", false)]
    [InlineData("https://user:pass@example.com", false)]
    [InlineData("https://exa mple.com", false)]
    [InlineData("https://", false)]
    [InlineData("", false)]
    public void Only_plain_https_urls_are_accepted(string url, bool expected)
    {
        Assert.Equal(expected, ProfileValidation.TryNormalizeUrl(url, out _, out _));
    }

    [Fact]
    public void Overlong_urls_are_rejected()
    {
        var url = "https://example.com/" + new string('a', ProfileValidation.LinkUrlMaxLength);

        Assert.False(ProfileValidation.TryNormalizeUrl(url, out _, out _));
    }

    [Fact]
    public void Link_errors_are_reported_per_row_and_field()
    {
        var links = new[]
        {
            new ProfileLinkDto("Fine", "https://example.com"),
            new ProfileLinkDto("", "http://example.com"),
            new ProfileLinkDto(new string('x', ProfileValidation.LinkLabelMaxLength + 1), "https://example.com"),
        };

        var (value, errors) = ProfileValidation.Validate(Valid(links: links));

        Assert.Null(value);
        Assert.DoesNotContain("links[0].label", errors.Keys);
        Assert.Contains("links[1].label", errors.Keys);
        Assert.Contains("links[1].url", errors.Keys);
        Assert.Contains("links[2].label", errors.Keys);
    }

    [Fact]
    public void Too_many_links_are_rejected()
    {
        var links = Enumerable.Range(0, ProfileValidation.MaxLinks + 1)
            .Select(i => new ProfileLinkDto($"L{i}", "https://example.com")).ToArray();

        Assert.Contains("links", ProfileValidation.Validate(Valid(links: links)).Errors.Keys);
    }
}
