using Athena.Api.Common.Contracts;
using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

/// <summary>Ein Konto ist aktiv, wenn es existiert und die E-Mail-Adresse bestaetigt ist.</summary>
public sealed class AccountStatus(UserManager<AppUser> users) : IAccountStatus
{
    public async Task<bool> IsActiveAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is { EmailConfirmed: true };
    }
}
