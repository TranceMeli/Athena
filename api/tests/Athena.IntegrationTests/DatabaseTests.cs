using System.Net;
using System.Net.Http.Json;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Athena.IntegrationTests;

public class DatabaseTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [DatabaseFact]
    public async Task Ready_returns_ok_with_running_database()
    {
        var response = await fixture.Client.GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal("ok", body!["database"]);
    }

    /// <summary>
    /// Schlaegt fehl, wenn das Modell geaendert wurde, ohne eine Migration zu erzeugen
    /// (dotnet ef migrations add ...).
    /// </summary>
    [DatabaseFact]
    public async Task Model_has_no_pending_changes_compared_to_migrations()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AthenaDbContext>();

        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }
}
