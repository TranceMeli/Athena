namespace Athena.Api.Common.Contracts;

public sealed record ProfileSummary(string Username, string DisplayName);

/// <summary>Lesender Vertrag: andere Module erfahren das Profil eines Benutzers, ohne das Profiles-Modul zu kennen.</summary>
public interface IProfileLookup
{
    Task<ProfileSummary?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);
}
