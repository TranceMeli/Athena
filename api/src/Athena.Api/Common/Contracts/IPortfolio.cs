namespace Athena.Api.Common.Contracts;

/// <summary>
/// Contract of the Works module for other modules (e.g. favorites): is a work or collection currently publicly visible?
/// Only then may it be saved as a favorite.
/// </summary>
public sealed record PortfolioWork(Guid Id, Guid ProfileId, string Title, string Slug, bool IsPublic);

public interface IPortfolio
{
    /// <summary>Finds a work of a profile by slug (also non-public ones; IsPublic says whether it is currently public).</summary>
    Task<PortfolioWork?> FindWorkAsync(Guid profileId, string slug, CancellationToken cancellationToken);

    Task<PortfolioWork?> FindWorkAsync(Guid workId, CancellationToken cancellationToken);

    Task<bool> IsPublicWorkAsync(Guid workId, CancellationToken cancellationToken);

    Task<bool> IsPublicCollectionAsync(Guid collectionId, CancellationToken cancellationToken);
}
