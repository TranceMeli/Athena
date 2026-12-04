using System.Net;
using System.Text.Json;

namespace Athena.IntegrationTests;

public class SocialApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<Guid> CreateWork(TestClient client, string title, string visibility = "public")
    {
        var response = await client.PostAsync("/api/me/works", new { title, discipline = "photography", visibility });
        return (await Json(response)).GetProperty("work").GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateCollection(TestClient client, string visibility = "public")
    {
        var id = (await Json(await client.PostAsync("/api/me/collections", new { title = "Set", visibility }))).GetProperty("collection").GetProperty("id").GetGuid();
        var work = await CreateWork(client, "Member");
        await client.PutAsync($"/api/me/collections/{id}/works", new { workIds = new[] { work } });
        return id;
    }

    private static async Task<(Guid[] Works, Guid[] Collections)> Favorites(TestClient client)
    {
        var body = await Json(await client.GetAsync("/api/me/favorites"));
        return (body.GetProperty("workIds").EnumerateArray().Select(e => e.GetGuid()).ToArray(),
            body.GetProperty("collectionIds").EnumerateArray().Select(e => e.GetGuid()).ToArray());
    }

    [DatabaseFact]
    public async Task Favorites_and_follows_need_a_login()
    {
        var anonymous = fixture.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me/favorites")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync($"/api/me/favorites/works/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me/following")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync("/api/me/following/someone")).StatusCode);
    }

    [DatabaseFact]
    public async Task A_public_work_can_be_added_to_and_removed_from_the_favorites()
    {
        var (artist, _) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var work = await CreateWork(artist, "Lovely");

        Assert.Equal(HttpStatusCode.NoContent, (await fan.PutAsync($"/api/me/favorites/works/{work}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await fan.PutAsync($"/api/me/favorites/works/{work}")).StatusCode); // nochmals: nichts zu tun
        Assert.Equal([work], (await Favorites(fan)).Works);

        Assert.Equal(HttpStatusCode.NoContent, (await fan.DeleteAsync($"/api/me/favorites/works/{work}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await fan.DeleteAsync($"/api/me/favorites/works/{work}")).StatusCode);
        Assert.Empty((await Favorites(fan)).Works);
    }

    [DatabaseFact]
    public async Task Works_that_are_not_public_cannot_be_favorited()
    {
        var (artist, _) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var secret = await CreateWork(artist, "Secret", "private");
        var draft = await CreateWork(artist, "Draft", "draft");

        Assert.Equal(HttpStatusCode.NotFound, (await fan.PutAsync($"/api/me/favorites/works/{secret}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fan.PutAsync($"/api/me/favorites/works/{draft}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fan.PutAsync($"/api/me/favorites/works/{Guid.NewGuid()}")).StatusCode);
        Assert.Empty((await Favorites(fan)).Works);
    }

    [DatabaseFact]
    public async Task Collections_can_be_favorited_only_when_public()
    {
        var (artist, _) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var open = await CreateCollection(artist);
        var closed = await CreateCollection(artist, visibility: "private");

        Assert.Equal(HttpStatusCode.NoContent, (await fan.PutAsync($"/api/me/favorites/collections/{open}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fan.PutAsync($"/api/me/favorites/collections/{closed}")).StatusCode);
        Assert.Equal([open], (await Favorites(fan)).Collections);
        Assert.Equal(HttpStatusCode.NoContent, (await fan.DeleteAsync($"/api/me/favorites/collections/{open}")).StatusCode);
        Assert.Empty((await Favorites(fan)).Collections);
    }

    [DatabaseFact]
    public async Task Favorites_are_private_to_the_user()
    {
        var (artist, _) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var (stranger, _) = await fixture.CreateLoggedInUserAsync();
        var work = await CreateWork(artist, "Mine to keep");
        await fan.PutAsync($"/api/me/favorites/works/{work}");

        Assert.Empty((await Favorites(stranger)).Works);
        Assert.Empty((await Favorites(artist)).Works); // auch der Kuenstler erfaehrt nicht, wer sein Werk gemerkt hat
    }

    [DatabaseFact]
    public async Task A_favorite_that_becomes_private_is_no_longer_listed_by_discover()
    {
        var (artist, _) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var work = await CreateWork(artist, "Fading");
        await fan.PutAsync($"/api/me/favorites/works/{work}");
        await artist.PutAsync($"/api/me/works/{work}", new { title = "Fading", discipline = "photography", visibility = "private" });

        var listed = await Json(await fixture.NewClient().GetAsync($"/api/works?ids={work}"));

        Assert.Empty(listed.GetProperty("items").EnumerateArray());
    }

    // ---------- Folgen ----------

    [DatabaseFact]
    public async Task An_artist_can_be_followed_and_unfollowed()
    {
        var (artist, artistUser) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await fan.PutAsync($"/api/me/following/{artistUser.Username}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await fan.PutAsync($"/api/me/following/{artistUser.Username.ToUpperInvariant()}")).StatusCode);

        var following = await Json(await fan.GetAsync("/api/me/following"));
        Assert.Equal([artistUser.Username], following.EnumerateArray().Select(f => f.GetProperty("username").GetString()!));

        Assert.Equal(HttpStatusCode.NoContent, (await fan.DeleteAsync($"/api/me/following/{artistUser.Username}")).StatusCode);
        Assert.Empty((await Json(await fan.GetAsync("/api/me/following"))).EnumerateArray());
        Assert.Empty((await Json(await artist.GetAsync("/api/me/following"))).EnumerateArray()); // der Kuenstler folgt niemandem
    }

    [DatabaseFact]
    public async Task Nobody_can_follow_themselves_or_a_missing_artist()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();

        var own = await client.PutAsync($"/api/me/following/{user.Username}");
        var missing = await client.PutAsync("/api/me/following/nobody-by-that-name");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, own.StatusCode);
        Assert.Equal("cannot_follow_self", (await Json(own)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
