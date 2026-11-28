using System;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Soft atmosphere plates under Assets/Backdrop. Used behind glass and idle screens.
/// </summary>
internal static class Materials
{
    private static SKImage? _grain;
    private static bool _tried;

    public static void Atmosphere(SKCanvas canvas, float w, float h, byte alpha = 22)
    {
        SKImage? img = Grain();
        if (img == null || alpha == 0) return;
        using var paint = new SKPaint
        {
            Color = SKColors.White.WithAlpha(alpha),
            FilterQuality = SKFilterQuality.Medium,
            ColorFilter = Glass.Saturation(0.9f)
        };
        canvas.DrawImage(img, new SKRect(0, 0, w, h), paint);
    }

    public static SKImage? Grain()
    {
        Ensure();
        return _grain;
    }

    public static Bitmap? AvaloniaPng(string relative)
    {
        try
        {
            using Stream? stream = Open(relative);
            return stream == null ? null : new Bitmap(stream);
        }
        catch { return null; }
    }

    private static void Ensure()
    {
        if (_tried) return;
        _tried = true;
        var a = LoadBitmap("plate-a@2x.png") ?? LoadBitmap("plate-a.png");
        var b = LoadBitmap("plate-b@2x.png") ?? LoadBitmap("plate-b.png");
        if (a == null && b == null) return;
        int w = Math.Max(a?.Width ?? 1, b?.Width ?? 1);
        int h = Math.Max(a?.Height ?? 1, b?.Height ?? 1);
        using var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (surface == null) return;
        if (a != null) surface.Canvas.DrawBitmap(a, new SKRect(0, 0, w, h));
        if (b != null)
        {
            using var p = new SKPaint { Color = SKColors.White.WithAlpha(140) };
            surface.Canvas.DrawBitmap(b, new SKRect(0, 0, w, h), p);
        }
        _grain = surface.Snapshot();
        a?.Dispose();
        b?.Dispose();
    }

    private static SKBitmap? LoadBitmap(string rel)
    {
        try
        {
            using Stream? s = Open(rel);
            return s == null ? null : SKBitmap.Decode(s);
        }
        catch { return null; }
    }

    private static Stream? Open(string relative)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Backdrop", relative);
        if (File.Exists(path)) return File.OpenRead(path);
        try
        {
            var uri = new Uri("avares://LyrAh/Assets/Backdrop/" + relative);
            if (AssetLoader.Exists(uri)) return AssetLoader.Open(uri);
        }
        catch { }
        return null;
    }
}
