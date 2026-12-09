using System.Net;
using System.Text;
using System.Text.Json;
using Athena.Api.Features.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Athena.IntegrationTests;

public class AuthFlowTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static Task<HttpResponseMessage> Login(TestClient client, TestUser user, string? password = null) =>
        client.PostAsync("/api/auth/login", new { email = user.Email, password = password ?? user.Password });

    private async Task<(TestClient Client, TestUser User)> LoggedInAsync()
    {
        var client = fixture.NewClient();
        var user = await fixture.CreateConfirmedUserAsync(client);
        var response = await Login(client, user);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (client, user);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> Code(HttpResponseMessage response) =>
        (await Json(response)).TryGetProperty("code", out var code) ? code.GetString() : null;

    private static async Task<string?> Title(HttpResponseMessage response) =>
        (await Json(response)).TryGetProperty("title", out var title) ? title.GetString() : null;

    // ---------- CSRF und Origin ----------

    [DatabaseFact]
    public async Task Post_without_csrf_token_is_rejected()
    {
        var response = await fixture.Client.PostAsync(
            "/api/auth/login", new { email = "a@example.com", password = "x" }, withCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("csrf_invalid", await Code(response));
    }

    [DatabaseFact]
    public async Task Post_from_foreign_origin_is_rejected_even_with_valid_token()
    {
        var response = await fixture.Client.PostAsync(
            "/api/auth/login", new { email = "a@example.com", password = "x" },
            configure: request => request.Headers.Add("Origin", "http://evil.example"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("origin_forbidden", await Code(response));
    }

    [DatabaseFact]
    public async Task Post_from_allowed_origin_passes_the_origin_check()
    {
        var response = await fixture.Client.PostAsync(
            "/api/auth/login", new { email = "nobody@example.com", password = "x" },
            configure: request => request.Headers.Add("Origin", "http://localhost:3000"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Csrf_token_issued_before_login_is_not_valid_after_login()
    {
        var (client, _) = await LoggedInAsync();
        var stale = await fixture.NewClient().GetAsync("/api/auth/csrf"); // Token eines anderen (anonymen) Browsers
        var staleToken = (await Json(stale)).GetProperty("token").GetString()!;

        var response = await client.PostAsync(
            "/api/auth/logout", withCsrf: false,
            configure: request => request.Headers.Add("X-XSRF-TOKEN", staleToken));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Login ----------

    [DatabaseFact]
    public async Task Login_sets_hardened_cookies_and_returns_the_user()
    {
        var client = fixture.NewClient();
        var user = await fixture.CreateConfirmedUserAsync(client);

        var response = await Login(client, user);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var access = ApiFixture.SetCookieHeader(response, "athena_at")!.ToLowerInvariant();
        Assert.Contains("httponly", access);
        Assert.Contains("samesite=lax", access);
        Assert.Contains("path=/", access);

        var refresh = ApiFixture.SetCookieHeader(response, "athena_rt")!.ToLowerInvariant();
        Assert.Contains("httponly", refresh);
        Assert.Contains("samesite=strict", refresh);
        Assert.Contains("path=/api/auth", refresh);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(client.CookieValue("athena_at")!, body); // Token steht nie im Body

        var me = JsonDocument.Parse(body).RootElement;
        Assert.Equal(user.Email, me.GetProperty("email").GetString());
        Assert.Equal(user.Username, me.GetProperty("profile").GetProperty("username").GetString());
        Assert.Contains("User", me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }

    [DatabaseFact]
    public async Task Wrong_password_and_unknown_email_look_identical()
    {
        var client = fixture.NewClient();
        var user = await fixture.CreateConfirmedUserAsync(client);

        var wrongPassword = await Login(client, user, "falsches-passwort-xyz");
        var unknownEmail = await client.PostAsync(
            "/api/auth/login", new { email = $"gibts-nicht-{Guid.NewGuid():N}@example.com", password = "irgendwas-langes-123" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await Title(wrongPassword), await Title(unknownEmail));
        Assert.Equal("invalid_credentials", await Code(wrongPassword));
        Assert.Equal("invalid_credentials", await Code(unknownEmail));
        Assert.Null(ApiFixture.SetCookieHeader(wrongPassword, "athena_at"));
    }

    [DatabaseFact]
    public async Task Login_requires_a_confirmed_email()
    {
        var client = fixture.NewClient();
        var s = Guid.NewGuid().ToString("N")[..10];
        await client.PostAsync("/api/auth/register", new
        {
            email = $"unconfirmed-{s}@example.com",
            password = ApiFixture.GoodPassword,
            username = $"unconfirmed-{s}",
            displayName = "Unconfirmed",
            acceptTerms = true,
        });

        var response = await client.PostAsync(
            "/api/auth/login", new { email = $"unconfirmed-{s}@example.com", password = ApiFixture.GoodPassword });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("email_not_confirmed", (await Json(response)).GetProperty("code").GetString());
        Assert.Null(ApiFixture.SetCookieHeader(response, "athena_at"));
    }

    [DatabaseFact]
    public async Task Account_is_locked_after_five_failed_attempts_even_for_the_correct_password()
    {
        var client = fixture.NewClient();
        var user = await fixture.CreateConfirmedUserAsync(client);

        for (var i = 0; i < 5; i++)
        {
            var failed = await Login(client, user, $"falsch-{i}-xxxxxxxxxx");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var locked = await Login(client, user);

        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Null(ApiFixture.SetCookieHeader(locked, "athena_at"));
    }

    // ---------- Zugriff und Token-Pruefung ----------

    [DatabaseFact]
    public async Task Me_requires_login()
    {
        var anonymous = await fixture.NewClient().GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (client, user) = await LoggedInAsync();
        var me = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(user.Email, (await Json(me)).GetProperty("email").GetString());
    }

    [DatabaseTheory]
    [InlineData("wrong-key")]
    [InlineData("wrong-audience")]
    [InlineData("unknown-session")]
    [InlineData("alg-none")]
    public async Task Forged_or_foreign_access_tokens_are_rejected(string kind)
    {
        var token = kind switch
        {
            "wrong-key" => Forge("ein-ganz-anderer-schluessel-0123456789abcdef", "athena-web"),
            "wrong-audience" => Forge(ApiFixture.SigningKey, "ein-anderes-ziel"),
            "unknown-session" => Forge(ApiFixture.SigningKey, "athena-web"), // gueltig signiert, aber keine Sitzung dazu
            _ => ForgeUnsigned(),
        };
        var client = fixture.NewClient();
        client.SetCookie("athena_at", token, "/");

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string Forge(string key, string audience) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "athena",
            Audience = audience,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = Guid.NewGuid().ToString(),
                ["sid"] = Guid.NewGuid().ToString(),
                ["role"] = new[] { "Admin" },
            },
        });

    private static string ForgeUnsigned()
    {
        static string B64(string s) => Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes(s));
        var payload = $$"""{"iss":"athena","aud":"athena-web","sub":"{{Guid.NewGuid()}}","sid":"{{Guid.NewGuid()}}","role":["Admin"],"exp":{{DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds()}}}""";
        return $"{B64("""{"alg":"none","typ":"JWT"}""")}.{B64(payload)}.";
    }

    [DatabaseFact]
    public async Task Expired_access_token_is_rejected_until_it_is_refreshed()
    {
        var (client, _) = await LoggedInAsync();

        fixture.Time.Advance(TimeSpan.FromMinutes(16));
        var expired = await client.GetAsync("/api/me");
        var refreshed = await client.PostAsync("/api/auth/refresh");
        var again = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    // ---------- Refresh-Rotation ----------

    [DatabaseFact]
    public async Task Refresh_issues_a_new_refresh_token_every_time()
    {
        var (client, _) = await LoggedInAsync();
        var first = client.CookieValue("athena_rt", "/api/auth");

        var response = await client.PostAsync("/api/auth/refresh");
        var second = client.CookieValue("athena_rt", "/api/auth");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(first);
        Assert.NotEqual(first, second);
    }

    [DatabaseFact]
    public async Task Reusing_a_rotated_refresh_token_after_the_grace_period_revokes_the_whole_session()
    {
        var (client, _) = await LoggedInAsync();
        var stolen = client.CookieValue("athena_rt", "/api/auth")!;
        await client.PostAsync("/api/auth/refresh"); // rechtmaessige Erneuerung, das alte Token ist jetzt verbraucht

        fixture.Time.Advance(TimeSpan.FromSeconds(11)); // Gnadenfrist (10 s) vorbei
        var attacker = fixture.NewClient();
        attacker.SetCookie("athena_rt", stolen, "/api/auth");
        var replay = await attacker.PostAsync("/api/auth/refresh");

        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        // Die ganze Sitzung ist widerrufen, auch fuer den rechtmaessigen Nutzer.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/refresh")).StatusCode);
    }

    [DatabaseFact]
    public async Task Reusing_a_rotated_refresh_token_within_the_grace_period_is_tolerated()
    {
        var (client, _) = await LoggedInAsync();
        var shared = client.CookieValue("athena_rt", "/api/auth")!;
        await client.PostAsync("/api/auth/refresh");

        fixture.Time.Advance(TimeSpan.FromSeconds(3)); // zweiter Tab mit demselben alten Token
        var secondTab = fixture.NewClient();
        secondTab.SetCookie("athena_rt", shared, "/api/auth");
        var response = await secondTab.PostAsync("/api/auth/refresh");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/me")).StatusCode);
    }

    [DatabaseFact]
    public async Task Refresh_without_a_session_cookie_is_rejected()
    {
        var response = await fixture.NewClient().PostAsync("/api/auth/refresh");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("no_session", await Code(response));
    }

    [DatabaseFact]
    public async Task A_session_ends_after_the_absolute_lifetime_even_with_regular_refreshes()
    {
        var (client, _) = await LoggedInAsync();

        // 6 x 13 Tage = 78 Tage: noch erlaubt (Grenze: 90 Tage).
        for (var i = 0; i < 6; i++)
        {
            fixture.Time.Advance(TimeSpan.FromDays(13));
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/auth/refresh")).StatusCode);
        }

        fixture.Time.Advance(TimeSpan.FromDays(13)); // Tag 91
        var response = await client.PostAsync("/api/auth/refresh");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Logout und Sitzungen ----------

    [DatabaseFact]
    public async Task Logout_revokes_the_session_immediately_and_clears_cookies()
    {
        var (client, _) = await LoggedInAsync();
        var capturedAccessToken = client.CookieValue("athena_at")!;
        var thief = fixture.NewClient();
        thief.SetCookie("athena_at", capturedAccessToken, "/");

        // Gegenprobe: Vor dem Logout wird das mitgeschnittene Token akzeptiert (Cookie-Weg funktioniert).
        Assert.Equal(HttpStatusCode.OK, (await thief.GetAsync("/api/me")).StatusCode);

        var response = await client.PostAsync("/api/auth/logout");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(client.CookieValue("athena_at"));

        // Ein mitgeschnittenes Access Token ist sofort wertlos, obwohl es noch nicht abgelaufen ist.
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.GetAsync("/api/me")).StatusCode);
    }

    [DatabaseFact]
    public async Task Sessions_can_be_listed_and_revoked_individually()
    {
        var phone = fixture.NewClient();
        var user = await fixture.CreateConfirmedUserAsync(phone);
        await Login(phone, user);
        var laptop = fixture.NewClient();
        await Login(laptop, user);

        var list = await Json(await laptop.GetAsync("/api/auth/sessions"));
        var sessions = list.EnumerateArray().ToList();
        Assert.Equal(2, sessions.Count);
        var other = Assert.Single(sessions, s => !s.GetProperty("isCurrent").GetBoolean());
        Assert.Single(sessions, s => s.GetProperty("isCurrent").GetBoolean());

        var revoke = await laptop.DeleteAsync($"/api/auth/sessions/{other.GetProperty("id").GetGuid()}");

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("/api/me")).StatusCode);
    }

    [DatabaseFact]
    public async Task Sessions_of_other_users_cannot_be_revoked()
    {
        var (victim, _) = await LoggedInAsync();
        var victimSession = (await Json(await victim.GetAsync("/api/auth/sessions")))
            .EnumerateArray().Single().GetProperty("id").GetGuid();
        var (attacker, _) = await LoggedInAsync();

        var response = await attacker.DeleteAsync($"/api/auth/sessions/{victimSession}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await victim.GetAsync("/api/me")).StatusCode);
    }

    [DatabaseFact]
    public async Task Logout_all_ends_every_session()
    {
        var phone = fixture.NewClient();
        var user = await fixture.CreateConfirmedUserAsync(phone);
        await Login(phone, user);
        var laptop = fixture.NewClient();
        await Login(laptop, user);

        var response = await laptop.PostAsync("/api/auth/logout-all");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await laptop.GetAsync("/api/me")).StatusCode);
    }

    // ---------- Passwort ----------

    [DatabaseFact]
    public async Task Password_reset_replaces_the_password_ends_all_sessions_and_link_works_once()
    {
        var (session, user) = await LoggedInAsync();
        var anonymous = fixture.NewClient();

        var forgot = await anonymous.PostAsync("/api/auth/forgot-password", new { email = user.Email });
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        var (userId, token) = ApiFixture.ParseLink(
            fixture.LastMail(user.Email, "Reset your password").TextBody, "reset-password");

        var reset = await anonymous.PostAsync("/api/auth/reset-password",
            new { userId, token, newPassword = "ein-ganz-neues-passwort-42" });
        var reuse = await anonymous.PostAsync("/api/auth/reset-password",
            new { userId, token, newPassword = "noch-ein-anderes-passwort-43" });

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reuse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(anonymous, user)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(anonymous, user, "ein-ganz-neues-passwort-42")).StatusCode);
    }

    [DatabaseFact]
    public async Task Forgot_password_does_not_reveal_whether_an_account_exists()
    {
        var email = $"gibts-nicht-{Guid.NewGuid():N}@example.com";

        var response = await fixture.NewClient().PostAsync("/api/auth/forgot-password", new { email });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.DoesNotContain(fixture.Emails.Messages, m => m.To == email);
    }

    [DatabaseFact]
    public async Task Reset_password_rejects_weak_passwords_and_bad_tokens()
    {
        var (_, user) = await LoggedInAsync();
        var anonymous = fixture.NewClient();
        await anonymous.PostAsync("/api/auth/forgot-password", new { email = user.Email });
        var (userId, token) = ApiFixture.ParseLink(
            fixture.LastMail(user.Email, "Reset your password").TextBody, "reset-password");

        var weak = await anonymous.PostAsync("/api/auth/reset-password", new { userId, token, newPassword = "kurz" });
        var badToken = await anonymous.PostAsync("/api/auth/reset-password",
            new { userId, token = "***", newPassword = "ein-ganz-neues-passwort-42" });

        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badToken.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(anonymous, user)).StatusCode); // altes Passwort gilt weiter
    }

    [DatabaseFact]
    public async Task Change_password_needs_the_current_password_and_keeps_only_the_current_session()
    {
        var current = fixture.NewClient();
        var user = await fixture.CreateConfirmedUserAsync(current);
        await Login(current, user);
        var other = fixture.NewClient();
        await Login(other, user);

        var wrong = await current.PostAsync("/api/auth/change-password",
            new { currentPassword = "falsch-falsch-falsch", newPassword = "ein-ganz-neues-passwort-42" });
        var ok = await current.PostAsync("/api/auth/change-password",
            new { currentPassword = user.Password, newPassword = "ein-ganz-neues-passwort-42" });

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await current.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(fixture.NewClient(), user, "ein-ganz-neues-passwort-42")).StatusCode);
        Assert.NotEmpty(fixture.Emails.Messages.Where(m => m.To == user.Email && m.Subject.Contains("password was changed")));
    }

    [DatabaseFact]
    public async Task Change_password_requires_login()
    {
        var response = await fixture.NewClient().PostAsync("/api/auth/change-password",
            new { currentPassword = "x", newPassword = "ein-ganz-neues-passwort-42" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- E-Mail-Adresse ----------

    [DatabaseFact]
    public async Task Email_change_takes_effect_only_after_confirmation_via_the_new_address()
    {
        var (client, user) = await LoggedInAsync();
        var newEmail = $"neu-{Guid.NewGuid():N}@example.com";

        var wrongPassword = await client.PostAsync("/api/auth/change-email",
            new { newEmail, currentPassword = "falsch-falsch-falsch" });
        var request = await client.PostAsync("/api/auth/change-email",
            new { newEmail, currentPassword = user.Password });

        Assert.Equal(HttpStatusCode.BadRequest, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);
        Assert.Equal(user.Email, (await Json(await client.GetAsync("/api/me"))).GetProperty("email").GetString());

        var (userId, token) = ApiFixture.ParseLink(
            fixture.LastMail(newEmail, "confirm your new email").TextBody, "change-email");
        var confirm = await fixture.NewClient().PostAsync("/api/auth/confirm-email-change", new { userId, newEmail, token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(fixture.NewClient(), user)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await fixture.NewClient().PostAsync("/api/auth/login", new { email = newEmail, password = user.Password })).StatusCode);
        Assert.Contains(fixture.Emails.Messages, m => m.To == user.Email && m.Subject.Contains("email address was changed"));
    }

    [DatabaseFact]
    public async Task Email_change_to_a_taken_address_reveals_nothing_and_changes_nothing()
    {
        var (client, user) = await LoggedInAsync();
        var other = await fixture.CreateConfirmedUserAsync();

        var response = await client.PostAsync("/api/auth/change-email",
            new { newEmail = other.Email, currentPassword = user.Password });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.DoesNotContain(fixture.Emails.Messages, m => m.To == other.Email && m.Subject.Contains("confirm your new email"));
        Assert.Equal(user.Email, (await Json(await client.GetAsync("/api/me"))).GetProperty("email").GetString());
    }

    // ---------- Rollen ----------

    [DatabaseFact]
    public async Task Admin_endpoint_requires_the_admin_role()
    {
        var anonymous = await fixture.NewClient().GetAsync("/api/admin/ping");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (client, user) = await LoggedInAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/ping")).StatusCode);

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var entity = (await users.FindByIdAsync(user.Id.ToString()))!;
            Assert.True((await users.AddToRoleAsync(entity, "Admin")).Succeeded);
        }

        // Die Rolle steht im Access Token: erst nach erneutem Login (oder Refresh) gilt sie.
        var again = fixture.NewClient();
        await Login(again, user);

        // Admin-Endpunkte verlangen zusaetzlich die Zwei-Faktor-Anmeldung.
        Assert.Equal(HttpStatusCode.Forbidden, (await again.GetAsync("/api/admin/ping")).StatusCode);
        await Totp.EnableAsync(again);
        Assert.Equal(HttpStatusCode.OK, (await again.GetAsync("/api/admin/ping")).StatusCode);
    }
}
