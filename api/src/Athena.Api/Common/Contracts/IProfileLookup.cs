namespace Athena.Api.Common.Contracts;

public sealed record ProfileSummary(string Username, string DisplayName);

/// <summary>Profile reference for other modules: ids and display data, without knowing the profile entity.</summary>
public sealed record ProfileRef(Guid ProfileId, Guid UserId, string Username, string DisplayName);

/// <summary>Read-only contract: other modules learn the profile of a user without knowing the Profiles module.</summary>
public interface IProfileLookup
{
    Task<ProfileSummary?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<ProfileRef?> FindRefByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Finds a profile by username (case-insensitive). Does not check whether the account is active.</summary>
    Task<ProfileRef?> FindRefByUsernameAsync(string username, CancellationToken cancellationToken);

    /// <summary>Has the artist switched on comments on the profile and works?</summary>
    Task<bool> AreCommentsEnabledAsync(Guid profileId, CancellationToken cancellationToken);

    Task<ProfileRef?> FindRefByProfileIdAsync(Guid profileId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, ProfileRef>> FindRefsByProfileIdsAsync(
        IReadOnlyCollection<Guid> profileIds, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, ProfileRef>> FindRefsByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProfileRef>> FindRefsByUsernamesAsync(
        IReadOnlyCollection<string> usernames, CancellationToken cancellationToken);
}
