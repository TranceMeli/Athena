using System.Buffers.Binary;
using Athena.Api.Common.Contracts;

namespace Athena.Api.Features.Media;

internal sealed record AudioProcessResult(string Extension, string ContentType, int DurationSeconds, AudioError Error)
{
    public static AudioProcessResult Fail(AudioError error) => new("", "", 0, error);
}

/// <summary>
/// Prueft hochgeladenes Audio und schreibt eine bereinigte Kopie.
///
/// Sicherheit und Datenschutz:
/// - Das Format wird am Inhalt erkannt (MP3 mit Layer III, WAV), nie am Dateinamen oder Content-Type des Clients.
/// - Bei MP3 werden alle Frames geprueft und gezaehlt (Dauer, Beschaedigungen); ID3v2-, ID3v1- und APE-Tags
///   (Kuenstler, Software, Ort, Kommentare, Bilder) werden nicht uebernommen.
/// - Bei WAV werden nur "fmt " und "data" uebernommen, alle anderen Bloecke (LIST/INFO, bext, ID3, Kommentare) entfallen.
/// </summary>
internal static class AudioProcessor
{
    private const int MinDurationSeconds = 1;

    private static readonly int[] BitrateV1L3 = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
    private static readonly int[] BitrateV2L3 = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0];

    /// <summary>Liest die Datei am angegebenen Pfad und schreibt die bereinigte Fassung in <paramref name="output"/>.</summary>
    public static AudioProcessResult Process(string inputPath, Stream output)
    {
        try
        {
            using var input = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            if (input.Length < 12)
            {
                return AudioProcessResult.Fail(AudioError.Unsupported);
            }

            Span<byte> head = stackalloc byte[12];
            input.ReadExactly(head);
            input.Position = 0;

            if (head[..4].SequenceEqual("RIFF"u8) && head[8..12].SequenceEqual("WAVE"u8))
            {
                return ProcessWav(input, output);
            }

            if (head[..3].SequenceEqual("ID3"u8) || (head[0] == 0xFF && (head[1] & 0xE0) == 0xE0))
            {
                return ProcessMp3(input, output);
            }

            return AudioProcessResult.Fail(AudioError.Unsupported);
        }
        catch (Exception ex) when (ex is EndOfStreamException or IOException or ArgumentException or InvalidDataException)
        {
            return AudioProcessResult.Fail(AudioError.Corrupt);
        }
    }

    // ---------- WAV ----------

    private static AudioProcessResult ProcessWav(FileStream input, Stream output)
    {
        var length = input.Length;
        var position = 12L;
        byte[]? fmt = null;
        long dataStart = -1;
        long dataSize = 0;

        Span<byte> chunkHeader = stackalloc byte[8];
        while (position + 8 <= length)
        {
            input.Position = position;
            input.ReadExactly(chunkHeader);
            var id = chunkHeader[..4].ToArray();
            var size = (long)BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..]);
            var bodyStart = position + 8;

            if (id.AsSpan().SequenceEqual("fmt "u8))
            {
                if (size < 16 || size > 1024 || bodyStart + size > length)
                {
                    return AudioProcessResult.Fail(AudioError.Corrupt);
                }

                fmt = new byte[size];
                input.ReadExactly(fmt);
            }
            else if (id.AsSpan().SequenceEqual("data"u8))
            {
                dataStart = bodyStart;
                // Ein Datenstrom ohne bekannte Groesse (0 oder 0xFFFFFFFF) reicht bis zum Dateiende.
                dataSize = size == 0 || size == 0xFFFFFFFF || bodyStart + size > length ? length - bodyStart : size;
                break;
            }

            position = bodyStart + size + (size & 1);
        }

        if (fmt is null || dataStart < 0 || dataSize <= 0)
        {
            return AudioProcessResult.Fail(AudioError.Corrupt);
        }

        var formatTag = BinaryPrimitives.ReadUInt16LittleEndian(fmt.AsSpan(0, 2));
        var channels = BinaryPrimitives.ReadUInt16LittleEndian(fmt.AsSpan(2, 2));
        var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(fmt.AsSpan(4, 4));
        var byteRate = BinaryPrimitives.ReadUInt32LittleEndian(fmt.AsSpan(8, 4));
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(fmt.AsSpan(14, 2));

        // PCM, Gleitkomma oder erweitertes Format; alles andere (komprimierte WAV) wird nicht unterstuetzt.
        if (formatTag is not (1 or 3 or 0xFFFE)
            || channels is < 1 or > 8
            || sampleRate is < 8000 or > 384000
            || byteRate == 0
            || bits is < 8 or > 64)
        {
            return AudioProcessResult.Fail(AudioError.Unsupported);
        }

        var duration = (int)Math.Round((double)dataSize / byteRate);
        if (duration < MinDurationSeconds)
        {
            return AudioProcessResult.Fail(AudioError.TooShort);
        }

        var fmtPadded = fmt.Length + (fmt.Length & 1);
        var dataPadded = dataSize + (dataSize & 1);
        var riffSize = 4 + 8 + fmtPadded + 8 + dataPadded;
        if (riffSize > uint.MaxValue)
        {
            return AudioProcessResult.Fail(AudioError.TooLarge);
        }

        Span<byte> u32 = stackalloc byte[4];
        output.Write("RIFF"u8);
        BinaryPrimitives.WriteUInt32LittleEndian(u32, (uint)riffSize);
        output.Write(u32);
        output.Write("WAVEfmt "u8);
        BinaryPrimitives.WriteUInt32LittleEndian(u32, (uint)fmt.Length);
        output.Write(u32);
        output.Write(fmt);
        if ((fmt.Length & 1) == 1)
        {
            output.WriteByte(0);
        }

        output.Write("data"u8);
        BinaryPrimitives.WriteUInt32LittleEndian(u32, (uint)dataSize);
        output.Write(u32);
        input.Position = dataStart;
        CopyBytes(input, output, dataSize);
        if ((dataSize & 1) == 1)
        {
            output.WriteByte(0);
        }

        return new AudioProcessResult("wav", "audio/wav", duration, AudioError.None);
    }

    // ---------- MP3 ----------

    private readonly record struct Mp3Frame(int Length, int SamplesPerFrame, int SampleRate);

    private static AudioProcessResult ProcessMp3(FileStream input, Stream output)
    {
        var length = input.Length;
        var start = 0L;
        var end = length;

        Span<byte> buffer = stackalloc byte[10];

        // ID3v2 am Anfang (Groesse als "synchsafe" Zahl, optional mit Footer).
        input.ReadExactly(buffer);
        if (buffer[..3].SequenceEqual("ID3"u8))
        {
            var size = ((buffer[6] & 0x7F) << 21) | ((buffer[7] & 0x7F) << 14) | ((buffer[8] & 0x7F) << 7) | (buffer[9] & 0x7F);
            var footer = (buffer[5] & 0x10) != 0 ? 10 : 0;
            start = 10L + size + footer;
        }

        // ID3v1 (128 Bytes) und APEv2 (Footer 32 Bytes) am Ende.
        if (end - 128 >= start)
        {
            input.Position = end - 128;
            Span<byte> tag = stackalloc byte[3];
            input.ReadExactly(tag);
            if (tag.SequenceEqual("TAG"u8))
            {
                end -= 128;
            }
        }

        if (end - 32 >= start)
        {
            input.Position = end - 32;
            Span<byte> ape = stackalloc byte[32];
            input.ReadExactly(ape);
            if (ape[..8].SequenceEqual("APETAGEX"u8))
            {
                var size = BinaryPrimitives.ReadUInt32LittleEndian(ape[12..16]);
                var flags = BinaryPrimitives.ReadUInt32LittleEndian(ape[20..24]);
                var total = size + ((flags & 0x80000000) != 0 ? 32L : 0L);
                if (total <= end - start)
                {
                    end -= total;
                }
            }
        }

        if (start >= end)
        {
            return AudioProcessResult.Fail(AudioError.Corrupt);
        }

        // Ersten Frame suchen (nach Tags kann etwas Fuellmaterial stehen); drei Frames in Folge muessen passen.
        var first = FindFirstFrame(input, start, end);
        if (first < 0)
        {
            return AudioProcessResult.Fail(AudioError.Unsupported);
        }

        var position = first;
        long frames = 0;
        double seconds = 0;
        while (position + 4 <= end)
        {
            var frame = ReadFrame(input, position);
            if (frame is null || position + frame.Value.Length > end)
            {
                break; // Ende der Audiodaten (Ausschuss oder abgeschnittener letzter Frame)
            }

            frames++;
            seconds += (double)frame.Value.SamplesPerFrame / frame.Value.SampleRate;
            position += frame.Value.Length;
        }

        if (frames < 3)
        {
            return AudioProcessResult.Fail(AudioError.Corrupt);
        }

        var duration = (int)Math.Round(seconds);
        if (duration < MinDurationSeconds)
        {
            return AudioProcessResult.Fail(AudioError.TooShort);
        }

        input.Position = first;
        CopyBytes(input, output, position - first);
        return new AudioProcessResult("mp3", "audio/mpeg", duration, AudioError.None);
    }

    private static long FindFirstFrame(FileStream input, long start, long end)
    {
        var searchEnd = Math.Min(end - 4, start + 65536);
        for (var candidate = start; candidate <= searchEnd; candidate++)
        {
            if (LooksLikeFrameRun(input, candidate, end))
            {
                return candidate;
            }
        }

        return -1;
    }

    private static bool LooksLikeFrameRun(FileStream input, long position, long end)
    {
        for (var i = 0; i < 3; i++)
        {
            var frame = ReadFrame(input, position);
            if (frame is null)
            {
                return false;
            }

            position += frame.Value.Length;
            if (i < 2 && position + 4 > end)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Liest den Kopf eines MP3-Frames (nur MPEG Layer III) und berechnet seine Laenge; null bei ungueltigem Kopf.</summary>
    private static Mp3Frame? ReadFrame(FileStream input, long position)
    {
        if (position < 0 || position + 4 > input.Length)
        {
            return null;
        }

        Span<byte> header = stackalloc byte[4];
        input.Position = position;
        if (input.Read(header) < 4 || header[0] != 0xFF || (header[1] & 0xE0) != 0xE0)
        {
            return null;
        }

        var version = (header[1] >> 3) & 3; // 0 = 2.5, 1 = reserviert, 2 = 2, 3 = 1
        var layer = (header[1] >> 1) & 3;   // 1 = Layer III
        if (version == 1 || layer != 1)
        {
            return null;
        }

        var bitrateIndex = header[2] >> 4;
        var rateIndex = (header[2] >> 2) & 3;
        var padding = (header[2] >> 1) & 1;
        if (bitrateIndex is 0 or 15 || rateIndex == 3)
        {
            return null;
        }

        var isV1 = version == 3;
        var bitrate = (isV1 ? BitrateV1L3 : BitrateV2L3)[bitrateIndex] * 1000;
        var sampleRate = version switch
        {
            3 => rateIndex switch { 0 => 44100, 1 => 48000, _ => 32000 },
            2 => rateIndex switch { 0 => 22050, 1 => 24000, _ => 16000 },
            _ => rateIndex switch { 0 => 11025, 1 => 12000, _ => 8000 },
        };

        var samples = isV1 ? 1152 : 576;
        var frameLength = (isV1 ? 144 : 72) * bitrate / sampleRate + padding;
        return frameLength < 4 ? null : new Mp3Frame(frameLength, samples, sampleRate);
    }

    private static void CopyBytes(Stream input, Stream output, long count)
    {
        var buffer = new byte[81920];
        while (count > 0)
        {
            var read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, count));
            if (read <= 0)
            {
                throw new EndOfStreamException();
            }

            output.Write(buffer, 0, read);
            count -= read;
        }
    }
}
