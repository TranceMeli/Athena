using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Athena.IntegrationTests;

/// <summary>Durchstich mit echter PostgreSQL-Datenbank (nur mit Docker).</summary>
public class ReadyWithDatabaseTests : IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;

    public async Task InitializeAsync()
    {
        if (!DockerAvailable())
        {
            return;
        }

        _postgres = new PostgreSqlBuilder("postgres:17").Build();
        await _postgres.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
    }

    private static bool DockerAvailable() => new DockerFactAttribute().Skip is null;

    [DockerFact]
    public async Task Ready_returns_ok_with_running_database()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Default", _postgres!.GetConnectionString());
            builder.UseSetting("Athena:Auth:SigningKey", "dev-only-test-signing-key-0123456789abcdef");
        });

        var response = await factory.CreateClient().GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal("ok", body!["database"]);
    }
}
