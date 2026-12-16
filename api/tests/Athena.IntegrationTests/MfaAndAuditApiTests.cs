using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Athena.Api.Features.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Athena.IntegrationTests;

public sealed class SmallStorageFixture : ApiFixture
{
    protected override string? MaxBytesPerProfile => "1000000"; // 1 MB, the minimum
}

public class MfaAndAuditApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [DatabaseFact]
    public async Task Two_step_verification_can_be_set_up_used_at_login_with_recovery_codes_and_turned_off()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        Assert.False((await Json(await client.GetAsync("/api/me/mfa/status"))).GetProperty("enabled").GetBoolean());

        var setup = await Json(await client.PostAsync("/api/me/mfa/setup", new { password = user.Password }));
        var key = setup.GetProperty("key").GetString()!;
        Assert.StartsWith("otpauth://totp/ATHENA:", setup.GetProperty("uri").GetString());

        var wrong = await client.PostAsync("/api/me/mfa/enable", new { code = "000000" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("invalid_mfa_code", (await Json(wrong)).GetProperty("code").GetString());

        var enabled = await Json(await client.PostAsync("/api/me/mfa/enable", new { code = Totp.Next(fixture, key) }));
        var recovery = enabled.GetProperty("recoveryCodes").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Equal(10, recovery.Length);
        Assert.Equal(10, (await Json(await client.GetAsync("/api/me/mfa/status"))).GetProperty("recoveryCodesLeft").GetInt32());

        // Login: without a code the API reports that one is needed; a wrong code fails.
        var fresh = fixture.NewClient();
        var login = new { email = user.Email, password = user.Password };
        var missing = await fresh.PostAsync("/api/auth/login", login);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal("mfa_required", (await Json(missing)).GetProperty("code").GetString());
        var bad = await fresh.PostAsync("/api/auth/login", new { login.email, login.password, code = "000000" });
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        Assert.Equal("invalid_mfa_code", (await Json(bad)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, (await fresh.PostAsync("/api/auth/login", new { login.email, login.password, code = Totp.Next(fixture, key) })).StatusCode);

        // Wiederherstellungscode: einmal nutzbar.
        var viaRecovery = fixture.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await viaRecovery.PostAsync("/api/auth/login", new { login.email, login.password, code = recovery[0] })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.NewClient().PostAsync("/api/auth/login", new { login.email, login.password, code = recovery[0] })).StatusCode);

        // Switching off needs the password and a code.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/me/mfa/disable", new { password = "wrong-password-123", code = Totp.Next(fixture, key) })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/me/mfa/disable", new { password = user.Password, code = Totp.Next(fixture, key) })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fixture.NewClient().PostAsync("/api/auth/login", login)).StatusCode);
    }

    [DatabaseFact]
    public async Task Security_events_show_up_in_the_audit_log_for_admins_only()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.NewClient().GetAsync("/api/admin/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/audit")).StatusCode);

        var changed = await client.PostAsync("/api/auth/change-password", new { currentPassword = user.Password, newPassword = "another-password-456" });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(user.Id.ToString()))!, "Admin")).Succeeded);
        }

        var admin = fixture.NewClient();
        Assert.True((await admin.PostAsync("/api/auth/login", new { email = user.Email, password = "another-password-456" })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/admin/audit")).StatusCode); // without two-step verification
        await Totp.EnableAsync(admin, fixture, "another-password-456");

        var events = (await Json(await admin.GetAsync("/api/admin/audit"))).EnumerateArray().ToList();
        Assert.Contains(events, e => e.GetProperty("name").GetString() == "password_changed" && e.GetProperty("actorUserId").GetGuid() == user.Id);
        Assert.Contains(events, e => e.GetProperty("name").GetString() == "mfa_enabled" && e.GetProperty("actorUserId").GetGuid() == user.Id);
        Assert.DoesNotContain(user.Email, JsonSerializer.Serialize(events)); // no email in the log
    }

    [DatabaseFact]
    public async Task The_media_export_is_a_zip_with_the_users_files()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var workId = (await Json(await client.PostAsync("/api/me/works", new { title = "Zipped", discipline = "photography", visibility = "public" }))).GetProperty("work").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostFileAsync($"/api/me/works/{workId}/images", "file", "a.png", "image/png", TestImages.Png(600, 400))).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.NewClient().GetAsync("/api/me/export/media")).StatusCode);
        var response = await client.GetAsync("/api/me/export/media");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        Assert.NotEmpty(zip.Entries);
        Assert.All(zip.Entries, e => Assert.EndsWith(".webp", e.FullName));
    }
}

public class StorageLimitApiTests(SmallStorageFixture fixture) : IClassFixture<SmallStorageFixture>
{
    [DatabaseFact]
    public async Task Uploads_are_refused_once_the_storage_of_the_profile_is_full()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var work = JsonDocument.Parse(await (await client.PostAsync("/api/me/works", new { title = "Heavy sound", discipline = "music-audio", mediaKind = "audio", visibility = "draft" })).Content.ReadAsStringAsync())
            .RootElement.GetProperty("work").GetProperty("id").GetGuid();

        // About 1.1 MB of audio fills the storage (limit 1 MB).
        var first = await client.PostFileAsync($"/api/me/works/{work}/audio", "file", "a.wav", "audio/wav", TestAudio.Wav(70, withMetadata: false));
        Assert.True(first.IsSuccessStatusCode);

        var second = (await client.PostAsync("/api/me/works", new { title = "Photo", discipline = "photography", visibility = "draft" }));
        var photo = JsonDocument.Parse(await second.Content.ReadAsStringAsync()).RootElement.GetProperty("work").GetProperty("id").GetGuid();
        var refused = await client.PostFileAsync($"/api/me/works/{photo}/images", "file", "a.png", "image/png", TestImages.Png(600, 400));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("storage_limit_reached", JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());
    }
}
