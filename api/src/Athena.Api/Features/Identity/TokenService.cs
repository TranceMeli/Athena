using System.Text;
using Athena.Api.Common.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Athena.Api.Features.Identity;

/// <summary>Erzeugt kurzlebige JWT-Access-Tokens (HS256). Enthalten sind nur sub, sid, jti und Rollen.</summary>
public sealed class TokenService(IOptions<AthenaOptions> options, TimeProvider timeProvider)
{
    private readonly JsonWebTokenHandler _handler = new();

    public static SymmetricSecurityKey CreateKey(string signingKey) => new(Encoding.UTF8.GetBytes(signingKey));

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(
        Guid userId, Guid sessionId, IEnumerable<string> roles)
    {
        var auth = options.Value.Auth;
        var now = timeProvider.GetUtcNow();
        var expires = now.AddMinutes(auth.AccessTokenMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = auth.Issuer,
            Audience = auth.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(CreateKey(auth.SigningKey), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = userId.ToString(),
                ["sid"] = sessionId.ToString(),
                ["jti"] = Guid.NewGuid().ToString("N"),
                ["role"] = roles.ToArray(),
            },
        };

        return (_handler.CreateToken(descriptor), expires);
    }
}
