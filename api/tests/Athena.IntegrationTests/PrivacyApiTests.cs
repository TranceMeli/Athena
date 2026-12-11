using System.Net;
using System.Text.Json;
using Athena.Api.Features.Works;
using Microsoft.Extensions.DependencyInjection;

namespace Athena.IntegrationTests;

public class PrivacyApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<(Guid Id, string Slug)> CreateWork(TestClient client, string title, string visibility = "public")
    {
        var work = (await Json(await client.PostAsync("/api/me/works", new { title, discipline = "photography", visibility }))).GetProperty("work");
        return (work.GetProperty("id").GetGuid(), work.GetProperty("slug").GetString()!);
    }

    private static async Task Upload(TestClient client, Guid workId) =>
        Assert.Equal(HttpStatusCode.Created, (await client.PostFileAsync($"/api/me/works/{workId}/images", "file", "a.png", "image/png", TestImages.Png(600, 400))).StatusCode);

    private int MediaFiles() => Directory.Exists(fixture.MediaDirectory) ? Directory.GetFiles(fixture.MediaDirectory, "*", SearchOption.AllDirectories).Length : 0;

    [DatabaseFact]
    public async Task Export_and_delete_need_a_login()
    {
        var anonymous = fixture.NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync("/api/me/account")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me/media/usage")).StatusCode);
    }

    [DatabaseFact]
    public async Task The_export_contains_everything_the_user_owns_without_secrets()
    {
        var (artist, user) = await fixture.CreateLoggedInUserAsync();
        var (fan, _) = await fixture.CreateLoggedInUserAsync();
        var (workId, slug) = await CreateWork(artist, "Exported piece");
        await Upload(artist, workId);
        await artist.PostAsync("/api/me/collections", new { title = "Exported set", visibility = "public" });
        await fan.PostAsync($"/api/profiles/{user.Username}/works/{slug}/comments", new { body = "Fan comment" });
        await fan.PutAsync($"/api/me/favorites/works/{workId}");
        await artist.PostAsync($"/api/profiles/{user.Username}/comments", new { body = "My own comment" });

        var response = await artist.GetAsync("/api/me/export");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        var text = await response.Content.ReadAsStringAsync();
        var export = JsonDocument.Parse(text).RootElement;

        Assert.Equal(user.Email, export.GetProperty("account").GetProperty("email").GetString());
        Assert.Equal(user.Username, export.GetProperty("profile").GetProperty("username").GetString());
        var work = export.GetProperty("works").GetProperty("works")[0];
        Assert.Equal("Exported piece", work.GetProperty("title").GetString());
        Assert.StartsWith("/api/media/", work.GetProperty("images")[0].GetProperty("file").GetString());
        Assert.Equal("Exported set", export.GetProperty("works").GetProperty("collections")[0].GetProperty("title").GetString());
        Assert.Equal("My own comment", export.GetProperty("conversations").GetProperty("commentsWritten")[0].GetProperty("body").GetString());
        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tokenHash", text, StringComparison.OrdinalIgnoreCase);

        // Favorites belong to the fan, not to the artist.
        var fanExport = await Json(await fan.GetAsync("/api/me/export"));
        Assert.Equal(workId, fanExport.GetProperty("social").GetProperty("favorites")[0].GetProperty("id").GetGuid());
        Assert.Equal(0, export.GetProperty("social").GetProperty("favorites").GetArrayLength());
    }

    [DatabaseFact]
    public async Task Media_usage_counts_files_and_bytes()
    {
        var (artist, _) = await fixture.CreateLoggedInUserAsync();
        Assert.Equal(0, (await Json(await artist.GetAsync("/api/me/media/usage"))).GetProperty("files").GetInt32());
        var (workId, _) = await CreateWork(artist, "Heavy");
        await Upload(artist, workId);
        var usage = await Json(await artist.GetAsync("/api/me/media/usage"));
        Assert.True(usage.GetProperty("files").GetInt32() >= 1);
        Assert.True(usage.GetProperty("bytes").GetInt64() > 0);
    }

    [DatabaseFact]
    public async Task Deleting_the_account_needs_the_password_and_removes_everything_but_anonymizes_comments()
    {
        var (artist, artistUser) = await fixture.CreateLoggedInUserAsync();
        var (leaver, leaverUser) = await fixture.CreateLoggedInUserAsync();
        var (workId, slug) = await CreateWork(leaver, "Soon gone");
        await Upload(leaver, workId);
        var (artistWork, artistSlug) = await CreateWork(artist, "Stays");
        await leaver.PostAsync($"/api/profiles/{artistUser.Username}/works/{artistSlug}/comments", new { body = "I was here" });
        var filesBefore = MediaFiles();
        Assert.True(filesBefore > 0);

        Assert.Equal(HttpStatusCode.BadRequest, (await leaver.DeleteAsync("/api/me/account")).StatusCode);
        var wrong = await leaver.DeleteAsync("/api/me/account", body: new { password = "wrong-password-123" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await leaver.GetAsync("/api/me")).StatusCode); // still there

        var done = await leaver.DeleteAsync("/api/me/account", body: new { password = leaverUser.Password });
        Assert.Equal(HttpStatusCode.NoContent, done.StatusCode);
        Assert.Contains("deleted", fixture.LastMail(leaverUser.Email, "deleted").Subject);

        Assert.Equal(HttpStatusCode.Unauthorized, (await leaver.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.NewClient().GetAsync($"/api/profiles/{leaverUser.Username}/works/{slug}")).StatusCode);
        var login = await fixture.NewClient().PostAsync("/api/auth/login", new { email = leaverUser.Email, password = leaverUser.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.True(MediaFiles() < filesBefore); // files are gone

        // The comment on the other person's page stays, without a name.
        var comments = await Json(await fixture.NewClient().GetAsync($"/api/profiles/{artistUser.Username}/works/{artistSlug}/comments"));
        var item = comments.GetProperty("items")[0];
        Assert.Equal("I was here", item.GetProperty("body").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("authorName").ValueKind);
        Assert.False(item.GetProperty("mine").GetBoolean());
        _ = artistWork;
    }

    [DatabaseFact]
    public async Task Soft_deleted_works_and_abandoned_drafts_are_purged_after_the_retention_period()
    {
        var (artist, _) = await fixture.CreateLoggedInUserAsync();
        var (gone, _) = await CreateWork(artist, "Deleted long ago");
        var (fresh, _) = await CreateWork(artist, "Deleted just now");
        var (kept, _) = await CreateWork(artist, "Kept");
        await Upload(artist, gone);
        await Upload(artist, kept);
        var abandoned = (await Json(await artist.PostAsync("/api/me/works", new { title = DeletedWorksPurger.UntitledTitle, discipline = "photography", visibility = "draft" }))).GetProperty("work").GetProperty("id").GetGuid();
        await artist.DeleteAsync($"/api/me/works/{gone}");
        fixture.Time.Advance(TimeSpan.FromDays(31));
        await artist.DeleteAsync($"/api/me/works/{fresh}");
        var filesBefore = MediaFiles();

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<DeletedWorksPurger>().PurgeAsync(CancellationToken.None);
            Assert.True(result.Works >= 1);
            Assert.True(result.Drafts >= 1);
        }

        Assert.True(MediaFiles() < filesBefore); // files of the old work are gone
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Athena.Api.Infrastructure.Persistence.AthenaDbContext>();
            Assert.False(db.CreativeWorks.Any(w => w.Id == gone));
            Assert.False(db.CreativeWorks.Any(w => w.Id == abandoned));
            Assert.True(db.CreativeWorks.Any(w => w.Id == fresh)); // still within the period
            Assert.True(db.CreativeWorks.Any(w => w.Id == kept));
        }
    }

    [DatabaseFact]
    public async Task Media_that_belongs_to_nothing_is_removed_after_a_day_but_used_media_stays()
    {
        var (artist, _) = await fixture.CreateLoggedInUserAsync();
        var (workId, _) = await CreateWork(artist, "With files");
        await Upload(artist, workId);
        await Upload(artist, workId);

        // An upload without assignment, as after an abort: the work image is removed, the file stays behind.
        Guid orphan;
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Athena.Api.Infrastructure.Persistence.AthenaDbContext>();
            var image = db.WorkImages.First(i => i.WorkId == workId);
            orphan = image.AssetId;
            db.WorkImages.Remove(image);
            await db.SaveChangesAsync();
        }

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<DeletedWorksPurger>().PurgeAsync(CancellationToken.None);
            Assert.Equal(0, result.Media); // within the grace period of one day
        }

        fixture.Time.Advance(TimeSpan.FromDays(2));
        var filesBefore = MediaFiles();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<DeletedWorksPurger>().PurgeAsync(CancellationToken.None);
            Assert.True(result.Media >= 1);
            var db = scope.ServiceProvider.GetRequiredService<Athena.Api.Infrastructure.Persistence.AthenaDbContext>();
            Assert.False(db.MediaAssets.Any(a => a.Id == orphan));
            Assert.Equal(1, db.WorkImages.Count(i => i.WorkId == workId)); // the used image stays
            Assert.True(db.MediaAssets.Any(a => db.WorkImages.Any(i => i.WorkId == workId && i.AssetId == a.Id)));
        }

        Assert.True(MediaFiles() < filesBefore);
    }
}
