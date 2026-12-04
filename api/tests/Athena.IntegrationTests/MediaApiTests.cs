using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Athena.IntegrationTests;

public partial class MediaApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> Code(HttpResponseMessage response) =>
        (await Json(response)).TryGetProperty("code", out var code) ? code.GetString() : null;

    private static Task<HttpResponseMessage> Upload(TestClient client, string kind, byte[] data, string contentType = "image/png") =>
        client.PostFileAsync($"/api/me/profile/{kind}", "file", $"{kind}.png", contentType, data);

    [GeneratedRegex("/api/media/profiles/(?<profile>[0-9a-f-]{36})/(?<asset>[0-9a-f-]{36})/")]
    private static partial Regex UrlPattern();

    private string AssetDirectory(string url)
    {
        var match = UrlPattern().Match(url);
        return Path.Combine(fixture.MediaDirectory, "profiles", match.Groups["profile"].Value, match.Groups["asset"].Value);
    }

    // ---------- Upload ----------

    [DatabaseFact]
    public async Task Avatar_upload_creates_variants_that_are_served_as_webp()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await Upload(client, "avatar", TestImages.Png(900, 600));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var image = await Json(response);
        var variants = image.GetProperty("variants");
        Assert.Equal(96, variants.GetProperty("s").GetProperty("width").GetInt32());
        Assert.Equal(256, variants.GetProperty("m").GetProperty("width").GetInt32());
        Assert.Equal(512, variants.GetProperty("l").GetProperty("width").GetInt32());
        Assert.Equal(variants.GetProperty("m").GetProperty("width").GetInt32(), variants.GetProperty("m").GetProperty("height").GetInt32());

        var url = variants.GetProperty("m").GetProperty("url").GetString()!;
        Assert.StartsWith("/api/media/profiles/", url);

        var file = await fixture.NewClient().GetAsync(url); // oeffentlich, ohne Anmeldung
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("image/webp", file.Content.Headers.ContentType!.MediaType);
        Assert.Contains("nosniff", file.Headers.GetValues("X-Content-Type-Options"));
        Assert.Contains("immutable", file.Headers.CacheControl!.ToString());
        var bytes = await file.Content.ReadAsByteArrayAsync();
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal("WEBP", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));

        var profile = await Json(await client.GetAsync("/api/me/profile"));
        Assert.Equal(image.GetProperty("id").GetGuid(), profile.GetProperty("avatar").GetProperty("id").GetGuid());
    }

    [DatabaseFact]
    public async Task Banner_upload_creates_wide_variants()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await Upload(client, "banner", TestImages.Png(2400, 1400));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var variants = (await Json(response)).GetProperty("variants");
        Assert.Equal((960, 300), (variants.GetProperty("m").GetProperty("width").GetInt32(), variants.GetProperty("m").GetProperty("height").GetInt32()));
        Assert.Equal((1920, 600), (variants.GetProperty("l").GetProperty("width").GetInt32(), variants.GetProperty("l").GetProperty("height").GetInt32()));
    }

    [DatabaseFact]
    public async Task Replacing_an_image_deletes_the_old_files()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var first = await Json(await Upload(client, "avatar", TestImages.Png(400, 400)));
        var oldUrl = first.GetProperty("variants").GetProperty("m").GetProperty("url").GetString()!;
        var oldDirectory = AssetDirectory(oldUrl);
        Assert.True(Directory.Exists(oldDirectory));

        var second = await Upload(client, "avatar", TestImages.Png(500, 500, SkiaSharp.SKColors.Crimson));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(Directory.Exists(oldDirectory), "alte Dateien sollten gelöscht sein");
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.NewClient().GetAsync(oldUrl)).StatusCode);
        var newUrl = (await Json(second)).GetProperty("variants").GetProperty("m").GetProperty("url").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await fixture.NewClient().GetAsync(newUrl)).StatusCode);
    }

    [DatabaseFact]
    public async Task Removing_an_image_clears_the_profile_and_deletes_the_files()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var uploaded = await Json(await Upload(client, "banner", TestImages.Png(1600, 800)));
        var directory = AssetDirectory(uploaded.GetProperty("variants").GetProperty("m").GetProperty("url").GetString()!);

        var delete = await client.DeleteAsync("/api/me/profile/banner");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.False(Directory.Exists(directory));
        var profile = await Json(await client.GetAsync("/api/me/profile"));
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("banner").ValueKind);
    }

    // ---------- Ablehnung ----------

    [DatabaseFact]
    public async Task Files_that_are_not_images_are_rejected_even_with_an_image_content_type()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await Upload(client, "avatar", "<script>alert(1)</script>"u8.ToArray(), contentType: "image/png");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("image_unsupported", await Code(response));
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("file", out _));
    }

    [DatabaseFact]
    public async Task Files_over_the_size_limit_are_rejected()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await Upload(client, "avatar", new byte[300_000]); // Limit im Test: 200000 Byte

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("image_too_large", await Code(response));
    }

    [DatabaseFact]
    public async Task Too_small_images_are_rejected()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await Upload(client, "avatar", TestImages.Png(64, 64));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("image_too_small", await Code(response));
    }

    [DatabaseFact]
    public async Task A_rejected_upload_keeps_the_previous_image()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var first = await Json(await Upload(client, "avatar", TestImages.Png(400, 400)));
        var id = first.GetProperty("id").GetGuid();

        await Upload(client, "avatar", "not an image"u8.ToArray());

        var profile = await Json(await client.GetAsync("/api/me/profile"));
        Assert.Equal(id, profile.GetProperty("avatar").GetProperty("id").GetGuid());
    }

    [DatabaseFact]
    public async Task Uploads_require_login_and_a_csrf_token()
    {
        var anonymous = fixture.NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Upload(anonymous, "avatar", TestImages.Png(300, 300))).StatusCode);

        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var noCsrf = await client.PostFileAsync(
            "/api/me/profile/avatar", "file", "a.png", "image/png", TestImages.Png(300, 300), withCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
        Assert.Equal("csrf_invalid", await Code(noCsrf));
    }

    // ---------- Auslieferung ----------

    [DatabaseTheory]
    [InlineData("/api/media/profiles/x/y/z.webp")]
    [InlineData("/api/media/appsettings.json")]
    [InlineData("/api/media/%2e%2e/%2e%2e/appsettings.json")]
    [InlineData("/api/media/profiles/00000000-0000-0000-0000-000000000000/00000000-0000-0000-0000-000000000000/m.png")]
    [InlineData("/api/media/profiles/00000000-0000-0000-0000-000000000000/00000000-0000-0000-0000-000000000000/m.webp")]
    public async Task The_media_endpoint_only_serves_known_image_files(string url)
    {
        var response = await fixture.NewClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Public_profile_contains_the_images()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        await Upload(client, "avatar", TestImages.Png(400, 400));
        await Upload(client, "banner", TestImages.Png(1600, 800));

        var profile = await Json(await fixture.NewClient().GetAsync($"/api/profiles/{user.Username}"));

        Assert.NotEqual(JsonValueKind.Null, profile.GetProperty("avatar").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, profile.GetProperty("banner").ValueKind);
    }
}
