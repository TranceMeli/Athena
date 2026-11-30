namespace Athena.IntegrationTests;

/// <summary>
/// Ueberspringt Tests, die eine PostgreSQL-Datenbank brauchen, wenn lokal keine erreichbar ist.
/// In der CI (Umgebungsvariable CI) oder mit REQUIRE_TEST_DB=1 werden sie nie uebersprungen,
/// sondern schlagen fehl, damit fehlende Datenbanken nicht unbemerkt bleiben.
/// </summary>
internal static class DatabaseAvailability
{
    private static readonly Lazy<bool> Available = new(TestDatabase.IsAvailable);

    public static string? SkipReason()
    {
        var mustRun = Environment.GetEnvironmentVariable("CI") is { Length: > 0 }
            || Environment.GetEnvironmentVariable("REQUIRE_TEST_DB") == "1";

        return !mustRun && !Available.Value
            ? "Keine PostgreSQL-Testdatenbank erreichbar (TEST_DB_CONNECTION)."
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
