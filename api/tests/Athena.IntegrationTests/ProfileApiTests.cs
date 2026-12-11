using System.Net;
using System.Text.Json;

namespace Athena.IntegrationTests;

public class ProfileApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> Code(HttpResponseMessage response) =>
        (await Json(response)).TryGetProperty("code", out var code) ? code.GetString() : null;

    private static object Body(
        string name = "Mira Valen",
        string? bio = "Painter and sound artist.",
        string[]? disciplines = null,
        object[]? links = null,
        bool commentsEnabled = true) => new
        {
            displayName = name,
            bio,
            disciplines = disciplines ?? [],
            links = links ?? [],
            commentsEnabled,
        };

    // ---------- Eigenes Profil ----------

    [DatabaseFact]
    public async Task Own_profile_requires_login()
    {
        var anonymous = fixture.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync("/api/me/profile", Body())).StatusCode);
    }

    [DatabaseFact]
    public async Task A_new_profile_has_sensible_defaults()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();

        var response = await client.GetAsync("/api/me/profile");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await Json(response);
        Assert.Equal(user.Username, profile.GetProperty("username").GetString());
        Assert.Equal("Test User", profile.GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("bio").ValueKind);
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("avatar").ValueKind);
        Assert.Equal(0, profile.GetProperty("disciplines").GetArrayLength());
        Assert.Equal(0, profile.GetProperty("links").GetArrayLength());
        Assert.True(profile.GetProperty("commentsEnabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task Updating_the_profile_is_visible_on_the_public_page()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();

        var update = await client.PutAsync("/api/me/profile", Body(
            name: "  Mira V.  ",
            bio: "Line one\r\nLine two",
            disciplines: ["photography", "music-audio"],
            links: [new { label = "Website", url = "https://example.com" }, new { label = "Bandcamp", url = "https://mira.bandcamp.com/music" }],
            commentsEnabled: false));

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var publicView = await fixture.NewClient().GetAsync($"/api/profiles/{user.Username}");
        Assert.Equal(HttpStatusCode.OK, publicView.StatusCode);
        var profile = await Json(publicView);
        Assert.Equal("Mira V.", profile.GetProperty("displayName").GetString());
        Assert.Equal("Line one\nLine two", profile.GetProperty("bio").GetString());
        Assert.Equal(
            ["photography", "music-audio"], // the order is preserved
            profile.GetProperty("disciplines").EnumerateArray().Select(d => d.GetProperty("slug").GetString()));
        Assert.Equal("disciplines.photography", profile.GetProperty("disciplines")[0].GetProperty("nameKey").GetString());
        var links = profile.GetProperty("links").EnumerateArray().ToList();
        Assert.Equal(["Website", "Bandcamp"], links.Select(l => l.GetProperty("label").GetString()));
        Assert.Equal("https://example.com/", links[0].GetProperty("url").GetString());
        Assert.False(profile.GetProperty("commentsEnabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task Updating_replaces_disciplines_and_links_instead_of_adding()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        await client.PutAsync("/api/me/profile", Body(
            disciplines: ["photography", "writing"], links: [new { label = "A", url = "https://a.example" }]));

        await client.PutAsync("/api/me/profile", Body(
            disciplines: ["graphic-design"], links: [new { label = "B", url = "https://b.example" }]));

        var profile = await Json(await client.GetAsync("/api/me/profile"));
        Assert.Equal(["graphic-design"], profile.GetProperty("disciplines").EnumerateArray().Select(d => d.GetProperty("slug").GetString()));
        Assert.Equal(["B"], profile.GetProperty("links").EnumerateArray().Select(l => l.GetProperty("label").GetString()));
        Assert.Equal(user.Username, profile.GetProperty("username").GetString());
    }

    [DatabaseFact]
    public async Task Omitting_commentsEnabled_keeps_the_current_value()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        await client.PutAsync("/api/me/profile", Body(commentsEnabled: false));

        var response = await client.PutAsync("/api/me/profile", new { displayName = "Mira", bio = (string?)null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await Json(response)).GetProperty("commentsEnabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task Profile_changes_need_a_csrf_token()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await client.PutAsync("/api/me/profile", Body(), withCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("csrf_invalid", await Code(response));
    }

    // ---------- Validierung ----------

    [DatabaseFact]
    public async Task Invalid_input_is_rejected_with_errors_per_field()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await client.PutAsync("/api/me/profile", Body(
            name: " ",
            bio: new string('x', 2001),
            links:
            [
                new { label = "Fine", url = "https://example.com" },
                new { label = "", url = "javascript:alert(1)" },
                new { label = "Plain http", url = "http://example.com" },
            ]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Json(response)).GetProperty("errors");
        foreach (var field in new[] { "displayName", "bio", "links[1].label", "links[1].url", "links[2].url" })
        {
            Assert.True(errors.TryGetProperty(field, out _), $"Error for {field} expected");
        }

        Assert.False(errors.TryGetProperty("links[0].url", out _));
    }

    [DatabaseFact]
    public async Task An_unknown_discipline_rejects_the_whole_update_and_changes_nothing()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        await client.PutAsync("/api/me/profile", Body(
            name: "Before", disciplines: ["writing"], links: [new { label = "Old", url = "https://old.example" }]));

        var response = await client.PutAsync("/api/me/profile", Body(
            name: "After", disciplines: ["writing", "underwater-basket-weaving"], links: [new { label = "New", url = "https://new.example" }]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("disciplines", out _));

        // All or nothing: name and links are unchanged too.
        var profile = await Json(await client.GetAsync("/api/me/profile"));
        Assert.Equal("Before", profile.GetProperty("displayName").GetString());
        Assert.Equal(["Old"], profile.GetProperty("links").EnumerateArray().Select(l => l.GetProperty("label").GetString()));
        Assert.Equal(["writing"], profile.GetProperty("disciplines").EnumerateArray().Select(d => d.GetProperty("slug").GetString()));
    }

    // ---------- Public view ----------

    [DatabaseFact]
    public async Task Public_lookup_ignores_case_and_returns_404_for_unknown_names()
    {
        var (_, user) = await fixture.CreateLoggedInUserAsync();
        var anonymous = fixture.NewClient();

        var upper = await anonymous.GetAsync($"/api/profiles/{user.Username.ToUpperInvariant()}");
        var unknown = await anonymous.GetAsync($"/api/profiles/does-not-exist-{Guid.NewGuid():N}");

        Assert.Equal(HttpStatusCode.OK, upper.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [DatabaseFact]
    public async Task Profiles_of_unconfirmed_accounts_are_not_public()
    {
        var s = Guid.NewGuid().ToString("N")[..10];
        var register = await fixture.NewClient().PostAsync("/api/auth/register", new
        {
            email = $"pending-{s}@example.com",
            password = ApiFixture.GoodPassword,
            username = $"pending-{s}",
            displayName = "Pending",
            acceptTerms = true,
        });
        register.EnsureSuccessStatusCode();

        var response = await fixture.NewClient().GetAsync($"/api/profiles/pending-{s}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Users_can_only_change_their_own_profile()
    {
        var (alice, aliceUser) = await fixture.CreateLoggedInUserAsync();
        var (bob, bobUser) = await fixture.CreateLoggedInUserAsync();

        await alice.PutAsync("/api/me/profile", Body(name: "Alice", bio: "Alice bio"));

        var bobProfile = await Json(await bob.GetAsync("/api/me/profile"));
        Assert.Equal("Test User", bobProfile.GetProperty("displayName").GetString());
        Assert.NotEqual(aliceUser.Username, bobUser.Username);
        var alicePublic = await Json(await fixture.NewClient().GetAsync($"/api/profiles/{aliceUser.Username}"));
        Assert.Equal("Alice", alicePublic.GetProperty("displayName").GetString());
    }

    // ---------- Disziplinen ----------

    [DatabaseFact]
    public async Task The_discipline_list_is_public_and_data_driven()
    {
        var response = await fixture.NewClient().GetAsync("/api/disciplines");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = (await Json(response)).EnumerateArray().ToList();
        Assert.Equal(8, list.Count); // Architecture is hidden
        Assert.DoesNotContain(list, d => d.GetProperty("slug").GetString() == "architecture");
        Assert.Contains(list, d => d.GetProperty("slug").GetString() == "music-audio"
            && d.GetProperty("nameKey").GetString() == "disciplines.music-audio");
        Assert.Contains("max-age", response.Headers.CacheControl!.ToString());
    }
}
