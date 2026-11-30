namespace Athena.Api.Common.Contracts;

public enum ProvisionOutcome
{
    Created,
    UsernameTaken,
}

/// <summary>
/// Vertrag zwischen den Modulen Identity und Profiles: Bei der Registrierung legt das
/// Profiles-Modul das Kuenstlerprofil an, ohne dass sich beide Module direkt kennen.
/// </summary>
public interface IProfileProvisioning
{
    /// <summary>Formale Pruefung von Benutzername und Kuenstlername. Leer = gueltig.</summary>
    IReadOnlyDictionary<string, string[]> Validate(string? username, string? displayName);

    /// <summary>Legt das Profil an. Speichert sofort (gehoert zur Transaktion des Aufrufers).</summary>
    Task<ProvisionOutcome> CreateAsync(Guid userId, string username, string displayName, CancellationToken cancellationToken);
}
