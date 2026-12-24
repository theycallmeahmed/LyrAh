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

    private static readonly Dictionary<(string, IntPtr, int, int), (SKImage Img, float Pad, float Top)> Blurs = new();

    /// <summary>A word out of focus. Rendered once per word and size, then drawn as a picture.</summary>
    public static void BlurText(SKCanvas canvas, string text, float x, float baseline, Block b, float sigma, SKColor color)
    {
        if (color.Alpha < 2) return;
        const float k = 0.5f;
        lock (Gate)
        {
            var key = (text, b.Face.Handle, (int)(b.Size * 4), (int)(sigma * 4));
            if (!Blurs.TryGetValue(key, out var hit))
            {
                if (Blurs.Count > 240) { foreach (var v in Blurs.Values) v.Img.Dispose(); Blurs.Clear(); }
                float pad = sigma * 3 + 6, w = Glass.Width(text, b.Face, b.Size, b.Tracking) + pad * 2, top = -b.Ascent * 1.25f + pad, h = top + b.Descent * 1.6f + pad;
                using var surf = SKSurface.Create(new SKImageInfo(Math.Max(2, (int)(w * k)), Math.Max(2, (int)(h * k)), SKColorType.Rgba8888, SKAlphaType.Premul));
                if (surf == null) return;
                surf.Canvas.Scale(k);
                using var p = new SKPaint { IsAntialias = true, Color = SKColors.White, ImageFilter = SKImageFilter.CreateBlur(sigma, sigma) };
                surf.Canvas.SaveLayer(p);
                Glyphs.Draw(surf.Canvas, text, pad, top, b.Face, b.Size, SKColors.White, b.Tracking);
                surf.Canvas.Restore();
                Blurs[key] = hit = (surf.Snapshot(), pad, top);
            }
            using var paint = new SKPaint { FilterQuality = SKFilterQuality.Low, Color = SKColors.White.WithAlpha(color.Alpha) };
            canvas.DrawImage(hit.Img, SKRect.Create(x - hit.Pad, baseline - hit.Top, hit.Img.Width / k, hit.Img.Height / k), paint);
        }
    }

    private static readonly Dictionary<string, SKSurface> Fields = new();

    /// <summary>
    /// Large soft light, painted into a tiny surface and scaled up. Costs the same at 1080p and 4K and
    /// has no visible edges. The painter works in the caller's w×h coordinates.
    /// </summary>
    public static void Field(string key, SKCanvas canvas, float w, float h, float blur, Action<SKCanvas> paint)
    {
        int fw = 256, fh = Math.Clamp((int)(256 * h / w), 64, 512);
        SKImage img;
        lock (Gate)
        {
            string k = key + fh;
            if (!Fields.TryGetValue(k, out var surf))
            {
                if (Fields.Count > 6) { foreach (var f in Fields.Values) f.Dispose(); Fields.Clear(); }
                surf = SKSurface.Create(new SKImageInfo(fw, fh, SKColorType.Rgba8888, SKAlphaType.Premul));
                if (surf == null) return;
                Fields[k] = surf;
            }
            var c = surf.Canvas;
            c.Clear();
            c.Save();
            float sigma = blur * fw / w;
            if (sigma > 0.3f)
            {
                using var layer = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(sigma, sigma, SKShaderTileMode.Clamp) };
                c.SaveLayer(layer);
                c.Scale(fw / w, fh / h);
                paint(c);
                c.Restore();
            }
            else
            {
                c.Scale(fw / w, fh / h);
                paint(c);
            }
            c.Restore();
            img = surf.Snapshot();
        }
        using (img)
        using (var p = new SKPaint { FilterQuality = SKFilterQuality.Medium, IsDither = true })
            canvas.DrawImage(img, new SKRect(0, 0, w, h), p);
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
