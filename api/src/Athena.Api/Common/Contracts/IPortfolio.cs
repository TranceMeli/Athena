namespace Athena.Api.Common.Contracts;

/// <summary>
/// Vertrag des Works-Moduls fuer andere Module (z. B. Favoriten): Ist ein Werk oder eine Sammlung gerade oeffentlich sichtbar?
/// Nur dann darf man sie als Favorit merken.
/// </summary>
public sealed record PortfolioWork(Guid Id, Guid ProfileId, string Title, string Slug, bool IsPublic);

public interface IPortfolio
{
    /// <summary>Sucht ein Werk eines Profils nach Slug (auch nicht oeffentliche; IsPublic sagt, ob es gerade oeffentlich ist).</summary>
    Task<PortfolioWork?> FindWorkAsync(Guid profileId, string slug, CancellationToken cancellationToken);

    Task<PortfolioWork?> FindWorkAsync(Guid workId, CancellationToken cancellationToken);

    Task<bool> IsPublicWorkAsync(Guid workId, CancellationToken cancellationToken);

    Task<bool> IsPublicCollectionAsync(Guid collectionId, CancellationToken cancellationToken);
}
