using SkiaSharp;

namespace Athena.UnitTests;

/// <summary>Erzeugt Testbilder zur Laufzeit (keine Binaerdateien im Repo).</summary>
internal static class TestImages
{
    public static byte[] Png(int width, int height, SKColor color) => Encode(Solid(width, height, color), SKEncodedImageFormat.Png);

    public static byte[] Jpeg(int width, int height, SKColor color) => Encode(Solid(width, height, color), SKEncodedImageFormat.Jpeg);

    public static byte[] Webp(int width, int height, SKColor color) => Encode(Solid(width, height, color), SKEncodedImageFormat.Webp);

    /// <summary>Linke Haelfte rot, rechte Haelfte blau (zum Pruefen von Drehung und Zuschnitt).</summary>
    public static SKBitmap RedBlue(int width, int height)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Blue);
        using var paint = new SKPaint { Color = SKColors.Red };
        canvas.DrawRect(0, 0, width / 2f, height, paint);
        return bitmap;
    }

    public static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format, int quality = 95)
    {
        using (bitmap)
        {
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(format, quality);
            return data.ToArray();
        }
    }

    /// <summary>
    /// Fuegt einem JPEG einen EXIF-Block (APP1) mit Ausrichtung und einem Marker-Text hinzu, der nach der
    /// Verarbeitung nirgends mehr vorkommen darf (Stellvertreter fuer GPS- und Kameradaten).
    /// </summary>
    public static byte[] WithExif(byte[] jpeg, int orientation, string marker)
    {
        // TIFF-Header (little endian) mit einem IFD-Eintrag "Orientation", danach der Marker-Text.
        var tiff = new List<byte>
        {
            0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00,                                   // "II", 42, Offset des ersten IFD
            0x01, 0x00,                                                                       // ein Eintrag
            0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00, (byte)orientation, 0x00, 0x00, 0x00, // Tag 0x0112, SHORT, 1, Wert
            0x00, 0x00, 0x00, 0x00,                                                           // kein weiterer IFD
        };
        tiff.AddRange(System.Text.Encoding.ASCII.GetBytes(marker));

        var payload = new List<byte>(System.Text.Encoding.ASCII.GetBytes("Exif\0\0"));
        payload.AddRange(tiff);

        var length = payload.Count + 2;
        var app1 = new List<byte> { 0xFF, 0xE1, (byte)(length >> 8), (byte)(length & 0xFF) };
        app1.AddRange(payload);

        // Direkt nach dem SOI-Marker (FF D8) einfuegen.
        var result = new List<byte>(jpeg.Length + app1.Count);
        result.AddRange(jpeg.Take(2));
        result.AddRange(app1);
        result.AddRange(jpeg.Skip(2));
        return result.ToArray();
    }

    /// <summary>Ein gueltiges 1x1-GIF (Format wird nicht unterstuetzt).</summary>
    public static byte[] Gif() => Convert.FromHexString("47494638396101000100800000000000ffffff21f90401000000002c00000000010001000002024401003b");

    private static SKBitmap Solid(int width, int height, SKColor color)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(color);
        return bitmap;
    }
}
