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

    // Transport hit targets in design units, refreshed whenever the stage draws the lock-screen widget.
    public static SKRect HitPrev, HitPlay, HitNext;
    public static bool HitsLive, HitsSeen;

    /// <summary>Button under the pointer, for the hover state.</summary>
    public static string? Hover;
    private static string? _pressed;
    private static double _pressedAt = -10;

    /// <summary>Plays the press animation on a transport button.</summary>
    public static void Press(string id) { _pressed = id; _pressedAt = Motion.Now; }

    /// <summary>Returns "prev", "play" or "next" when the point lands on a lock-screen transport button.</summary>
    public static string? HitTest(float x, float y)
    {
        if (!HitsLive) return null;
        if (HitPlay.Contains(x, y)) return "play";
        if (HitPrev.Contains(x, y)) return "prev";
        if (HitNext.Contains(x, y)) return "next";
        return null;
    }

    // ------------------------------------------------------------------ lock screen
    private static void LockScreen(SKCanvas c, Player p, float w, float h, double pulse, double t)
    {
        if (PaintBg) Glass.Wallpaper(c, p, w, h, t, 0.30f);
        if (!PaintFg) return;
        DateTime now = DateTime.Now;
        // 1.4.3 heights: date 5 %, clock 19 %. They now hold on every display scale.
        Type.Label(c, now.ToString("dddd, d MMMM"), w / 2, h * 0.056f, Glass.Semibold, 42f, W(225));
        Attract.Clock(c, now, w / 2, h * 0.190f, 236f, p.Accent);

        const float ww = 940f, wh = 226f;
        float top = h - Stage.Foot - wh - 14f;
        float lyricTop = h * 0.31f, mid = (lyricTop + top) / 2f - 4f;
        Glass.Light(c, w / 2, mid, 620f, p.Accent.WithAlpha((byte)(34 + 26 * pulse)));
        Type.Roll(c, p, w / 2, mid, new Type.RollStyle
        {
            Face = Gfx.Bold, Size = 92f, MaxW = Math.Min(w * 0.84f, 1620f), Rows = 2, Context = 0.42f, Gap = 30f, MaxH = 212f,
            Unsung = Stage.White(0.40f), Past = Stage.White(0.34f), Next = Stage.White(0.50f)
        });
        NowPlayingWidget(c, p, w, h, SKRect.Create(w / 2 - ww / 2, top, ww, wh), t);
        using var hi = new SKPaint { IsAntialias = true, Color = W(200) };
        c.DrawRoundRect(SKRect.Create(w / 2 - 130f, h - 22f, 260f, 7f), 3.5f, 3.5f, hi);
    }

    public static void NowPlayingWidget(SKCanvas c, Player p, float w, float h, SKRect r, double t)
    {
        var snap = p.Snapshot;
        if (snap == null) return;
        const float pad = 26f;
        Glass.Panel(c, r, 48f, w, h, Glass.FrostedCover(p.Cover, w, h), Glass.Tone(p.Accent, 60, 70), 1f, true, 1.1f);
        float art = r.Height - pad * 2;
        var artR = SKRect.Create(r.Left + pad, r.Top + pad, art, art);
        Glass.Artwork(c, p.Cover, artR, 26f, Glass.Tone(p.Accent, 60, 42));
        float x0 = artR.Right + 32f, x1 = r.Right - 38f;
        float live = Stage.S.Spring("bars", snap.Playing ? 1 : 0, 60, 16);
        Attract.Bars(c, x1 - 18f, r.Top + 60f, 38f, t, live, Glass.Tone(p.Accent, 85, 76));
        Type.Label(c, snap.Title, x0, r.Top + 47f, Glass.Semibold, 33f, White, 0f, x1 - x0 - 70f, -0.012f);
        Type.Label(c, snap.Artist, x0, r.Top + 87f, Glass.Text, 26f, W(168), 0f, x1 - x0 - 70f);
        double dur = Math.Max(snap.DurationSec, 1), pos = Math.Clamp(p.Position, 0, dur);
        var bar = new SKRect(x0, r.Top + 121f, x1, r.Top + 129f);
        Glass.Capsule(c, bar, W(58), W(238), (float)(pos / dur));
        Type.Label(c, Glass.Clock(pos), x0, r.Top + 156f, Glass.Semibold, 21f, W(150), 0f);
        Type.Label(c, "-" + Glass.Clock(dur - pos), x1, r.Top + 156f, Glass.Semibold, 21f, W(150), 1f);

        float gx = (x0 + x1) / 2f, gy = r.Top + 176f;
        Button("prev", gx - 116f, 30f); Button("play", gx, 40f); Button("next", gx + 116f, 30f);
        if (Stage.S.Main)
        {
            HitPrev = SKRect.Create(gx - 116f - 46f, gy - 46f, 92f, 92f);
            HitPlay = SKRect.Create(gx - 52f, gy - 52f, 104f, 104f);
            HitNext = SKRect.Create(gx + 116f - 46f, gy - 46f, 92f, 92f);
            HitsSeen = true;
        }

        void Button(string id, float x, float s)
        {
            bool hot = Stage.S.Main && Hover == id;
            float glow = Stage.S.Spring("hot" + id, hot ? 1 : 0, 320, 34);
            double since = Motion.Now - _pressedAt;
            bool down = Stage.S.Main && _pressed == id && since < 0.14;
            float z = Stage.S.Spring("press" + id, down ? 0.84f : 1f, 420, 24);
            if (glow > 0.01f)
                using (var bg = new SKPaint { IsAntialias = true, Color = Stage.White(0.14f * glow) }) c.DrawCircle(x, gy, 41f, bg);
            c.Save();
            c.Translate(x, gy);
            c.Scale(z);
            if (id == "play") Glass.Play(c, 0, 0, s, White, snap.Playing);
            else Glass.Skip(c, 0, 0, s, W(236), id == "next");
            c.Restore();
        }
    }

    // ------------------------------------------------------------------ notifications
    private static void Notifications(SKCanvas c, Player p, float w, float h, double t)
    {
        if (PaintBg) Glass.Wallpaper(c, p, w, h, t, 0.34f);
        if (!PaintFg) return;
        SKImage? frost = Glass.FrostedCover(p.Cover, w, h);
        var (lines, idx) = Stage.Current(p);
        var snap = p.Snapshot!;
        DateTime now = DateTime.Now;
        Type.Label(c, now.ToString("dddd, d MMMM"), w / 2, h * 0.056f, Glass.Semibold, 36f, W(220));
        Attract.Clock(c, now, w / 2, h * 0.156f, 168f, p.Accent);

        const float cw = 1120f, pad = 28f, badge = 76f, gap = 16f;
        float x0 = w / 2 - cw / 2, y0 = h * 0.262f, bottom = h - Stage.Foot - 12f;
        float tx = pad + badge + 26f, tw = cw - tx - pad - 6f;
        // Every card owns its spring, keyed by its line, so cards slide as one deck and never cross.
        float y = y0;
        for (int k = 0; k < 6 && idx - k >= 0; k++)
        {
            int li = idx - k;
            var b = Type.Set(p.SpansFor(li), Glass.Text, 38f, tw, 2, 0f, 1.24f);
            float ch = 74f + Math.Max(b.Height, 46f) + 22f;
            string key = "n" + li;
            float ty = Stage.S.Spring(key, y, 150 - k * 12, 23, k == 0 ? y0 - 56f : y);
            float room = Math.Clamp((bottom - (ty + ch)) / 60f + 1f, 0f, 1f);
            float show = Stage.S.Spring(key + "a", room, 120, 22, k == 0 ? 0f : room);
            float z = k == 0 ? 0.93f + 0.07f * Math.Clamp(show, 0, 1) : 1f;
            if (show > 0.01f)
            {
                float dim = 1f - k * 0.13f;
                var r = SKRect.Create(x0, ty, cw, ch);
                c.Save();
                c.Translate(r.MidX, r.MidY); c.Scale(z); c.Translate(-r.MidX, -r.MidY);
                Glass.Panel(c, r, 36f, w, h, frost, White, Math.Min(1f, show), k < 2, 0.9f);
                float o = Math.Min(1f, show) * dim;
                var icon = SKRect.Create(r.Left + pad, r.MidY - badge / 2, badge, badge);
                using (new SKAutoCanvasRestore(c))
                {
                    if (o < 0.99f) { using var lp = new SKPaint { Color = Stage.White(o) }; c.SaveLayer(SKRect.Inflate(icon, 6, 6), lp); }
                    Glass.AppBadge(c, icon, p.Accent, p.Accent2);
                }
                Type.Label(c, snap.Title + "  ·  " + snap.Artist, r.Left + tx, r.Top + 42f, Glass.Semibold, 25f, Stage.White(0.72f * o), 0f, tw - 130f);
                Type.Label(c, k == 0 ? "now" : Ago(p.Position - lines[li].Start), r.Right - pad, r.Top + 42f, Glass.Text, 23f, Stage.White(0.55f * o), 1f);
                if (b.Words.Length == 0) Type.Break(c, r.Left + tx + 40f, r.Top + 86f, 6f, p, li, Stage.White(o));
                else if (k == 0) Type.Fill(c, b, r.Left + tx, r.Top + 66f, p.CurrentLineIndex < 0 ? -1 : p.Position, Stage.White(o), Stage.White(0.42f * o), 0f);
                else Type.Flat(c, b, r.Left + tx, r.Top + 66f, Stage.White(0.92f * o));
                c.Restore();
            }
            y += ch + gap;
            if (y > bottom + 40f) break;
        }

        static string Ago(double s) => s < 60 ? $"{Math.Max(1, (int)s)}s ago" : $"{(int)(s / 60)}m ago";
    }

    // ------------------------------------------------------------------ maps
    private const float Tile = 250f;
    private static List<LyricLine>? _routeFor;
    private static SKPoint[] _route = Array.Empty<SKPoint>();

    /// <summary>One leg per lyric line along the street grid. Turns happen exactly on line changes.</summary>
    private static SKPoint[] Route(List<LyricLine> lines)
    {
        if (ReferenceEquals(_routeFor, lines)) return _route;
        var pts = new SKPoint[lines.Count + 6];
        int x = 0, y = 0;
        for (int i = 0; i < pts.Length; i++)
        {
            pts[i] = new SKPoint(x * Tile, y * Tile);
            int hash = Hash(i, 71);
            if (i % 2 == 0) y -= 3 + hash % 2;
            else x += (hash % 3 == 0 ? -1 : 1) * (2 + hash % 2);
        }
        _routeFor = lines;
        return _route = pts;
    }

    private static int Hash(int a, int b)
    {
        unchecked { uint v = (uint)(a * 73856093) ^ (uint)(b * 19349663); v ^= v >> 13; v *= 0x5bd1e995; v ^= v >> 15; return (int)(v & 0xFFFFFF); }
    }

    private static readonly SKPath Blocks = new(), Parks = new(), Water = new();

    private static void Maps(SKCanvas c, Player p, float w, float h, double t)
    {
        var (lines, idx) = Stage.Current(p);
        var snap = p.Snapshot!;
        double pos = p.Position;
        var route = Route(lines);
        double legStart = lines[idx].Start, legEnd = idx + 1 < lines.Count ? lines[idx + 1].Start : Math.Max(legStart + 4, snap.DurationSec);
        float leg = p.CurrentLineIndex < 0 ? 0f : (float)Math.Clamp((pos - legStart) / Math.Max(0.3, legEnd - legStart), 0, 1);
        SKColor blue = Glass.Tone(p.Accent, 88, 60);
        if (PaintBg)
        {
            SKPoint a = route[idx], b = route[idx + 1];
            var at = new SKPoint(a.X + (b.X - a.X) * leg, a.Y + (b.Y - a.Y) * leg);
            float want = (float)(Math.Atan2(b.X - a.X, -(b.Y - a.Y)) * 180 / Math.PI);
            float head = Stage.S.Spring("head", want, 26, 9.5f);
            float px = w / 2, py = h * 0.665f;
            c.DrawColor(new SKColor(46, 52, 64));
            c.Save();
            c.Translate(px, py);
            c.RotateDegrees(-head);
            c.Translate(-at.X, -at.Y);
            float reach = (float)Math.Sqrt(w * w + h * h) * 0.62f;
            int i0 = (int)Math.Floor((at.X - reach) / Tile), i1 = (int)Math.Ceiling((at.X + reach) / Tile);
            int j0 = (int)Math.Floor((at.Y - reach) / Tile), j1 = (int)Math.Ceiling((at.Y + reach) / Tile);
            Blocks.Rewind(); Parks.Rewind(); Water.Rewind();
            for (int i = i0; i < i1; i++)
                for (int j = j0; j < j1; j++)
                {
                    int k = Hash(i, j);
                    const float road = 17f;
                    float x = i * Tile + road, y = j * Tile + road, s = Tile - road * 2;
                    if (k % 17 == 0) { Parks.AddRoundRect(SKRect.Create(x, y, s, s), 26, 26); continue; }
                    if (k % 23 == 1) { Water.AddRoundRect(SKRect.Create(x, y, s, s), 40, 40); continue; }
                    const float lane = 5f;
                    float cx = x + s * (0.38f + 0.24f * ((k >> 5) % 100) / 100f), cy = y + s * (0.38f + 0.24f * ((k >> 9) % 100) / 100f);
                    if (k % 3 == 0) { Blocks.AddRoundRect(new SKRect(x, y, cx - lane, y + s), 10, 10); Blocks.AddRoundRect(new SKRect(cx + lane, y, x + s, y + s), 10, 10); }
                    else if (k % 3 == 1) { Blocks.AddRoundRect(new SKRect(x, y, x + s, cy - lane), 10, 10); Blocks.AddRoundRect(new SKRect(x, cy + lane, x + s, y + s), 10, 10); }
                    else
                    {
                        Blocks.AddRoundRect(new SKRect(x, y, cx - lane, cy - lane), 10, 10); Blocks.AddRoundRect(new SKRect(cx + lane, y, x + s, cy - lane), 10, 10);
                        Blocks.AddRoundRect(new SKRect(x, cy + lane, cx - lane, y + s), 10, 10); Blocks.AddRoundRect(new SKRect(cx + lane, cy + lane, x + s, y + s), 10, 10);
                    }
                }
            using (var f = new SKPaint { IsAntialias = true })
            {
                f.Color = new SKColor(30, 34, 43); c.DrawPath(Blocks, f);
                f.Color = new SKColor(35, 66, 52); c.DrawPath(Parks, f);
                f.Color = new SKColor(28, 58, 92); c.DrawPath(Water, f);
            }
            using (var ahead = new SKPath())
            using (var done = new SKPath())
            {
                int from = Math.Max(0, idx - 2), to = Math.Min(route.Length - 1, idx + 5);
                done.MoveTo(route[from]);
                for (int i = from + 1; i <= idx; i++) done.LineTo(route[i]);
                done.LineTo(at);
                ahead.MoveTo(at);
                for (int i = idx + 1; i <= to; i++) ahead.LineTo(route[i]);
                using var corner = SKPathEffect.CreateCorner(34f);
                using var s = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, PathEffect = corner };
                s.StrokeWidth = 22f; s.Color = new SKColor(96, 104, 120); c.DrawPath(done, s);
                s.StrokeWidth = 34f; s.Color = Glass.Tone(p.Accent, 80, 32); c.DrawPath(ahead, s);
                s.StrokeWidth = 24f; s.Color = blue; c.DrawPath(ahead, s);
            }
            c.Restore();
            Glass.Vignette(c, w, h, 0f, 0.55f);
            float beat = Motion.Reduced ? 0.4f : (float)(t * 0.5 % 1.0);
            using (var halo = new SKPaint { IsAntialias = true, Color = blue.WithAlpha((byte)(80 * (1 - beat))) }) c.DrawCircle(px, py, 46f + 62f * Motion.OutCubic(beat), halo);
            Soft.Shadow(c, SKRect.Create(px - 40, py - 40, 80, 80), 40, 120, 9, 6);
            using (var pk = new SKPaint { IsAntialias = true, Color = White }) c.DrawCircle(px, py, 42f, pk);
            using (var pk = new SKPaint { IsAntialias = true, Color = Glass.Tone(p.Accent, 88, 50) })
            using (var arrow = new SKPath())
            {
                arrow.MoveTo(px, py - 25f); arrow.LineTo(px + 19f, py + 19f); arrow.LineTo(px, py + 9f); arrow.LineTo(px - 19f, py + 19f); arrow.Close();
                c.DrawPath(arrow, pk);
            }
        }
        if (!PaintFg) return;

        const float bw = 1240f;
        int turn = Turn(route, idx), metres = (int)(Math.Max(0, legEnd - pos) * 25 / 10.0) * 10;
        SKColor sign = Glass.Tone(p.Accent, 55, 27);
        var text = Type.Set(p.SpansFor(idx), Gfx.Bold, 62f, bw - 270f, 2, 0f, 1.14f);
        float textH = Math.Max(text.Height, 72f), bh = Stage.S.Spring("bh", textH + 112f, 220, 28);
        var br = SKRect.Create(w / 2 - bw / 2, 48f, bw, bh);
        bool then = idx + 1 < lines.Count && lines[idx + 1].Text.Trim().Length > 0;
        if (then)
        {
            string nextText = lines[idx + 1].Text;
            float nw = Math.Min(bw - 120f, Type.LabelWidth(nextText, Glass.Text, 28f, bw - 330f) + 210f);
            nw = Stage.S.Spring("nw", nw, 200, 28);
            var nr = SKRect.Create(br.Left + 40f, br.Bottom - 40f, nw, 104f);
            Solid(c, nr, 28f, Glass.Mix(sign, SKColors.Black, 0.38f));
            float ny = nr.Bottom - 32f;
            Type.Label(c, "Then", nr.Left + 30f, ny, Glass.Semibold, 28f, W(170), 0f);
            TurnArrow(c, nr.Left + 128f, ny, 34f, Turn(route, idx + 1));
            Type.Label(c, nextText, nr.Left + 166f, ny, Glass.Text, 28f, W(225), 0f, nw - 190f);
        }
        Solid(c, br, 44f, sign);
        TurnArrow(c, br.Left + 110f, br.MidY, 104f, turn);
        Type.Label(c, metres >= 1000 ? $"{metres / 1000.0:0.0} km" : $"{metres} m", br.Left + 212f, br.Top + 50f, Glass.Semibold, 36f, W(200), 0f, tracking: -0.01f);
        float ty = br.Top + 78f + (textH - text.Height) / 2f, ein = Stage.S.Ease(0.5);
        if (text.Words.Length == 0) Type.Break(c, br.Left + 246f, br.Top + 78f + textH / 2f, 8f, p, idx, White);
        else Type.Fill(c, text, br.Left + 212f + (1 - ein) * 26f, ty, p.CurrentLineIndex < 0 ? -1 : pos, White.Fade(ein), W(118).Fade(ein), 0.03f);

        double left = Math.Max(0, snap.DurationSec - pos);
        var ar = SKRect.Create(w / 2 - bw / 2, h - Stage.Foot - 142f, bw, 130f);
        Solid(c, ar, 40f, new SKColor(26, 28, 36));
        Stat(ar.Left + 48f, DateTime.Now.AddSeconds(left).ToString("h:mm"), "arrival");
        Stat(ar.Left + 268f, Glass.Clock(left), "to go");
        float art = 82f;
        Glass.Artwork(c, p.Cover, SKRect.Create(ar.Right - 24f - art, ar.MidY - art / 2, art, art), 20f, Glass.Tone(p.Accent, 60, 42));
        float mx = ar.Right - 24f - art - 24f;
        Type.Label(c, snap.Title, mx, ar.Top + 48f, Glass.Semibold, 32f, White, 1f, 560f);
        Type.Label(c, snap.Artist, mx, ar.Top + 88f, Glass.Text, 25f, W(160), 1f, 560f);

        void Stat(float x, string big, string small)
        {
            Type.Label(c, big, x, ar.Top + 50f, Glass.Semibold, 46f, White, 0f, tracking: -0.025f);
            Type.Label(c, small, x, ar.Top + 94f, Glass.Text, 25f, W(160), 0f);
        }
    }

    /// <summary>0 straight on, 1 right, 2 left at the end of leg <paramref name="i"/>.</summary>
    private static int Turn(SKPoint[] r, int i)
    {
        if (i + 2 >= r.Length) return 0;
        float ax = r[i + 1].X - r[i].X, ay = r[i + 1].Y - r[i].Y, bx = r[i + 2].X - r[i + 1].X, by = r[i + 2].Y - r[i + 1].Y;
        float cross = ax * by - ay * bx;
        return Math.Abs(cross) < 1 ? 0 : cross > 0 ? 1 : 2;
    }

    private static void Solid(SKCanvas c, SKRect r, float radius, SKColor color)
    {
        Soft.Shadow(c, r, radius, 110, 12, 10);
        using var p = new SKPaint { IsAntialias = true, Color = color };
        Glass.DrawSquircle(c, r, radius, p);
        p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 1.5f; p.Color = W(26);
        Glass.DrawSquircle(c, SKRect.Inflate(r, -0.75f, -0.75f), radius, p);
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
    private static void Wallet(SKCanvas c, Player p, float w, float h, double pulse, double t)
    {
        if (PaintBg) Glass.Wallpaper(c, p, w, h, t, 0.55f);
        if (!PaintFg) return;
        var (lines, idx) = Stage.Current(p);
        var snap = p.Snapshot!;
        const float cw = 760f, ch = 479f, lw = 860f;
        bool tall = w < h * 1.3f;
        float left = tall ? w / 2 - cw / 2 : w / 2 - (cw + 96f + lw) / 2, lx = tall ? w / 2 - lw / 2 : left + cw + 96f;
        float mid = (h - Stage.Foot) / 2f + 14f;
        var card = SKRect.Create(left, tall ? 120f : mid - ch / 2, cw, ch);
        const float rad = 40f, pad = 44f;
        Soft.Shadow(c, card, rad, 170, 12, 30);
        c.Save();
        Glass.ClipSquircle(c, card, rad);
        using (var g = new SKPaint { IsDither = true })
        {
            g.Shader = SKShader.CreateLinearGradient(new SKPoint(card.Left, card.Top), new SKPoint(card.Right, card.Bottom),
                new[] { Glass.Tone(p.Accent, 72, 54), Glass.Tone(p.Accent2, 70, 38), Glass.Tone(p.Accent, 65, 18) }, new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
            c.DrawRect(card, g);
        }
        using (var gl = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.2f, Color = W(17) })
            for (int i = 0; i < 22; i++) c.DrawCircle(card.Right - 60f, card.Bottom + 40f, 130f + i * 27f, gl);
        if (!Motion.Reduced)
            using (var holo = new SKPaint { BlendMode = SKBlendMode.Screen })
            {
                float sx = card.Left + cw * (float)(t * 0.11 % 2.4 - 0.7);
                holo.Shader = SKShader.CreateLinearGradient(new SKPoint(sx - 260, card.Top), new SKPoint(sx + 260, card.Bottom),
                    new[] { SKColors.Transparent, W(34), SKColors.Transparent }, new[] { 0f, 0.5f, 1f }, SKShaderTileMode.Clamp);
                c.DrawRect(card, holo);
            }
        c.Restore();
        using (var edge = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, Color = W(48) })
            Glass.DrawSquircle(c, SKRect.Inflate(card, -0.75f, -0.75f), rad, edge);
        Glass.Note(c, card.Left + pad + 17f, card.Top + pad + 20f, 36f, White);
        Type.Label(c, "LyrAh Pass", card.Left + pad + 56f, card.Top + pad + 20f, Glass.Semibold, 34f, White, 0f);
        using (var arc = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 5f, Color = W(225), StrokeCap = SKStrokeCap.Round })
            for (int i = 0; i < 3; i++)
            {
                float r0 = 13f + i * 12f, ax = card.Right - pad - 38f, ay = card.Top + pad + 20f;
                c.DrawArc(new SKRect(ax - r0, ay - r0, ax + r0, ay + r0), -45, 90, false, arc);
            }
        Type.Label(c, "Now playing", card.Left + pad, card.Bottom - 178f, Glass.Semibold, 24f, W(180), 0f);
        Type.Label(c, snap.Title, card.Left + pad, card.Bottom - 126f, Glass.Heavy, 54f, White, 0f, cw - pad * 2, -0.022f);
        Type.Label(c, snap.Artist, card.Left + pad, card.Bottom - 58f, Glass.Semibold, 29f, W(222), 0f, cw * 0.6f);
        Type.Label(c, Glass.Clock(p.Position) + " / " + Glass.Clock(snap.DurationSec), card.Right - pad, card.Bottom - 58f, Glass.Semibold, 27f, W(200), 1f);

        // ledger
        const float row = 124f, ipad = 30f;
        int shown = tall ? 8 : 5;
        float listH = Stage.S.Spring("listH", row * Math.Clamp(idx + 1, 1, shown), 130, 22), fullH = row * shown, top = tall ? card.Bottom + 150f : Math.Max(mid - (fullH + 74f) / 2f + 74f, mid - ch / 2f + 74f);
        Type.Label(c, "Latest lines", lx + 6f, top - 48f, Glass.Semibold, 40f, White, 0f, tracking: -0.015f);
        var group = SKRect.Create(lx, top, lw, listH);
        Glass.Panel(c, group, 40f, w, h, Glass.FrostedCover(p.Cover, w, h), White, 1f, true, 0.9f);
        c.Save();
        Glass.ClipSquircle(c, group, 40f);
        // the ledger is one strip that slides down by a row when a line is added
        float slide = Stage.S.Spring("ledger", idx, 130, 22) - idx;
        slide = Math.Clamp(slide, -1.2f, 1.2f);
        for (int k = -1; k <= shown; k++)
        {
            int li = idx - k;
            if (li < 0 || li > idx) continue;
            float ry = group.Top + (k + slide) * row;
            float fade = k == 0 ? 1f - Math.Clamp(-slide, 0f, 1f) * 0.8f : 1f;
            float ic = 62f, ix = group.Left + ipad;
            using (var ip = new SKPaint { IsAntialias = true, Color = Glass.Tone(li % 2 == 0 ? p.Accent : p.Accent2, 62, 50).Fade(fade) })
                c.DrawCircle(ix + ic / 2, ry + row / 2, ic / 2, ip);
            Glass.Note(c, ix + ic / 2 - 1.5f, ry + row / 2, 29f, White.Fade(fade));
            float tx = ix + ic + 24f;
            int count = p.SpansFor(li).Count;
            string amt = count == 0 ? "" : "+" + count;
            float amtW = Type.LabelWidth(amt, Glass.Semibold, 32f), max = group.Right - ipad - amtW - 28f - tx;
            var b = Type.Set(p.SpansFor(li), Glass.Semibold, 33f, max, 1, 0f, 1.2f, scale: false);
            if (b.Size < 27f) b = Type.Set(p.SpansFor(li), Glass.Semibold, 25f, max, 2, 0f, 1.16f, scale: false);
            float by = ry + (b.Rows > 1 ? 40f : 45f) - b.Height / 2f;
            if (b.Words.Length == 0) Type.Break(c, tx + 24f, ry + 46f, 5f, p, li, White.Fade(fade));
            else if (k == 0) Type.Fill(c, b, tx, by, p.CurrentLineIndex < 0 ? -1 : p.Position, White.Fade(fade), W(120).Fade(fade), 0f);
            else Type.Flat(c, b, tx, by, W(222));
            Type.Label(c, k == 0 ? "Now" : Glass.Clock(lines[li].Start), tx, ry + (b.Rows > 1 ? 95f : 86f), Glass.Text, 24f, W(146).Fade(fade), 0f);
            Type.Label(c, amt, group.Right - ipad, ry + row / 2, Glass.Semibold, 32f, (k == 0 ? Glass.Tone(p.Accent, 90, 78) : W(190)).Fade(fade), 1f);
            using var sep = new SKPaint { Color = W(24), StrokeWidth = 1.5f };
            c.DrawLine(tx, ry + row, group.Right, ry + row, sep);
        }
        c.Restore();
    }
}
