using System.Security.Cryptography;
using Athena.Api.Common.Configuration;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Identity;

public sealed record IssuedSession(
    string AccessToken,
    DateTimeOffset AccessExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshExpiresAt,
    Guid SessionId);

public enum RotationStatus
{
    Rotated,
    Invalid,
    ReuseDetected,
}

public sealed record RotationResult(RotationStatus Status, AppUser? User = null, IssuedSession? Session = null);

public sealed record SessionInfo(Guid Id, DateTimeOffset StartedAt, DateTimeOffset LastSeenAt, string? UserAgent, bool IsCurrent);

/// <summary>
/// Sitzungen = Refresh-Token-Familien. Jedes Refresh Token wird bei der Nutzung durch ein neues ersetzt
/// (Rotation). Wird ein bereits benutztes Token nach der Gnadenfrist erneut vorgelegt, gilt das als
/// Diebstahlsverdacht und die gesamte Familie wird widerrufen. In der Datenbank liegt nur der Hash.
/// </summary>
public sealed class SessionService(
    AthenaDbContext db,
    UserManager<AppUser> users,
    TokenService tokens,
    TimeProvider timeProvider,
    IOptions<AthenaOptions> options,
    ILogger<SessionService> logger)
{
    private AuthOptions Auth => options.Value.Auth;

    public async Task<IssuedSession> StartAsync(AppUser user, string? userAgent, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var familyId = Guid.CreateVersion7();
        var expires = now.AddDays(Auth.RefreshTokenDays);

        var (raw, entity) = NewToken(user.Id, familyId, now, sessionStartedAt: now, expires, userAgent);
        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildAsync(user, familyId, raw, expires);
    }

    public async Task<RotationResult> RotateAsync(string rawToken, string? userAgent, CancellationToken cancellationToken)
    {
        var hash = Hash(rawToken);
        var token = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null)
        {
            return new RotationResult(RotationStatus.Invalid);
        }

        var now = timeProvider.GetUtcNow();
        if (token.RevokedAt is not null || token.ExpiresAt <= now)
        {
            return new RotationResult(RotationStatus.Invalid);
        }

        var grace = TimeSpan.FromSeconds(Auth.RefreshGraceSeconds);

        if (token.UsedAt is not null)
        {
            if (now - token.UsedAt.Value > grace)
            {
                logger.LogWarning(
                    "Wiederverwendetes Refresh Token erkannt: Sitzung {SessionId} von Benutzer {UserId} wird widerrufen",
                    token.FamilyId, token.UserId);
                await RevokeSessionAsync(token.UserId, token.FamilyId, cancellationToken);
                return new RotationResult(RotationStatus.ReuseDetected);
            }

            // Innerhalb der Gnadenfrist (z. B. zweiter Tab): wie eine normale Erneuerung behandeln.
        }
        else
        {
            // Atomar beanspruchen: nur eine von mehreren gleichzeitigen Anfragen setzt UsedAt.
            var claimed = await db.RefreshTokens
                .Where(t => t.Id == token.Id && t.UsedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

            if (claimed == 0)
            {
                // Jemand war eine Millisekunde schneller: gilt als Gnadenfall.
                logger.LogDebug("Refresh Token {TokenId} gleichzeitig benutzt, Gnadenfrist greift", token.Id);
            }
        }

        var user = await users.FindByIdAsync(token.UserId.ToString());
        if (user is null || await users.IsLockedOutAsync(user))
        {
            await RevokeSessionAsync(token.UserId, token.FamilyId, cancellationToken);
            return new RotationResult(RotationStatus.Invalid);
        }

        var sessionEnd = token.SessionStartedAt.AddDays(Auth.AbsoluteSessionDays);
        if (sessionEnd <= now)
        {
            await RevokeSessionAsync(token.UserId, token.FamilyId, cancellationToken);
            return new RotationResult(RotationStatus.Invalid);
        }

        var expires = Min(now.AddDays(Auth.RefreshTokenDays), sessionEnd);
        var (raw, next) = NewToken(user.Id, token.FamilyId, now, token.SessionStartedAt, expires, userAgent);

        token.ReplacedById ??= next.Id;
        db.RefreshTokens.Add(next);
        await db.SaveChangesAsync(cancellationToken);

        return new RotationResult(RotationStatus.Rotated, user, await BuildAsync(user, token.FamilyId, raw, expires));
    }

    /// <summary>Widerruft die Sitzung, zu der das (rohe) Refresh Token gehoert. Unbekannte Tokens werden ignoriert.</summary>
    public async Task RevokeByTokenAsync(string rawToken, CancellationToken cancellationToken)
    {
        var hash = Hash(rawToken);
        var token = await db.RefreshTokens
            .AsNoTracking()
            .Where(t => t.TokenHash == hash)
            .Select(t => new { t.UserId, t.FamilyId })
            .FirstOrDefaultAsync(cancellationToken);

        if (token is not null)
        {
            await RevokeSessionAsync(token.UserId, token.FamilyId, cancellationToken);
        }
    }

    public async Task<int> RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return await db.RefreshTokens
            .Where(t => t.UserId == userId && t.FamilyId == sessionId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    /// <summary>Widerruft alle Sitzungen eines Benutzers, optional bis auf eine.</summary>
    public async Task<int> RevokeAllAsync(Guid userId, Guid? exceptSessionId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.FamilyId != exceptSessionId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    /// <summary>Ist die Sitzung noch aktiv? Wird bei jeder authentifizierten Anfrage geprueft, damit ein Widerruf sofort wirkt.</summary>
    public Task<bool> IsSessionActiveAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken) =>
        db.RefreshTokens.AnyAsync(
            t => t.UserId == userId && t.FamilyId == sessionId && t.RevokedAt == null, cancellationToken);

    public async Task<IReadOnlyList<SessionInfo>> ListAsync(Guid userId, Guid? currentSessionId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var tokens = await db.RefreshTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now)
            .ToListAsync(cancellationToken);

        return tokens
            .GroupBy(t => t.FamilyId)
            .Select(g =>
            {
                var latest = g.OrderByDescending(t => t.LastSeenAt).First();
                return new SessionInfo(
                    g.Key, g.Min(t => t.SessionStartedAt), latest.LastSeenAt, latest.UserAgent, g.Key == currentSessionId);
            })
            .OrderByDescending(s => s.LastSeenAt)
            .ToList();
    }

    private async Task<IssuedSession> BuildAsync(AppUser user, Guid sessionId, string rawRefresh, DateTimeOffset refreshExpires)
    {
        var roles = await users.GetRolesAsync(user);
        var (access, accessExpires) = tokens.CreateAccessToken(user.Id, sessionId, roles);
        return new IssuedSession(access, accessExpires, rawRefresh, refreshExpires, sessionId);
    }

    private static (string Raw, RefreshToken Entity) NewToken(
        Guid userId, Guid familyId, DateTimeOffset now, DateTimeOffset sessionStartedAt,
        DateTimeOffset expires, string? userAgent)
    {
        var raw = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var entity = new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            FamilyId = familyId,
            TokenHash = Hash(raw),
            CreatedAt = now,
            SessionStartedAt = sessionStartedAt,
            ExpiresAt = expires,
            LastSeenAt = now,
            UserAgent = userAgent is { Length: > 512 } ? userAgent[..512] : userAgent,
        };

        return (raw, entity);
    }

    // Das Token hat 256 Bit Zufall, ein schneller Hash (SHA-256) genuegt.
    public static string Hash(string rawToken) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawToken)));

    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
}
