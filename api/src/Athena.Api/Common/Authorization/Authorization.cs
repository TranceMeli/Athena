using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Athena.Api.Common.Authorization;

public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";
}

public static class AuthPolicies
{
    public const string Admin = "Admin";
}

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;

    /// <summary>Session id (= FamilyId of the refresh tokens) from the access token.</summary>
    public static Guid? GetSessionId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sid"), out var id) ? id : null;
}

/// <summary>Resources with an owner (profile, work, collection, ...).</summary>
public interface IOwnedResource
{
    Guid OwnerUserId { get; }
}

/// <summary>Requirement "owner of the resource (or admin)". Usage: authorizationService.AuthorizeAsync(user, resource, OwnerRequirement.Instance).</summary>
public sealed class OwnerRequirement : IAuthorizationRequirement
{
    public static readonly OwnerRequirement Instance = new();
}

public sealed class OwnerAuthorizationHandler : AuthorizationHandler<OwnerRequirement, IOwnedResource>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OwnerRequirement requirement, IOwnedResource resource)
    {
        var userId = context.User.GetUserId();
        if (userId is not null && (userId == resource.OwnerUserId || context.User.IsInRole(Roles.Admin)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
