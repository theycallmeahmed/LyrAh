using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>Tiles: the song as a dashboard. One tile sings, the others show what is around it.</summary>
internal static class BentoStyle
{
    public static void Draw(SKCanvas c, Player p, float w, float h)
    {
        var (lines, idx) = Stage.Current(p);
        var snap = p.Snapshot!;
        if (Styles.Pass != 2) c.DrawColor(new SKColor(10, 10, 13));
        if (Styles.Pass == 1) return;
        const float m = 56f, g = 22f, rad = 44f;
        float W = Math.Min(w - m * 2, (h - Stage.Foot - m) * 2.1f), H = h - Stage.Foot - m, x0 = (w - W) / 2f, y0 = m;
        float unit = (H - g * 2) / 3f, side = unit * 2 + g, left = W - side - g;
        SKColor a = Glass.Tone(p.Accent, 78, 46), b = Glass.Tone(p.Accent2, 72, 30), quiet = Glass.Tone(p.Accent, 14, 13), soft = Glass.Tone(p.Accent, 55, 82);

        // the line
        var main = SKRect.Create(x0, y0, left, side);
        using (var f = new SKPaint { IsAntialias = true, IsDither = true })
        {
            f.Shader = SKShader.CreateLinearGradient(new SKPoint(main.Left, main.Top), new SKPoint(main.Right, main.Bottom), new[] { a, b }, SKShaderTileMode.Clamp);
            Glass.DrawSquircle(c, main, rad, f);
        }
        c.Save();
        Glass.ClipSquircle(c, main, rad);
        Glass.Light(c, main.Left + main.Width * 0.18f, main.Top, main.Width * 0.6f, Stage.White(0.20f));
        Type.Roll(c, p, main.Left + 60f, main.MidY, new Type.RollStyle
        {
            Face = Gfx.Bold, Size = 118f, MaxW = main.Width - 120f, Align = 0f, Rows = 5, Before = 0, After = 0, Gap = 200f, Context = 0.94f, Leading = 1.08f, MaxH = main.Height - 90f, Unsung = Stage.White(0.42f)
        });
        c.Restore();

        // the cover
        var art = SKRect.Create(x0 + left + g, y0, side, side);
        Glass.Artwork(c, p.Cover, art, rad, a);

        // the row below: song, next line, time left, clock
        float y = y0 + side + g, small = (side - g) / 2f, songW = (left - g) * 0.46f, nextW = left - g - songW;
        var song = Tile(x0, songW);
        Type.Label(c, snap.Title, song.Left + 40f, song.MidY - 24f, Glass.Semibold, 46f, SKColors.White, 0f, song.Width - 80f, -0.02f);
        Type.Label(c, snap.Artist, song.Left + 40f, song.MidY + 32f, Glass.Text, 31f, Stage.White(0.62f), 0f, song.Width - 80f);

        var next = Tile(x0 + songW + g, nextW);
        Type.Label(c, "Next", next.Left + 40f, next.Top + 58f, Glass.Semibold, 27f, soft, 0f);
        c.Save();
        c.ClipRect(new SKRect(next.Left, next.Top + 84f, next.Right, next.Bottom - 22f));
        float into = Stage.S.Ease(0.55);
        if (into < 0.99f && Stage.S.Previous >= 0) Coming(idx, -70f * into, 1f - into);
        Coming(idx + 1, 70f * (1f - into), into);
        c.Restore();

        var ring = Tile(art.Left, small);
        double dur = Math.Max(1, snap.DurationSec), pr = Math.Clamp(p.Position / dur, 0, 1);
        float rr = Math.Min(ring.Width, ring.Height) * 0.35f;
        using (var s = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 17f, StrokeCap = SKStrokeCap.Round, Color = Stage.White(0.12f) })
        {
            c.DrawCircle(ring.MidX, ring.MidY, rr, s);
            s.Color = soft;
            if (pr > 0.002) c.DrawArc(SKRect.Create(ring.MidX - rr, ring.MidY - rr, rr * 2, rr * 2), -90, (float)(360 * pr), false, s);
        }
        Type.Label(c, Glass.Clock(dur - p.Position), ring.MidX, ring.MidY, Glass.Semibold, 42f, SKColors.White, tracking: -0.02f);

        var clock = SKRect.Create(art.Left + small + g, y, small, unit);
        using (var f = new SKPaint { IsAntialias = true, Color = soft }) Glass.DrawSquircle(c, clock, rad, f);
        SKColor dark = Glass.Tone(p.Accent, 60, 14);
        var now = DateTime.Now;
        Type.Label(c, now.ToString("h:mm"), clock.MidX, clock.MidY - 14f, Glass.ClockBold, 94f, dark, maxW: clock.Width - 40f, tracking: -0.045f);
        Type.Label(c, now.ToString("ddd d MMM"), clock.MidX, clock.MidY + 56f, Glass.Semibold, 27f, dark.WithAlpha(190));

        SKRect Tile(float x, float width)
        {
            var r = SKRect.Create(x, y, width, unit);
            using var f = new SKPaint { IsAntialias = true, Color = quiet };
            Glass.DrawSquircle(c, r, rad, f);
            return r;
        }

        void Coming(int li, float dy, float alpha)
        {
            float cy = next.Top + 84f + (next.Height - 116f) / 2f + dy;
            if (li >= lines.Count) { Type.Label(c, "Last line", next.Left + 40f, cy, Glass.Semibold, 38f, Stage.White(0.5f * alpha), 0f); return; }
            var t = Type.Set(p.SpansFor(li), Glass.Semibold, 40f, next.Width - 80f, 3, 0f, 1.2f, scale: false);
            if (t.Words.Length == 0) { Type.Label(c, "Instrumental", next.Left + 40f, cy, Glass.Semibold, 38f, Stage.White(0.5f * alpha), 0f); return; }
            Type.Flat(c, t, next.Left + 40f, cy - t.Height / 2f, Stage.White(0.92f * alpha));
        }
    }
}
