using System.Text;
using Athena.Api.Common.Contracts;
using Athena.Api.Features.Media;

namespace Athena.UnitTests;

public class AudioProcessorTests
{
    private static (AudioProcessResult Result, byte[] Output) Run(byte[] input)
    {
        var path = Path.Combine(Path.GetTempPath(), "athena-test-" + Guid.NewGuid().ToString("N"));
        File.WriteAllBytes(path, input);
        try
        {
            using var output = new MemoryStream();
            var result = AudioProcessor.Process(path, output);
            return (result, output.ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static bool Contains(byte[] data, string text) =>
        data.AsSpan().IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;

    // ---------- WAV ----------

    [Fact]
    public void Wav_keeps_only_format_and_data_and_reports_the_duration()
    {
        var (result, output) = Run(TestAudio.Wav(seconds: 3));

        Assert.Equal(AudioError.None, result.Error);
        Assert.Equal(("wav", "audio/wav", 3), (result.Extension, result.ContentType, result.DurationSeconds));
        Assert.False(Contains(output, "LIST"));
        Assert.False(Contains(output, TestAudio.Secret));
        Assert.Equal("RIFF", Encoding.ASCII.GetString(output, 0, 4));
        Assert.Equal("WAVEfmt ", Encoding.ASCII.GetString(output, 8, 8));
        Assert.Equal(12 + 8 + 16 + 8 + 3 * 8000 * 2, output.Length);
    }

    [Fact]
    public void A_wav_without_metadata_stays_the_same_size()
    {
        var input = TestAudio.Wav(2, withMetadata: false);

        var (result, output) = Run(input);

        Assert.Equal(AudioError.None, result.Error);
        Assert.Equal(input, output);
    }

    [Fact]
    public void Compressed_wav_formats_are_not_supported()
    {
        var (result, _) = Run(TestAudio.Wav(2, formatTag: 2));

        Assert.Equal(AudioError.Unsupported, result.Error);
    }

    [Fact]
    public void A_wav_without_data_is_corrupt()
    {
        var wav = TestAudio.Wav(2, withMetadata: false);
        var cut = wav[..(12 + 8 + 16)]; // nur Kopf und "fmt ", keine Daten

        var (result, _) = Run(cut);

        Assert.Equal(AudioError.Corrupt, result.Error);
    }

    [Fact]
    public void A_very_short_wav_is_rejected()
    {
        var (result, _) = Run(TestAudio.Wav(seconds: 0, withMetadata: false));

        Assert.NotEqual(AudioError.None, result.Error);
    }

    // ---------- MP3 ----------

    [Fact]
    public void Mp3_tags_are_removed_and_only_the_frames_remain()
    {
        var (result, output) = Run(TestAudio.Mp3WithTags(frames: 115));

        Assert.Equal(AudioError.None, result.Error);
        Assert.Equal(("mp3", "audio/mpeg", 3), (result.Extension, result.ContentType, result.DurationSeconds));
        Assert.False(Contains(output, TestAudio.Secret));
        Assert.False(Contains(output, "ID3"));
        Assert.Equal(TestAudio.Mp3Frames(115), output);
    }

    [Fact]
    public void An_ape_tag_at_the_end_is_removed_too()
    {
        var (result, output) = Run(TestAudio.WithApeTail(TestAudio.Mp3Frames(115)));

        Assert.Equal(AudioError.None, result.Error);
        Assert.False(Contains(output, TestAudio.Secret));
        Assert.Equal(TestAudio.Mp3Frames(115), output);
    }

    [Fact]
    public void Trailing_garbage_after_the_last_frame_is_dropped()
    {
        byte[] input = [.. TestAudio.Mp3Frames(115), .. new byte[300]];

        var (result, output) = Run(input);

        Assert.Equal(AudioError.None, result.Error);
        Assert.Equal(TestAudio.Mp3Frames(115), output);
    }

    [Fact]
    public void A_cut_last_frame_is_dropped()
    {
        var input = TestAudio.Mp3Frames(115)[..^200];

        var (result, output) = Run(input);

        Assert.Equal(AudioError.None, result.Error);
        Assert.Equal(114 * TestAudio.FrameLength, output.Length);
    }

    [Fact]
    public void A_very_short_mp3_is_rejected()
    {
        var (result, _) = Run(TestAudio.Mp3Frames(10));

        Assert.Equal(AudioError.TooShort, result.Error);
    }

    // ---------- Ablehnung ----------

    [Fact]
    public void Other_files_are_not_supported_even_if_they_look_like_audio_by_name()
    {
        Assert.Equal(AudioError.Unsupported, Run("<script>alert(1)</script> and more text to be long enough"u8.ToArray()).Result.Error);
        Assert.Equal(AudioError.Unsupported, Run(TestImages.Png(100, 100, SkiaSharp.SKColors.Teal)).Result.Error);
        Assert.Equal(AudioError.Unsupported, Run([1, 2, 3]).Result.Error);
    }
}
