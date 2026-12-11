using Athena.Api.Common.Contracts;
using Athena.Api.Features.Media;
using SkiaSharp;

namespace Athena.UnitTests;

public class ImageProcessorTests
{
    private static SKBitmap Decode(byte[] data) => SKBitmap.Decode(data);

    private static SKEncodedImageFormat FormatOf(byte[] data)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(data));
        return codec!.EncodedFormat;
    }

    // ---------- Variants and cropping ----------

    [Fact]
    public void Avatar_becomes_square_webp_variants_without_upscaling()
    {
        var result = ImageProcessor.Process(TestImages.Png(1200, 800, SKColors.Teal), ProfileImageKind.Avatar);

        Assert.Equal(ImageError.None, result.Error);
        var variants = result.Variants!.ToDictionary(v => v.Name);
        Assert.Equal(["s", "m", "l"], result.Variants!.Select(v => v.Name));
        Assert.Equal((96, 96), (variants["s"].Width, variants["s"].Height));
        Assert.Equal((256, 256), (variants["m"].Width, variants["m"].Height));
        Assert.Equal((512, 512), (variants["l"].Width, variants["l"].Height));
        Assert.All(result.Variants!, v => Assert.Equal(SKEncodedImageFormat.Webp, FormatOf(v.Data)));
    }

    [Fact]
    public void Small_avatar_sources_do_not_get_upscaled()
    {
        var result = ImageProcessor.Process(TestImages.Png(300, 300, SKColors.Teal), ProfileImageKind.Avatar);

        var large = result.Variants!.Single(v => v.Name == "l");
        Assert.Equal((300, 300), (large.Width, large.Height)); // not enlarged to 512
    }

    [Fact]
    public void Banner_is_cropped_to_16_to_5_with_two_sizes()
    {
        var result = ImageProcessor.Process(TestImages.Png(2400, 1200, SKColors.Orange), ProfileImageKind.Banner);

        Assert.Equal(ImageError.None, result.Error);
        var medium = result.Variants!.Single(v => v.Name == "m");
        var large = result.Variants!.Single(v => v.Name == "l");
        Assert.Equal((960, 300), (medium.Width, medium.Height));
        Assert.Equal((1920, 600), (large.Width, large.Height));
    }

    [Theory]
    [InlineData(1000, 1000, 1.0, 0, 0, 1000, 1000)]
    [InlineData(2000, 1000, 1.0, 500, 0, 1000, 1000)]
    [InlineData(1000, 2000, 1.0, 0, 500, 1000, 1000)]
    [InlineData(2000, 2000, 3.2, 0, 687, 2000, 625)]
    public void CropRect_is_centered_and_keeps_the_aspect_ratio(int w, int h, double aspect, int x, int y, int cw, int ch)
    {
        Assert.Equal((x, y, cw, ch), ImageProcessor.CropRect(w, h, aspect));
    }

    [Fact]
    public void Cropping_keeps_the_center_of_the_image()
    {
        // Red on the left, blue on the right: the square crop of a landscape image shows the middle, so both.
        var source = Decode(TestImages.Encode(TestImages.RedBlue(800, 400), SKEncodedImageFormat.Png));
        using (source) { }

        var result = ImageProcessor.Process(TestImages.Encode(TestImages.RedBlue(800, 400), SKEncodedImageFormat.Png), ProfileImageKind.Avatar);
        using var medium = Decode(result.Variants!.Single(v => v.Name == "m").Data);

        Assert.True(medium.GetPixel(10, 128).Red > 200);          // links rot
        Assert.True(medium.GetPixel(medium.Width - 10, 128).Blue > 200); // rechts blau
    }

    // ---------- Ablehnung ----------

    [Fact]
    public void Non_image_data_is_rejected()
    {
        var result = ImageProcessor.Process("this is not an image"u8.ToArray(), ProfileImageKind.Avatar);

        Assert.Null(result.Variants);
        Assert.Equal(ImageError.Unsupported, result.Error);
    }

    [Fact]
    public void Unsupported_formats_are_rejected_by_content_not_by_name()
    {
        var result = ImageProcessor.Process(TestImages.Gif(), ProfileImageKind.Avatar);

        Assert.Null(result.Variants);
        Assert.Equal(ImageError.Unsupported, result.Error);
    }

    [Theory]
    [InlineData(100, 100, ProfileImageKind.Avatar)]
    [InlineData(127, 400, ProfileImageKind.Avatar)]
    [InlineData(500, 400, ProfileImageKind.Banner)]
    public void Too_small_images_are_rejected(int width, int height, ProfileImageKind kind)
    {
        var result = ImageProcessor.Process(TestImages.Png(width, height, SKColors.Gray), kind);

        Assert.Equal(ImageError.TooSmall, result.Error);
    }

    [Fact]
    public void Images_with_too_many_pixels_are_rejected_before_decoding()
    {
        var result = ImageProcessor.Process(TestImages.Png(ImageProcessor.MaxSide + 1, 200, SKColors.Gray), ProfileImageKind.Banner);

        Assert.Equal(ImageError.DimensionsTooLarge, result.Error);
    }

    [Fact]
    public void Truncated_files_do_not_succeed()
    {
        var full = TestImages.Png(800, 800, SKColors.Gray);

        var result = ImageProcessor.Process(full.Take(full.Length / 3).ToArray(), ProfileImageKind.Avatar);

        Assert.Null(result.Variants);
        Assert.NotEqual(ImageError.None, result.Error);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public void Jpeg_png_and_webp_are_accepted(SKEncodedImageFormat format)
    {
        var data = TestImages.Encode(TestImages.RedBlue(600, 600), format);

        var result = ImageProcessor.Process(data, ProfileImageKind.Avatar);

        Assert.Equal(ImageError.None, result.Error);
    }

    // ---------- Privacy: metadata ----------

    [Fact]
    public void Exif_and_other_embedded_metadata_do_not_survive()
    {
        const string marker = "SECRET-GPS-MARKER-48.137,11.575";
        var jpeg = TestImages.WithExif(TestImages.Jpeg(600, 600, SKColors.Green), orientation: 1, marker);
        Assert.Contains(marker, System.Text.Encoding.ASCII.GetString(jpeg)); // control: the marker is in the input image

        var result = ImageProcessor.Process(jpeg, ProfileImageKind.Avatar);

        Assert.Equal(ImageError.None, result.Error);
        foreach (var variant in result.Variants!)
        {
            var text = System.Text.Encoding.ASCII.GetString(variant.Data);
            Assert.DoesNotContain("SECRET-GPS", text);
            Assert.DoesNotContain("Exif", text);
            Assert.DoesNotContain("EXIF", text);
        }
    }

    [Fact]
    public void Exif_orientation_is_applied_before_cropping()
    {
        // Landscape, red on the left and blue on the right, with EXIF "rotate 90 degrees clockwise" (value 6):
        // the displayed image is a portrait with red on top and blue at the bottom.
        var jpeg = TestImages.WithExif(
            TestImages.Encode(TestImages.RedBlue(600, 300), SKEncodedImageFormat.Jpeg), orientation: 6, "marker");

        var result = ImageProcessor.Process(jpeg, ProfileImageKind.Avatar);

        Assert.Equal(ImageError.None, result.Error);
        using var medium = Decode(result.Variants!.Single(v => v.Name == "m").Data);
        Assert.True(medium.GetPixel(128, 10).Red > 180, "oben sollte rot sein");
        Assert.True(medium.GetPixel(128, medium.Height - 10).Blue > 180, "unten sollte blau sein");
    }

    // ---------- Ausrichtung (EXIF 1 bis 8) ----------

    private static readonly SKColor Tl = SKColors.Red;
    private static readonly SKColor Tr = SKColors.Lime;
    private static readonly SKColor Bl = SKColors.Blue;
    private static readonly SKColor Br = SKColors.Yellow;

    private static SKBitmap Corners()
    {
        var bitmap = new SKBitmap(6, 4);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);
        bitmap.SetPixel(0, 0, Tl);
        bitmap.SetPixel(5, 0, Tr);
        bitmap.SetPixel(0, 3, Bl);
        bitmap.SetPixel(5, 3, Br);
        return bitmap;
    }

    // Expectation per orientation: source corner that ends up at the top left / top right / bottom left / bottom right.
    [Theory]
    [InlineData(SKEncodedOrigin.TopLeft, 'a', 'b', 'c', 'd')]
    [InlineData(SKEncodedOrigin.TopRight, 'b', 'a', 'd', 'c')]
    [InlineData(SKEncodedOrigin.BottomRight, 'd', 'c', 'b', 'a')]
    [InlineData(SKEncodedOrigin.BottomLeft, 'c', 'd', 'a', 'b')]
    [InlineData(SKEncodedOrigin.LeftTop, 'a', 'c', 'b', 'd')]
    [InlineData(SKEncodedOrigin.RightTop, 'c', 'a', 'd', 'b')]
    [InlineData(SKEncodedOrigin.RightBottom, 'd', 'b', 'c', 'a')]
    [InlineData(SKEncodedOrigin.LeftBottom, 'b', 'd', 'a', 'c')]
    public void ApplyOrigin_maps_the_corners_as_defined_by_exif(
        SKEncodedOrigin origin, char topLeft, char topRight, char bottomLeft, char bottomRight)
    {
        // a = top left, b = top right, c = bottom left, d = bottom right of the source
        var map = new Dictionary<char, SKColor> { ['a'] = Tl, ['b'] = Tr, ['c'] = Bl, ['d'] = Br };
        using var source = Corners();

        var result = ImageProcessor.ApplyOrigin(source, origin);
        try
        {
            var swapped = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
                or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
            Assert.Equal(swapped ? (4, 6) : (6, 4), (result.Width, result.Height));

            Assert.Equal(map[topLeft], result.GetPixel(0, 0));
            Assert.Equal(map[topRight], result.GetPixel(result.Width - 1, 0));
            Assert.Equal(map[bottomLeft], result.GetPixel(0, result.Height - 1));
            Assert.Equal(map[bottomRight], result.GetPixel(result.Width - 1, result.Height - 1));
        }
        finally
        {
            if (!ReferenceEquals(result, source))
            {
                result.Dispose();
            }
        }
    }
}
