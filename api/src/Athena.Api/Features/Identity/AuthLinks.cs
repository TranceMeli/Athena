using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Athena.Api.Features.Identity;

/// <summary>Links in system mails and encoding of the Identity tokens (URL-safe, Base64Url).</summary>
public static class AuthLinks
{
    public static string EncodeToken(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    public static bool TryDecodeToken(string? encoded, out string token)
    {
        token = "";
        if (string.IsNullOrWhiteSpace(encoded))
        {
            return false;
        }

        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded));
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static string Create(string publicOrigin, string path, params (string Key, string Value)[] query)
    {
        var parts = query.Select(q => $"{q.Key}={Uri.EscapeDataString(q.Value)}");
        return $"{publicOrigin.TrimEnd('/')}/{path.TrimStart('/')}?{string.Join('&', parts)}";
    }
}
