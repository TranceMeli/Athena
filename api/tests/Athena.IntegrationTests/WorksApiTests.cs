using System.Net;
using System.Text.Json;
using Athena.Api.Features.Works;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Athena.IntegrationTests;

public class WorksApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> Code(HttpResponseMessage response) =>
        (await Json(response)).TryGetProperty("code", out var code) ? code.GetString() : null;

    private static object Body(
        string title = "Blue Hour",
        string visibility = "draft",
        string discipline = "photography",
        DateTimeOffset? publishAt = null,
        int? year = 2024,
        string[]? tags = null) => new
        {
            title,
            description = "A series of night photographs.",
            discipline,
            year,
            medium = "Film",
            tags = tags ?? ["night", "city"],
            visibility,
            publishAt,
        };

    /// <summary>Legt ein Werk an und gibt seine Id (und den Slug) zurueck.</summary>
    private static async Task<(Guid Id, string Slug)> CreateWork(TestClient client, object? body = null)
    {
        var response = await client.PostAsync("/api/me/works", body ?? Body());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var work = (await Json(response)).GetProperty("work");
        return (work.GetProperty("id").GetGuid(), work.GetProperty("slug").GetString()!);
    }

    private static Task<HttpResponseMessage> UploadImage(TestClient client, Guid workId, byte[]? data = null) =>
        client.PostFileAsync($"/api/me/works/{workId}/images", "file", "work.png", "image/png", data ?? TestImages.Png(600, 400));

    private string DirectoryOf(string url)
    {
        var key = url["/api/media/".Length..];
        return Path.GetDirectoryName(Path.Combine(fixture.MediaDirectory, key))!;
    }

    // ---------- Anlegen und Bearbeiten ----------

    [DatabaseFact]
    public async Task Own_works_require_login()
    {
        var anonymous = fixture.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me/works")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/me/works", Body())).StatusCode);
    }

    [DatabaseFact]
    public async Task A_new_work_is_a_draft_with_a_slug_from_its_title()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await client.PostAsync("/api/me/works", Body(title: "Blue Hour"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await Json(response);
        var work = created.GetProperty("work");
        Assert.Equal("blue-hour", work.GetProperty("slug").GetString());
        Assert.Equal("Draft", created.GetProperty("visibility").GetString());
        Assert.False(created.GetProperty("isLive").GetBoolean());
        Assert.Equal("photography", work.GetProperty("discipline").GetProperty("slug").GetString());
        Assert.Equal(["night", "city"], work.GetProperty("tags").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal(JsonValueKind.Null, created.GetProperty("shareLink").ValueKind);
    }

    [DatabaseFact]
    public async Task Works_with_the_same_title_get_distinct_slugs()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var first = await CreateWork(client);
        var second = await CreateWork(client);
        var third = await CreateWork(client);

        Assert.Equal(["blue-hour", "blue-hour-2", "blue-hour-3"], new[] { first.Slug, second.Slug, third.Slug });
    }

    [DatabaseFact]
    public async Task Invalid_input_is_reported_per_field()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await client.PostAsync("/api/me/works", Body(title: " ", discipline: "no-such-discipline"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("title", out _));

        var unknown = await client.PostAsync("/api/me/works", Body(discipline: "no-such-discipline"));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.True((await Json(unknown)).GetProperty("errors").TryGetProperty("discipline", out _));
    }

    [DatabaseFact]
    public async Task Updating_changes_the_fields_but_keeps_the_slug()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, slug) = await CreateWork(client, Body(visibility: "public")); // einmal oeffentlich: die Adresse bleibt

        var response = await client.PutAsync($"/api/me/works/{id}", Body(title: "Completely New Title", discipline: "digital-art", year: 2023, tags: ["x"]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var work = (await Json(response)).GetProperty("work");
        Assert.Equal("Completely New Title", work.GetProperty("title").GetString());
        Assert.Equal(slug, work.GetProperty("slug").GetString());
        Assert.Equal("digital-art", work.GetProperty("discipline").GetProperty("slug").GetString());
        Assert.Equal(2023, work.GetProperty("year").GetInt32());
    }

    [DatabaseFact]
    public async Task Works_of_other_users_cannot_be_read_changed_or_deleted()
    {
        var (owner, _) = await fixture.CreateLoggedInUserAsync();
        var (other, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(owner);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/me/works/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsync($"/api/me/works/{id}", Body(title: "Hijacked"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/me/works/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadImage(other, id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/me/works/{id}/share-link")).StatusCode);

        var mine = await Json(await owner.GetAsync($"/api/me/works/{id}"));
        Assert.Equal("Blue Hour", mine.GetProperty("work").GetProperty("title").GetString());
        Assert.Empty((await Json(await other.GetAsync("/api/me/works"))).EnumerateArray());
    }

    // ---------- Sichtbarkeit ----------

    [DatabaseFact]
    public async Task Drafts_and_private_works_are_not_public_but_public_works_are()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var draft = await CreateWork(client, Body(title: "Draft Work", visibility: "draft"));
        var secret = await CreateWork(client, Body(title: "Private Work", visibility: "private"));
        var open = await CreateWork(client, Body(title: "Public Work", visibility: "public"));
        var visitor = fixture.NewClient();

        var list = await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/works"));
        Assert.Equal(["public-work"], list.EnumerateArray().Select(w => w.GetProperty("slug").GetString()));

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/{draft.Slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/{secret.Slug}")).StatusCode);

        var detail = await visitor.GetAsync($"/api/profiles/{user.Username.ToUpperInvariant()}/works/{open.Slug}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var body = await Json(detail);
        Assert.Equal("Public Work", body.GetProperty("title").GetString());
        Assert.Equal(user.Username, body.GetProperty("author").GetProperty("username").GetString());

        // Der Besitzer sieht alle drei in seiner Liste.
        var own = await Json(await client.GetAsync("/api/me/works"));
        Assert.Equal(3, own.GetArrayLength());
    }

    [DatabaseFact]
    public async Task A_scheduled_draft_becomes_public_when_its_time_comes()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var publishAt = fixture.Time.GetUtcNow().AddMinutes(5);
        var (id, slug) = await CreateWork(client, Body(title: "Scheduled", visibility: "draft", publishAt: publishAt));
        var visitor = fixture.NewClient();

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/{slug}")).StatusCode);
        var before = await Json(await client.GetAsync($"/api/me/works/{id}"));
        Assert.False(before.GetProperty("isLive").GetBoolean());

        fixture.Time.Advance(TimeSpan.FromMinutes(6));

        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/{slug}")).StatusCode);
        var list = await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/works"));
        Assert.Single(list.EnumerateArray());
    }

    [DatabaseFact]
    public async Task A_publication_date_needs_a_draft_and_must_be_in_the_future()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var now = fixture.Time.GetUtcNow();

        var forPublic = await client.PostAsync("/api/me/works", Body(visibility: "public", publishAt: now.AddDays(1)));
        var inPast = await client.PostAsync("/api/me/works", Body(visibility: "draft", publishAt: now.AddDays(-1)));

        Assert.Equal(HttpStatusCode.BadRequest, forPublic.StatusCode);
        Assert.True((await Json(forPublic)).GetProperty("errors").TryGetProperty("publishAt", out _));
        Assert.Equal(HttpStatusCode.BadRequest, inPast.StatusCode);
    }

    [DatabaseFact]
    public async Task Making_a_work_private_hides_it_again()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var (id, slug) = await CreateWork(client, Body(visibility: "public"));
        var visitor = fixture.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/{slug}")).StatusCode);

        await client.PutAsync($"/api/me/works/{id}", Body(visibility: "private"));

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/{slug}")).StatusCode);
    }

    [DatabaseFact]
    public async Task A_deleted_work_disappears_everywhere_and_its_share_link_stops_working()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var (id, slug) = await CreateWork(client, Body(visibility: "public"));
        var token = (await Json(await client.PostAsync($"/api/me/works/{id}/share-link"))).GetProperty("token").GetString();
        var visitor = fixture.NewClient();

        var delete = await client.DeleteAsync($"/api/me/works/{id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/{slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/{token}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/me/works/{id}")).StatusCode);
        Assert.Empty((await Json(await client.GetAsync("/api/me/works"))).EnumerateArray());
    }

    // ---------- Bilder ----------

    [DatabaseFact]
    public async Task Work_images_keep_the_aspect_ratio_and_the_first_one_is_the_cover()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var (id, slug) = await CreateWork(client, Body(visibility: "public"));

        var first = await UploadImage(client, id, TestImages.Png(1800, 1200));
        var second = await UploadImage(client, id, TestImages.Png(500, 800));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var variants = (await Json(first)).GetProperty("image").GetProperty("variants");
        Assert.Equal((960, 640), (variants.GetProperty("m").GetProperty("width").GetInt32(), variants.GetProperty("m").GetProperty("height").GetInt32()));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var visitor = fixture.NewClient();
        var list = await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/works"));
        var cover = list[0].GetProperty("cover");
        Assert.Equal((await Json(first)).GetProperty("id").GetGuid(), cover.GetProperty("id").GetGuid());

        var detail = await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/works/{slug}"));
        Assert.Equal(2, detail.GetProperty("images").GetArrayLength());
        var url = cover.GetProperty("image").GetProperty("variants").GetProperty("m").GetProperty("url").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync(url)).StatusCode);
    }

    [DatabaseFact]
    public async Task Images_can_be_reordered_described_and_removed()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(client);
        var a = (await Json(await UploadImage(client, id))).GetProperty("id").GetGuid();
        var b = (await Json(await UploadImage(client, id, TestImages.Png(700, 500)))).GetProperty("id").GetGuid();

        var reorder = await client.PutAsync($"/api/me/works/{id}/images/order", new { imageIds = new[] { b, a } });
        var alt = await client.PutAsync($"/api/me/works/{id}/images/{b}", new { altText = "  A red door at night " });

        Assert.Equal(HttpStatusCode.NoContent, reorder.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, alt.StatusCode);
        var images = (await Json(await client.GetAsync($"/api/me/works/{id}"))).GetProperty("work").GetProperty("images");
        Assert.Equal([b, a], images.EnumerateArray().Select(i => i.GetProperty("id").GetGuid()));
        Assert.Equal("A red door at night", images[0].GetProperty("altText").GetString());

        var url = images[1].GetProperty("image").GetProperty("variants").GetProperty("m").GetProperty("url").GetString()!;
        var directory = DirectoryOf(url);
        Assert.True(Directory.Exists(directory));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/me/works/{id}/images/{a}")).StatusCode);

        Assert.False(Directory.Exists(directory), "Dateien des gelöschten Bildes sollten entfernt sein");
        var remaining = (await Json(await client.GetAsync($"/api/me/works/{id}"))).GetProperty("work").GetProperty("images");
        Assert.Single(remaining.EnumerateArray());
    }

    [DatabaseFact]
    public async Task Reordering_needs_every_image_exactly_once()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(client);
        var a = (await Json(await UploadImage(client, id))).GetProperty("id").GetGuid();
        await UploadImage(client, id);

        var response = await client.PutAsync($"/api/me/works/{id}/images/order", new { imageIds = new[] { a } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [DatabaseFact]
    public async Task A_work_has_at_most_ten_images()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(client);
        var png = TestImages.Png(300, 300);
        for (var i = 0; i < WorkValidation.MaxImages; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await UploadImage(client, id, png)).StatusCode);
        }

        var eleventh = await UploadImage(client, id, png);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, eleventh.StatusCode);
        Assert.Equal("too_many_images", await Code(eleventh));
    }

    [DatabaseFact]
    public async Task Files_that_are_not_images_are_rejected_for_works()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(client);

        var response = await UploadImage(client, id, "<script>alert(1)</script>"u8.ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("image_unsupported", await Code(response));
    }

    // ---------- Freundes-Link ----------

    [DatabaseFact]
    public async Task A_share_link_shows_a_private_work_view_only_and_not_indexable()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var (id, slug) = await CreateWork(client, Body(title: "Secret Sketch", visibility: "private"));
        await UploadImage(client, id);

        var created = await client.PostAsync($"/api/me/works/{id}/share-link");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var token = (await Json(created)).GetProperty("token").GetString()!;
        Assert.Equal(43, token.Length);

        var visitor = fixture.NewClient();
        var shared = await visitor.GetAsync($"/api/shared/{token}");
        Assert.Equal(HttpStatusCode.OK, shared.StatusCode);
        Assert.Equal("no-store", shared.Headers.CacheControl!.ToString());
        Assert.Contains("noindex", shared.Headers.GetValues("X-Robots-Tag").Single());
        Assert.Equal("no-referrer", shared.Headers.GetValues("Referrer-Policy").Single());
        var body = await Json(shared);
        Assert.Equal("Secret Sketch", body.GetProperty("title").GetString());
        Assert.Equal(1, body.GetProperty("images").GetArrayLength());

        // Das Werk bleibt auf der normalen Adresse unsichtbar.
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/profiles/{user.Username}/works/{slug}")).StatusCode);

        // Der Besitzer sieht, dass ein Link aktiv ist, aber nie das Token selbst.
        var own = await Json(await client.GetAsync($"/api/me/works/{id}"));
        Assert.NotEqual(JsonValueKind.Null, own.GetProperty("shareLink").ValueKind);
        Assert.DoesNotContain(token, await (await client.GetAsync($"/api/me/works/{id}")).Content.ReadAsStringAsync());
    }

    [DatabaseFact]
    public async Task Only_the_hash_of_the_token_is_stored()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(client);
        var token = (await Json(await client.PostAsync($"/api/me/works/{id}/share-link"))).GetProperty("token").GetString()!;

        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AthenaDbContext>();
        var stored = await db.WorkShareLinks.AsNoTracking().Where(l => l.WorkId == id).Select(l => l.TokenHash).ToListAsync();

        Assert.Single(stored);
        Assert.NotEqual(token, stored[0]);
        Assert.Equal(WorkEndpoints.HashToken(token), stored[0]);
    }

    [DatabaseFact]
    public async Task Revoking_or_replacing_a_share_link_stops_the_old_one()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(client, Body(visibility: "private"));
        var visitor = fixture.NewClient();
        var first = (await Json(await client.PostAsync($"/api/me/works/{id}/share-link"))).GetProperty("token").GetString();
        var second = (await Json(await client.PostAsync($"/api/me/works/{id}/share-link"))).GetProperty("token").GetString();

        Assert.NotEqual(first, second);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/{first}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/shared/{second}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/me/works/{id}/share-link")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/{second}")).StatusCode);
        var own = await Json(await client.GetAsync($"/api/me/works/{id}"));
        Assert.Equal(JsonValueKind.Null, own.GetProperty("shareLink").ValueKind);
    }

    [DatabaseFact]
    public async Task A_share_link_can_expire()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(client, Body(visibility: "private"));
        var created = await client.PostAsync($"/api/me/works/{id}/share-link", new { expiresInDays = 1 });
        var token = (await Json(created)).GetProperty("token").GetString();
        var visitor = fixture.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/api/shared/{token}")).StatusCode);

        fixture.Time.Advance(TimeSpan.FromDays(2));

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/{token}")).StatusCode);
    }

    [DatabaseFact]
    public async Task Unknown_or_malformed_share_tokens_are_not_found()
    {
        var visitor = fixture.NewClient();

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync("/api/shared/not-a-token")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/shared/{new string('a', 43)}")).StatusCode);
    }

    [DatabaseFact]
    public async Task Share_link_expiry_must_be_reasonable()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, _) = await CreateWork(client);

        var response = await client.PostAsync($"/api/me/works/{id}/share-link", new { expiresInDays = 400 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Slug und Titel ----------

    [DatabaseFact]
    public async Task The_slug_follows_the_title_until_the_work_has_been_public()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (id, first) = await CreateWork(client, Body(title: "Untitled work"));
        Assert.Equal("untitled-work", first);

        var renamed = await Json(await client.PutAsync($"/api/me/works/{id}", Body(title: "Blue Hour")));
        Assert.Equal("blue-hour", renamed.GetProperty("work").GetProperty("slug").GetString());

        await client.PutAsync($"/api/me/works/{id}", Body(title: "Blue Hour", visibility: "public"));
        var afterPublic = await Json(await client.PutAsync($"/api/me/works/{id}", Body(title: "Renamed later", visibility: "private")));

        Assert.Equal("blue-hour", afterPublic.GetProperty("work").GetProperty("slug").GetString()); // Adresse bleibt stabil
        Assert.Equal("Renamed later", afterPublic.GetProperty("work").GetProperty("title").GetString());
    }

    [DatabaseFact]
    public async Task A_retitled_slug_never_collides_with_another_work()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        await CreateWork(client, Body(title: "Alpha"));
        var (id, _) = await CreateWork(client, Body(title: "Untitled work"));

        var renamed = await Json(await client.PutAsync($"/api/me/works/{id}", Body(title: "Alpha")));

        Assert.Equal("alpha-2", renamed.GetProperty("work").GetProperty("slug").GetString());
    }

    [DatabaseFact]
    public async Task Saving_without_a_title_change_keeps_the_slug_and_a_scheduled_work_keeps_its_address()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var publishAt = fixture.Time.GetUtcNow().AddDays(2);
        var (id, slug) = await CreateWork(client, Body(title: "Soon", publishAt: publishAt));

        var same = await Json(await client.PutAsync($"/api/me/works/{id}", Body(title: "Soon", publishAt: publishAt)));
        var retitled = await Json(await client.PutAsync($"/api/me/works/{id}", Body(title: "Much later", publishAt: publishAt)));

        Assert.Equal(slug, same.GetProperty("work").GetProperty("slug").GetString());
        Assert.Equal(slug, retitled.GetProperty("work").GetProperty("slug").GetString()); // geplant gilt als veroeffentlicht
    }
}
