using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Athena.Api.Features.Identity;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Athena.IntegrationTests;

public partial class RegistrationTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string GoodPassword = "ein-langes-passwort-123";

    private static string Unique() => Guid.NewGuid().ToString("N")[..10];

    private static object Request(string suffix, string? email = null, string? username = null,
        string password = GoodPassword, bool acceptTerms = true) => new
    {
        email = email ?? $"user-{suffix}@example.com",
        password,
        username = username ?? $"mira-{suffix}",
        displayName = "Mira Valen",
        acceptTerms,
    };

    private Task<HttpResponseMessage> Register(object body) => fixture.Client.PostAsJsonAsync("/api/auth/register", body);

    private async Task<T> InScope<T>(Func<AthenaDbContext, UserManager<AppUser>, Task<T>> action)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        return await action(
            scope.ServiceProvider.GetRequiredService<AthenaDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>());
    }

    private static async Task<Dictionary<string, string[]>> ErrorsOf(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(e => e.GetString()!).ToArray());
    }

    private static (Guid UserId, string Token) ParseLink(string mailBody)
    {
        var match = ConfirmLink().Match(mailBody);
        Assert.True(match.Success, "Kein Bestätigungslink in der Mail gefunden.");
        return (Guid.Parse(match.Groups["id"].Value), match.Groups["token"].Value);
    }

    [GeneratedRegex(@"bestaetigen\?userId=(?<id>[0-9a-f-]{36})&token=(?<token>[A-Za-z0-9_-]+)")]
    private static partial Regex ConfirmLink();

    [DatabaseFact]
    public async Task Register_creates_user_profile_and_sends_confirmation_mail()
    {
        var s = Unique();

        var response = await Register(Request(s));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var mail = Assert.Single(fixture.Emails.Messages, m => m.To == $"user-{s}@example.com");
        Assert.Contains("bestätige", mail.Subject);
        Assert.Contains("http://localhost:8080/bestaetigen?userId=", mail.TextBody);

        await InScope(async (db, users) =>
        {
            var user = await users.FindByEmailAsync($"user-{s}@example.com");
            Assert.NotNull(user);
            Assert.False(user.EmailConfirmed);
            Assert.NotEqual(GoodPassword, user.PasswordHash); // nur der Hash wird gespeichert
            Assert.True(user.TermsAcceptedAt > DateTimeOffset.UtcNow.AddMinutes(-5));

            var profile = await db.ArtistProfiles.SingleAsync(p => p.UserId == user.Id);
            Assert.Equal($"mira-{s}", profile.Username);
            Assert.Equal("Mira Valen", profile.DisplayName);
            return 0;
        });
    }

    [DatabaseFact]
    public async Task Register_stores_username_in_lowercase_and_rejects_case_variants()
    {
        var s = Unique();

        var first = await Register(Request(s, username: $"Mira-{s}"));
        var second = await Register(Request(Unique(), username: $"MIRA-{s}"));

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Contains("username", (await ErrorsOf(second)).Keys);

        await InScope(async (db, _) =>
        {
            Assert.True(await db.ArtistProfiles.AnyAsync(p => p.Username == $"mira-{s}"));
            return 0;
        });
    }

    [DatabaseFact]
    public async Task Register_with_taken_username_leaves_no_user_behind()
    {
        var s = Unique();
        await Register(Request(s));
        var otherEmail = $"other-{Unique()}@example.com";

        var response = await Register(Request(Unique(), email: otherEmail, username: $"mira-{s}"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await InScope(async (_, users) =>
        {
            Assert.Null(await users.FindByEmailAsync(otherEmail));
            return 0;
        });
    }

    [DatabaseFact]
    public async Task Register_with_existing_email_answers_the_same_and_creates_no_second_user()
    {
        var s = Unique();
        var email = $"user-{s}@example.com";
        await Register(Request(s));

        var response = await Register(Request(Unique(), email: email));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Contains(fixture.Emails.Messages, m => m.To == email && m.Subject.Contains("Registrierung"));
        await InScope(async (db, _) =>
        {
            Assert.Equal(1, await db.Users.CountAsync(u => u.Email == email));
            return 0;
        });
    }

    [DatabaseTheory]
    [InlineData("ab")]
    [InlineData("admin")]
    [InlineData("hat leerzeichen")]
    [InlineData("umlaut-ä")]
    public async Task Register_rejects_invalid_or_reserved_usernames(string username)
    {
        var response = await Register(Request(Unique(), username: username));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("username", (await ErrorsOf(response)).Keys);
    }

    [DatabaseFact]
    public async Task Register_rejects_short_password()
    {
        var response = await Register(Request(Unique(), password: "kurz"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("password", (await ErrorsOf(response)).Keys);
    }

    [DatabaseFact]
    public async Task Register_requires_accepted_terms_and_valid_email()
    {
        var noTerms = await Register(Request(Unique(), acceptTerms: false));
        var badEmail = await Register(Request(Unique(), email: "keine-mail"));

        Assert.Equal(HttpStatusCode.BadRequest, noTerms.StatusCode);
        Assert.Contains("acceptTerms", (await ErrorsOf(noTerms)).Keys);
        Assert.Equal(HttpStatusCode.BadRequest, badEmail.StatusCode);
        Assert.Contains("email", (await ErrorsOf(badEmail)).Keys);
    }

    [DatabaseFact]
    public async Task Concurrent_registrations_with_the_same_username_create_exactly_one_profile()
    {
        var name = $"race-{Unique()}";

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => Register(Request(Unique(), username: name))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Accepted);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        await InScope(async (db, _) =>
        {
            Assert.Equal(1, await db.ArtistProfiles.CountAsync(p => p.Username == name));
            return 0;
        });
    }

    [DatabaseFact]
    public async Task Confirm_email_with_link_from_mail_confirms_the_account()
    {
        var s = Unique();
        await Register(Request(s));
        var (userId, token) = ParseLink(fixture.Emails.Single(s).TextBody);

        var response = await fixture.Client.PostAsJsonAsync("/api/auth/confirm-email", new { userId, token });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await InScope(async (_, users) =>
        {
            Assert.True((await users.FindByIdAsync(userId.ToString()))!.EmailConfirmed);
            return 0;
        });
    }

    [DatabaseFact]
    public async Task Confirm_email_rejects_tampered_or_unknown_tokens()
    {
        var s = Unique();
        await Register(Request(s));
        var (userId, token) = ParseLink(fixture.Emails.Single(s).TextBody);

        var tampered = await fixture.Client.PostAsJsonAsync("/api/auth/confirm-email",
            new { userId, token = token[..^3] + "abc" });
        var garbage = await fixture.Client.PostAsJsonAsync("/api/auth/confirm-email",
            new { userId, token = "***" });
        var unknownUser = await fixture.Client.PostAsJsonAsync("/api/auth/confirm-email",
            new { userId = Guid.NewGuid(), token });

        Assert.Equal(HttpStatusCode.BadRequest, tampered.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, garbage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownUser.StatusCode);
        await InScope(async (_, users) =>
        {
            Assert.False((await users.FindByIdAsync(userId.ToString()))!.EmailConfirmed);
            return 0;
        });
    }

    [DatabaseFact]
    public async Task Resend_confirmation_sends_a_new_link_and_never_reveals_accounts()
    {
        var s = Unique();
        await Register(Request(s));
        var before = fixture.Emails.Messages.Count(m => m.To == $"user-{s}@example.com");

        var known = await fixture.Client.PostAsJsonAsync("/api/auth/resend-confirmation",
            new { email = $"user-{s}@example.com" });
        var unknown = await fixture.Client.PostAsJsonAsync("/api/auth/resend-confirmation",
            new { email = $"nobody-{s}@example.com" });

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(before + 1, fixture.Emails.Messages.Count(m => m.To == $"user-{s}@example.com"));
        Assert.DoesNotContain(fixture.Emails.Messages, m => m.To == $"nobody-{s}@example.com");
    }
}

internal static class EmailTestExtensions
{
    /// <summary>Die (letzte) Bestätigungsmail für user-{suffix}@example.com.</summary>
    public static Athena.Api.Common.Email.EmailMessage Single(this CapturingEmailSender sender, string suffix) =>
        sender.Messages.Last(m => m.To == $"user-{suffix}@example.com" && m.Subject.Contains("bestätige"));
}
