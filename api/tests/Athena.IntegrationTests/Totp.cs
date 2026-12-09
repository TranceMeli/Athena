using System.Security.Cryptography;
using System.Text.Json;

namespace Athena.IntegrationTests;

/// <summary>Berechnet TOTP-Codes (RFC 6238: SHA-1, 30 Sekunden, 6 Stellen) wie eine Authenticator-App.</summary>
internal static class Totp
{
    public static string Code(string base32Key, int stepOffset = 0)
    {
        var key = Base32Decode(base32Key.Replace(" ", ""));
        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30 + stepOffset;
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

    /// <summary>Schaltet die Zwei-Faktor-Anmeldung fuer den angemeldeten Client ein und gibt Schluessel und Wiederherstellungscodes zurueck.</summary>
    public static async Task<(string Key, string[] RecoveryCodes)> EnableAsync(TestClient client)
    {
        var setup = JsonDocument.Parse(await (await client.PostAsync("/api/me/mfa/setup")).Content.ReadAsStringAsync()).RootElement;
        var key = setup.GetProperty("key").GetString()!;
        var enabled = await client.PostAsync("/api/me/mfa/enable", new { code = Code(key) });
        enabled.EnsureSuccessStatusCode();
        var codes = JsonDocument.Parse(await enabled.Content.ReadAsStringAsync()).RootElement.GetProperty("recoveryCodes")
            .EnumerateArray().Select(e => e.GetString()!).ToArray();
        return (key, codes);
    }
}
