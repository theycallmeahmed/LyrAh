using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>What the stage shows when there are no lyrics to show: idle, searching, not found, offline.</summary>
internal static class Attract
{
    /// <summary>Nothing playing. A clock, and one quiet line saying what to do next.</summary>
    public static void Idle(SKCanvas c, Player p, float w, float h, double t, float into)
    {
        DateTime now = DateTime.Now;
        float rise = (1f - into) * 24f, cy = h * 0.42f + rise;
        // the whole composition drifts a few pixels, so a TV left idle overnight does not burn in
        cy += (float)Math.Sin(t * 0.05) * 10f;
        float cx = w / 2f + (float)Math.Cos(t * 0.037) * 14f;
        Type.Label(c, now.ToString("dddd, d MMMM"), cx, cy - 190f, Glass.Semibold, 40f, Stage.White(0.82f * into));
        Clock(c, now, cx, cy, 300f, p.Accent, into);

        string error = SmtcPlayer.LastError;
        bool bad = !string.IsNullOrEmpty(error);
        string head = bad ? "LyrAh can’t see what’s playing" : "Play something on this PC";
        string body = bad ? error : "Spotify, Apple Music or a browser. The lyrics follow.";
        float tw = Math.Max(Type.LabelWidth(head, Glass.Semibold, 32f), Type.LabelWidth(body, Glass.Text, 26f, 1000f));
        const float ch = 132f;
        float cw = tw + 188f;
        var r = SKRect.Create(cx - cw / 2f, cy + 236f, cw, ch);
        Glass.Panel(c, r, 40f, w, h, Glass.FrostedCover(p.Cover, w, h), Glass.Tone(p.Accent, 50, 70), into, true, 1.1f);
        float bx = r.Left + 74f;
        if (bad)
        {
            using var dot = new SKPaint { IsAntialias = true, Color = new SKColor(255, 120, 105).Fade(into) };
            c.DrawCircle(bx, r.MidY, 34f, dot);
            Type.Label(c, "!", bx, r.MidY, Glass.Heavy, 40f, Stage.White(into));
        }
        else Bars(c, bx, r.MidY, 52f, t, 1f, Stage.White(0.92f * into));
        float tx = r.Left + 136f;
        Type.Label(c, head, tx, r.MidY - 22f, Glass.Semibold, 32f, Stage.White(0.97f * into), 0f);
        Type.Label(c, body, tx, r.MidY + 24f, Glass.Text, 26f, Stage.White(0.66f * into), 0f, 1000f);
    }

    /// <summary>A track is playing but there are no lines: the artwork takes the stage.</summary>
    public static void NoLyrics(SKCanvas c, Player p, float w, float h, double t, float into)
    {
        var snap = p.Snapshot!;
        const float art = 460f;
        float cx = w / 2f, top = (h - Stage.Foot - (art + 270f)) / 2f + 20f + (1f - into) * 24f;
        var r = SKRect.Create(cx - art / 2f, top, art, art);
        Soft.Shadow(c, r, 36f, (byte)(130 * into), 12f, 26f);
        Glass.Artwork(c, p.Cover, r, 36f, Glass.Tone(p.Accent, 60, 42));
        float y = r.Bottom + 74f;
        Type.Label(c, snap.Title, cx, y, Glass.Semibold, 56f, Stage.White(0.98f * into), maxW: w * 0.72f, tracking: -0.02f);
        string by = string.IsNullOrWhiteSpace(snap.SourceApp) ? snap.Artist : string.IsNullOrWhiteSpace(snap.Artist) ? snap.SourceApp : snap.Artist + "  ·  " + snap.SourceApp;
        Type.Label(c, by, cx, y + 54f, Glass.Text, 30f, Stage.White(0.68f * into), maxW: w * 0.6f);

        bool loading = p.LyricsLoading;
        string status = loading ? "Finding lyrics" : p.LyricsOffline ? "No internet connection. Lyrics will load when you’re back." : "No synced lyrics for this song";
        float sw = Type.LabelWidth(status, Glass.Semibold, 25f) + (loading ? 118f : 64f);
        var pill = SKRect.Create(cx - sw / 2f, y + 102f, sw, 58f);
        Glass.Panel(c, pill, 29f, w, h, Glass.FrostedCover(p.Cover, w, h), Stage.White(1), into, false, 1.1f);
        if (loading)
        {
            Type.Label(c, status, pill.Left + 32f, pill.MidY, Glass.Semibold, 25f, Stage.White(0.9f * into), 0f);
            Dots(c, pill.Right - 52f, pill.MidY, 4.5f, t, Stage.White(0.9f * into));
        }
        else Type.Label(c, status, cx, pill.MidY, Glass.Semibold, 25f, Stage.White(0.84f * into));
    }

    /// <summary>The clock used by the lock screen, notifications and idle screen.</summary>
    public static void Clock(SKCanvas c, DateTime now, float cx, float cy, float size, SKColor accent, float opacity = 1f)
    {
        string text = now.ToString("h:mm");
        const float tr = -0.045f;
        var (asc, desc) = Glyphs.Metrics(Glass.ClockBold, size);
        float x = cx - Glass.Width(text, Glass.ClockBold, size, tr) / 2f, b = cy - (asc + desc) / 2f;
        using var sh = SKShader.CreateLinearGradient(new SKPoint(0, -size * 0.75f), new SKPoint(0, 0),
            new[] { SKColors.White, Glass.Mix(SKColors.White, Glass.Tone(accent, 70, 80), 0.5f) }, SKShaderTileMode.Clamp);
        using var p = new SKPaint { IsAntialias = true, Shader = sh, Color = Stage.White(0.97f * opacity) };
        Glyphs.Draw(c, text, x, b, Glass.ClockBold, size, p, tr);
    }

    /// <summary>Four equaliser bars. <paramref name="live"/> 0 settles them flat.</summary>
    public static void Bars(SKCanvas c, float cx, float cy, float size, double t, float live, SKColor color)
    {
        using var p = new SKPaint { IsAntialias = true, Color = color };
        float bw = size * 0.14f, gap = size * 0.14f, x = cx - (bw * 4 + gap * 3) / 2f;
        for (int i = 0; i < 4; i++)
        {
            float a = 0.5f + 0.5f * (float)(Math.Sin(t * (2.3 + i * 0.7) + i * 1.9) * 0.6 + Math.Sin(t * (3.9 + i * 0.4) + i) * 0.4);
            float bh = size * (0.2f + 0.8f * a * live);
            c.DrawRoundRect(SKRect.Create(x + i * (bw + gap), cy - bh / 2f, bw, bh), bw / 2f, bw / 2f, p);
        }
    }

    public static void Dots(SKCanvas c, float cx, float cy, float r, double t, SKColor color)
    {
        using var p = new SKPaint { IsAntialias = true };
        for (int i = 0; i < 3; i++)
        {
            float a = (float)Math.Max(0, Math.Sin(t * 4.6 - i * 0.75));
            p.Color = color.Fade(0.38f + 0.62f * a);
            c.DrawCircle(cx + (i - 1) * r * 3.2f, cy - a * r * 0.9f, r, p);
        }
    }
}
