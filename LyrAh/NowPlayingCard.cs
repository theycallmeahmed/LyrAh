using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>Compact glass now-playing banner used at the top of the Poster style.</summary>
internal static class NowPlayingCard
{
    public static float Height(float h) => Math.Clamp(h * 0.088f, 62f, 100f);

    public static void Draw(SKCanvas canvas, SKBitmap? cover, string title, string artist, double durationSec, float w, float h)
    {
        float ch = Height(h);
        float cw = Math.Clamp(Math.Max(Gfx.Measure(title, Glass.Semibold, 19f), Gfx.Measure(artist, Glass.Text, 15f)) + 48f + ch, 300f, 580f);
        float x = (w - cw) / 2f, y = h * 0.05f;
        var r = new SKRect(x, y, x + cw, y + ch);
        Glass.Panel(canvas, r, ch * 0.28f, w, h, Glass.FrostedCover(cover, w, h));
        float pad = ch * 0.14f;
        var art = SKRect.Create(x + pad, y + pad, ch - pad * 2, ch - pad * 2);
        Glass.Artwork(canvas, cover, art, art.Width * 0.18f, new SKColor(80, 80, 110));
        float tx = art.Right + pad * 1.2f, mw = r.Right - pad - tx;
        Glass.Draw(canvas, Glass.Fit(title, Glass.Semibold, 19f, mw), tx, y + ch * 0.42f, Glass.Semibold, 19f, SKColors.White);
        string sub = durationSec > 0 ? artist + "  ·  " + Glass.Clock(durationSec) : artist;
        Glass.Draw(canvas, Glass.Fit(sub, Glass.Text, 15f, mw), tx, y + ch * 0.72f, Glass.Text, 15f, new SKColor(255, 255, 255, 165));
    }
}
