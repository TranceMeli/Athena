using System.Net;
using System.Text.Json;
using Athena.Api.Features.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Athena.IntegrationTests;

public class ConversationsApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string> CreateWork(TestClient client, string title, string visibility = "public")
    {
        var response = await client.PostAsync("/api/me/works", new { title, discipline = "photography", visibility });
        return (await Json(response)).GetProperty("work").GetProperty("slug").GetString()!;
    }

    private static async Task<Guid> Comment(TestClient client, string path, string body, Guid? parent = null)
    {
        var response = await client.PostAsync(path, new { body, parentId = parent });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> List(TestClient client, string path) => await Json(await client.GetAsync(path));

    [DatabaseFact]
    public async Task Commenting_needs_a_login_but_reading_does_not()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var slug = await CreateWork(artist, "Open");
        var anonymous = fixture.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/profiles/{user.Username}/works/{slug}/comments", new { body = "Hello" })).StatusCode);
        var list = await List(anonymous, $"/api/profiles/{user.Username}/works/{slug}/comments");
        Assert.True(list.GetProperty("enabled").GetBoolean());
        Assert.Equal(0, list.GetProperty("items").GetArrayLength());
    }

    [DatabaseFact]
    public async Task A_comment_with_a_reply_shows_up_for_everyone_and_marks_the_authors_own()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var (fan, fanUser) = await fixture.CreateLoggedInUserAsync();
        var slug = await CreateWork(artist, "Open");
        var path = $"/api/profiles/{user.Username}/works/{slug}/comments";

        var first = await Comment(fan, path, "  Lovely light!  ");
        await Comment(artist, path, "Thank you.", first);

        var asFan = await List(fan, path);
        var item = asFan.GetProperty("items")[0];
        Assert.Equal("Lovely light!", item.GetProperty("body").GetString());
        Assert.Equal(fanUser.Username, item.GetProperty("authorUsername").GetString());
        Assert.True(item.GetProperty("mine").GetBoolean());
        Assert.Equal("Thank you.", item.GetProperty("replies")[0].GetProperty("body").GetString());
        Assert.False(item.GetProperty("replies")[0].GetProperty("mine").GetBoolean());

        var anonymous = await List(fixture.NewClient(), path);
        Assert.False(anonymous.GetProperty("items")[0].GetProperty("mine").GetBoolean());
    }

    [DatabaseFact]
    public async Task Comments_on_a_profile_are_separate_from_comments_on_works()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var slug = await CreateWork(artist, "Open");

        await Comment(fan, $"/api/profiles/{user.Username}/comments", "Hello profile");
        Assert.Equal(1, (await List(fan, $"/api/profiles/{user.Username}/comments")).GetProperty("items").GetArrayLength());
        Assert.Equal(0, (await List(fan, $"/api/profiles/{user.Username}/works/{slug}/comments")).GetProperty("items").GetArrayLength());
    }

    [DatabaseFact]
    public async Task Replies_go_one_level_deep_only_and_text_is_validated()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var path = $"/api/profiles/{user.Username}/comments";
        var top = await Comment(fan, path, "Top");
        var reply = await Comment(artist, path, "Reply", top);

        var nested = await fan.PostAsync(path, new { body = "Too deep", parentId = reply });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, nested.StatusCode);
        Assert.Equal("invalid_parent", (await Json(nested)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await fan.PostAsync(path, new { body = "   " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await fan.PostAsync(path, new { body = new string('x', 2001) })).StatusCode);
    }

    [DatabaseFact]
    public async Task Comments_can_be_turned_off_and_unreleased_works_cannot_be_commented_on()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var secret = await CreateWork(artist, "Secret", "private");

        Assert.Equal(HttpStatusCode.NotFound, (await fan.PostAsync($"/api/profiles/{user.Username}/works/{secret}/comments", new { body = "Hi" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fan.GetAsync($"/api/profiles/{user.Username}/works/{secret}/comments")).StatusCode);

        var profile = await Json(await artist.GetAsync("/api/me/profile"));
        Assert.True((await artist.PutAsync("/api/me/profile", new
        {
            displayName = profile.GetProperty("displayName").GetString(),
            bio = "",
            commentsEnabled = false,
            links = Array.Empty<object>(),
        })).IsSuccessStatusCode);

        var off = await fan.PostAsync($"/api/profiles/{user.Username}/comments", new { body = "Hi" });
        Assert.Equal(HttpStatusCode.Forbidden, off.StatusCode);
        Assert.Equal("comments_disabled", (await Json(off)).GetProperty("code").GetString());
        Assert.False((await List(fan, $"/api/profiles/{user.Username}/comments")).GetProperty("enabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task Authors_edit_and_delete_and_artists_hide_and_delete()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var (stranger, _) = await fixture.CreateLoggedInUserAsync();
        var path = $"/api/profiles/{user.Username}/comments";
        var mine = await Comment(fan, path, "First draft");

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync($"/api/me/comments/{mine}", new { body = "Hijack" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/me/comments/{mine}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync($"/api/me/comments/{mine}/hidden", new { hidden = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await fan.PutAsync($"/api/me/comments/{mine}", new { body = "Second draft" })).StatusCode);
        var edited = (await List(fan, path)).GetProperty("items")[0];
        Assert.Equal("Second draft", edited.GetProperty("body").GetString());
        Assert.NotEqual(JsonValueKind.Null, edited.GetProperty("editedAt").ValueKind);

        // Der Kuenstler blendet aus: fuer Besucher weg, wieder einblendbar.
        Assert.Equal(HttpStatusCode.NoContent, (await artist.PutAsync($"/api/me/comments/{mine}/hidden", new { hidden = true })).StatusCode);
        Assert.Equal(0, (await List(stranger, path)).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await artist.PutAsync($"/api/me/comments/{mine}/hidden", new { hidden = false })).StatusCode);
        Assert.Equal(1, (await List(stranger, path)).GetProperty("items").GetArrayLength());

        // Eine geloeschte Wurzel mit Antwort bleibt als Platzhalter ohne Text und Namen; ohne Antwort verschwindet sie.
        await Comment(artist, path, "Answer", mine);
        Assert.Equal(HttpStatusCode.NoContent, (await fan.DeleteAsync($"/api/me/comments/{mine}")).StatusCode);
        var placeholder = (await List(stranger, path)).GetProperty("items")[0];
        Assert.True(placeholder.GetProperty("deleted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, placeholder.GetProperty("body").ValueKind);
        Assert.Equal(JsonValueKind.Null, placeholder.GetProperty("authorUsername").ValueKind);
        Assert.Equal("Answer", placeholder.GetProperty("replies")[0].GetProperty("body").GetString());

        var lone = await Comment(fan, path, "Alone");
        Assert.Equal(HttpStatusCode.NoContent, (await artist.DeleteAsync($"/api/me/comments/{lone}")).StatusCode); // Besitzer darf loeschen
        Assert.Equal(1, (await List(stranger, path)).GetProperty("items").GetArrayLength());
    }

    [DatabaseFact]
    public async Task The_artists_inbox_counts_new_comments_until_seen()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var (fan, fanUser) = await fixture.CreateLoggedInUserAsync();
        var slug = await CreateWork(artist, "Open");
        await Comment(fan, $"/api/profiles/{user.Username}/works/{slug}/comments", "Nice");
        await Comment(artist, $"/api/profiles/{user.Username}/comments", "My own note"); // eigener Kommentar ist nie neu

        var inbox = await Json(await artist.GetAsync("/api/me/comments/inbox"));
        Assert.Equal(1, inbox.GetProperty("unseen").GetInt32());
        var fromFan = inbox.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("body").GetString() == "Nice");
        Assert.Equal(fanUser.Username, fromFan.GetProperty("authorUsername").GetString());
        Assert.Equal("Open", fromFan.GetProperty("workTitle").GetString());
        Assert.Equal(slug, fromFan.GetProperty("workSlug").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await artist.PostAsync("/api/me/comments/inbox/seen")).StatusCode);
        Assert.Equal(0, (await Json(await artist.GetAsync("/api/me/comments/inbox"))).GetProperty("unseen").GetInt32());
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.NewClient().GetAsync("/api/me/comments/inbox")).StatusCode);
    }

    [DatabaseFact]
    public async Task Reports_reach_the_admin_who_can_hide_delete_or_dismiss()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var (reporter, _) = await fixture.CreateLoggedInUserAsync();
        var path = $"/api/profiles/{user.Username}/comments";
        var rude = await Comment(fan, path, "Rude words");

        Assert.Equal(HttpStatusCode.NotFound, (await fan.PostAsync($"/api/me/comments/{rude}/report", new { reason = "Self" })).StatusCode); // nicht den eigenen
        Assert.Equal(HttpStatusCode.BadRequest, (await reporter.PostAsync($"/api/me/comments/{rude}/report", new { reason = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await reporter.PostAsync($"/api/me/comments/{rude}/report", new { reason = "Insulting" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await reporter.PostAsync($"/api/me/comments/{rude}/report", new { reason = "Insulting" })).StatusCode); // doppelt: nichts

        Assert.Equal(HttpStatusCode.Forbidden, (await reporter.GetAsync("/api/admin/reports")).StatusCode);

        var (admin, adminUser) = await fixture.CreateLoggedInUserAsync();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(adminUser.Id.ToString()))!, "Admin")).Succeeded);
        }

        var adminClient = fixture.NewClient();
        Assert.True((await adminClient.PostAsync("/api/auth/login", new { email = adminUser.Email, password = adminUser.Password })).IsSuccessStatusCode);
        await Totp.EnableAsync(adminClient); // Admin-Endpunkte verlangen die Zwei-Faktor-Anmeldung

        var reports = await Json(await adminClient.GetAsync("/api/admin/reports"));
        var mine = reports.EnumerateArray().Single(r => r.GetProperty("commentId").GetGuid() == rude);
        Assert.Equal(1, mine.GetProperty("reports").GetInt32());
        Assert.Equal(user.Username, mine.GetProperty("ownerUsername").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.PostAsync($"/api/admin/reports/{rude}/resolve", new { action = "explode" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await adminClient.PostAsync($"/api/admin/reports/{rude}/resolve", new { action = "hide" })).StatusCode);
        Assert.Equal(0, (await List(fan, path)).GetProperty("items").GetArrayLength());
        Assert.DoesNotContain((await Json(await adminClient.GetAsync("/api/admin/reports"))).EnumerateArray(), r => r.GetProperty("commentId").GetGuid() == rude);
        _ = artist;
    }

    [DatabaseFact]
    public async Task An_inquiry_is_saved_mailed_to_the_artist_and_listed_in_the_inbox()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var slug = await CreateWork(artist, "For sale");
        var visitor = fixture.NewClient();

        var response = await visitor.PostAsync($"/api/profiles/{user.Username}/inquiries", new
        {
            kind = "purchase",
            name = "Pat Buyer",
            email = "pat@example.org",
            message = "Is this still available?",
            workSlug = slug,
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var mail = fixture.LastMail(user.Email, "New inquiry");
        Assert.Contains("pat@example.org", mail.TextBody);
        Assert.Contains("Is this still available?", mail.TextBody);

        var list = await Json(await artist.GetAsync("/api/me/inquiries"));
        Assert.Equal(1, list.GetProperty("unread").GetInt32());
        var item = list.GetProperty("items")[0];
        Assert.Equal("Purchase", item.GetProperty("kind").GetString());
        Assert.Equal("For sale", item.GetProperty("workTitle").GetString());

        var id = item.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await artist.PostAsync($"/api/me/inquiries/{id}/read")).StatusCode);
        Assert.Equal(0, (await Json(await artist.GetAsync("/api/me/inquiries"))).GetProperty("unread").GetInt32());

        var (other, _) = await fixture.CreateLoggedInUserAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/me/inquiries/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await artist.DeleteAsync($"/api/me/inquiries/{id}")).StatusCode);
        Assert.Equal(0, (await Json(await artist.GetAsync("/api/me/inquiries"))).GetProperty("items").GetArrayLength());
    }

    [DatabaseFact]
    public async Task Invalid_inquiries_and_bots_are_handled()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var visitor = fixture.NewClient();
        var path = $"/api/profiles/{user.Username}/inquiries";

        var bad = await visitor.PostAsync(path, new { kind = "nonsense", name = "", email = "not-an-email", message = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var errors = (await Json(bad)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("kind", out _) && errors.TryGetProperty("name", out _)
            && errors.TryGetProperty("email", out _) && errors.TryGetProperty("message", out _));

        // Honeypot: scheinbar erfolgreich, aber nichts gespeichert und keine Mail.
        var before = fixture.Emails.Messages.Count;
        var bot = await visitor.PostAsync(path, new { kind = "other", name = "Bot", email = "bot@example.org", message = "Buy cheap watches now", website = "http://spam.example" });
        Assert.Equal(HttpStatusCode.NoContent, bot.StatusCode);
        Assert.Equal(before, fixture.Emails.Messages.Count);
        Assert.Equal(0, (await Json(await artist.GetAsync("/api/me/inquiries"))).GetProperty("items").GetArrayLength());

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.PostAsync("/api/profiles/nobody-here/inquiries",
            new { kind = "other", name = "Pat", email = "pat@example.org", message = "Anybody home there?" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/me/inquiries")).StatusCode);
    }
}
