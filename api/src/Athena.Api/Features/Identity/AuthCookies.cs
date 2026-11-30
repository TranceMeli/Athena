using Athena.Api.Common.Configuration;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Identity;

/// <summary>
/// Cookie-Namen und -Attribute fuer Access und Refresh Token. Beide sind HttpOnly, damit JavaScript
/// sie nie lesen kann. Mit CookieSecure (Produktion) gelten die Praefixe __Host- bzw. __Secure-.
/// </summary>
public sealed class AuthCookies(IOptions<AthenaOptions> options)
{
    public const string RefreshPath = "/api/auth";

    private AuthOptions Auth => options.Value.Auth;

    public string AccessName => Auth.CookieSecure ? "__Host-athena_at" : "athena_at";

    // __Host- verlangt Path=/, der Refresh-Cookie ist auf /api/auth beschraenkt, daher __Secure-.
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
