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
/// Sessions = refresh token families. Every refresh token is replaced by a new one on use
/// (rotation). If an already used token is presented again after the grace period, that counts as
/// suspected theft and the whole family is revoked. Only the hash is in the database.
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
                    "Reused refresh token detected: session {SessionId} of user {UserId} is being revoked",
                    token.FamilyId, token.UserId);
                await RevokeSessionAsync(token.UserId, token.FamilyId, cancellationToken);
                return new RotationResult(RotationStatus.ReuseDetected);
            }

            // Within the grace period (e.g. second tab): treat like a normal renewal.
        }
        else
        {
            // Claim atomically: only one of several simultaneous requests sets UsedAt.
            var claimed = await db.RefreshTokens
                .Where(t => t.Id == token.Id && t.UsedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

            if (claimed == 0)
            {
                // Someone was a millisecond faster: counts as a grace case.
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

    /// <summary>Revokes the session the (raw) refresh token belongs to. Unknown tokens are ignored.</summary>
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

    /// <summary>
    /// After a change of security settings (password, two-step verification): signs out every device,
    /// including the current one, and starts a new session for the current device. A token that
    /// was copied earlier is worthless afterwards.
    /// </summary>
    public async Task<IssuedSession> RenewAllAsync(AppUser user, string? userAgent, CancellationToken cancellationToken)
    {
        await RevokeAllAsync(user.Id, exceptSessionId: null, cancellationToken);
        return await StartAsync(user, userAgent, cancellationToken);
    }

    /// <summary>Revokes all sessions of a user, optionally all but one.</summary>
    public async Task<int> RevokeAllAsync(Guid userId, Guid? exceptSessionId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.FamilyId != exceptSessionId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    /// <summary>Is the session still active? Checked on every authenticated request so that a revocation takes effect immediately.</summary>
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

    // The token has 256 bits of randomness, a fast hash (SHA-256) is enough.
    public static string Hash(string rawToken) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawToken)));

    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
}
