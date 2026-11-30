using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace Athena.UnitTests;

public class OwnerAuthorizationHandlerTests
{
    private sealed record Resource(Guid OwnerUserId) : IOwnedResource;

    private static ClaimsPrincipal User(Guid? id, params string[] roles)
    {
        var claims = new List<Claim>();
        if (id is not null)
        {
            claims.Add(new Claim("sub", id.Value.ToString()));
        }

        claims.AddRange(roles.Select(r => new Claim("role", r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test", "sub", "role"));
    }

    private static async Task<bool> Authorize(ClaimsPrincipal user, IOwnedResource resource)
    {
        var requirement = OwnerRequirement.Instance;
        var context = new AuthorizationHandlerContext([requirement], user, resource);
        await new OwnerAuthorizationHandler().HandleAsync(context);
        return context.HasSucceeded;
    }

    [Fact]
    public async Task Owner_is_allowed()
    {
        var id = Guid.NewGuid();

        Assert.True(await Authorize(User(id), new Resource(id)));
    }

    [Fact]
    public async Task Other_user_is_denied()
    {
        Assert.False(await Authorize(User(Guid.NewGuid(), Roles.User), new Resource(Guid.NewGuid())));
    }

    [Fact]
    public async Task Admin_is_allowed_on_any_resource()
    {
        Assert.True(await Authorize(User(Guid.NewGuid(), Roles.Admin), new Resource(Guid.NewGuid())));
    }

    [Fact]
    public async Task Anonymous_is_denied()
    {
        Assert.False(await Authorize(User(null), new Resource(Guid.NewGuid())));
    }
}
