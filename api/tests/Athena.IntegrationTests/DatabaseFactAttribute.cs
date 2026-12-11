namespace Athena.IntegrationTests;

/// <summary>
/// Skips tests that need a PostgreSQL database if none is reachable locally.
/// In CI (environment variable CI) or with REQUIRE_TEST_DB=1 they are never skipped,
/// but fail, so that missing databases do not go unnoticed.
/// </summary>
internal static class DatabaseAvailability
{
    private static readonly Lazy<bool> Available = new(TestDatabase.IsAvailable);

    public static string? SkipReason()
    {
        var mustRun = Environment.GetEnvironmentVariable("CI") is { Length: > 0 }
            || Environment.GetEnvironmentVariable("REQUIRE_TEST_DB") == "1";

        return !mustRun && !Available.Value
            ? "No PostgreSQL test database reachable (TEST_DB_CONNECTION)."
            : null;
    }
}

public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute() => Skip = DatabaseAvailability.SkipReason();
}

public sealed class DatabaseTheoryAttribute : TheoryAttribute
{
    public DatabaseTheoryAttribute() => Skip = DatabaseAvailability.SkipReason();
}
