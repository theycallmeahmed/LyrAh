using System;
using System.Collections.Generic;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// "Native design" scenes: lyrics presented as familiar system surfaces
/// (lock screen with a glass now-playing widget, notification stack, turn-by-turn
/// navigation and a wallet pass). All drawing is original Skia code.
/// </summary>
internal static class NativeStyles
{
    public static readonly HashSet<string> Ids = new() { "lockscreen", "notify", "maps", "wallet" };

    /// <summary>0 = everything, 1 = background only, 2 = lyrics / chrome only.</summary>
    public static int Pass;
    private static bool PaintBg => Pass != 2;
    private static bool PaintFg => Pass != 1;

    public static bool TryDraw(string style, SKCanvas canvas, Player player, float w, float h, double pulse, double t)
    {
        switch (style)
        {
            case "lockscreen": LockScreen(canvas, player, w, h, pulse, t); return true;
            case "notify": Notifications(canvas, player, w, h, t); return true;
            case "maps": Maps(canvas, player, w, h, t); return true;
            case "wallet": Wallet(canvas, player, w, h, pulse, t); return true;
            default: return false;
        }
    }

    private static readonly SKColor White = SKColors.White;
    private static SKColor W(byte a) => new SKColor(255, 255, 255, a);

    // Transport hit targets, refreshed on every lock-screen widget draw (view coordinates).
    public static SKRect HitPrev, HitPlay, HitNext;
    public static bool HitsLive;

    /// <summary>Returns "prev", "play" or "next" when the point lands on a lock-screen transport button.</summary>
    public static string? HitTest(float x, float y)
    {
        if (!HitsLive) return null;
        if (HitPlay.Contains(x, y)) return "play";
        if (HitPrev.Contains(x, y)) return "prev";
        if (HitNext.Contains(x, y)) return "next";
        return null;
    }

    private static (List<LyricLine> lines, int idx) Current(Player p)
    {
        var lines = p.Lines!;
        return (lines, Math.Clamp(p.CurrentLineIndex, 0, lines.Count - 1));
    }

    private static string Fallback(Player p, int idx) =>
        p.CurrentLineIndex < 0 ? "♪" : p.Lines![idx].Text;

    // ------------------------------------------------------------------ lock screen
    private static int _lsIdx = -9;
    private static float _lsY, _lsV;

    private static void LockScreen(SKCanvas c, Player p, float w, float h, double pulse, double t)
    {
        if (PaintBg) Glass.Wallpaper(c, p, w, h, t, 0.30f);
        if (!PaintFg) return;
        SKImage? frost = Glass.FrostedCover(p.Cover, w, h);
        var (lines, idx) = Current(p);
        DateTime now = DateTime.Now;
        float u = Math.Min(w / 16f, h / 9f); // layout unit

        // date + clock (tinted toward the album accent, like a depth-effect clock)
        // Raised in 1.4.3: clock centre h*0.19 (was 0.215 in 1.4.2, 0.255 originally) —
        // the earlier 0.04h step was too small to notice on a TV across the room.
        Glass.DrawCentered(c, now.ToString("dddd, d MMMM"), w / 2, h * 0.050f, Glass.Semibold, u * 0.42f, W(225));
        string clock = now.ToString("h:mm");
        float cs = u * 2.15f;
        using (var cp = new SKPaint { IsAntialias = true })
        {
            var (asc, desc) = Gfx.Metrics(Glass.ClockBold, cs);
            float cw = Glass.Width(clock, Glass.ClockBold, cs);
            float base0 = h * 0.190f - (asc + desc) / 2;
            cp.Shader = SKShader.CreateLinearGradient(new SKPoint(0, base0 + asc), new SKPoint(0, base0),
                new[] { W(250), Glass.Mix(White, Glass.Tone(p.Accent, 70, 80), 0.55f) }, SKShaderTileMode.Clamp);
            using var font = new SKFont(Glass.ClockBold, cs);
            c.DrawText(clock, w / 2 - cw / 2, base0, font, cp);
        }

        // lyric block with a spring when the line changes
        if (idx != _lsIdx) { _lsIdx = idx; _lsY = u * 0.9f; _lsV = 0; }
        Glass.Spring(ref _lsY, ref _lsV, 0);
        float ly = h * 0.535f + _lsY;
        float size = u * 0.78f * (float)(1 + 0.015 * pulse);
        float maxW = w * 0.82f;
        if (idx > 0 && p.CurrentLineIndex >= 0)
            Glass.DrawCentered(c, Glass.Fit(lines[idx - 1].Text, Glass.Semibold, u * 0.38f, maxW), w / 2, ly - u * 0.85f, Glass.Semibold, u * 0.38f, W(80));
        var spans = p.SpansFor(idx);
        if (p.CurrentLineIndex >= 0 && spans.Count > 0)
        {
            float lw = 0, sp = Glass.Width(" ", Glass.Heavy, size);
            foreach (var s in spans) lw += Glass.Width(s.Text, Glass.Heavy, size) + sp;
            lw -= sp;
            float fs = lw > maxW ? size * maxW / lw : size;
            float fw = Math.Min(lw, maxW);
            var (a, d) = Gfx.Metrics(Glass.Heavy, fs);
            using (new SKAutoCanvasRestore(c))
            {
                // soft glow behind the sung text
                Glass.Light(c, w / 2, ly, fw * 0.55f, p.Accent.WithAlpha((byte)(40 + 50 * pulse)));
            }
            Glass.Karaoke(c, spans, p.Position, w / 2 - fw / 2, ly - (a + d) / 2, Glass.Heavy, fs, White, W(95));
        }
        else Glass.DrawCentered(c, "♪", w / 2, ly, Glass.Heavy, size, W(150));
        if (idx + 1 < lines.Count)
            Glass.DrawCentered(c, Glass.Fit(lines[idx + 1].Text, Glass.Semibold, u * 0.42f, maxW), w / 2, ly + u * 0.9f, Glass.Semibold, u * 0.42f, W(120));

        // glass now-playing widget
        HitsLive = false; // re-armed by the widget draw below, only while it is on screen
        NowPlayingWidget(c, p, w, h, frost, new SKRect(w / 2 - Math.Min(w * 0.46f, u * 9.2f) / 2, h * 0.70f,
            w / 2 + Math.Min(w * 0.46f, u * 9.2f) / 2, h * 0.70f + u * 2.15f), t);

        // home indicator
        using var hi = new SKPaint { IsAntialias = true, Color = W(200) };
        c.DrawRoundRect(new SKRect(w / 2 - u * 1.3f, h - u * 0.32f, w / 2 + u * 1.3f, h - u * 0.24f), u * 0.04f, u * 0.04f, hi);
    }

    public static void NowPlayingWidget(SKCanvas c, Player p, float w, float h, SKImage? frost, SKRect r, double t)
    {
        var snap = p.Snapshot;
        if (snap == null) return;
        float pad = r.Height * 0.14f;
        Glass.Panel(c, r, r.Height * 0.2f, w, h, frost, Glass.Tone(p.Accent, 60, 70));
        float art = r.Height * 0.5f;
        var artR = SKRect.Create(r.Left + pad, r.Top + pad, art, art);
        Glass.Artwork(c, p.Cover, artR, art * 0.16f, p.Accent);
        float tx = artR.Right + pad * 0.8f;
        float rightLimit = r.Right - pad - art * 0.5f;
        float ts = r.Height * 0.115f;
        Glass.Draw(c, Glass.Fit(snap.Title, Glass.Semibold, ts, rightLimit - tx), tx, artR.Top + art * 0.42f, Glass.Semibold, ts, White);
        Glass.Draw(c, Glass.Fit(snap.Artist, Glass.Text, ts * 0.92f, rightLimit - tx), tx, artR.Top + art * 0.84f, Glass.Text, ts * 0.92f, W(165));
        // live "now playing" bars
        float bx = r.Right - pad - art * 0.42f, by = artR.MidY;
        using (var bp = new SKPaint { IsAntialias = true, Color = Glass.Tone(p.Accent, 80, 72) })
        {
            for (int i = 0; i < 4; i++)
            {
                double amp = snap.Playing ? 0.35 + 0.65 * Math.Abs(Math.Sin(t * (3.1 + i * 1.3) + i)) : 0.25;
                float bh = (float)(art * 0.42 * amp);
                float x = bx + i * art * 0.11f;
                c.DrawRoundRect(new SKRect(x, by - bh / 2, x + art * 0.065f, by + bh / 2), art * 0.03f, art * 0.03f, bp);
            }
        }
        // scrubber
        float sy = artR.Bottom + pad * 0.95f;
        double pos = p.Position, dur = Math.Max(snap.DurationSec, 1);
        var bar = new SKRect(r.Left + pad, sy, r.Right - pad, sy + r.Height * 0.035f);
        Glass.Capsule(c, bar, W(55), W(235), (float)(pos / dur));
        float ls = r.Height * 0.075f;
        Glass.Draw(c, Glass.Clock(pos), bar.Left, bar.Bottom + ls * 1.45f, Glass.Semibold, ls, W(140));
        string rem = "-" + Glass.Clock(dur - pos);
        Glass.Draw(c, rem, bar.Right - Glass.Width(rem, Glass.Semibold, ls), bar.Bottom + ls * 1.45f, Glass.Semibold, ls, W(140));
        // transport
        float gy = r.Bottom - pad * 1.25f, gs = r.Height * 0.11f;
        Glass.Skip(c, r.MidX - gs * 2.6f, gy, gs, W(230), false);
        Glass.Play(c, r.MidX, gy, gs * 1.1f, White, snap.Playing);
        Glass.Skip(c, r.MidX + gs * 2.6f, gy, gs, W(230), true);
        // generous click targets around the glyphs, in the same view coordinates
        float hb = gs * 1.3f;
        HitPrev = new SKRect(r.MidX - gs * 2.6f - hb, gy - hb, r.MidX - gs * 2.6f + hb, gy + hb);
        HitPlay = new SKRect(r.MidX - hb, gy - hb, r.MidX + hb, gy + hb);
        HitNext = new SKRect(r.MidX + gs * 2.6f - hb, gy - hb, r.MidX + gs * 2.6f + hb, gy + hb);
        HitsLive = true;
    }

    // ------------------------------------------------------------------ notifications
    private static int _nIdx = -9;
    private static float _nY, _nV, _nIn = 1;

    private static void Notifications(SKCanvas c, Player p, float w, float h, double t)
    {
        if (PaintBg) Glass.Wallpaper(c, p, w, h, t, 0.34f);
        if (!PaintFg) return;
        SKImage? frost = Glass.FrostedCover(p.Cover, w, h);
        var (lines, idx) = Current(p);
        float u = Math.Min(w / 16f, h / 9f);
        DateTime now = DateTime.Now;
        Glass.DrawCentered(c, now.ToString("dddd, d MMMM"), w / 2, h * 0.075f, Glass.Semibold, u * 0.32f, W(220));
        Glass.DrawCentered(c, now.ToString("h:mm"), w / 2, h * 0.17f, Glass.ClockBold, u * 1.45f, W(240));

        float cw = Math.Min(w * 0.5f, u * 9.6f), ch = u * 1.42f, gap = u * 0.16f;
        float x0 = w / 2 - cw / 2, y0 = h * 0.30f;
        if (idx != _nIdx) { _nIdx = idx; _nY = -(ch + gap); _nV = 0; _nIn = 0; }
        Glass.Spring(ref _nY, ref _nV, 0, 140, 20);
        _nIn = Math.Min(1, _nIn + 0.07f);
        var snap = p.Snapshot!;
        int shown = 0;
        int maxCards = Math.Clamp((int)((h * 0.86f - y0) / (ch + gap)), 1, 4);
        for (int k = 0; k < maxCards && idx - k >= 0; k++)
        {
            int li = idx - k;
            float y = k == 0 ? y0 : y0 + k * (ch + gap) + _nY;
            float fade = k == 0 ? _nIn : Math.Max(0.15f, 1 - k * 0.22f);
            float scale = k == 0 ? 0.94f + 0.06f * (float)Gfx.Standard(_nIn) : 1 - k * 0.012f;
            using (new SKAutoCanvasRestore(c))
            {
                c.Translate(w / 2, y + ch / 2);
                c.Scale(scale, scale);
                c.Translate(-w / 2, -(y + ch / 2));
                var r = SKRect.Create(x0, y, cw, ch);
                Glass.Panel(c, r, ch * 0.24f, w, h, frost, null, fade);
                float pad = ch * 0.17f;
                var badge = SKRect.Create(r.Left + pad, r.Top + pad, ch * 0.34f, ch * 0.34f);
                Glass.AppBadge(c, badge, p.Accent, p.Accent2);
                float fs = ch * 0.135f;
                byte A(int a) => (byte)(a * fade);
                Glass.Draw(c, "LYRAH", badge.Right + pad * 0.6f, badge.MidY + fs * 0.36f, Glass.Semibold, fs * 0.9f, W(A(160)));
                string when = k == 0 ? "now" : Glass.Clock(lines[li].Start);
                Glass.Draw(c, when, r.Right - pad - Glass.Width(when, Glass.Text, fs * 0.9f), badge.MidY + fs * 0.36f, Glass.Text, fs * 0.9f, W(A(140)));
                float tx = r.Left + pad;
                float titleY = badge.Bottom + fs * 1.55f;
                Glass.Draw(c, Glass.Fit(snap.Title + " · " + snap.Artist, Glass.Semibold, fs * 1.1f, cw - pad * 2), tx, titleY, Glass.Semibold, fs * 1.1f, W(A(245)));
                float bodyY = titleY + fs * 1.55f;
                if (k == 0 && p.CurrentLineIndex >= 0)
                    Glass.Karaoke(c, p.SpansFor(li), p.Position, tx, bodyY, Glass.Text, fs * 1.18f, W(A(255)), W(A(120)), cw - pad * 2);
                else
                    Glass.Draw(c, Glass.Fit(lines[li].Text, Glass.Text, fs * 1.18f, cw - pad * 2), tx, bodyY, Glass.Text, fs * 1.18f, W(A(215)));
            }
            shown++;
        }
        // collapsed stack slivers under the last card
        float sy = y0 + shown * (ch + gap) - gap + u * 0.02f;
        for (int i = 0; i < 2 && idx - shown - i >= 0 && sy + u * 0.3f < h * 0.89f; i++)
        {
            var r = new SKRect(x0 + u * (0.3f + i * 0.3f), sy + i * u * 0.12f, x0 + cw - u * (0.3f + i * 0.3f), sy + i * u * 0.12f + u * 0.16f);
            Glass.Panel(c, r, u * 0.08f, w, h, frost, null, 0.7f - i * 0.25f, false);
        }
        // upcoming line, quietly
        if (idx + 1 < lines.Count)
            Glass.DrawCentered(c, "Up next · " + Glass.Fit(lines[idx + 1].Text, Glass.Text, u * 0.3f, cw), w / 2, h * 0.93f, Glass.Text, u * 0.3f, W(140));
    }

    // ------------------------------------------------------------------ maps
    private static void Maps(SKCanvas c, Player p, float w, float h, double t)
    {
        var (lines, idx) = Current(p);
        var snap = p.Snapshot!;
        float u = Math.Min(w / 16f, h / 9f);
        double pos = p.Position;
        if (PaintBg)
        {
        // map canvas
        using (var bg = new SKPaint { Color = new SKColor(28, 32, 40) }) c.DrawRect(0, 0, w, h, bg);
        int seed = (snap.TrackId ?? snap.Title).GetHashCode();
        var rnd = new Random(seed);
        float travel = (float)(pos * u * 0.55f);
        using (new SKAutoCanvasRestore(c))
        {
            c.Translate(w / 2, h * 0.7f);
            c.RotateDegrees(-14 + (float)Math.Sin(pos * 0.05) * 6);
            c.Translate(0, travel % (u * 40));
            float span = Math.Max(w, h) * 1.6f;
            // parks + water
            for (int i = 0; i < 9; i++)
            {
                float px = (float)(rnd.NextDouble() - 0.5) * span, py = (float)(rnd.NextDouble() - 0.8) * span * 1.4f;
                float pr = u * (1.2f + (float)rnd.NextDouble() * 2.4f);
                var park = i % 3 == 0 ? new SKColor(38, 70, 110) : Glass.Mix(new SKColor(40, 74, 52), Glass.Tone(p.Accent, 40, 30), 0.3f);
                using var pp = new SKPaint { IsAntialias = true, Color = park };
                c.DrawRoundRect(SKRect.Create(px, py, pr * 2.2f, pr * 1.4f), pr * 0.5f, pr * 0.5f, pp);
            }
            using var minor = new SKPaint { IsAntialias = true, Color = new SKColor(52, 58, 70), StrokeWidth = u * 0.07f, Style = SKPaintStyle.Stroke };
            using var major = new SKPaint { IsAntialias = true, Color = new SKColor(78, 86, 102), StrokeWidth = u * 0.16f, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round };
            float step = u * 1.6f;
            for (float x = -span; x < span; x += step)
                c.DrawLine(x + (float)rnd.NextDouble() * step * 0.3f, -span * 1.5f, x, span, Math.Abs((int)(x / step)) % 4 == 0 ? major : minor);
            for (float y = -span * 1.5f; y < span; y += step * 1.15f)
                c.DrawLine(-span, y, span, y + (float)rnd.NextDouble() * step * 0.4f, Math.Abs((int)(y / step)) % 5 == 0 ? major : minor);
            // route
            using var route = new SKPath();
            route.MoveTo(0, span);
            route.LineTo(0, 0 - travel % (u * 40));
            float yy = -travel % (u * 40);
            for (int i = 0; i < 8; i++)
            {
                yy -= u * (3 + i % 3);
                route.LineTo((i % 2 == 0 ? 1 : -1) * u * (i % 3) * 1.6f, yy);
            }
            using var glow = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = u * 0.5f, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, Color = Glass.Tone(p.Accent, 90, 55).WithAlpha(90), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, Soft.Cap(u * 0.2f)) };
            c.DrawPath(route, glow);
            using var line = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = u * 0.26f, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, Color = Glass.Tone(p.Accent, 90, 58) };
            c.DrawPath(route, line);
        }
        // puck
        float pxc = w / 2, pyc = h * 0.7f;
        Glass.Light(c, pxc, pyc, u * 1.2f, Glass.Tone(p.Accent, 90, 60).WithAlpha(90));
        using (var pk = new SKPaint { IsAntialias = true, Color = White }) c.DrawCircle(pxc, pyc, u * 0.36f, pk);
        using (var pk = new SKPaint { IsAntialias = true, Color = Glass.Tone(p.Accent, 90, 50) })
        {
            using var arrow = new SKPath();
            arrow.MoveTo(pxc, pyc - u * 0.24f); arrow.LineTo(pxc + u * 0.17f, pyc + u * 0.17f);
            arrow.LineTo(pxc, pyc + u * 0.08f); arrow.LineTo(pxc - u * 0.17f, pyc + u * 0.17f); arrow.Close();
            c.DrawPath(arrow, pk);
        }

        }
        if (!PaintFg) return;

        // instruction banner
        float bw = Math.Min(w * 0.62f, u * 11), bh = u * 2.0f;
        var br = SKRect.Create(w / 2 - bw / 2, h * 0.05f, bw, bh);
        Glass.Panel(c, br, u * 0.42f, w, h, null, Glass.Tone(p.Accent, 55, 32), 1, true, 2.4f);
        double next = idx + 1 < lines.Count ? lines[idx + 1].Start : snap.DurationSec;
        double secs = Math.Max(0, next - pos);
        int metres = (int)Math.Round(secs * 25 / 10.0) * 10;
        string dist = metres >= 1000 ? $"{metres / 1000.0:0.0} km" : $"{metres} m";
        float pad = u * 0.4f;
        TurnArrow(c, br.Left + pad + u * 0.55f, br.Top + bh * 0.5f, u * 0.95f, idx % 3);
        float tx = br.Left + pad + u * 1.45f;
        Glass.Draw(c, dist, tx, br.Top + bh * 0.42f, Glass.Heavy, u * 0.62f, White);
        if (p.CurrentLineIndex >= 0)
            Glass.Karaoke(c, p.SpansFor(idx), pos, tx, br.Top + bh * 0.78f, Glass.Semibold, u * 0.44f, White, W(130), br.Right - pad - tx);
        else
            Glass.Draw(c, "Head out with the music", tx, br.Top + bh * 0.78f, Glass.Semibold, u * 0.44f, W(200));
        if (idx + 1 < lines.Count)
        {
            var thenR = SKRect.Create(br.Left + u * 0.2f, br.Bottom - u * 0.05f, Math.Min(bw * 0.7f, u * 7), u * 0.62f);
            Glass.Panel(c, thenR, u * 0.2f, w, h, null, Glass.Tone(p.Accent, 55, 22), 1, false, 2.4f);
            Glass.Draw(c, "Then", thenR.Left + u * 0.25f, thenR.MidY + u * 0.1f, Glass.Semibold, u * 0.27f, W(170));
            TurnArrow(c, thenR.Left + u * 1.1f, thenR.MidY, u * 0.32f, (idx + 1) % 3);
            Glass.Draw(c, Glass.Fit(lines[idx + 1].Text, Glass.Text, u * 0.27f, thenR.Width - u * 1.7f), thenR.Left + u * 1.45f, thenR.MidY + u * 0.1f, Glass.Text, u * 0.27f, W(220));
        }

        // arrival card
        double left = Math.Max(0, snap.DurationSec - pos);
        var ar = SKRect.Create(w / 2 - bw / 2, h - u * 1.75f, bw, u * 1.35f);
        Glass.Panel(c, ar, u * 0.42f, w, h, null, new SKColor(40, 40, 48), 1, true, 2.0f);
        float col = ar.Width / 3;
        void Stat(int i, string big, string small)
        {
            float cx = ar.Left + col * i + col / 2;
            Glass.DrawCentered(c, big, cx, ar.Top + ar.Height * 0.4f, Glass.Heavy, u * 0.46f, White);
            Glass.DrawCentered(c, small, cx, ar.Top + ar.Height * 0.72f, Glass.Text, u * 0.26f, W(150));
        }
        Stat(0, DateTime.Now.AddSeconds(left).ToString("h:mm"), "arrival");
        Stat(1, Glass.Clock(left), "min left");
        Stat(2, Glass.Fit(snap.Title, Glass.Heavy, u * 0.46f, col - u * 0.3f), Glass.Fit(snap.Artist, Glass.Text, u * 0.26f, col - u * 0.3f));
    }

    private static void TurnArrow(SKCanvas c, float cx, float cy, float s, int kind)
    {
        using var p = new SKPaint { IsAntialias = true, Color = White, Style = SKPaintStyle.Stroke, StrokeWidth = s * 0.16f, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        using var head = new SKPaint { IsAntialias = true, Color = White };
        using var path = new SKPath();
        using var tip = new SKPath();
        if (kind == 0) // straight
        {
            path.MoveTo(cx, cy + s * 0.45f); path.LineTo(cx, cy - s * 0.2f);
            tip.MoveTo(cx - s * 0.28f, cy - s * 0.15f); tip.LineTo(cx, cy - s * 0.5f); tip.LineTo(cx + s * 0.28f, cy - s * 0.15f); tip.Close();
        }
        else
        {
            float d = kind == 1 ? 1 : -1;
            path.MoveTo(cx - d * s * 0.2f, cy + s * 0.45f); path.LineTo(cx - d * s * 0.2f, cy - s * 0.05f);
            path.QuadTo(cx - d * s * 0.2f, cy - s * 0.2f, cx, cy - s * 0.2f); path.LineTo(cx + d * s * 0.15f, cy - s * 0.2f);
            tip.MoveTo(cx + d * s * 0.12f, cy - s * 0.47f); tip.LineTo(cx + d * s * 0.48f, cy - s * 0.2f); tip.LineTo(cx + d * s * 0.12f, cy + s * 0.07f); tip.Close();
        }
        c.DrawPath(path, p);
        c.DrawPath(tip, head);
    }

    // ------------------------------------------------------------------ wallet
    private static int _wIdx = -9;
    private static float _wY, _wV;

    private static void Wallet(SKCanvas c, Player p, float w, float h, double pulse, double t)
    {
        if (PaintBg) Glass.Wallpaper(c, p, w, h, t, 0.55f);
        if (!PaintFg) return;
        SKImage? frost = Glass.FrostedCover(p.Cover, w, h);
        var (lines, idx) = Current(p);
        var snap = p.Snapshot!;
        float u = Math.Min(w / 16f, h / 9f);
        float cw = Math.Min(w * 0.36f, u * 7.4f), ch = cw / 1.586f;
        float cx = w * 0.3f - cw / 2 + w * 0.02f, cy = h / 2 - ch / 2;
        if (w < h * 1.3f) { cx = w / 2 - cw / 2; cy = h * 0.08f; }
        var card = SKRect.Create(cx, cy, cw, ch);
        float rad = ch * 0.075f;
        // tilt with the beat
        using (new SKAutoCanvasRestore(c))
        {
            using (var sh = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, 140), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, Soft.Cap(u * 0.45f)) })
                c.DrawRoundRect(SKRect.Create(card.Left, card.Top + u * 0.3f, cw, ch), rad, rad, sh);
            c.ClipRoundRect(new SKRoundRect(card, rad, rad), SKClipOperation.Intersect, true);
            using (var g = new SKPaint { IsAntialias = true })
            {
                g.Shader = SKShader.CreateLinearGradient(new SKPoint(card.Left, card.Top), new SKPoint(card.Right, card.Bottom),
                    new[] { Glass.Tone(p.Accent, 85, 58), Glass.Tone(p.Accent2, 85, 42), Glass.Tone(p.Accent, 70, 22) }, new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
                c.DrawRect(card, g);
            }
            // fine guilloché lines
            using (var gl = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = W(18) })
                for (int i = 0; i < 26; i++)
                    c.DrawCircle(card.Right - cw * 0.1f, card.Bottom + ch * 0.1f, ch * (0.3f + i * 0.06f), gl);
            // holographic sweep
            float sweep = (float)((t * 0.18) % 1.6 - 0.3);
            using (var holo = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Screen })
            {
                float sx = card.Left + cw * sweep;
                holo.Shader = SKShader.CreateLinearGradient(new SKPoint(sx - cw * 0.3f, card.Top), new SKPoint(sx + cw * 0.3f, card.Bottom),
                    new[] { SKColors.Transparent, new SKColor(160, 255, 240, (byte)(40 + 40 * pulse)), new SKColor(255, 170, 255, (byte)(40 + 40 * pulse)), SKColors.Transparent },
                    new[] { 0f, 0.45f, 0.55f, 1f }, SKShaderTileMode.Clamp);
                c.DrawRect(card, holo);
            }
            float pad = ch * 0.1f;
            Glass.AppBadge(c, SKRect.Create(card.Left + pad, card.Top + pad, ch * 0.13f, ch * 0.13f), White.WithAlpha(90), White.WithAlpha(40));
            Glass.Draw(c, "LyrAh Pass", card.Left + pad + ch * 0.17f, card.Top + pad + ch * 0.1f, Glass.Semibold, ch * 0.08f, White);
            // contactless arcs
            using (var arc = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = ch * 0.018f, Color = W(220), StrokeCap = SKStrokeCap.Round })
                for (int i = 0; i < 3; i++)
                {
                    float r0 = ch * (0.035f + i * 0.03f);
                    float ax = card.Right - pad - ch * 0.1f, ay = card.Top + pad + ch * 0.065f;
                    c.DrawArc(new SKRect(ax - r0, ay - r0, ax + r0, ay + r0), -50, 100, false, arc);
                }
            Glass.Draw(c, "NOW PLAYING", card.Left + pad, card.Top + ch * 0.52f, Glass.Semibold, ch * 0.055f, W(190));
            Glass.Draw(c, Glass.Fit(snap.Title, Glass.Heavy, ch * 0.13f, cw - pad * 2), card.Left + pad, card.Top + ch * 0.68f, Glass.Heavy, ch * 0.13f, White);
            Glass.Draw(c, Glass.Fit(snap.Artist, Glass.Semibold, ch * 0.065f, cw * 0.6f), card.Left + pad, card.Bottom - pad, Glass.Semibold, ch * 0.065f, W(220));
            string num = "•••• " + Glass.Clock(snap.DurationSec);
            Glass.Draw(c, num, card.Right - pad - Glass.Width(num, Glass.Semibold, ch * 0.065f), card.Bottom - pad, Glass.Semibold, ch * 0.065f, W(220));
        }

        // transactions list
        float lx = w * 0.56f, lw = Math.Min(w * 0.38f, u * 8);
        float ly = h * 0.2f;
        if (w < h * 1.3f) { lx = w / 2 - lw / 2; ly = card.Bottom + u * 0.7f; }
        Glass.Draw(c, "Latest Lines", lx, ly, Glass.Heavy, u * 0.5f, White);
        float rowH = u * 1.05f;
        int rows = Math.Min(5, idx + 1);
        if (idx != _wIdx) { _wIdx = idx; _wY = -rowH; _wV = 0; }
        Glass.Spring(ref _wY, ref _wV, 0, 160, 22);
        var group = SKRect.Create(lx, ly + u * 0.35f, lw, rowH * Math.Max(1, rows));
        Glass.Panel(c, group, u * 0.32f, w, h, frost);
        using (new SKAutoCanvasRestore(c))
        {
            c.ClipRoundRect(new SKRoundRect(group, u * 0.32f, u * 0.32f), SKClipOperation.Intersect, true);
            for (int k = 0; k < rows; k++)
            {
                int li = idx - k;
                float ry = k == 0 ? group.Top : group.Top + k * rowH + _wY;
                float ipad = u * 0.28f;
                float ic = rowH * 0.56f;
                var icon = SKRect.Create(group.Left + ipad, ry + (rowH - ic) / 2, ic, ic);
                using (var ip = new SKPaint { IsAntialias = true, Color = Glass.Tone(k % 2 == 0 ? p.Accent : p.Accent2, 75, 52) })
                    c.DrawOval(icon, ip);
                Glass.Note(c, icon.MidX - ic * 0.05f, icon.MidY, ic * 0.5f, White);
                float tx = icon.Right + ipad * 0.8f;
                string amt = "+" + lines[li].Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                float amtW = Glass.Width(amt, Glass.Semibold, u * 0.32f);
                float maxT = group.Right - ipad - amtW - u * 0.3f - tx;
                if (k == 0 && p.CurrentLineIndex >= 0)
                    Glass.Karaoke(c, p.SpansFor(li), p.Position, tx, ry + rowH * 0.45f, Glass.Semibold, u * 0.32f, White, W(130), maxT);
                else
                    Glass.Draw(c, Glass.Fit(lines[li].Text, Glass.Semibold, u * 0.32f, maxT), tx, ry + rowH * 0.45f, Glass.Semibold, u * 0.32f, W(225));
                Glass.Draw(c, k == 0 ? "Sung just now" : "At " + Glass.Clock(lines[li].Start), tx, ry + rowH * 0.76f, Glass.Text, u * 0.25f, W(140));
                Glass.Draw(c, amt, group.Right - ipad - amtW, ry + rowH * 0.58f, Glass.Semibold, u * 0.32f, k == 0 ? Glass.Tone(p.Accent, 90, 75) : W(200));
                if (k < rows - 1)
                    using (var sep = new SKPaint { Color = W(28), StrokeWidth = 1 })
                        c.DrawLine(tx, ry + rowH, group.Right, ry + rowH, sep);
            }
        }
    }
}
