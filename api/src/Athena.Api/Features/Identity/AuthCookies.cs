using Athena.Api.Common.Configuration;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Identity;

/// <summary>
/// Cookie names and attributes for access and refresh tokens. Both are HttpOnly so that JavaScript
/// can never read them. With CookieSecure (production) the prefixes __Host- and __Secure- apply.
/// </summary>
public sealed class AuthCookies(IOptions<AthenaOptions> options)
{
    public const string RefreshPath = "/api/auth";

    private AuthOptions Auth => options.Value.Auth;

    public string AccessName => Auth.CookieSecure ? "__Host-athena_at" : "athena_at";

    // __Host- requires Path=/, the refresh cookie is restricted to /api/auth, hence __Secure-.
    public string RefreshName => Auth.CookieSecure ? "__Secure-athena_rt" : "athena_rt";

    public void SetAccess(HttpResponse response, string token, DateTimeOffset expires) =>
        response.Cookies.Append(AccessName, token, Create("/", SameSiteMode.Lax, expires));

    public void SetRefresh(HttpResponse response, string token, DateTimeOffset expires) =>
        response.Cookies.Append(RefreshName, token, Create(RefreshPath, SameSiteMode.Strict, expires));

    public string? ReadRefresh(HttpRequest request) =>
        request.Cookies.TryGetValue(RefreshName, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    public void Clear(HttpResponse response)
    {
        response.Cookies.Delete(AccessName, Create("/", SameSiteMode.Lax, null));
        response.Cookies.Delete(RefreshName, Create(RefreshPath, SameSiteMode.Strict, null));
    }

    private CookieOptions Create(string path, SameSiteMode sameSite, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = Auth.CookieSecure,
        SameSite = sameSite,
        Path = path,
        Expires = expires,
        IsEssential = true,
    };
}
