using System;
using System.Collections.Generic;
using SkiaSharp;

namespace LyrAh;

/// <summary>Typography and motion lyric looks: big type, glass, chrome, terminal, spiral, and the rest.</summary>
internal static partial class LyricLooks
{
    public static readonly (string Id, string Name, string Tag)[] Catalog =
    {
        ("bigwords", "Big Words", "One word takes the stage."),
        ("lens", "Focus", "The current word comes into focus."),
        ("terminal", "Terminal", "The song as a running prompt."),
        ("typoglass", "Frosted Glass", "Frosted type on a dark plate."),
        ("chrome", "Chrome", "Hard highlights on heavy letters."),
        ("particles", "Dust", "The line gathers from dust."),
        ("reveal", "Reveal", "Each word is uncovered in turn."),
        ("breath", "Breathing", "The line gently scales with the beat."),
        ("flythrough", "Fly Through", "Words come toward you."),
        ("hologram", "Hologram", "A double-exposed cyan and magenta line."),
        ("tunnel", "Tunnel", "Receding frames around the lyric."),
        ("spiral", "Spiral", "The words wind inward."),
        ("globe", "Globe", "A line wrapped on a sphere."),
        ("slot", "Flip Words", "Each word flips into place."),
        ("typwall", "Wall of Lyrics", "A wall of upcoming lines."),
        ("metro", "Station Sign", "Condensed type on a sign."),
        ("waveform", "Sound Wave", "The line rides a sound wave."),
        ("collage", "Collage", "Words as torn scraps of type."),
    };

    public static readonly HashSet<string> Ids = new();

    static LyricLooks()
    {
        foreach (var c in Catalog) Ids.Add(c.Id);
    }

    public static bool TryDraw(string style, SKCanvas canvas, Player player, float w, float h, double pulse, double time)
    {
        if (!Ids.Contains(style)) return false;
        if (LyrAh.Styles.Pass != 2)
            PaintBg(canvas, player, w, h, time, style);
        if (LyrAh.Styles.Pass != 1 && player.Lines != null && player.Lines.Count > 0)
            PaintFg(canvas, player, w, h, pulse, time, style);
        return true;
    }

    private static void PaintBg(SKCanvas c, Player player, float w, float h, double time, string style)
    {
        switch (style)
        {
            case "terminal":
                c.DrawColor(new SKColor(5, 10, 8));
                Glass.Light(c, w * 0.4f, h * 0.45f, w * 0.62f, new SKColor(20, 74, 46, 110));
                return;
            case "metro":
                c.DrawColor(new SKColor(24, 25, 29));
                Tiles(c, w, h);
                return;
            case "typoglass":
            case "slot":
                Glass.Wallpaper(c, player, w, h, time, 0.16f);
                return;
            case "bigwords":
                c.DrawColor(Glass.Tone(player.Accent, 62, 11));
                Glass.Light(c, w * 0.5f, h * 0.46f, w * 0.52f, Glass.Tone(player.Accent, 80, 38).WithAlpha(120));
                return;
        }
        c.DrawColor(Glass.Tone(player.Accent, 45, 6));
        float m = Math.Max(w, h);
        Glass.Light(c, w * (0.24f + 0.05f * (float)Math.Sin(time * 0.09)), h * 0.24f, m * 0.5f, Glass.Tone(player.Accent, 70, 42).WithAlpha(96));
        Glass.Light(c, w * (0.8f + 0.04f * (float)Math.Cos(time * 0.07)), h * 0.82f, m * 0.46f, Glass.Tone(player.Accent2, 70, 38).WithAlpha(80));
    }

    private static void Tiles(SKCanvas c, float w, float h)
    {
        using var p = new SKPaint { Color = Stage.White(0.035f) };
        for (float y = 0; y < h; y += 90f) c.DrawRect(SKRect.Create(0, y, w, 2f), p);
        for (int r = 0; r * 90f < h; r++)
            for (float x = r % 2 == 0 ? 0 : -90f; x < w; x += 180f) c.DrawRect(SKRect.Create(x, r * 90f, 2f, 90f), p);
        Glass.Vignette(c, w, h, 0f, 0.5f);
    }

    private static void PaintFg(SKCanvas c, Player player, float w, float h, double pulse, double time, string style)
    {
        var (lines, idx) = Stage.Current(player);
        double pos = player.Position;
        float cx = w / 2f, cy = (h - Stage.Foot) * 0.5f + 18f;
        switch (style)
        {
            case "bigwords": BigWords(c, player, w, h, cx, cy); break;
            case "lens": Lens(c, player, w, cx, cy); break;
            case "terminal": Terminal(c, player, w, h, time); break;
            case "typoglass": FrostedGlass(c, player, w, h, cx, cy); break;
            case "particles": Dust(c, player, w, cx, cy); break;
            case "reveal": Reveal(c, player, w, cx, cy); break;
            case "flythrough": Fly(c, player, w, h, cx, cy); break;
            case "slot": Flap(c, player, w, h, cx, cy); break;
            case "typwall":
                Type.Roll(c, player, cx, cy, new Type.RollStyle { Face = Gfx.Bold, Size = 84f, MaxW = w * 0.84f, Rows = 2, Context = 0.52f, Before = 4, After = 5, Gap = 30f, Past = Stage.White(0.20f), Next = Stage.White(0.36f), Top = 24f, Bottom = h - Stage.Foot });
                break;
            case "metro": Metro(c, player, w, h, cx, cy); break;
            case "waveform": Wave(c, player, w, h, cx, cy, time); break;
            default: Retiring(c, player, w, h, pulse, time, style); break;
        }
    }

    // ---- one word at a time, filling the screen
    private static void BigWords(SKCanvas c, Player player, float w, float h, float cx, float cy)
    {
        var (lines, idx) = Stage.Current(player);
        var spans = player.SpansFor(idx);
        double pos = player.Position;
        if (spans.Count == 0) { Type.Break(c, cx, cy, 13f, player, idx, SKColors.White); return; }
        int cur = Math.Max(0, CurrentWord(spans, pos));
        for (int k = 1; k >= 0; k--)
        {
            int i = cur - k;
            if (i < 0) continue;
            float t = Motion.Reduced ? 1f : Motion.OutQuint((pos - spans[cur].Start) / 0.42);
            string word = spans[i].Text;
            float size = 400f * Stage.TextScale, ww = Glass.Width(word, Looks.Heavy, size, -0.035f);
            float max = w * 0.88f;
            if (ww > max) size *= max / ww;
            size = Math.Min(size, h * 0.62f);
            float z = k == 0 ? 0.86f + 0.14f * t : 1f + 0.10f * t, a = k == 0 ? Math.Min(1f, t * 1.5f) : 1f - Math.Min(1f, t * 2.2f);
            if (a <= 0.01f) continue;
            c.Save(); c.Translate(cx, cy - 30f); c.Scale(z);
            Type.Label(c, word, 0, 0, Looks.Heavy, size, (k == 0 ? Stage.Sung(SKColors.White) : SKColors.White).Fade(a), tracking: -0.035f);
            c.Restore();
        }
        var line = Type.Set(spans, Glass.Text, 38f, w * 0.8f, 2);
        Type.Fill(c, line, cx - line.Width / 2f, h - Stage.Foot - 44f - line.Height, pos, Stage.White(0.95f), Stage.White(0.42f), 0f);
    }

    // ---- depth of field: only the word being sung is sharp
    private static void Lens(SKCanvas c, Player player, float w, float cx, float cy)
    {
        var (lines, idx) = Stage.Current(player);
        double pos = player.Position;
        float into = Stage.S.Ease(0.6);
        var b = Type.Set(player.SpansFor(idx), Gfx.Bold, 138f, w * 0.84f, 4, 0.5f, 1.2f);
        if (b.Words.Length == 0) { Type.Break(c, cx, cy, 12f, player, idx, SKColors.White); return; }
        float x = cx - b.Width / 2f, y = cy - b.Height / 2f + (1f - into) * 30f;
        for (int i = 0; i < b.Words.Length; i++)
        {
            ref readonly var word = ref b.Words[i];
            float want = pos >= word.Start - 0.10 && pos < word.End ? 1f : 0f;
            float f = Math.Clamp(Stage.S.Spring($"lens{idx}:{i}", want, 90, 18, 0), 0f, 1f);
            float rest = (pos >= word.End ? 0.62f : 0.40f) * into;
            if (f < 0.99f) Soft.BlurText(c, word.Text, x + word.X, y + word.Base, b, 9f, Stage.Unsung(Stage.White(1)).Fade(rest * (1f - f)));
            if (f > 0.01f) Glyphs.Draw(c, word.Text, x + word.X, y + word.Base, b.Face, b.Size, Stage.Sung(SKColors.White).Fade(f * into), b.Tracking);
        }
    }

    // ---- a prompt that types the song
    private static void Terminal(SKCanvas c, Player player, float w, float h, double time)
    {
        SKColor green = new(124, 255, 178), dim = new(124, 255, 178, 104);
        const float x = 150f;
        var snap = player.Snapshot;
        double pos = player.Position;
        Type.Label(c, "$ play \"" + (snap?.Title ?? "track") + "\"", x, 110f, Looks.Mono, 34f, dim, 0f, w - x * 2);
        c.Save();
        c.ClipRect(new SKRect(0, 160f, w, h - Stage.Foot));
        Type.Roll(c, player, x + 70f, h - Stage.Foot - 190f, new Type.RollStyle
        {
            Face = Looks.Mono, Size = 66f, MaxW = w - x * 2 - 70f, Align = 0f, Rows = 3, Before = 7, After = 0, Context = 0.72f, Gap = 26f, Lift = 0f, Leading = 1.3f, MaxH = 260f,
            Sung = green, Unsung = SKColors.Transparent, Past = dim, Next = SKColors.Transparent,
            Row = (li, cy, focus, vis, b, z) =>
            {
                float edge = Math.Clamp((cy - 190f) / 90f, 0f, 1f);
                Type.Label(c, ">", x, cy - (b.Rows - 1) * b.RowH * z / 2f, Looks.Mono, 66f * z, Glass.Mix(dim, green, focus).Fade(vis * edge), 0f);
                if (li != player.CurrentLineIndex || focus < 0.4f || b.Words.Length == 0) return;
                int cur = LyrAh.Styles.Active(b, pos);
                ref readonly var word = ref b.Words[Math.Max(0, cur)];
                float at = cur < 0 ? 0 : word.X + (word.Rtl ? -b.Size * 0.6f : word.W * (float)word.Prog(pos) + 8f);
                bool on = cur >= 0 && word.Prog(pos) < 1 || (long)(time * 1.9) % 2 == 0;
                if (!on) return;
                using var p = new SKPaint { Color = green.Fade(focus) };
                if (b.Rtl) at += w - x * 2 - 70f - b.Width;
                c.DrawRect(SKRect.Create(x + 70f + at, cy - b.Height / 2f + word.Row * b.RowH + b.RowH * 0.14f, b.Size * 0.5f, b.RowH * 0.72f), p);
            }
        });
        c.Restore();
    }

    private static void FrostedGlass(SKCanvas c, Player player, float w, float h, float cx, float cy)
    {
        var (lines, idx) = Stage.Current(player);
        var st = new Type.RollStyle { Face = Gfx.Bold, Size = 104f, MaxW = Math.Min(1420f, w - 420f), Rows = 3, Before = 0, After = 0, Gap = 160f, Context = 0.92f, MaxH = 420f, Unsung = Stage.White(0.42f) };
        var b = Type.SetLine(player, idx, st);
        float pw = Stage.S.Spring("gw", Math.Max(420f, b.Width + 190f), 130, 22), ph = Stage.S.Spring("gh", Math.Max(230f, b.Height + 150f), 130, 22);
        var r = SKRect.Create(cx - pw / 2f, cy - ph / 2f, pw, ph);
        Glass.Panel(c, r, 64f, w, h, Glass.FrostedCover(player.Cover, w, h), SKColors.White, 1f, true, 1.7f);
        c.Save();
        Glass.ClipSquircle(c, r, 64f);
        Type.Roll(c, player, cx, cy, st);
        c.Restore();
        var snap = player.Snapshot;
        if (snap != null) Type.Label(c, snap.Title + "  ·  " + snap.Artist, cx, h - Stage.Foot - 62f, Glass.Text, 28f, Stage.White(0.72f), maxW: w * 0.6f);
    }

    // ---- each word gathers out of dust
    private static readonly Dictionary<(string, IntPtr, int), SKPoint[]> DustCache = new();

    private static SKPoint[] Grains(string text, Block b)
    {
        var key = (text, b.Face.Handle, (int)(b.Size * 2));
        if (DustCache.TryGetValue(key, out var hit)) return hit;
        if (DustCache.Count > 160) DustCache.Clear();
        var pts = new List<SKPoint>();
        float pen = 0;
        foreach (var run in Glyphs.Runs(text, b.Face))
        {
            using var paint = new SKPaint { Typeface = run.Face, TextSize = b.Size };
            using var path = paint.GetTextPath(run.Text, pen, 0);
            using var measure = new SKPathMeasure(path, false);
            do
            {
                float step = Math.Max(5f, b.Size * 0.075f);
                for (float d = 0; d < measure.Length && pts.Count < 420; d += step)
                    if (measure.GetPosition(d, out var pt)) pts.Add(pt);
            } while (measure.NextContour() && pts.Count < 420);
            pen += Glyphs.MeasureRun(run, b.Size);
        }
        return DustCache[key] = pts.ToArray();
    }

    private static void Dust(SKCanvas c, Player player, float w, float cx, float cy)
    {
        var (lines, idx) = Stage.Current(player);
        double pos = player.Position;
        int prev = Stage.S.Previous;
        double age = Stage.S.Age;
        if (prev >= 0 && prev < lines.Count && age < 0.9 && !Motion.Reduced) Cloud(prev, true);
        Cloud(idx, false);

        void Cloud(int li, bool leaving)
        {
            var b = Type.Set(player.SpansFor(li), Gfx.Bold, 132f, w * 0.82f, 4, 0.5f, 1.16f);
            if (b.Words.Length == 0) { if (!leaving) Type.Break(c, cx, cy, 12f, player, li, SKColors.White); return; }
            using var p = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round, Style = SKPaintStyle.Stroke };
            SKColor tint = Glass.Tone(player.Accent, 80, 78);
            float x = cx - b.Width / 2f, y = cy - b.Height / 2f;
            for (int i = 0; i < b.Words.Length; i++)
            {
                var word = b.Words[i];
                // 0 = scattered, 1 = formed
                double lead = 0.55, q = leaving ? 1 - age / 0.8 : (pos - word.Start + lead * 0.6) / lead;
                if (Motion.Reduced) q = pos >= word.Start ? 1 : 0;
                float f = Motion.InOut(q), solid = Motion.InOut((q - 0.62) / 0.38);
                if (solid > 0.01f) Glyphs.Draw(c, word.Text, x + word.X, y + word.Base, b.Face, b.Size, Stage.Sung(SKColors.White).Fade(solid), b.Tracking);
                if (solid > 0.99f) continue;
                var grains = Grains(word.Text, b);
                var at = new SKPoint[grains.Length];
                for (int g = 0; g < at.Length; g++)
                {
                    int hash = (g * 7919 + i * 104729 + li * 31) & 0xFFFF;
                    float a = hash / 65535f * 6.283f, r = 40f + (hash * 13 % 997) / 997f * 230f, away = 1f - f;
                    float drift = Motion.Reduced ? 0 : (float)Math.Sin(Stage.Now * 0.9 + g) * 7f;
                    at[g] = new SKPoint(x + word.X + grains[g].X + ((float)Math.Cos(a) * r + drift) * away + (leaving ? 120f * away : 0), y + word.Base + grains[g].Y + ((float)Math.Sin(a) * r * 0.62f + drift) * away - (leaving ? 50f * away : 0));
                }
                p.StrokeWidth = 2.4f + 1.2f * f;
                p.Color = Glass.Mix(tint, SKColors.White, f).WithAlpha((byte)(255 * (1f - solid) * (leaving ? f : 0.30f + 0.6f * f)));
                c.DrawPoints(SKPointMode.Points, at, p);
            }
        }
    }

    // ---- words slide up from behind an invisible edge
    private static void Reveal(SKCanvas c, Player player, float w, float cx, float cy)
    {
        var (lines, idx) = Stage.Current(player);
        double pos = player.Position, age = Stage.S.Age;
        int prev = Stage.S.Previous;
        const float x = 150f;
        if (prev >= 0 && prev < lines.Count && age < 0.6 && !Motion.Reduced) Rows(prev, true);
        Rows(idx, false);

        void Rows(int li, bool leaving)
        {
            var b = Type.Set(player.SpansFor(li), Gfx.Bold, 172f, w - x * 2, 4, 0f, 1.08f);
            if (b.Words.Length == 0) { if (!leaving) Type.Break(c, x + 60f, cy, 12f, player, li, SKColors.White); return; }
            float left = b.Rtl ? w - x - b.Width : x, y = cy - b.Height / 2f;
            foreach (var word in b.Words)
            {
                float q = leaving ? Motion.InOut((age - word.Row * 0.04) / 0.38) : Motion.Reduced ? (pos >= word.Start ? 1f : 0f) : Motion.OutQuint((pos - word.Start + 0.10) / 0.6);
                if (leaving ? q >= 1 : q <= 0) continue;
                float top = y + word.Row * b.RowH - b.RowH * 0.06f;
                c.Save();
                c.ClipRect(new SKRect(left + word.X - 20f, top, left + word.X + word.W + 20f, top + b.RowH * 1.12f));
                float dy = leaving ? -q * b.RowH * 1.15f : (1f - q) * b.RowH * 1.15f;
                Glyphs.Draw(c, word.Text, left + word.X, y + word.Base + dy, b.Face, b.Size, Stage.Sung(SKColors.White), b.Tracking);
                c.Restore();
            }
        }
    }

    // ---- lines approach out of the distance and pass the camera
    private static void Fly(SKCanvas c, Player player, float w, float h, float cx, float cy)
    {
        var (lines, idx) = Stage.Current(player);
        double pos = player.Position;
        float scroll = Stage.S.Scroll;
        // coming lines hang above the one in front of them, however many rows that one has
        float clear = Stage.S.Spring("fly", Type.Set(player.SpansFor(idx), Gfx.Bold, 128f, w * 0.8f, 3, 0.5f, 1.12f).Height / 2f, 120, 22);
        for (int li = Math.Min(lines.Count - 1, idx + 3); li >= Math.Max(0, idx - 1); li--)
        {
            double start = lines[li].Start, len = Math.Max(1.0, (li + 1 < lines.Count ? lines[li + 1].Start : start + 4) - start);
            // depth 1 is the reading plane; the line keeps creeping forward while it is sung
            float d = li - Math.Max(0, scroll) - (li == player.CurrentLineIndex && !Motion.Reduced ? 0.10f * (float)Math.Clamp((pos - start) / len, 0, 1) : 0);
            float z = 1f / Math.Max(0.12f, 1f + d * 0.95f);
            float a = d < 0 ? 1f - Math.Clamp((-d - 0.12f) / 0.5f, 0f, 1f) : (float)Math.Pow(Math.Clamp(1f - d / 2.6f, 0f, 1f), 2.2);
            if (a <= 0.01f || z > 4f) continue;
            var b = Type.Set(player.SpansFor(li), Gfx.Bold, 128f, w * 0.8f, 3, 0.5f, 1.12f);
            c.Save();
            c.Translate(cx, cy + 60f - Math.Clamp(d, 0f, 1f) * (clear + 92f) - Math.Max(0f, d - 1f) * 128f);
            c.Scale(z);
            if (b.Words.Length == 0) Type.Break(c, 0, 0, 12f, player, li, Stage.White(a));
            else Type.Fill(c, b, -b.Width / 2f, -b.Height / 2f, li < player.CurrentLineIndex ? double.MaxValue : pos, SKColors.White.Fade(a), Stage.White(0.42f * a));
            c.Restore();
        }
    }

    // ---- split-flap board
    private static readonly Dictionary<int, (string Text, string Before, double At)> Flaps = new();

    private static void Flap(SKCanvas c, Player player, float w, float h, float cx, float cy)
    {
        var (lines, idx) = Stage.Current(player);
        var spans = player.SpansFor(idx);
        double pos = player.Position;
        if (spans.Exists(s => Glyphs.Runs(s.Text, Looks.Condensed).Exists(r => r.Shape || r.Face.Handle != Looks.Condensed.Handle)))
        {
            // joined and wide scripts cannot be cut into letter tiles, so the board shows them whole
            var one = new Type.RollStyle { Face = Gfx.Bold, Size = 128f, MaxW = 1500f, Rows = 2, Before = 0, After = 0, Gap = 160f, Context = 0.95f, MaxH = 360f, Lift = 0f };
            var plate = SKRect.Create(cx - 860f, cy - 270f, 1720f, 540f);
            Soft.Shadow(c, plate, 44f, 200, 12, 28);
            using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(16, 16, 20, 244) }) Glass.DrawSquircle(c, plate, 44f, p);
            using (var p = new SKPaint { Color = new SKColor(44, 44, 50) }) c.DrawRoundRect(SKRect.Inflate(plate, -40f, -40f), 14f, 14f, p);
            Type.Roll(c, player, cx, cy, one);
            using (var p = new SKPaint { Color = new SKColor(8, 8, 10) }) c.DrawRect(new SKRect(plate.Left + 40f, cy - 1.5f, plate.Right - 40f, cy + 1.5f), p);
            return;
        }
        const int cols = 16, rows = 3;
        const float gap = 9f;
        float tw = Math.Min(104f, (w - 240f) / cols - gap), th = tw * 1.46f;
        // the board shows the words sung so far, wrapped like a departures board
        var grid = new char[rows, cols];
        for (int r = 0; r < rows; r++) for (int q = 0; q < cols; q++) grid[r, q] = ' ';
        var layout = new List<(string Word, int Row, int Col, double At)>();
        int row = 0, col = 0, page = 0;
        var pages = new List<int>();
        foreach (var s in spans)
        {
            string word = s.Text.ToUpperInvariant();
            if (word.Length > cols) word = word[..cols];
            if (col > 0 && col + word.Length > cols) { row++; col = 0; }
            if (row >= rows) { row = 0; page++; }
            layout.Add((word, row, col, s.Start));
            pages.Add(page);
            col += word.Length + 1;
        }
        int cur = CurrentWord(spans, pos), show = pages.Count > 0 ? pages[Math.Clamp(cur, 0, pages.Count - 1)] : 0, used = 0;
        for (int i = 0; i < layout.Count; i++)
        {
            if (pages[i] != show) continue;
            used = Math.Max(used, layout[i].Row + 1);
            if (pos < layout[i].At) continue;
            for (int k = 0; k < layout[i].Word.Length; k++) grid[layout[i].Row, layout[i].Col + k] = layout[i].Word[k];
        }
        float bw = cols * (tw + gap) - gap, bh = rows * (th + gap) - gap;
        var board = SKRect.Create(cx - bw / 2f - 44f, cy - bh / 2f - 44f, bw + 88f, bh + 88f);
        Soft.Shadow(c, board, 44f, 200, 12, 28);
        using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(16, 16, 20, 244) }) Glass.DrawSquircle(c, board, 44f, p);
        using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, Color = Stage.White(0.12f) }) Glass.DrawSquircle(c, SKRect.Inflate(board, -0.75f, -0.75f), 44f, p);
        SKColor hot = Glass.Tone(player.Accent, 85, 74);
        for (int r = 0; r < rows; r++)
            for (int q = 0; q < cols; q++)
            {
                string want = grid[r, q] == ' ' ? "" : grid[r, q].ToString();
                int id = r * 100 + q;
                if (!Flaps.TryGetValue(id, out var f)) f = ("", "", -10);
                if (f.Text != want) f = (want, f.Text, Motion.Now + (Motion.Reduced ? -1 : q * 0.012));
                Flaps[id] = f;
                Tile(SKRect.Create(cx - bw / 2f + q * (tw + gap), cy - bh / 2f + r * (th + gap), tw, th), f, hot);
            }

        void Tile(SKRect r, (string Text, string Before, double At) f, SKColor tint)
        {
            float t = (float)Math.Clamp((Motion.Now - f.At) / 0.26, 0, 1);
            if (t >= 1) { Half(r, f.Text, true, 1f, 0f); Half(r, f.Text, false, 1f, 0f); }
            else
            {
                Half(r, f.Text, true, 1f, 0f);
                Half(r, f.Before, false, 1f, 0f);
                if (t < 0.5f) Half(r, f.Before, true, 1f - t * 2f, t);
                else Half(r, f.Text, false, t * 2f - 1f, 1f - t);
            }
            using var seam = new SKPaint { Color = new SKColor(8, 8, 10) };
            c.DrawRect(SKRect.Create(r.Left, r.MidY - 1.25f, r.Width, 2.5f), seam);
        }

        void Half(SKRect r, string s, bool top, float squash, float shade)
        {
            c.Save();
            c.ClipRect(top ? new SKRect(r.Left, r.Top, r.Right, r.MidY) : new SKRect(r.Left, r.MidY, r.Right, r.Bottom));
            c.Translate(0, r.MidY); c.Scale(1f, Math.Max(0.02f, squash)); c.Translate(0, -r.MidY);
            using var p = new SKPaint { IsAntialias = true, Color = Glass.Mix(top ? new SKColor(44, 44, 50) : new SKColor(38, 38, 44), SKColors.Black, shade * 0.6f) };
            c.DrawRoundRect(r, 12f, 12f, p);
            if (s.Length > 0) Type.Label(c, s, r.MidX, r.MidY, Looks.Condensed, r.Height * 0.78f, new SKColor(248, 246, 238));
            c.Restore();
        }
    }

    // ---- enamel station sign
    private static void Metro(SKCanvas c, Player player, float w, float h, float cx, float cy)
    {
        var (lines, idx) = Stage.Current(player);
        double pos = player.Position;
        SKColor line = Glass.Tone(player.Accent, 85, 50);
        const float sh = 430f;
        float sw = Math.Min(w - 200f, 1660f), slide = Stage.S.Ease(0.7);
        var sign = SKRect.Create(cx - sw / 2f, cy - sh / 2f - 40f, sw, sh);
        Soft.Shadow(c, sign, 18f, 190, 12, 22);
        using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(245, 245, 242) }) Glass.DrawSquircle(c, sign, 18f, p);
        using (var p = new SKPaint { IsAntialias = true, Color = line })
        {
            c.Save(); Glass.ClipSquircle(c, sign, 18f);
            c.DrawRect(new SKRect(sign.Left, sign.Bottom - 92f, sign.Right, sign.Bottom), p);
            c.Restore();
        }
        c.Save();
        c.ClipRect(new SKRect(sign.Left + 40f, sign.Top, sign.Right - 40f, sign.Bottom - 92f));
        int prev = Stage.S.Previous;
        float mid = sign.Top + (sh - 92f) / 2f;
        if (slide < 0.99f && prev >= 0 && prev < lines.Count) Name(prev, -slide * (sw + 100f), true);
        Name(idx, (1f - slide) * (sw + 100f), false);
        c.Restore();
        // route strip: the lines around this one, as stops
        float ry = sign.Bottom - 46f;
        using (var dot = new SKPaint { IsAntialias = true, Color = SKColors.White })
        {
            const float pitch = 128f;
            float scroll = Math.Max(0, Stage.S.Scroll);
            c.Save(); c.ClipRect(new SKRect(sign.Left + 40f, ry - 30f, sign.Right - 40f, ry + 30f));
            c.DrawRect(new SKRect(sign.Left, ry - 3f, sign.Right, ry + 3f), dot);
            for (int i = Math.Max(0, idx - 8); i < Math.Min(lines.Count, idx + 9); i++)
            {
                float x = cx + (i - scroll) * pitch, near = Math.Clamp(1f - Math.Abs(i - scroll), 0f, 1f);
                dot.Color = SKColors.White; c.DrawCircle(x, ry, 12f + 11f * near, dot);
                dot.Color = i <= idx ? line : SKColors.White; c.DrawCircle(x, ry, 6f + 9f * near, dot);
            }
            c.Restore();
        }
        var snap = player.Snapshot;
        if (snap != null) Type.Label(c, snap.Title + "  ·  " + snap.Artist, cx, sign.Bottom + 74f, Glass.Text, 30f, Stage.White(0.66f), maxW: sw);

        void Name(int li, float dx, bool old)
        {
            var b = Type.Set(Upper(player.SpansFor(li)), Looks.Condensed, 206f, sw - 130f, 2, 0.5f, 0.98f, 0.005f);
            for (int g = 0; g < 8 && b.Height > sh - 110f; g++) b = Type.Set(Upper(player.SpansFor(li)), Looks.Condensed, b.Size * 0.92f, sw - 130f, 2, 0.5f, 0.98f, 0.005f, scale: false);
            if (b.Words.Length == 0) { Type.Break(c, cx + dx, mid, 12f, player, li, new SKColor(20, 20, 24)); return; }
            Type.Fill(c, b, cx + dx - b.Width / 2f, mid - b.Height / 2f, old ? double.MaxValue : pos, new SKColor(18, 18, 22), new SKColor(18, 18, 22, 84), 0f);
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<List<WordSpan>, List<WordSpan>> Caps = new();

    private static List<WordSpan> Upper(List<WordSpan> spans) =>
        Caps.GetValue(spans, s => s.ConvertAll(x => x with { Text = x.Text.ToUpperInvariant() }));

    // ---- the song as a waveform, filling as it plays
    private static void Wave(SKCanvas c, Player player, float w, float h, float cx, float cy, double time)
    {
        var snap = player.Snapshot;
        double dur = Math.Max(1, snap?.DurationSec ?? 1), pos = player.Position;
        var lines = player.Lines!;
        const float x0 = 150f, bw = 9f, step = 15f;
        float x1 = w - x0, mid = h - Stage.Foot - 172f, head = x0 + (x1 - x0) * (float)Math.Clamp(pos / dur, 0, 1);
        int n = (int)((x1 - x0) / step);
        float live = Stage.S.Spring("wave", snap?.Playing == true ? 1 : 0, 40, 13);
        SKColor hot = Glass.Tone(player.Accent, 85, 74);
        using (var p = new SKPaint { IsAntialias = true })
            for (int i = 0; i < n; i++)
            {
                float x = x0 + i * step;
                double s = i / (double)n * dur;
                // louder where there are words, quieter in the gaps
                double sung = 0.35;
                foreach (var l in lines) { double d = s - l.Start; if (d > -0.4 && d < 3.4 && l.Text.Length > 0) { sung = 1; break; } }
                double k = 0.5 + 0.5 * Math.Sin(i * 0.9) * Math.Cos(i * 0.37 + 1.2), k2 = 0.5 + 0.5 * Math.Sin(i * 2.3 + 0.4);
                float hh = 16f + (float)(sung * (34 + 74 * k + 34 * k2));
                float near = (float)Math.Exp(-Math.Pow((x - head) / 90.0, 2)) * live;
                hh *= 1f + near * (0.16f + 0.14f * (float)Math.Sin(time * 5 + i));
                p.Color = x + bw <= head ? hot : Stage.White(0.22f + 0.2f * near);
                c.DrawRoundRect(SKRect.Create(x, mid - hh / 2f, bw, hh), bw / 2f, bw / 2f, p);
            }
        Type.Label(c, Glass.Clock(pos), x0, mid + 116f, Glass.Semibold, 27f, Stage.White(0.7f), 0f);
        Type.Label(c, Glass.Clock(dur), x1, mid + 116f, Glass.Semibold, 27f, Stage.White(0.5f), 1f);
        Type.Roll(c, player, cx, (mid - 90f) * 0.53f, new Type.RollStyle { Face = Gfx.Bold, Size = 124f, MaxW = w * 0.82f, Rows = 3, Before = 0, After = 0, Gap = 100f, Context = 0.9f, MaxH = 440f });
    }

    private static void Retiring(SKCanvas canvas, Player player, float w, float h, double pulse, double time, string style)
    {
        var lines = player.Lines;
        int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
        var spans = player.SpansFor(idx);
        string text = lines[idx].Text;
        float cx = w / 2f, cy = h * 0.5f;

        switch (style)
        {
            case "chrome":
            {
                float s = Math.Clamp(h * 0.08f, 36f, 96f);
                DrawChrome(canvas, text, cx, cy, s);
                break;
            }
            case "breath":
            {
                float s = Math.Clamp(h * 0.07f, 30f, 84f) * (1f + 0.06f * (float)pulse);
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy, Looks.Display, s, SKColors.White, new SKColor(255, 255, 255, 110), false, w * 0.9f);
                break;
            }
            case "hologram":
            {
                float s = Math.Clamp(h * 0.07f, 30f, 80f);
                float wob = 2.5f * (float)Math.Sin(time * 6);
                Gfx.CentreLine(canvas, text, cx + wob, cy, Looks.Display, s, new SKColor(0, 220, 255, 160));
                Gfx.CentreLine(canvas, text, cx - wob, cy, Looks.Display, s, new SKColor(255, 40, 160, 140));
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy, Looks.Display, s, SKColors.White, new SKColor(255, 255, 255, 70), false, w * 0.92f);
                break;
            }
            case "tunnel":
            {
                using var st = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, Color = new SKColor(255, 255, 255, 30) };
                for (int i = 0; i < 8; i++)
                {
                    float t = (float)((time * 0.2 + i / 8.0) % 1.0);
                    float s = 0.1f + t * 1.1f;
                    canvas.DrawRect(new SKRect(cx - w * s / 2, cy - h * s / 2, cx + w * s / 2, cy + h * s / 2), st);
                }
                float sz = Math.Clamp(h * 0.06f, 28f, 70f);
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy, Looks.Display, sz, SKColors.White, new SKColor(255, 255, 255, 100), false, w * 0.8f);
                break;
            }
            case "spiral":
            {
                float s = Math.Clamp(h * 0.045f, 18f, 40f);
                var words = text.Split(' ');
                for (int i = 0; i < words.Length; i++)
                {
                    float ang = (float)(i * 0.7 - time * 0.35);
                    float rad = 40 + i * Math.Min(w, h) * 0.055f;
                    float x = cx + rad * (float)Math.Cos(ang);
                    float y = cy + rad * (float)Math.Sin(ang) * 0.72f;
                    Glyphs.Draw(canvas, words[i], x, y, Looks.Display, s, SKColors.White.WithAlpha((byte)(80 + 175 * (i == CurrentWord(spans, player.Position) ? 1 : 0.5))));
                }
                break;
            }
            case "globe":
            {
                float r = Math.Min(w, h) * 0.32f;
                using (var orb = new SKPaint { IsAntialias = true })
                {
                    orb.Shader = SKShader.CreateRadialGradient(new SKPoint(cx - r * 0.25f, cy - r * 0.3f), r * 1.1f,
                        new[] { Glass.Tone(player.Accent, 40, 28), new SKColor(8, 8, 14) }, SKShaderTileMode.Clamp);
                    canvas.DrawCircle(cx, cy, r, orb);
                }
                using (var ring = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = new SKColor(255, 255, 255, 40) })
                    canvas.DrawCircle(cx, cy, r, ring);
                float s = Math.Clamp(h * 0.05f, 22f, 56f);
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy, Looks.Display, s, SKColors.White, new SKColor(255, 255, 255, 100), false, r * 1.6f);
                break;
            }
            case "collage":
            {
                var rng = new Random(idx * 17);
                float s = Math.Clamp(h * 0.055f, 24f, 64f);
                float x = w * 0.12f, y = h * 0.32f;
                for (int i = 0; i < spans.Count; i++)
                {
                    float rot = (float)(rng.NextDouble() * 16 - 8);
                    canvas.Save();
                    canvas.Translate(x, y);
                    canvas.RotateDegrees(rot);
                    float ww = Glyphs.Measure(spans[i].Text, Looks.Serif, s);
                    var card = new SKRect(-8, -s * 0.8f, ww + 8, s * 0.5f);
                    using (var fill = new SKPaint { Color = i % 2 == 0 ? new SKColor(245, 240, 230) : new SKColor(30, 30, 34), IsAntialias = true })
                        canvas.DrawRect(card, fill);
                    Glyphs.Draw(canvas, spans[i].Text, 0, 0, Looks.Serif, s, i % 2 == 0 ? new SKColor(20, 20, 20) : SKColors.White);
                    canvas.Restore();
                    x += ww + 18;
                    if (x > w * 0.85f) { x = w * 0.12f; y += s * 1.6f; }
                }
                break;
            }
            default:
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy, Looks.Display, Math.Clamp(h * 0.06f, 28f, 70f), SKColors.White, new SKColor(255, 255, 255, 110), false, w * 0.9f);
                break;
        }
    }

    private static void DrawChrome(SKCanvas canvas, string text, float cx, float cy, float size)
    {
        float w = Glyphs.Measure(text, Looks.Display, size);
        float x = cx - w / 2f;
        Glyphs.Draw(canvas, text, x, cy + 3, Looks.Display, size, new SKColor(0, 0, 0, 80));
        Glyphs.Draw(canvas, text, x, cy, Looks.Display, size, new SKColor(200, 205, 215));
        Glyphs.Draw(canvas, text, x, cy - 1, Looks.Display, size, SKColors.White.WithAlpha(180));
    }

    private static int CurrentWord(IReadOnlyList<WordSpan> spans, double pos)
    {
        for (int i = 0; i < spans.Count; i++)
            if (pos >= spans[i].Start && pos <= spans[i].End) return i;
        for (int i = spans.Count - 1; i >= 0; i--)
            if (pos >= spans[i].Start) return i;
        return 0;
    }
}
