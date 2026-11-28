using System;
using System.Collections.Generic;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Cached glass/shadow/blob layers. Blur is capped and (when a bitmap is needed)
/// rendered once, then composited — no MaskFilter on the live 1080p/4K frame.
/// </summary>
internal static class Soft
{
    public const float MaxSigma = 12f;
    public static float Cap(float sigma) => Math.Clamp(sigma, 0.35f, MaxSigma);

    private static readonly object Gate = new();
    private static readonly Dictionary<(int, int, int, int), SKImage> Shadows = new();
    private static readonly Dictionary<(int, int, int), SKImage> Blobs = new();

    public static void Shadow(SKCanvas canvas, SKRect r, float radius, byte alpha, float sigma, float dy)
    {
        if (alpha == 0 || r.Width < 1 || r.Height < 1) return;
        sigma = Cap(sigma);
        int w = Math.Max(1, (int)Math.Round(r.Width));
        int h = Math.Max(1, (int)Math.Round(r.Height));
        int rad = (int)Math.Round(radius * 2);
        int sig = (int)Math.Round(sigma * 2);
        int pad = (int)Math.Ceiling(sigma * 3) + 4;
        var key = (w, h, rad, sig);
        SKImage img;
        lock (Gate)
        {
            if (!Shadows.TryGetValue(key, out img!))
            {
                if (Shadows.Count > 48)
                {
                    foreach (var v in Shadows.Values) v.Dispose();
                    Shadows.Clear();
                }
                var info = new SKImageInfo(w + pad * 2, h + pad * 2, SKColorType.Rgba8888, SKAlphaType.Premul);
                using var surf = SKSurface.Create(info);
                if (surf == null) return;
                var rr = SKRect.Create(pad, pad, w, h);
                using var p = new SKPaint
                {
                    IsAntialias = true,
                    Color = SKColors.Black,
                    MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma)
                };
                Glass.DrawSquircle(surf.Canvas, rr, radius, p);
                img = surf.Snapshot();
                Shadows[key] = img;
            }
        }
        using var tint = new SKPaint { Color = SKColors.White.WithAlpha(alpha), FilterQuality = SKFilterQuality.Low };
        canvas.DrawImage(img, new SKRect(r.Left - pad, r.Top + dy - pad, r.Right + pad, r.Bottom + dy + pad), tint);
    }

    /// <summary>
    /// Soft oval. Large requested sigmas become a radial gradient (same look, no blur).
    /// Smaller ones are cached bitmaps.
    /// </summary>
    public static void Blob(SKCanvas canvas, SKRect oval, SKColor color, float sigma)
    {
        if (color.Alpha == 0 || oval.Width < 1 || oval.Height < 1) return;
        if (sigma > MaxSigma)
        {
            float cx = oval.MidX, cy = oval.MidY, rx = oval.Width / 2f, ry = oval.Height / 2f;
            canvas.Save();
            canvas.Translate(cx, cy);
            canvas.Scale(Math.Max(0.5f, rx), Math.Max(0.5f, ry));
            using var p = new SKPaint { IsAntialias = true };
            p.Shader = SKShader.CreateRadialGradient(new SKPoint(0, 0), 1f,
                new[] { color, color.WithAlpha(0) }, new[] { 0.32f, 1f }, SKShaderTileMode.Clamp);
            canvas.DrawCircle(0, 0, 1f, p);
            canvas.Restore();
            return;
        }
        sigma = Cap(sigma);
        int w = Math.Max(4, (int)(oval.Width / 2));
        int h = Math.Max(4, (int)(oval.Height / 2));
        int sig = (int)Math.Round(sigma);
        int pad = sig * 3 + 4;
        var key = (w, h, sig);
        SKImage img;
        lock (Gate)
        {
            if (!Blobs.TryGetValue(key, out img!))
            {
                if (Blobs.Count > 32)
                {
                    foreach (var v in Blobs.Values) v.Dispose();
                    Blobs.Clear();
                }
                var info = new SKImageInfo(w + pad * 2, h + pad * 2, SKColorType.Rgba8888, SKAlphaType.Premul);
                using var surf = SKSurface.Create(info);
                if (surf == null) return;
                using var p = new SKPaint
                {
                    IsAntialias = true,
                    Color = SKColors.White,
                    MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma / 2f)
                };
                surf.Canvas.DrawOval(new SKRect(pad, pad, pad + w, pad + h), p);
                img = surf.Snapshot();
                Blobs[key] = img;
            }
        }
        using var tint = new SKPaint { Color = color, FilterQuality = SKFilterQuality.Low };
        float sx = oval.Width / w, sy = oval.Height / h;
        canvas.DrawImage(img, new SKRect(oval.Left - pad * sx, oval.Top - pad * sy, oval.Right + pad * sx, oval.Bottom + pad * sy), tint);
    }
}
