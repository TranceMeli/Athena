namespace Athena.Api.Common.Contracts;

public enum ProvisionOutcome
{
    Created,
    UsernameTaken,
}

/// <summary>
/// Contract between the modules Identity and Profiles: on registration the
/// Profiles module creates the artist profile, without the two modules knowing each other directly.
/// </summary>
public interface IProfileProvisioning
{
    /// <summary>Formal check of username and artist name. Empty = valid.</summary>
    IReadOnlyDictionary<string, string[]> Validate(string? username, string? displayName);

    /// <summary>Creates the profile. Saves immediately (part of the caller's transaction).</summary>
    Task<ProvisionOutcome> CreateAsync(Guid userId, string username, string displayName, CancellationToken cancellationToken);
}
