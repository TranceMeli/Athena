using Athena.Api.Common.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Identity;

/// <summary>Ein Konto ist aktiv, wenn es existiert und die E-Mail-Adresse bestaetigt ist.</summary>
public sealed class AccountStatus(UserManager<AppUser> users) : IAccountStatus
{
    public async Task<bool> IsActiveAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is { EmailConfirmed: true };
    }

    public async Task<string?> GetEmailAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is { EmailConfirmed: true } ? user.Email : null;
    }

    public async Task<IReadOnlySet<Guid>> FilterActiveAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var active = await users.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id) && u.EmailConfirmed)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);
        return active.ToHashSet();
    }
}
