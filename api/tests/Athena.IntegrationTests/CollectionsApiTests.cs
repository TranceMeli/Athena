using System.Net;
using System.Text.Json;

namespace Athena.IntegrationTests;

public class CollectionsApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<Guid> CreateWork(TestClient client, string title, string visibility = "public")
    {
        var response = await client.PostAsync("/api/me/works", new { title, discipline = "photography", visibility, year = 2024 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("work").GetProperty("id").GetGuid();
    }

    private static async Task<(Guid Id, string Slug)> CreateCollection(
        TestClient client, string title = "Night walks", string kind = "collection", string visibility = "public", DateTimeOffset? publishAt = null)
    {
        var response = await client.PostAsync("/api/me/collections", new { kind, title, description = "A few evenings.", visibility, publishAt });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var collection = (await Json(response)).GetProperty("collection");
        return (collection.GetProperty("id").GetGuid(), collection.GetProperty("slug").GetString()!);
    }

    private static Task<HttpResponseMessage> SetWorks(TestClient client, Guid collectionId, params Guid[] workIds) =>
        client.PutAsync($"/api/me/collections/{collectionId}/works", new { workIds });

    private static string[] Titles(JsonElement works) => works.EnumerateArray().Select(w => w.GetProperty("title").GetString()!).ToArray();

    // ---------- Anlegen ----------

    [DatabaseFact]
    public async Task Collections_need_a_login()
    {
        var anonymous = fixture.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me/collections")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/me/collections", new { title = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync("/api/me/featured", new { workIds = Array.Empty<Guid>() })).StatusCode);
    }

    [DatabaseFact]
    public async Task A_new_collection_is_a_draft_with_a_slug_and_validates_its_input()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var created = await Json(await client.PostAsync("/api/me/collections", new { title = "Night Walks", kind = "series" }));
        Assert.Equal("night-walks", created.GetProperty("collection").GetProperty("slug").GetString());
        Assert.Equal("Series", created.GetProperty("collection").GetProperty("kind").GetString());
        Assert.Equal("Draft", created.GetProperty("visibility").GetString());

        var bad = await client.PostAsync("/api/me/collections", new { title = " ", kind = "album", visibility = "public", publishAt = DateTimeOffset.UtcNow.AddDays(1) });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var errors = (await Json(bad)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("title", out _));
        Assert.True(errors.TryGetProperty("kind", out _));
        Assert.True(errors.TryGetProperty("publishAt", out _));
    }

    [DatabaseFact]
    public async Task Collections_with_the_same_title_get_distinct_slugs_and_the_kind_cannot_change()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (first, firstSlug) = await CreateCollection(client, "Same");
        var (_, secondSlug) = await CreateCollection(client, "Same");

        Assert.Equal(["same", "same-2"], new[] { firstSlug, secondSlug });
        var changed = await client.PutAsync($"/api/me/collections/{first}", new { title = "Same", kind = "series", visibility = "draft" });
        Assert.Equal(HttpStatusCode.BadRequest, changed.StatusCode);
    }

    [DatabaseFact]
    public async Task Collections_of_other_users_cannot_be_touched()
    {
        var (owner, _) = await fixture.CreateLoggedInUserAsync();
        var (other, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateCollection(owner);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/me/collections/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsync($"/api/me/collections/{id}", new { title = "Hijack" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/me/collections/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetWorks(other, id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/me/collections/{id}/share-link")).StatusCode);
    }

    // ---------- Werke und Reihenfolge ----------

    [DatabaseFact]
    public async Task Works_are_kept_in_the_given_order_and_can_be_replaced()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var a = await CreateWork(client, "Work A");
        var b = await CreateWork(client, "Work B");
        var c = await CreateWork(client, "Work C");
        var (id, _) = await CreateCollection(client);

        var first = await Json(await SetWorks(client, id, c, a, b));
        Assert.Equal(["Work C", "Work A", "Work B"], Titles(first.GetProperty("collection").GetProperty("works")));

        var second = await Json(await SetWorks(client, id, b, c));
        Assert.Equal(["Work B", "Work C"], Titles(second.GetProperty("collection").GetProperty("works")));

        var list = await Json(await client.GetAsync("/api/me/collections"));
        Assert.Equal(2, list[0].GetProperty("collection").GetProperty("workCount").GetInt32());
    }

    [DatabaseFact]
    public async Task Only_own_existing_works_can_be_added_once()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (other, _) = await fixture.CreateLoggedInUserAsync();
        var mine = await CreateWork(client, "Mine");
        var theirs = await CreateWork(other, "Theirs");
        var (id, _) = await CreateCollection(client);

        Assert.Equal(HttpStatusCode.BadRequest, (await SetWorks(client, id, mine, theirs)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetWorks(client, id, mine, mine)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetWorks(client, id, Guid.NewGuid())).StatusCode);
    }

    // ---------- Sichtbarkeit ----------

    [DatabaseFact]
    public async Task Only_public_collections_with_public_works_are_visible_to_visitors()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var open = await CreateWork(client, "Open work", "public");
        var secret = await CreateWork(client, "Secret work", "private");
        var draft = await CreateWork(client, "Draft work", "draft");
        var (publicId, publicSlug) = await CreateCollection(client, "Public set");
        var (draftId, draftSlug) = await CreateCollection(client, "Hidden set", visibility: "draft");
        var (_, emptySlug) = await CreateCollection(client, "Empty set");
        await SetWorks(client, publicId, secret, open, draft);
        await SetWorks(client, draftId, open);
        var visitor = fixture.NewClient();

        var list = await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/collections"));
        Assert.Equal(["Public set"], list.EnumerateArray().Select(c => c.GetProperty("title").GetString()!));
        Assert.Equal(1, list[0].GetProperty("workCount").GetInt32());

        var detail = await visitor.GetAsync($"/api/profiles/{user.Username.ToUpperInvariant()}/collections/{publicSlug}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(["Open work"], Titles((await Json(detail)).GetProperty("works")));

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/collections/{draftSlug}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/profiles/{user.Username}/collections/{emptySlug}")).StatusCode); // direkt erreichbar, aber nicht gelistet
    }

    [DatabaseFact]
    public async Task A_scheduled_collection_appears_when_its_time_comes()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var work = await CreateWork(client, "Scheduled member");
        var (id, slug) = await CreateCollection(client, "Soon", visibility: "draft", publishAt: fixture.Time.GetUtcNow().AddMinutes(5));
        await SetWorks(client, id, work);
        var visitor = fixture.NewClient();
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/collections/{slug}")).StatusCode);

        fixture.Time.Advance(TimeSpan.FromMinutes(6));

        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/profiles/{user.Username}/collections/{slug}")).StatusCode);
    }

    [DatabaseFact]
    public async Task A_deleted_collection_disappears_and_its_share_link_stops_working()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var (id, slug) = await CreateCollection(client);
        var token = (await Json(await client.PostAsync($"/api/me/collections/{id}/share-link"))).GetProperty("token").GetString();
        var visitor = fixture.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/shared/collections/{token}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/me/collections/{id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/collections/{slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/collections/{token}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/me/collections/{id}")).StatusCode);
    }

    // ---------- Freundes-Link ----------

    [DatabaseFact]
    public async Task A_collection_link_shows_private_works_but_not_drafts_and_opens_each_work()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var open = await CreateWork(client, "Open piece", "public");
        var secret = await CreateWork(client, "Secret piece", "private");
        var draft = await CreateWork(client, "Draft piece", "draft");
        var (id, slug) = await CreateCollection(client, "Friends only", visibility: "private");
        await SetWorks(client, id, open, secret, draft);
        var created = await client.PostAsync($"/api/me/collections/{id}/share-link");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var token = (await Json(created)).GetProperty("token").GetString()!;
        Assert.Equal(43, token.Length);
        var visitor = fixture.NewClient();

        var shared = await visitor.GetAsync($"/api/shared/collections/{token}");
        Assert.Equal(HttpStatusCode.OK, shared.StatusCode);
        Assert.Equal("no-store", shared.Headers.CacheControl!.ToString());
        Assert.Contains("noindex", shared.Headers.GetValues("X-Robots-Tag").Single());
        Assert.Equal(["Open piece", "Secret piece"], Titles((await Json(shared)).GetProperty("works")));

        // Das private Werk ist ueber die Sammlung ansehbar, ein Entwurf nicht, und die normale Adresse bleibt zu.
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/shared/collections/{token}/works/secret-piece")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/collections/{token}/works/draft-piece")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/secret-piece")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/collections/{slug}")).StatusCode);
    }

    [DatabaseFact]
    public async Task Share_links_can_be_replaced_and_revoked()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateCollection(client, visibility: "private");
        var visitor = fixture.NewClient();
        var first = (await Json(await client.PostAsync($"/api/me/collections/{id}/share-link"))).GetProperty("token").GetString();
        var second = (await Json(await client.PostAsync($"/api/me/collections/{id}/share-link"))).GetProperty("token").GetString();

        Assert.NotEqual(first, second);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/collections/{first}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/shared/collections/{second}")).StatusCode);
        Assert.NotEqual(JsonValueKind.Null, (await Json(await client.GetAsync($"/api/me/collections/{id}"))).GetProperty("shareLink").ValueKind);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/me/collections/{id}/share-link")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/collections/{second}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync("/api/shared/collections/not-a-token")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/me/collections/{id}/share-link", new { expiresInDays = 400 })).StatusCode);
    }

    [DatabaseFact]
    public async Task A_share_link_can_expire()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateCollection(client, visibility: "private");
        var token = (await Json(await client.PostAsync($"/api/me/collections/{id}/share-link", new { expiresInDays = 1 }))).GetProperty("token").GetString();
        var visitor = fixture.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/shared/collections/{token}")).StatusCode);

        fixture.Time.Advance(TimeSpan.FromDays(2));

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/collections/{token}")).StatusCode);
    }

    // ---------- Serien ----------

    [DatabaseFact]
    public async Task A_work_belongs_to_at_most_one_series_but_can_be_in_many_collections()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var work = await CreateWork(client, "Shared piece");
        var (seriesA, _) = await CreateCollection(client, "Series A", "series");
        var (seriesB, _) = await CreateCollection(client, "Series B", "series");
        var (collection, _) = await CreateCollection(client, "Collection", "collection");
        Assert.Equal(HttpStatusCode.OK, (await SetWorks(client, seriesA, work)).StatusCode);

        var clash = await SetWorks(client, seriesB, work);

        Assert.Equal(HttpStatusCode.BadRequest, clash.StatusCode);
        Assert.Contains("Series A", (await Json(clash)).GetProperty("errors").GetProperty("workIds")[0].GetString());
        Assert.Equal(HttpStatusCode.OK, (await SetWorks(client, collection, work)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetWorks(client, seriesA, work)).StatusCode); // erneutes Speichern derselben Serie ist erlaubt
    }

    [DatabaseFact]
    public async Task Works_in_a_public_series_know_their_position_and_neighbours()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var one = await CreateWork(client, "Part one");
        var hidden = await CreateWork(client, "Hidden part", "private");
        var two = await CreateWork(client, "Part two");
        var three = await CreateWork(client, "Part three");
        var (id, slug) = await CreateCollection(client, "The series", "series");
        await SetWorks(client, id, one, hidden, two, three);
        var visitor = fixture.NewClient();

        var middle = await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/works/part-two"));
        var series = middle.GetProperty("series");

        Assert.Equal("The series", series.GetProperty("title").GetString());
        Assert.Equal(slug, series.GetProperty("slug").GetString());
        Assert.Equal((2, 3), (series.GetProperty("position").GetInt32(), series.GetProperty("total").GetInt32())); // das private Werk zaehlt nicht
        Assert.Equal("part-one", series.GetProperty("previous").GetProperty("slug").GetString());
        Assert.Equal("part-three", series.GetProperty("next").GetProperty("slug").GetString());

        var first = (await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/works/part-one"))).GetProperty("series");
        Assert.Equal(JsonValueKind.Null, first.GetProperty("previous").ValueKind);
    }

    [DatabaseFact]
    public async Task A_series_that_is_not_public_shows_no_navigation()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var one = await CreateWork(client, "Solo one");
        var two = await CreateWork(client, "Solo two");
        var (id, _) = await CreateCollection(client, "Private series", "series", visibility: "private");
        await SetWorks(client, id, one, two);

        var detail = await Json(await fixture.NewClient().GetAsync($"/api/profiles/{user.Username}/works/solo-one"));

        Assert.Equal(JsonValueKind.Null, detail.GetProperty("series").ValueKind);
    }

    [DatabaseFact]
    public async Task A_work_never_gets_a_slug_that_is_reserved_for_collections()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await client.PostAsync("/api/me/works", new { title = "C", discipline = "photography", visibility = "draft" });

        Assert.Equal("c-2", (await Json(response)).GetProperty("work").GetProperty("slug").GetString());
    }

    // ---------- Highlights ----------

    [DatabaseFact]
    public async Task Up_to_three_works_can_be_highlights_in_a_chosen_order()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var a = await CreateWork(client, "High A");
        var b = await CreateWork(client, "High B");
        var c = await CreateWork(client, "High C");
        var d = await CreateWork(client, "High D");

        var set = await client.PutAsync("/api/me/featured", new { workIds = new[] { c, a, b } });
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);

        var list = await Json(await fixture.NewClient().GetAsync($"/api/profiles/{user.Username}/works"));
        var orders = list.EnumerateArray().ToDictionary(w => w.GetProperty("title").GetString()!, w => w.GetProperty("featuredOrder"));
        Assert.Equal(1, orders["High C"].GetInt32());
        Assert.Equal(2, orders["High A"].GetInt32());
        Assert.Equal(3, orders["High B"].GetInt32());
        Assert.Equal(JsonValueKind.Null, orders["High D"].ValueKind);

        // Ersetzen: die alten verlieren ihren Platz.
        await client.PutAsync("/api/me/featured", new { workIds = new[] { d } });
        var after = await Json(await client.GetAsync($"/api/me/works/{d}"));
        Assert.Equal(1, after.GetProperty("featuredOrder").GetInt32());
        var oldOne = await Json(await client.GetAsync($"/api/me/works/{c}"));
        Assert.Equal(JsonValueKind.Null, oldOne.GetProperty("featuredOrder").ValueKind);
    }

    [DatabaseFact]
    public async Task Highlights_are_limited_and_must_be_own_works()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (other, _) = await fixture.CreateLoggedInUserAsync();
        var mine = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            mine.Add(await CreateWork(client, $"Own {i}"));
        }

        var theirs = await CreateWork(other, "Theirs");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync("/api/me/featured", new { workIds = mine.ToArray() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync("/api/me/featured", new { workIds = new[] { theirs } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync("/api/me/featured", new { workIds = new[] { mine[0], mine[0] } })).StatusCode);
    }

    [DatabaseFact]
    public async Task Deleting_a_highlight_frees_its_place()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var a = await CreateWork(client, "Soon gone");
        var b = await CreateWork(client, "Stays");
        await client.PutAsync("/api/me/featured", new { workIds = new[] { a, b } });

        await client.DeleteAsync($"/api/me/works/{a}");
        var set = await client.PutAsync("/api/me/featured", new { workIds = new[] { b } });

        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
    }

    // ---------- Entdecken nach Ids und Kuenstlern ----------

    [DatabaseFact]
    public async Task Discover_can_be_narrowed_to_ids_and_artists_but_stays_public_only()
    {
        var (a, userA) = await fixture.CreateLoggedInUserAsync();
        var (b, userB) = await fixture.CreateLoggedInUserAsync();
        var openA = await CreateWork(a, "Pick me A");
        var secretA = await CreateWork(a, "Never shown", "private");
        await CreateWork(b, "Pick me B");
        var visitor = fixture.NewClient();

        var byIds = await Json(await visitor.GetAsync($"/api/works?ids={openA},{secretA}"));
        Assert.Equal(["Pick me A"], byIds.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!));

        var byAuthor = await Json(await visitor.GetAsync($"/api/works?authors={userB.Username}"));
        Assert.Equal(["Pick me B"], byAuthor.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!));

        var both = await Json(await visitor.GetAsync($"/api/works?authors={userA.Username},{userB.Username}"));
        Assert.Equal(2, both.GetProperty("items").GetArrayLength());
        var none = await Json(await visitor.GetAsync("/api/works?authors=nobody-by-that-name"));
        Assert.Empty(none.GetProperty("items").EnumerateArray());
    }

    [DatabaseFact]
    public async Task Collections_can_be_looked_up_by_id_when_public_and_not_empty()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var work = await CreateWork(client, "Member");
        var (shown, _) = await CreateCollection(client, "Shown");
        var (empty, _) = await CreateCollection(client, "Empty");
        var (hidden, _) = await CreateCollection(client, "Hidden", visibility: "private");
        await SetWorks(client, shown, work);
        await SetWorks(client, hidden, work);

        var result = await Json(await fixture.NewClient().GetAsync($"/api/collections?ids={shown},{empty},{hidden}"));

        Assert.Equal(["Shown"], result.EnumerateArray().Select(c => c.GetProperty("title").GetString()!));
        Assert.Equal(1, result[0].GetProperty("workCount").GetInt32());
    }
}
