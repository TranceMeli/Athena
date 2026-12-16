using System.Net;
using System.Text.Json;
using Athena.Api.Features.Identity;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Athena.IntegrationTests;

/// <summary>
/// Hardening of sign-in: sessions end after changes of security settings, two-step verification
/// needs the password and every code works only once, weak passwords are refused, hashes are strong.
/// </summary>
public class AuthHardeningTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<HttpStatusCode> MeAsync(TestClient client) => (await client.GetAsync("/api/me")).StatusCode;

    private async Task<TestClient> SecondDeviceAsync(TestUser user)
    {
        var device = fixture.NewClient();
        (await device.PostAsync("/api/auth/login", new { email = user.Email, password = user.Password })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, await MeAsync(device));
        return device;
    }

    // ---------- Sessions end after sensitive changes ----------

    [DatabaseFact]
    public async Task Changing_the_password_signs_out_other_devices_and_gives_this_device_a_new_session()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var other = await SecondDeviceAsync(user);
        var before = (await Json(await client.GetAsync("/api/auth/sessions"))).EnumerateArray()
            .Single(s => s.GetProperty("isCurrent").GetBoolean()).GetProperty("id").GetGuid();

        var change = await client.PostAsync("/api/auth/change-password",
            new { currentPassword = user.Password, newPassword = "a-different-password-789" });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(other));
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client));
        var sessions = (await Json(await client.GetAsync("/api/auth/sessions"))).EnumerateArray().ToList();
        Assert.Single(sessions);
        Assert.NotEqual(before, sessions[0].GetProperty("id").GetGuid());
    }

    [DatabaseFact]
    public async Task Confirming_an_email_change_signs_out_every_device()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var other = await SecondDeviceAsync(user);
        var newEmail = $"new-{Guid.NewGuid():N}@example.com";

        Assert.Equal(HttpStatusCode.Accepted,
            (await client.PostAsync("/api/auth/change-email", new { newEmail, currentPassword = user.Password })).StatusCode);
        var (userId, token) = ApiFixture.ParseLink(fixture.LastMail(newEmail, "confirm your new email").TextBody, "change-email");
        Assert.Equal(HttpStatusCode.NoContent,
            (await fixture.NewClient().PostAsync("/api/auth/confirm-email-change", new { userId, newEmail, token })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(other));
    }

    [DatabaseFact]
    public async Task Turning_two_step_verification_on_and_off_signs_out_other_devices()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var other = await SecondDeviceAsync(user);

        var (key, _) = await Totp.EnableAsync(client, fixture, user.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(other));
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client));

        var second = fixture.NewClient();
        var login = await second.PostAsync("/api/auth/login", new { email = user.Email, password = user.Password, code = Totp.Next(fixture, key) });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var disable = await client.PostAsync("/api/me/mfa/disable", new { password = user.Password, code = Totp.Next(fixture, key) });
        Assert.Equal(HttpStatusCode.NoContent, disable.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(second));
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client));
    }

    // ---------- Two-step verification ----------

    [DatabaseFact]
    public async Task Setting_up_two_step_verification_needs_the_current_password()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();

        var none = await client.PostAsync("/api/me/mfa/setup", new { });
        var wrong = await client.PostAsync("/api/me/mfa/setup", new { password = "not-my-password-123" });
        var right = await client.PostAsync("/api/me/mfa/setup", new { password = user.Password });

        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.False((await Json(wrong)).GetProperty("errors").GetProperty("currentPassword").EnumerateArray().First().GetString() is null);
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        Assert.False((await Json(await client.GetAsync("/api/me/mfa/status"))).GetProperty("enabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task An_authenticator_code_works_only_once()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var (key, _) = await Totp.EnableAsync(client, fixture, user.Password);

        // The code that switched it on cannot be used again for sign-in, within the same time step or after.
        var enablingCode = Totp.Code(key, fixture.Time.GetUtcNow());
        var replayOfEnabling = await fixture.NewClient().PostAsync("/api/auth/login",
            new { email = user.Email, password = user.Password, code = enablingCode });
        Assert.Equal(HttpStatusCode.Unauthorized, replayOfEnabling.StatusCode);
        Assert.Equal("invalid_mfa_code", (await Json(replayOfEnabling)).GetProperty("code").GetString());

        // A fresh code works once, then it is used up.
        var fresh = Totp.Next(fixture, key);
        Assert.Equal(HttpStatusCode.OK, (await fixture.NewClient().PostAsync("/api/auth/login",
            new { email = user.Email, password = user.Password, code = fresh })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.NewClient().PostAsync("/api/auth/login",
            new { email = user.Email, password = user.Password, code = fresh })).StatusCode);

        // An older code (earlier step) is not accepted either, although it is inside the clock tolerance.
        var older = Totp.Code(key, fixture.Time.GetUtcNow(), stepOffset: -1);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.NewClient().PostAsync("/api/auth/login",
            new { email = user.Email, password = user.Password, code = older })).StatusCode);
    }

    [DatabaseFact]
    public async Task Two_simultaneous_sign_ins_with_the_same_code_let_only_one_through()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var (key, _) = await Totp.EnableAsync(client, fixture, user.Password);
        var code = Totp.Next(fixture, key);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => fixture.NewClient().PostAsync("/api/auth/login",
            new { email = user.Email, password = user.Password, code })));

        Assert.Equal(1, attempts.Count(a => a.StatusCode == HttpStatusCode.OK));
    }

    // ---------- Passwords ----------

    [DatabaseTheory]
    [InlineData("passwordpassword")]
    [InlineData("123456789012")]
    [InlineData("qwertyuiopasdf")]
    [InlineData("Welcome12345")]
    public async Task Weak_passwords_are_refused_at_registration(string password)
    {
        var s = Guid.NewGuid().ToString("N")[..10];
        var response = await fixture.NewClient().PostAsync("/api/auth/register", new
        {
            email = $"weak-{s}@example.com",
            password,
            username = $"weak-{s}",
            displayName = "Weak Password",
            acceptTerms = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("too easy to guess",
            (await Json(response)).GetProperty("errors").GetProperty("password").EnumerateArray().First().GetString());
    }

    [DatabaseFact]
    public async Task A_weak_new_password_is_refused_when_changing_it()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();

        var response = await client.PostAsync("/api/auth/change-password",
            new { currentPassword = user.Password, newPassword = "abcdefghijkl" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("newPassword", out _));
        Assert.Equal(HttpStatusCode.OK, (await fixture.NewClient().PostAsync("/api/auth/login",
            new { email = user.Email, password = user.Password })).StatusCode);
    }

    // ---------- Password hashes ----------

    private static int IterationsOf(string hash)
    {
        var bytes = Convert.FromBase64String(hash);
        Assert.Equal(1, bytes[0]); // Identity format V3
        return (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(5, 4));
    }

    private async Task<string> HashOfAsync(Guid userId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AthenaDbContext>();
        return (await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId)).PasswordHash!;
    }

    [DatabaseFact]
    public async Task New_password_hashes_use_the_strong_iteration_count()
    {
        var user = await fixture.CreateConfirmedUserAsync();

        Assert.Equal(IdentityFeature.PasswordHashIterations, IterationsOf(await HashOfAsync(user.Id)));
    }

    [DatabaseFact]
    public async Task An_old_weaker_hash_is_replaced_at_the_next_sign_in()
    {
        var user = await fixture.CreateConfirmedUserAsync();

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AthenaDbContext>();
            var entity = await db.Users.SingleAsync(u => u.Id == user.Id);
            var old = new PasswordHasher<AppUser>(Options.Create(new PasswordHasherOptions { IterationCount = 100_000 }));
            entity.PasswordHash = old.HashPassword(entity, user.Password);
            await db.SaveChangesAsync();
        }

        Assert.Equal(100_000, IterationsOf(await HashOfAsync(user.Id)));
        Assert.Equal(HttpStatusCode.OK, (await fixture.NewClient().PostAsync("/api/auth/login",
            new { email = user.Email, password = user.Password })).StatusCode);
        Assert.Equal(IdentityFeature.PasswordHashIterations, IterationsOf(await HashOfAsync(user.Id)));
    }
}
