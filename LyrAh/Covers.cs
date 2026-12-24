using System.Runtime.CompilerServices;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// One GPU-friendly image per cover. SKCanvas.DrawBitmap copies the bitmap into a brand-new image on
/// every call, so a 1200 px cover was being copied and re-uploaded to the GPU on every single frame.
/// </summary>
internal static class Covers
{
    private static readonly ConditionalWeakTable<SKBitmap, SKImage> Cache = new();

    public static SKImage Of(SKBitmap bitmap) => Cache.GetValue(bitmap, static b => SKImage.FromBitmap(b));

    /// <summary>Aspect-fills <paramref name="r"/> with the cover, centred.</summary>
    public static void Fill(SKCanvas canvas, SKBitmap bitmap, SKRect r, SKPaint paint)
    {
        SKImage img = Of(bitmap);
        float s = System.Math.Max(r.Width / img.Width, r.Height / img.Height);
        float dw = img.Width * s, dh = img.Height * s;
        canvas.DrawImage(img, new SKRect(r.MidX - dw / 2, r.MidY - dh / 2, r.MidX + dw / 2, r.MidY + dh / 2), paint);
    }
}
