namespace Athena.Api.Common.Contracts;

public sealed record ProfileSummary(string Username, string DisplayName);

/// <summary>Profil-Verweis fuer andere Module: Ids und Anzeigedaten, ohne die Profil-Entitaet zu kennen.</summary>
public sealed record ProfileRef(Guid ProfileId, Guid UserId, string Username, string DisplayName);

/// <summary>Lesender Vertrag: andere Module erfahren das Profil eines Benutzers, ohne das Profiles-Modul zu kennen.</summary>
public interface IProfileLookup
{
    Task<ProfileSummary?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<ProfileRef?> FindRefByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Sucht ein Profil nach Benutzername (Gross-/Kleinschreibung egal). Prueft nicht, ob das Konto aktiv ist.</summary>
    Task<ProfileRef?> FindRefByUsernameAsync(string username, CancellationToken cancellationToken);

    /// <summary>Hat der Kuenstler Kommentare auf Profil und Werken eingeschaltet?</summary>
    Task<bool> AreCommentsEnabledAsync(Guid profileId, CancellationToken cancellationToken);

    Task<ProfileRef?> FindRefByProfileIdAsync(Guid profileId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, ProfileRef>> FindRefsByProfileIdsAsync(
        IReadOnlyCollection<Guid> profileIds, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, ProfileRef>> FindRefsByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProfileRef>> FindRefsByUsernamesAsync(
        IReadOnlyCollection<string> usernames, CancellationToken cancellationToken);
}
