using Athena.Api.Common.Contracts;
using SkiaSharp;

namespace Athena.Api.Features.Media;

internal sealed record ProcessedVariant(string Name, byte[] Data, int Width, int Height);

internal sealed record ProcessResult(IReadOnlyList<ProcessedVariant>? Variants, ImageError Error)
{
    public static ProcessResult Fail(ImageError error) => new(null, error);

    public static ProcessResult Ok(IReadOnlyList<ProcessedVariant> variants) => new(variants, ImageError.None);
}

/// <summary>
/// Checks uploaded images and creates the variants from them.
///
/// Security and privacy:
/// - The format is detected from the content (JPEG, PNG, WebP), never from the file name or content type of the client.
/// - Size and pixel limits protect against "decompression bombs".
/// - The image is completely re-encoded (WebP). That removes EXIF, GPS data, camera information
///   and embedded profiles; what is delivered is always own, known content.
/// - The EXIF rotation is applied beforehand so that the image does not lie on its side.
/// </summary>
internal static class ImageProcessor
{
    public const int MaxPixels = 25_000_000;
    public const int MaxSide = 8000;
    private const int WebpQuality = 82;

    private sealed record Spec(string Name, int Width);

    /// <summary>Aspect &gt; 0: crop centered to this aspect ratio, Spec.Width is the width. Aspect = 0: do not crop, Spec.Width is the longer side.</summary>
    private sealed record Rules(double Aspect, int MinWidth, int MinHeight, Spec[] Variants);

    private static readonly Rules AvatarRules = new(1.0, 128, 128, [new("s", 96), new("m", 256), new("l", 512)]);

    // Banner: aspect ratio 16:5, adapted to the display with CSS (object-fit: cover).
    private static readonly Rules BannerRules = new(16.0 / 5.0, 640, 200, [new("m", 960), new("l", 1920)]);

    // Work images: keep the whole composition (portrait and landscape), never scale up.
    private static readonly Rules WorkRules = new(0, 200, 200, [new("s", 480), new("m", 960), new("l", 1920)]);

    public static ProcessResult Process(byte[] data, ProfileImageKind kind)
    {
        var rules = kind switch
        {
            ProfileImageKind.Avatar => AvatarRules,
            ProfileImageKind.Banner => BannerRules,
            _ => WorkRules,
        };

        try
        {
            using var input = new SKMemoryStream(data);
            using var codec = SKCodec.Create(input);
            if (codec is null)
            {
                return ProcessResult.Fail(ImageError.Unsupported);
            }

            if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            {
                return ProcessResult.Fail(ImageError.Unsupported);
            }

            var info = codec.Info;
            if (info.Width > MaxSide || info.Height > MaxSide || (long)info.Width * info.Height > MaxPixels)
            {
                return ProcessResult.Fail(ImageError.DimensionsTooLarge);
            }

            var origin = codec.EncodedOrigin;
            var swapped = SwapsAxes(origin);
            var displayWidth = swapped ? info.Height : info.Width;
            var displayHeight = swapped ? info.Width : info.Height;
            if (displayWidth < rules.MinWidth || displayHeight < rules.MinHeight)
            {
                return ProcessResult.Fail(ImageError.TooSmall);
            }

            // Decode strictly: truncated or damaged files would otherwise yield half an image.
            var decodeInfo = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var decoded = new SKBitmap(decodeInfo);
            if (codec.GetPixels(decodeInfo, decoded.GetPixels()) != SKCodecResult.Success)
            {
                return ProcessResult.Fail(ImageError.Corrupt);
            }

            var oriented = ApplyOrigin(decoded, origin);
            try
            {
                return ProcessResult.Ok(CreateVariants(oriented, rules));
            }
            finally
            {
                if (!ReferenceEquals(oriented, decoded))
                {
                    oriented.Dispose();
                }
            }
        }
        catch (Exception)
        {
            // Damaged files can trigger different exceptions in the decoder.
            return ProcessResult.Fail(ImageError.Corrupt);
        }
    }

    private static List<ProcessedVariant> CreateVariants(SKBitmap source, Rules rules)
    {
        var keepAspect = rules.Aspect <= 0;
        var (cropX, cropY, cropW, cropH) = keepAspect
            ? (0, 0, source.Width, source.Height)
            : CropRect(source.Width, source.Height, rules.Aspect);
        var sourceRect = SKRect.Create(cropX, cropY, cropW, cropH);
        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);

        using var image = SKImage.FromBitmap(source);
        var variants = new List<ProcessedVariant>();

        foreach (var spec in rules.Variants)
        {
            // Nie hochskalieren: kleinere Quellen liefern kleinere Varianten.
            int width;
            int height;
            if (keepAspect)
            {
                var scale = Math.Min(1.0, (double)spec.Width / Math.Max(cropW, cropH));
                width = Math.Max(1, (int)Math.Round(cropW * scale));
                height = Math.Max(1, (int)Math.Round(cropH * scale));
            }
            else
            {
                width = Math.Min(spec.Width, cropW);
                height = Math.Max(1, (int)Math.Round(width / rules.Aspect));
            }

            using var target = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(target))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawImage(image, sourceRect, SKRect.Create(0, 0, width, height), sampling, null);
            }

            using var output = SKImage.FromBitmap(target);
            using var encoded = output.Encode(SKEncodedImageFormat.Webp, WebpQuality);
            variants.Add(new ProcessedVariant(spec.Name, encoded.ToArray(), width, height));
        }

        return variants;
    }

    /// <summary>Mittiger Ausschnitt mit dem gewuenschten Seitenverhaeltnis.</summary>
    internal static (int X, int Y, int Width, int Height) CropRect(int width, int height, double aspect)
    {
        int cropW;
        int cropH;
        if ((double)width / height > aspect)
        {
            cropH = height;
            cropW = (int)Math.Round(height * aspect);
        }
        else
        {
            cropW = width;
            cropH = (int)Math.Round(width / aspect);
        }

        cropW = Math.Clamp(cropW, 1, width);
        cropH = Math.Clamp(cropH, 1, height);
        return ((width - cropW) / 2, (height - cropH) / 2, cropW, cropH);
    }

    private static bool SwapsAxes(SKEncodedOrigin origin) =>
        origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

    /// <summary>
    /// Applies the EXIF orientation. Returns the same instance for normal orientation,
    /// otherwise a new bitmap (which the caller has to release).
    /// </summary>
    internal static SKBitmap ApplyOrigin(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
        {
            return source;
        }

        float w = source.Width;
        float h = source.Height;
        var swapped = SwapsAxes(origin);
        var target = new SKBitmap(new SKImageInfo(
            swapped ? source.Height : source.Width,
            swapped ? source.Width : source.Height,
            SKColorType.Rgba8888,
            SKAlphaType.Premul));

        // Mapping of the source coordinates (x, y) to the target coordinates (x', y') per orientation (EXIF 2 to 8).
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),          // horizontal spiegeln
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),       // 180 degrees
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),         // vertikal spiegeln
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),             // transponieren
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),           // 90 degrees clockwise
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),       // transversal
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),         // 90 degrees counterclockwise
            _ => SKMatrix.Identity,
        };

        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(source, 0, 0);
        return target;
    }
}
