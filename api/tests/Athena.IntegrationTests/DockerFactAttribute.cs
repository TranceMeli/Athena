using System.Diagnostics;

namespace Athena.IntegrationTests;

/// <summary>
/// Ueberspringt Tests, die Docker (Testcontainers) brauchen, wenn Docker lokal nicht verfuegbar ist.
/// In der CI ist Docker vorhanden, dort laufen sie.
/// </summary>
public sealed class DockerFactAttribute : FactAttribute
{
    private static readonly Lazy<bool> DockerAvailable = new(CheckDocker);

    public DockerFactAttribute()
    {
        if (!DockerAvailable.Value)
        {
            Skip = "Docker ist nicht verfuegbar.";
        }
    }

    private static bool CheckDocker()
    {
        try
        {
            var info = new ProcessStartInfo("docker", "info")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using var process = Process.Start(info);
            if (process is null)
            {
                return false;
            }

            return process.WaitForExit(5000) && process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}
