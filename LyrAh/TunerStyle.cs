using System;
using System.Collections.Generic;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Radio Dial: the song printed along a tuning scale. The needle stays still and the words slide under it,
/// so it always points at the exact place being sung.
/// </summary>
internal static class TunerStyle
{
    private readonly record struct Mark(double Start, double End, float X, float W, string Text, int Line);

    private static List<LyricLine>? _for;
    private static float _size;
    private static bool _mirror;
    private static Mark[] _tape = Array.Empty<Mark>();

    private const float Size = 148f;

    private static Mark[] Tape(Player p)
    {
        var lines = p.Lines!;
        float size = Size * Stage.TextScale;
        if (ReferenceEquals(_for, lines) && _size == size) return _tape;
        var list = new List<Mark>();
        float x = 0;
        int rtl = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            foreach (var s in p.SpansFor(i))
            {
                float ww = Glyphs.Measure(s.Text, Looks.Condensed, size);
                list.Add(new Mark(s.Start, Math.Max(s.End, s.Start + 0.05), x, ww, s.Text, i));
                if (Glyphs.IsRtl(s.Text)) rtl++;
                x += ww + size * 0.30f;
            }
            x += size * 1.5f;
        }
        _for = lines;
        _size = size;
        _mirror = rtl * 2 > list.Count; // Urdu and Arabic songs run right to left along the dial
        return _tape = list.ToArray();
    }

    /// <summary>Where on the tape a moment in the song falls.</summary>
    private static float At(Mark[] tape, double pos, out int index)
    {
        int lo = 0, hi = tape.Length - 1;
        index = -1;
        if (tape.Length == 0) return 0;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (tape[mid].Start <= pos) { index = mid; lo = mid + 1; } else hi = mid - 1;
        }
        if (index < 0) return tape[0].X - (float)Math.Min(900, (tape[0].Start - pos) * 160);
        var k = tape[index];
        if (pos <= k.End) return k.X + k.W * (float)((pos - k.Start) / (k.End - k.Start));
        if (index + 1 >= tape.Length) return k.X + k.W + (float)Math.Min(600, (pos - k.End) * 60);
        var n = tape[index + 1];
        double u = (pos - k.End) / Math.Max(0.01, n.Start - k.End);
        return k.X + k.W + (n.X - k.X - k.W) * (float)Math.Clamp(u, 0, 1);
    }

    public static void Draw(SKCanvas c, Player p, float w, float h)
    {
        var (lines, idx) = Stage.Current(p);
        SKColor glow = Glass.Tone(p.Accent, 80, 60);
        float cy = (h - Stage.Foot) * 0.43f, dh = 430f, cx = w / 2f;
        var dial = new SKRect(-60f, cy - dh / 2f, w + 60f, cy + dh / 2f);
        if (Styles.Pass != 2)
        {
            c.DrawColor(new SKColor(12, 11, 13));
            Glass.Light(c, cx, cy, w * 0.62f, glow.WithAlpha(70));
            using var f = new SKPaint { IsAntialias = true, IsDither = true };
            f.Shader = SKShader.CreateLinearGradient(new SKPoint(0, dial.Top), new SKPoint(0, dial.Bottom), new[] { Glass.Tone(p.Accent, 60, 13), Glass.Tone(p.Accent, 66, 22), Glass.Tone(p.Accent, 60, 14) }, new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
            c.DrawRect(dial, f);
            f.Shader = null;
            f.Color = Stage.White(0.14f);
            c.DrawRect(SKRect.Create(0, dial.Top, w, 1.5f), f);
            f.Color = Stage.Black(0.5f);
            c.DrawRect(SKRect.Create(0, dial.Bottom, w, 2f), f);
            // backlight, strongest behind the needle
            c.Save();
            c.ClipRect(dial);
            Glass.Light(c, cx, cy, w * 0.42f, Glass.Tone(p.Accent, 85, 62).WithAlpha(135));
            c.Restore();
        }
        if (Styles.Pass == 1) return;

        var tape = Tape(p);
        float size = Size * Stage.TextScale;
        double pos = p.Position;
        // averaged over a moment either side: glides between words without falling behind the voice
        float here = 0;
        for (int k = -4; k <= 4; k++) here += At(tape, pos + k * 0.03, out _) / 9f;
        At(tape, pos, out int cur);
        var (asc, desc) = Glyphs.Metrics(Looks.Condensed, size);
        float baseline = cy - 22f - (asc + desc) / 2f;
        c.Save();
        c.ClipRect(new SKRect(0, dial.Top, w, dial.Bottom));

        // printed scale, moving with the words
        using (var tick = new SKPaint { IsAntialias = true })
        {
            const float step = 24f;
            int k0 = (int)Math.Floor((here - cx) / step), k1 = (int)Math.Ceiling((here + cx) / step);
            for (int k = k0; k <= k1; k++)
            {
                float x = cx + (k * step - here) * (_mirror ? -1f : 1f), edge = Edge(x);
                bool major = ((k % 5) + 5) % 5 == 0;
                tick.Color = Stage.White((major ? 0.62f : 0.28f) * edge);
                float th = major ? 34f : 18f;
                c.DrawRect(SKRect.Create(x - 1f, dial.Bottom - 62f - th, 2f, th), tick);
                c.DrawRect(SKRect.Create(x - 1f, dial.Top + 28f, 2f, major ? 20f : 11f), tick);
            }
        }
        int line = -1;
        for (int i = 0; i < tape.Length; i++)
        {
            ref readonly var k = ref tape[i];
            float x = _mirror ? cx - (k.X + k.W - here) : cx + k.X - here;
            bool first = k.Line != line;
            line = k.Line;
            if (k.X - here > cx + 40f) break;
            if (x > w + 40f || x + k.W < -40f) continue;
            float edge = Math.Min(Edge(x + k.W * 0.5f), 1f);
            float near = i == cur ? Math.Clamp(1f - (float)(pos - k.End) * 3f, 0f, 1f) : 0f;
            SKColor ink = i < cur ? Stage.White(0.46f) : i == cur ? Glass.Mix(Stage.White(0.46f), Stage.Sung(SKColors.White), near) : Stage.Unsung(Stage.White(0.40f));
            Glyphs.Draw(c, k.Text, x, baseline, Looks.Condensed, size, ink.Fade(edge));
            // each line is a station, marked with its time
            if (first) Type.Label(c, Glass.Clock(lines[k.Line].Start), _mirror ? x + k.W : x, dial.Bottom - 32f, Glass.Semibold, 24f, Stage.White(0.66f * edge), _mirror ? 1f : 0f);
        }
        c.Restore();

        using (var needle = new SKPaint { IsAntialias = true })
        {
            var red = new SKColor(255, 74, 52);
            for (int i = 4; i >= 1; i--) { needle.Color = red.WithAlpha(22); c.DrawRoundRect(SKRect.Create(cx - 2f - i * 5f, dial.Top, 4f + i * 10f, dh), i * 5f, i * 5f, needle); }
            needle.Color = red;
            c.DrawRoundRect(SKRect.Create(cx - 2.5f, dial.Top - 16f, 5f, dh + 32f), 2.5f, 2.5f, needle);
        }

        // the whole line, for reading at a glance
        Type.Roll(c, p, cx, (dial.Bottom + h - Stage.Foot) / 2f - 24f, new Type.RollStyle
        {
            Face = Glass.Semibold, Size = 54f, MaxW = w * 0.8f, Rows = 2, Before = 0, After = 0, Gap = 70f, Context = 0.94f, MaxH = 140f, Lift = 0f, Unsung = Stage.White(0.44f)
        });
        var snap = p.Snapshot;
        if (snap != null) Type.Label(c, snap.Title + "  ·  " + snap.Artist, cx, h - Stage.Foot - 34f, Glass.Text, 28f, Stage.Secondary(Stage.White(0.56f)), maxW: w * 0.7f);

        float Edge(float x) => Math.Clamp(Math.Min(x + 30f, w - x + 30f) / (w * 0.16f), 0f, 1f);
    }
}
