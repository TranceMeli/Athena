using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Athena.Api.Common.Email;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace Athena.IntegrationTests;

/// <summary>Intercepts sent mails so that tests can read confirmation links.</summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public IReadOnlyCollection<EmailMessage> Messages => _messages;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }
}

public sealed record TestUser(Guid Id, string Email, string Password, string Username);

/// <summary>
/// Starts the complete API against a fresh test database (with all migrations).
/// One instance per test class (IClassFixture). The time of the API can be controlled through <see cref="Time"/>.
/// </summary>
public partial class ApiFixture : IAsyncLifetime
{
    public const string SigningKey = "dev-only-test-signing-key-0123456789abcdef";
    public const string GoodPassword = "a-long-password-123";

    private TestDatabase? _database;
    private WebApplicationFactory<Program>? _factory;

    /// <summary>Allowed auth requests per minute. Tests that check the limit override this.</summary>
    protected virtual string AuthRateLimit => "100000";

    /// <summary>Storage limit per profile in bytes; null = default. Tests of the storage limit set a small value.</summary>
    protected virtual string? MaxBytesPerProfile => null;

    public CapturingEmailSender Emails { get; } = new();

    /// <summary>Own media folder per fixture (deleted on cleanup).</summary>
    public string MediaDirectory { get; } = Path.Combine(Path.GetTempPath(), "athena-it-media-" + Guid.NewGuid().ToString("N"));

    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    public TestClient Client { get; private set; } = null!;

    public IServiceProvider Services => _factory!.Services;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();

        try
        {
            await StartAsync();
        }
        catch
        {
            // If the startup fails, xUnit does not call DisposeAsync: drop the test database ourselves.
            await DisposeAsync();
            throw;
        }
    }

    private async Task StartAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Default", _database.ConnectionString);
            builder.UseSetting("Athena:Auth:SigningKey", SigningKey);
            builder.UseSetting("Athena:RateLimits:AuthPerMinute", AuthRateLimit);
            if (MaxBytesPerProfile is not null)
            {
                builder.UseSetting("Athena:Storage:MaxBytesPerProfile", MaxBytesPerProfile);
            }
            builder.UseSetting("Athena:PublicOrigin", "http://localhost:8080");
            builder.UseSetting("Athena:AllowedOrigins:0", "http://localhost:3100");
            builder.UseSetting("Athena:Storage:LocalPath", MediaDirectory);
            builder.UseSetting("Athena:Storage:MaxAvatarBytes", "200000"); // small, so that tests can easily check "too large"
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(Emails);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Time);
            });
        });

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AthenaDbContext>();
            await db.Database.MigrateAsync();
        }

        Client = NewClient();
    }

    /// <summary>New client with its own cookie store (like another device or browser profile).</summary>
    public TestClient NewClient()
    {
        var jar = new CookieContainer();
        return new TestClient(_factory!.CreateDefaultClient(new CookieJarHandler(jar)), jar);
    }

    /// <summary>Registers a user and confirms the email through the link from the mail.</summary>
    public async Task<TestUser> CreateConfirmedUserAsync(TestClient? client = null)
    {
        client ??= Client;
        var s = Guid.NewGuid().ToString("N")[..10];
        var user = new TestUser(Guid.Empty, $"user-{s}@example.com", GoodPassword, $"user-{s}");

        var register = await client.PostAsync("/api/auth/register", new
        {
            email = user.Email,
            password = user.Password,
            username = user.Username,
            displayName = "Test User",
            acceptTerms = true,
        });
        register.EnsureSuccessStatusCode();

        var (userId, token) = ParseLink(LastMail(user.Email, "confirm your email").TextBody, "confirm-email");
        var confirm = await client.PostAsync("/api/auth/confirm-email", new { userId, token });
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        return user with { Id = userId };
    }

    /// <summary>New client, user registered, confirmed and signed in.</summary>
    public async Task<(TestClient Client, TestUser User)> CreateLoggedInUserAsync()
    {
        var client = NewClient();
        var user = await CreateConfirmedUserAsync(client);
        var login = await client.PostAsync("/api/auth/login", new { email = user.Email, password = user.Password });
        login.EnsureSuccessStatusCode();
        return (client, user);
    }

    public EmailMessage LastMail(string to, string subjectPart) =>
        Emails.Messages.Last(m => m.To == to && m.Subject.Contains(subjectPart));

    public static (Guid UserId, string Token) ParseLink(string mailBody, string path)
    {
        var match = LinkPattern(path).Match(mailBody);
        Assert.True(match.Success, $"No link to /{path} found in the mail.");
        return (Guid.Parse(match.Groups["id"].Value), match.Groups["token"].Value);
    }

    private static Regex LinkPattern(string path) =>
        new($@"{Regex.Escape(path)}\?userId=(?<id>[0-9a-f-]{{36}})(?:&newEmail=[^&\s]+)?&token=(?<token>[A-Za-z0-9_-]+)");

    /// <summary>Value of a cookie from the Set-Cookie headers of a response.</summary>
    public static string? SetCookieHeader(HttpResponseMessage response, string cookieName) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith(cookieName + "=", StringComparison.Ordinal))
            : null;

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }

        if (Directory.Exists(MediaDirectory))
        {
            Directory.Delete(MediaDirectory, recursive: true);
        }
    }
}
