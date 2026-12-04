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
/// Prueft hochgeladene Bilder und erzeugt daraus die Varianten.
///
/// Sicherheit und Datenschutz:
/// - Das Format wird am Inhalt erkannt (JPEG, PNG, WebP), nie am Dateinamen oder Content-Type des Clients.
/// - Groessen- und Pixelgrenzen schuetzen vor "Dekompressionsbomben".
/// - Das Bild wird komplett neu kodiert (WebP). Dadurch verschwinden EXIF, GPS-Daten, Kamerainformationen
///   und eingebettete Profile; was ausgeliefert wird, ist immer eigener, bekannter Inhalt.
/// - Die EXIF-Drehung wird vorher angewendet, damit das Bild nicht auf der Seite liegt.
/// </summary>
internal static class ImageProcessor
{
    public const int MaxPixels = 25_000_000;
    public const int MaxSide = 8000;
    private const int WebpQuality = 82;

    private sealed record Spec(string Name, int Width);

    /// <summary>Aspect &gt; 0: mittig auf dieses Seitenverhaeltnis zuschneiden, Spec.Width ist die Breite. Aspect = 0: nicht zuschneiden, Spec.Width ist die laengere Seite.</summary>
    private sealed record Rules(double Aspect, int MinWidth, int MinHeight, Spec[] Variants);

    private static readonly Rules AvatarRules = new(1.0, 128, 128, [new("s", 96), new("m", 256), new("l", 512)]);

    // Banner: Seitenverhaeltnis 16:5, wird per CSS (object-fit: cover) an die Anzeige angepasst.
    private static readonly Rules BannerRules = new(16.0 / 5.0, 640, 200, [new("m", 960), new("l", 1920)]);

    // Werkbilder: ganze Komposition behalten (Hoch- und Querformat), nie hochskalieren.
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

            // Streng dekodieren: abgeschnittene oder beschaedigte Dateien ergaeben sonst ein halbes Bild.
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
            // Beschaedigte Dateien koennen im Decoder verschiedene Ausnahmen ausloesen.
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
    /// Wendet die EXIF-Ausrichtung an. Gibt bei normaler Ausrichtung dieselbe Instanz zurueck,
    /// sonst ein neues Bitmap (das der Aufrufer freigeben muss).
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

        // Abbildung der Quellkoordinaten (x, y) auf die Zielkoordinaten (x', y') je Ausrichtung (EXIF 2 bis 8).
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),          // horizontal spiegeln
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),       // 180 Grad
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),         // vertikal spiegeln
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),             // transponieren
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),           // 90 Grad im Uhrzeigersinn
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),       // transversal
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),         // 90 Grad gegen den Uhrzeigersinn
            _ => SKMatrix.Identity,
        };

        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(source, 0, 0);
        return target;
    }
}
