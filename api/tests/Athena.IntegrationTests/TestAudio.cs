using System.Text;

namespace Athena.IntegrationTests;

/// <summary>Generates test audio at runtime (no binary files in the repo). The tags contain the word SECRET.</summary>
internal static class TestAudio
{
    public const string Secret = "SECRET-ARTIST";
    public const int FrameLength = 417; // MPEG-1 Layer III, 128 kbit/s, 44.1 kHz, without padding

    /// <summary>16-bit-Mono-PCM, still. Mit Metadaten: ein LIST/INFO-Block vor den Daten.</summary>
    public static byte[] Wav(int seconds, bool withMetadata = true, ushort formatTag = 1, int sampleRate = 8000)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        var data = new byte[seconds * sampleRate * 2];
        var list = withMetadata ? Encoding.ASCII.GetBytes("INFOIART" + "\u0010\u0000\u0000\u0000" + Secret + "\0\0\0") : [];

        writer.Write("RIFF"u8);
        writer.Write(4 + 8 + 16 + (list.Length > 0 ? 8 + list.Length : 0) + 8 + data.Length);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write(formatTag);
        writer.Write((ushort)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((ushort)2);
        writer.Write((ushort)16);
        if (list.Length > 0)
        {
            writer.Write("LIST"u8);
            writer.Write(list.Length);
            writer.Write(list);
        }

        writer.Write("data"u8);
        writer.Write(data.Length);
        writer.Write(data);
        return stream.ToArray();
    }

    public static byte[] Mp3Frames(int frames)
    {
        var all = new byte[frames * FrameLength];
        for (var i = 0; i < frames; i++)
        {
            var offset = i * FrameLength;
            all[offset] = 0xFF;
            all[offset + 1] = 0xFB;
            all[offset + 2] = 0x90;
            all[offset + 3] = 0x00;
        }

        return all;
    }

    /// <summary>MP3 with ID3v2 at the start and ID3v1 at the end (both with secret text).</summary>
    public static byte[] Mp3WithTags(int frames)
    {
        var v2Body = new byte[200];
        Encoding.ASCII.GetBytes(Secret).CopyTo(v2Body, 20);
        var v2 = new List<byte> { (byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0, 0, (byte)(v2Body.Length >> 7), (byte)(v2Body.Length & 0x7F) };
        v2.AddRange(v2Body);

        var v1 = new byte[128];
        Encoding.ASCII.GetBytes("TAG" + Secret).CopyTo(v1, 0);

        return [.. v2, .. Mp3Frames(frames), .. v1];
    }

    public static byte[] WithApeTail(byte[] mp3)
    {
        var ape = new byte[32];
        Encoding.ASCII.GetBytes("APETAGEX").CopyTo(ape, 0);
        BitConverter.GetBytes(32u + 20u).CopyTo(ape, 12); // size incl. footer, here with 20 bytes of content
        var body = Encoding.ASCII.GetBytes(Secret + new string('x', 7));
        return [.. mp3, .. body, .. ape];
    }
}
