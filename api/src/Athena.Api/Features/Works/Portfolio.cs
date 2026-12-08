using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Works;

public sealed class Portfolio(AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts, TimeProvider time) : IPortfolio
{
    public async Task<PortfolioWork?> FindWorkAsync(Guid profileId, string slug, CancellationToken cancellationToken)
    {
        var work = await db.CreativeWorks.AsNoTracking()
            .FirstOrDefaultAsync(w => w.ProfileId == profileId && w.Slug == slug && w.DeletedAt == null, cancellationToken);
        return await ToPortfolioWorkAsync(work, cancellationToken);
    }

    public async Task<PortfolioWork?> FindWorkAsync(Guid workId, CancellationToken cancellationToken)
    {
        var work = await db.CreativeWorks.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workId && w.DeletedAt == null, cancellationToken);
        return await ToPortfolioWorkAsync(work, cancellationToken);
    }

    private async Task<PortfolioWork?> ToPortfolioWorkAsync(CreativeWork? work, CancellationToken cancellationToken) =>
        work is null
            ? null
            : new PortfolioWork(work.Id, work.ProfileId, work.Title, work.Slug,
                work.IsLive(time.GetUtcNow()) && await AuthorActiveAsync(work.ProfileId, cancellationToken));

    public async Task<bool> IsPublicWorkAsync(Guid workId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var work = await db.CreativeWorks.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workId, cancellationToken);
        return work is not null && work.IsLive(now) && await AuthorActiveAsync(work.ProfileId, cancellationToken);
    }

    public async Task<bool> IsPublicCollectionAsync(Guid collectionId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var collection = await db.WorkCollections.AsNoTracking().FirstOrDefaultAsync(c => c.Id == collectionId, cancellationToken);
        return collection is not null && collection.IsLive(now) && await AuthorActiveAsync(collection.ProfileId, cancellationToken);
    }

    private async Task<bool> AuthorActiveAsync(Guid profileId, CancellationToken cancellationToken)
    {
        var author = await profiles.FindRefByProfileIdAsync(profileId, cancellationToken);
        return author is not null && await accounts.IsActiveAsync(author.UserId, cancellationToken);
    }
}
