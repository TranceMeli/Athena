using Athena.Api.Common.Contracts;
using Athena.Api.Features.Media;
using Athena.Api.Features.Works;
using SkiaSharp;

namespace Athena.UnitTests;

public class WorkValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static WorkRequest Valid(
        string? title = "Blue Hour",
        string? visibility = null,
        DateTimeOffset? publishAt = null,
        int? year = 2024,
        string[]? tags = null,
        string? discipline = "photography") =>
        new(title, "A series.", discipline, year, "Oil on canvas", tags ?? ["night", "city"], visibility, publishAt);

    [Fact]
    public void Valid_input_is_accepted_and_defaults_to_draft()
    {
        var (value, errors) = WorkValidation.Validate(Valid(), Now);

        Assert.Empty(errors);
        Assert.Equal(WorkVisibility.Draft, value!.Visibility);
        Assert.Equal("Blue Hour", value.Title);
        Assert.Equal(["night", "city"], value.Tags);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Title_is_required(string? title)
    {
        var (value, errors) = WorkValidation.Validate(Valid(title: title), Now);

        Assert.Null(value);
        Assert.Contains("title", errors.Keys);
    }

    [Fact]
    public void Title_must_not_be_too_long_or_contain_control_characters()
    {
        Assert.Contains("title", WorkValidation.Validate(Valid(title: new string('a', 121)), Now).Errors.Keys);
        Assert.Contains("title", WorkValidation.Validate(Valid(title: "bad\u0007title"), Now).Errors.Keys);
    }

    [Theory]
    [InlineData("draft", WorkVisibility.Draft)]
    [InlineData("Public", WorkVisibility.Public)]
    [InlineData("PRIVATE", WorkVisibility.Private)]
    public void Visibility_is_parsed_case_insensitively(string text, WorkVisibility expected)
    {
        var (value, _) = WorkValidation.Validate(Valid(visibility: text), Now);

        Assert.Equal(expected, value!.Visibility);
    }

    [Fact]
    public void Unknown_visibility_is_rejected()
    {
        Assert.Contains("visibility", WorkValidation.Validate(Valid(visibility: "friends"), Now).Errors.Keys);
    }

    [Fact]
    public void A_future_publication_date_is_allowed_for_drafts_only()
    {
        var future = Now.AddDays(3);

        Assert.Empty(WorkValidation.Validate(Valid(visibility: "draft", publishAt: future), Now).Errors);
        Assert.Contains("publishAt", WorkValidation.Validate(Valid(visibility: "public", publishAt: future), Now).Errors.Keys);
        Assert.Contains("publishAt", WorkValidation.Validate(Valid(visibility: "private", publishAt: future), Now).Errors.Keys);
    }

    [Fact]
    public void A_publication_date_in_the_past_is_rejected_unless_unchanged()
    {
        var past = Now.AddDays(-1);

        Assert.Contains("publishAt", WorkValidation.Validate(Valid(publishAt: past), Now).Errors.Keys);
        Assert.Empty(WorkValidation.Validate(Valid(publishAt: past), Now, existingPublishAt: past).Errors);
    }

    [Theory]
    [InlineData(999, false)]
    [InlineData(1000, true)]
    [InlineData(2027, true)] // naechstes Jahr (Entwurf fuer eine geplante Veroeffentlichung)
    [InlineData(2028, false)]
    public void Year_has_sensible_bounds(int year, bool valid)
    {
        var errors = WorkValidation.Validate(Valid(year: year), Now).Errors;

        Assert.Equal(valid, !errors.ContainsKey("year"));
    }

    [Fact]
    public void Tags_are_trimmed_deduplicated_and_limited()
    {
        var (value, _) = WorkValidation.Validate(Valid(tags: [" night ", "Night", "city"]), Now);
        Assert.Equal(["night", "city"], value!.Tags);

        var tooMany = Enumerable.Range(0, 11).Select(i => $"t{i}").ToArray();
        Assert.Contains("tags", WorkValidation.Validate(Valid(tags: tooMany), Now).Errors.Keys);
        Assert.Contains("tags", WorkValidation.Validate(Valid(tags: [new string('x', 31)]), Now).Errors.Keys);
        Assert.Contains("tags", WorkValidation.Validate(Valid(tags: [" "]), Now).Errors.Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Photography")] // Slugs sind klein geschrieben
    [InlineData("a b")]
    public void Discipline_must_look_like_a_slug(string discipline)
    {
        Assert.Contains("discipline", WorkValidation.Validate(Valid(discipline: discipline), Now).Errors.Keys);
    }

    [Fact]
    public void Alt_text_is_trimmed_and_limited()
    {
        Assert.Equal("A red door", WorkValidation.NormalizeAltText("  A red door ", out var error));
        Assert.Null(error);
        Assert.Null(WorkValidation.NormalizeAltText("   ", out _));

        WorkValidation.NormalizeAltText(new string('a', 301), out error);
        Assert.NotNull(error);
    }
}

public class SlugGeneratorTests
{
    [Theory]
    [InlineData("Blue Hour", "blue-hour")]
    [InlineData("  Café — Nº 5!  ", "cafe-n-5")]
    [InlineData("Über den Dächern", "uber-den-dachern")]
    [InlineData("!!!", "work")]
    [InlineData("日本", "work")]
    public void Titles_become_url_safe_slugs(string title, string expected)
    {
        Assert.Equal(expected, SlugGenerator.Create(title));
    }

    [Fact]
    public void Long_titles_are_shortened_without_a_trailing_dash()
    {
        var slug = SlugGenerator.Create(new string('a', 59) + " bbbbbb");

        Assert.True(slug.Length <= SlugGenerator.MaxLength);
        Assert.DoesNotContain("--", slug);
        Assert.False(slug.EndsWith('-'));
    }

    [Fact]
    public void Collisions_get_a_numeric_suffix()
    {
        var taken = new HashSet<string> { "blue-hour", "blue-hour-2" };

        Assert.Equal("blue-hour-3", SlugGenerator.MakeUnique("blue-hour", taken));
        Assert.Equal("other", SlugGenerator.MakeUnique("other", taken));
    }
}

public class WorkImageProcessingTests
{
    [Fact]
    public void Work_images_keep_their_aspect_ratio_and_are_never_upscaled()
    {
        var landscape = ImageProcessor.Process(TestImages.Png(3000, 1500, SKColors.Teal), ProfileImageKind.Work);
        var portrait = ImageProcessor.Process(TestImages.Png(1000, 2000, SKColors.Teal), ProfileImageKind.Work);

        Assert.Equal(ImageError.None, landscape.Error);
        var l = landscape.Variants!.ToDictionary(v => v.Name);
        Assert.Equal((480, 240), (l["s"].Width, l["s"].Height));
        Assert.Equal((960, 480), (l["m"].Width, l["m"].Height));
        Assert.Equal((1920, 960), (l["l"].Width, l["l"].Height));

        var p = portrait.Variants!.ToDictionary(v => v.Name);
        Assert.Equal((240, 480), (p["s"].Width, p["s"].Height)); // laengere Seite begrenzt
        Assert.Equal((960, 1920), (p["l"].Width, p["l"].Height));
    }

    [Fact]
    public void Small_work_images_are_not_enlarged()
    {
        var result = ImageProcessor.Process(TestImages.Png(500, 300, SKColors.Teal), ProfileImageKind.Work);

        Assert.All(result.Variants!, v => Assert.True(v.Width <= 500 && v.Height <= 300));
        Assert.Equal((500, 300), (result.Variants!.Last().Width, result.Variants!.Last().Height));
    }

    [Fact]
    public void Very_small_images_are_rejected()
    {
        var result = ImageProcessor.Process(TestImages.Png(100, 100, SKColors.Teal), ProfileImageKind.Work);

        Assert.Equal(ImageError.TooSmall, result.Error);
    }
}

public class WorkLicenseValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static WorkRequest Request(string? license = null, string? dimensions = null) =>
        new("Title", null, "photography", null, null, null, null, null, dimensions, license);

    [Fact]
    public void License_defaults_to_all_rights_reserved()
    {
        var (value, errors) = WorkValidation.Validate(Request(), Now);

        Assert.Empty(errors);
        Assert.Equal(WorkLicenses.AllRightsReserved, value!.License);
    }

    [Theory]
    [InlineData("cc-by-nc")]
    [InlineData("cc0")]
    [InlineData("all-rights-reserved")]
    public void Known_licenses_are_accepted(string license)
    {
        var (value, errors) = WorkValidation.Validate(Request(license), Now);

        Assert.Empty(errors);
        Assert.Equal(license, value!.License);
    }

    [Fact]
    public void License_identifiers_are_case_sensitive()
    {
        Assert.Contains("license", WorkValidation.Validate(Request("CC0"), Now).Errors.Keys);
    }

    [Fact]
    public void Unknown_licenses_are_rejected()
    {
        Assert.Contains("license", WorkValidation.Validate(Request("public-domain-ish"), Now).Errors.Keys);
    }

    [Fact]
    public void Dimensions_are_trimmed_and_limited()
    {
        Assert.Equal("80 × 60 cm", WorkValidation.Validate(Request(dimensions: "  80 × 60 cm "), Now).Value!.Dimensions);
        Assert.Contains("dimensions", WorkValidation.Validate(Request(dimensions: new string('x', 61)), Now).Errors.Keys);
        Assert.Contains("dimensions", WorkValidation.Validate(Request(dimensions: "bad\u0007"), Now).Errors.Keys);
    }
}

public class AudioWorkValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static WorkRequest Request(
        string? kind = null, string? genre = null, string[]? credits = null, string? transcript = null) =>
        new("Low Tide", null, "music-audio", null, null, null, null, null, null, null, kind, genre, credits, transcript);

    [Fact]
    public void The_kind_defaults_to_image_and_audio_is_accepted_in_any_case()
    {
        Assert.Equal(WorkMediaKind.Image, WorkValidation.Validate(Request(), Now).Value!.MediaKind);
        Assert.Equal(WorkMediaKind.Audio, WorkValidation.Validate(Request(kind: "Audio"), Now).Value!.MediaKind);
        Assert.Equal(WorkMediaKind.Audio, WorkValidation.Validate(Request(kind: "audio"), Now).Value!.MediaKind);
        Assert.Contains("mediaKind", WorkValidation.Validate(Request(kind: "video"), Now).Errors.Keys);
    }

    [Fact]
    public void Credits_are_trimmed_and_empty_lines_dropped()
    {
        var (value, errors) = WorkValidation.Validate(Request(credits: [" Written by: Ada ", "", "  ", "Produced by: Ada"]), Now);

        Assert.Empty(errors);
        Assert.Equal(["Written by: Ada", "Produced by: Ada"], value!.Credits);
    }

    [Fact]
    public void Credits_are_limited()
    {
        var many = Enumerable.Range(0, 13).Select(i => $"Role {i}: Person").ToArray();

        Assert.Contains("credits", WorkValidation.Validate(Request(credits: many), Now).Errors.Keys);
        Assert.Contains("credits", WorkValidation.Validate(Request(credits: [new string('x', 121)]), Now).Errors.Keys);
    }

    [Fact]
    public void The_transcript_keeps_line_breaks_but_is_limited()
    {
        var (value, _) = WorkValidation.Validate(Request(transcript: "0:00 Waves\r\n1:10 Birds"), Now);
        Assert.Equal("0:00 Waves\n1:10 Birds", value!.Transcript);

        Assert.Contains("transcript", WorkValidation.Validate(Request(transcript: new string('a', 20001)), Now).Errors.Keys);
        Assert.Contains("genre", WorkValidation.Validate(Request(genre: new string('a', 41)), Now).Errors.Keys);
    }
}
