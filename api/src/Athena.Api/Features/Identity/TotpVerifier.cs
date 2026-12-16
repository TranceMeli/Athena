using System.Security.Cryptography;
using System.Text;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Identity;

/// <summary>
/// Checks codes of an authenticator app (RFC 6238: HMAC-SHA1, 30 seconds, 6 digits) and accepts every
/// code only once: the time step of the last accepted code is stored, and a code of the same or an
/// earlier step is rejected. Identity's own check would accept a code repeatedly within its window.
/// </summary>
public sealed class TotpVerifier(AthenaDbContext db, UserManager<AppUser> users, TimeProvider time)
{
    private const int StepSeconds = 30;
    private const int Digits = 6;

    // Tolerance for a clock that is slightly off, like Identity's own authenticator check (two steps either way).
    private const int WindowSteps = 2;

    public async Task<bool> VerifyAsync(AppUser user, string? code, CancellationToken cancellationToken = default)
    {
        if (code is not { Length: Digits } || !code.All(char.IsAsciiDigit))
        {
            return false;
        }

        var base32 = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(base32))
        {
            return false;
        }

        var key = DecodeBase32(base32);
        var current = time.GetUtcNow().ToUnixTimeSeconds() / StepSeconds;
        var given = Encoding.ASCII.GetBytes(code);

        // Check every step of the window without stopping early (no timing hint about which step matched).
        long? matched = null;
        for (var offset = -WindowSteps; offset <= WindowSteps; offset++)
        {
            var step = current + offset;
            var expected = Encoding.ASCII.GetBytes(Compute(key, step));
            if (CryptographicOperations.FixedTimeEquals(expected, given))
            {
                matched = step;
            }
        }

        if (matched is not { } accepted || accepted <= (user.LastTotpStep ?? -1))
        {
            return false;
        }

        // Claim the step atomically: of two simultaneous requests with the same code only one succeeds.
        var claimed = await db.Users
            .Where(u => u.Id == user.Id && (u.LastTotpStep == null || u.LastTotpStep < accepted))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastTotpStep, accepted), cancellationToken);

        if (claimed == 0)
        {
            return false;
        }

        user.LastTotpStep = accepted;
        return true;
    }

    /// <summary>Forgets the last used step, for example after a new secret key was generated.</summary>
    public async Task ResetAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        await db.Users
            .Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastTotpStep, (long?)null), cancellationToken);
        user.LastTotpStep = null;
    }

    private static string Compute(byte[] key, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, step);

        var hash = HMACSHA1.HashData(key, counter);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];

        return (binary % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static byte[] DecodeBase32(string text)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new List<byte>(text.Length * 5 / 8);
        var buffer = 0;
        var bits = 0;
        foreach (var c in text.Replace(" ", "").TrimEnd('=').ToUpperInvariant())
        {
            var value = alphabet.IndexOf(c);
            if (value < 0)
            {
                continue;
            }

            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                result.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }

        return [.. result];
    }
}
