using Npgsql;

namespace Athena.IntegrationTests;

/// <summary>
/// Creates a fresh, empty PostgreSQL database for a test run and drops it afterwards.
/// Connection: environment variable TEST_DB_CONNECTION (a user with the CREATEDB right, any database),
/// the default is the local development user "athena". It never tests against the development database.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    public const string AdminConnectionVariable = "TEST_DB_CONNECTION";

    private const string DefaultAdminConnection =
        "Host=localhost;Port=5432;Database=postgres;Username=athena;Password=change-me-local-only;Timeout=3";

    private readonly string _adminConnectionString;

    private TestDatabase(string adminConnectionString, string name, string connectionString)
    {
        _adminConnectionString = adminConnectionString;
        Name = name;
        ConnectionString = connectionString;
    }

    public string Name { get; }

    public string ConnectionString { get; }

    public static string AdminConnectionString =>
        Environment.GetEnvironmentVariable(AdminConnectionVariable) is { Length: > 0 } value
            ? value
            : DefaultAdminConnection;

    /// <summary>Is the database server reachable with these credentials?</summary>
    public static bool IsAvailable()
    {
        try
        {
            using var connection = new NpgsqlConnection(AdminConnectionString);
            connection.Open();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<TestDatabase> CreateAsync()
    {
        var name = $"athena_test_{Guid.NewGuid():N}";

        await using (var admin = new NpgsqlConnection(AdminConnectionString))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText = $"CREATE DATABASE \"{name}\"";
            await command.ExecuteNonQueryAsync();
        }

        var builder = new NpgsqlConnectionStringBuilder(AdminConnectionString) { Database = name };
        return new TestDatabase(AdminConnectionString, name, builder.ConnectionString);
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        await using var admin = new NpgsqlConnection(_adminConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{Name}\" WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }
}
