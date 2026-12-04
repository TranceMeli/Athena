namespace Athena.Api.Common.Contracts;

/// <summary>
/// Vertrag des Works-Moduls fuer andere Module (z. B. Favoriten): Ist ein Werk oder eine Sammlung gerade oeffentlich sichtbar?
/// Nur dann darf man sie als Favorit merken.
/// </summary>
public interface IPortfolio
{
    Task<bool> IsPublicWorkAsync(Guid workId, CancellationToken cancellationToken);

    Task<bool> IsPublicCollectionAsync(Guid collectionId, CancellationToken cancellationToken);
}
