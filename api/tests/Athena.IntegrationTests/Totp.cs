using System.Security.Cryptography;
using System.Text.Json;

namespace Athena.IntegrationTests;

/// <summary>Computes TOTP codes (RFC 6238: SHA-1, 30 seconds, 6 digits) like an authenticator app.</summary>
internal static class Totp
{
    /// <summary>The code for the time of the API's clock (<see cref="ApiFixture.Time"/>), optionally some 30-second steps off.</summary>
    public static string Code(string base32Key, DateTimeOffset now, int stepOffset = 0)
    {
        var key = Base32Decode(base32Key.Replace(" ", ""));
        var counter = now.ToUnixTimeSeconds() / 30 + stepOffset;
        var message = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(message);
        }

        var hash = HMACSHA1.HashData(key, message);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    /// <summary>
    /// A code the API has not seen yet: every code is accepted only once, so the clock of the API
    /// is moved to the next 30-second step first.
    /// </summary>
    public static string Next(ApiFixture fixture, string base32Key)
    {
        fixture.Time.Advance(TimeSpan.FromSeconds(30));
        return Code(base32Key, fixture.Time.GetUtcNow());
    }

    private static byte[] Base32Decode(string text)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = 0;
        var value = 0;
        var result = new List<byte>();
        foreach (var c in text.ToUpperInvariant())
        {
            value = (value << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits >= 8)
            {
                result.Add((byte)((value >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }

        return [.. result];
    }

    /// <summary>Switches two-step verification on for the signed-in client and returns key and recovery codes.</summary>
    public static async Task<(string Key, string[] RecoveryCodes)> EnableAsync(TestClient client, ApiFixture fixture, string password)
    {
        var setup = JsonDocument.Parse(await (await client.PostAsync("/api/me/mfa/setup", new { password })).Content.ReadAsStringAsync()).RootElement;
        var key = setup.GetProperty("key").GetString()!;
        var enabled = await client.PostAsync("/api/me/mfa/enable", new { code = Next(fixture, key) });
        enabled.EnsureSuccessStatusCode();
        var codes = JsonDocument.Parse(await enabled.Content.ReadAsStringAsync()).RootElement.GetProperty("recoveryCodes")
            .EnumerateArray().Select(e => e.GetString()!).ToArray();
        return (key, codes);
    }
}
