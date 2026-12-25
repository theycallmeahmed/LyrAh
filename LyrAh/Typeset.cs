using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SkiaSharp;

namespace LyrAh;

/// <summary>One word (or CJK character) placed inside a lyric block. Coordinates are block-relative.</summary>
internal readonly struct Word
{
    public readonly string Text;
    public readonly double Start, End;
    public readonly float X, Base, W;
    public readonly int Row, Span;
    public readonly bool Rtl;

    public Word(string text, double start, double end, float x, float b, float w, int row, int span, bool rtl)
    {
        Text = text; Start = start; End = end; X = x; Base = b; W = w; Row = row; Span = span; Rtl = rtl;
    }

    public double Prog(double pos) => pos <= Start ? 0 : pos >= End ? 1 : (pos - Start) / Math.Max(End - Start, 0.01);
}

/// <summary>A lyric line after wrapping, balancing and fitting.</summary>
internal sealed class Block
{
    public Word[] Words = Array.Empty<Word>();
    public SKTypeface Face = SKTypeface.Default;
    public float Size, Width, Height, RowH, Tracking, Ascent, Descent;
    public int Rows;
    public bool Rtl;
}

/// <summary>
/// The one place lyrics are set. Lines wrap into balanced rows and only then shrink, so long lines
/// never run off the screen; Urdu, Arabic and Hebrew run right to left and fill right to left.
/// </summary>
internal static class Type
{
    private static readonly Dictionary<(object, IntPtr, int, int, int, int), Block> Cache = new(new KeyComparer());

    private sealed class KeyComparer : IEqualityComparer<(object, IntPtr, int, int, int, int)>
    {
        public bool Equals((object, IntPtr, int, int, int, int) a, (object, IntPtr, int, int, int, int) b) =>
            ReferenceEquals(a.Item1, b.Item1) && a.Item2 == b.Item2 && a.Item3 == b.Item3 && a.Item4 == b.Item4 && a.Item5 == b.Item5 && a.Item6 == b.Item6;

        public int GetHashCode((object, IntPtr, int, int, int, int) k) =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(k.Item1), k.Item2, k.Item3, k.Item4, k.Item5, k.Item6);
    }

    /// <param name="align">0 left, 0.5 centre, 1 right. Right-to-left text mirrors left alignment.</param>
    public static Block Set(IReadOnlyList<WordSpan> spans, SKTypeface face, float size, float maxW, int maxRows = 3, float align = 0.5f, float leading = 1.16f, float? tracking = null, bool scale = true)
    {
        if (scale) size *= Stage.TextScale;
        var key = ((object)spans, face.Handle, (int)(size * 8), (int)(maxW * 2), maxRows * 1000 + (int)(align * 100), (int)(leading * 100) * 1000 + (int)((tracking ?? 9) * 1000));
        if (Cache.TryGetValue(key, out var hit)) return hit;
        if (Cache.Count > 600) Cache.Clear();
        return Cache[key] = Build(spans, face, size, maxW, maxRows, align, leading, tracking);
    }

    private readonly record struct Token(string Text, double Start, double End, bool Space, int Span);

    private static bool Cjk(int cp) => cp is >= 0x3040 and <= 0x30FF or >= 0x3400 and <= 0x9FFF or >= 0xAC00 and <= 0xD7AF or >= 0xF900 and <= 0xFAFF;

    private static List<Token> Tokens(IReadOnlyList<WordSpan> spans)
    {
        var list = new List<Token>();
        for (int i = 0; i < spans.Count; i++)
        {
            string text = spans[i].Text.Trim();
            if (text.Length == 0) continue;
            int cjk = 0;
            var runes = new List<string>();
            foreach (var r in text.EnumerateRunes()) { runes.Add(r.ToString()); if (Cjk(r.Value)) cjk++; }
            if (cjk < 3 || runes.Count < 5) { list.Add(new Token(text, spans[i].Start, spans[i].End, list.Count > 0, i)); continue; }
            // languages without spaces: break anywhere, share the word's time out evenly
            double per = (spans[i].End - spans[i].Start) / runes.Count;
            for (int k = 0; k < runes.Count; k++)
            {
                if (k > 0 && "、。，．！？）」』】…ー,.!?)".Contains(runes[k]))
                {
                    var last = list[^1];
                    list[^1] = last with { Text = last.Text + runes[k], End = spans[i].Start + (k + 1) * per };
                    continue;
                }
                list.Add(new Token(runes[k], spans[i].Start + k * per, spans[i].Start + (k + 1) * per, k == 0 && list.Count > 0, i));
            }
        }
        return list;
    }

    private static Block Build(IReadOnlyList<WordSpan> spans, SKTypeface face, float size, float maxW, int maxRows, float align, float leading, float? tracking)
    {
        var tokens = Tokens(spans);
        var block = new Block { Face = face };
        if (tokens.Count == 0) { block.Size = size; return block; }
        var w = new float[tokens.Count];
        float space = 0, widest = 0;
        void MeasureAll()
        {
            float tr = tracking ?? Glass.TrackingFor(size);
            space = Glyphs.Measure(" ", face, size) * (tracking is > 0 ? 1.25f : 1f) + tr * size;
            widest = 0;
            for (int i = 0; i < w.Length; i++)
            {
                w[i] = Glass.Width(tokens[i].Text, face, size, tr);
                widest = Math.Max(widest, w[i]);
            }
        }
        List<(int From, int To, float W)> Wrap(float width)
        {
            var rows = new List<(int, int, float)>();
            int from = 0;
            float cur = 0;
            for (int i = 0; i < w.Length; i++)
            {
                float add = (i > from && tokens[i].Space ? space : 0) + w[i];
                if (i > from && cur + add > width)
                {
                    rows.Add((from, i, cur));
                    from = i;
                    cur = w[i];
                }
                else cur += add;
            }
            rows.Add((from, w.Length, cur));
            return rows;
        }
        MeasureAll();
        var best = Wrap(maxW);
        float floor = size * 0.3f;
        while ((best.Count > maxRows || widest > maxW) && size > floor)
        {
            size *= widest > maxW ? Math.Min(0.96f, maxW / widest * 0.995f) : 0.95f;
            MeasureAll();
            best = Wrap(maxW);
        }
        if (best.Count > 1)
        {
            // balance: the narrowest measure that still gives the same number of rows
            float lo = widest, hi = maxW;
            for (int i = 0; i < 12; i++)
            {
                float mid = (lo + hi) / 2;
                var trial = Wrap(mid);
                if (trial.Count <= best.Count) { hi = mid; best = trial; }
                else lo = mid;
            }
        }
        float blockW = 0;
        foreach (var r in best) blockW = Math.Max(blockW, r.W);
        var (asc, desc) = Glyphs.Metrics(face, size);
        bool tall = false;
        foreach (var t in tokens) foreach (var r in t.Text.EnumerateRunes()) tall |= Glyphs.NeedsShaping(r.Value);
        float rowH = size * (tall ? Math.Max(leading, face == Glyphs.Nastaliq ? 2.1f : 1.5f) : leading);
        string all = "";
        foreach (var t in tokens) all += t.Text;
        bool rtl = Glyphs.IsRtl(all);
        if (rtl && align == 0f) align = 1f;
        var words = new Word[tokens.Count];
        for (int row = 0; row < best.Count; row++)
        {
            var (from, to, rw) = best[row];
            float x = (blockW - rw) * align;
            float bl = rowH * (row + 0.5f) - (asc + desc) / 2f;
            int n = to - from;
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = from + i;
            if (rtl) Array.Reverse(order);
            // words running against the line keep their own reading order
            for (int i = 0; i < n;)
            {
                if (Glyphs.IsRtl(tokens[order[i]].Text) == rtl) { i++; continue; }
                int j = i;
                while (j < n && Glyphs.IsRtl(tokens[order[j]].Text) != rtl) j++;
                Array.Reverse(order, i, j - i);
                i = j;
            }
            for (int i = 0; i < n; i++)
            {
                int k = order[i];
                if (i > 0 && (tokens[k].Space || rtl)) x += space;
                words[k] = new Word(tokens[k].Text, tokens[k].Start, tokens[k].End, x, bl, w[k], row, tokens[k].Span, Glyphs.IsRtl(tokens[k].Text));
                x += w[k];
            }
        }
        block.Words = words;
        block.Size = size;
        block.Tracking = tracking ?? Glass.TrackingFor(size);
        block.Width = blockW;
        block.RowH = rowH;
        block.Rows = best.Count;
        block.Height = rowH * best.Count;
        block.Ascent = asc;
        block.Descent = desc;
        block.Rtl = rtl;
        return block;
    }

    [ThreadStatic] private static SKPaint? _wipe;

    /// <summary>One word with a feathered karaoke fill.</summary>
    public static void Word(SKCanvas c, Block b, in Word w, float x, float y, double p, SKColor sung, SKColor unsung)
    {
        if (p <= 0 || p >= 1)
        {
            Glyphs.Draw(c, w.Text, x, y, b.Face, b.Size, p <= 0 ? unsung : sung, b.Tracking);
            return;
        }
        float feather = Math.Min(b.Size * 0.42f, w.W * 0.6f + 1f);
        float edge = -feather + (w.W + feather * 2) * (float)p;
        // Glyphs.Draw moves its origin to the word, so the gradient is measured from the word's own left edge
        float a = edge - feather, z = edge + feather;
        if (w.Rtl) { a = w.W - edge + feather; z = w.W - edge - feather; }
        _wipe ??= new SKPaint { IsAntialias = true };
        using var sh = SKShader.CreateLinearGradient(new SKPoint(a, 0), new SKPoint(z, 0), new[] { sung, unsung.Alpha == 0 ? sung.WithAlpha(0) : unsung }, SKShaderTileMode.Clamp);
        _wipe.Shader = sh;
        _wipe.Color = SKColors.White;
        Glyphs.Draw(c, w.Text, x, y, b.Face, b.Size, _wipe, b.Tracking);
        _wipe.Shader = null;
    }

    /// <summary>Karaoke block. (x, y) is its top-left corner. Words lift slightly as they are sung.</summary>
    public static void Fill(SKCanvas c, Block b, float x, float y, double pos, SKColor sung, SKColor unsung, float lift = 0.05f)
    {
        sung = Stage.Sung(sung);
        unsung = Stage.Unsung(unsung);
        foreach (ref readonly var w in b.Words.AsSpan())
        {
            double p = w.Prog(pos);
            float up = Motion.Reduced ? 0 : Motion.InOut((pos - w.Start) / 0.45) * lift * b.Size;
            Word(c, b, w, x + w.X, y + w.Base - up, p, sung, unsung);
        }
    }

    /// <summary>The whole block in one colour.</summary>
    public static void Flat(SKCanvas c, Block b, float x, float y, SKColor color)
    {
        if (color.Alpha == 0) return;
        foreach (ref readonly var w in b.Words.AsSpan())
            Glyphs.Draw(c, w.Text, x + w.X, y + w.Base, b.Face, b.Size, color, b.Tracking);
    }

    public sealed class RollStyle
    {
        public SKTypeface Face = Looks.Display;
        public float Size = 64, MaxW = 1500, Align = 0.5f, Context = 0.5f, Gap = 40, Lift = 0.05f, Leading = 1.16f;
        public int Rows = 3, Before = 1, After = 1;
        public SKColor Sung = SKColors.White, Unsung = Stage.White(0.38f), Past = Stage.White(0.34f), Next = Stage.White(0.42f);
        /// <summary>Keep the current line's block inside this height.</summary>
        public float MaxH = 0;
        /// <summary>Blur added for each line of distance from the current one. 0 keeps every line sharp.</summary>
        public float Depth = 0;
        /// <summary>Rows fade out as they reach these edges. Unused when Bottom is 0.</summary>
        public float Top = 0, Bottom = 0;
        /// <summary>Drawn in each visible row before its text: (index, centre y, focus 0-1, visibility 0-1, block, zoom).</summary>
        public Action<int, float, float, float, Block, float>? Row;
    }

    /// <summary>
    /// The lyric roll: previous, current and coming lines as one column that glides up on every line
    /// change. A line grows into place and fades out of it; nothing pops or cuts.
    /// (x, y) is the anchor of the current line: x by alignment, y its centre.
    /// </summary>
    public static void Roll(SKCanvas c, Player player, float x, float y, RollStyle r, float opacity = 1f)
    {
        var lines = player.Lines;
        if (lines == null || lines.Count == 0) return;
        float scroll = Math.Clamp(Stage.S.Scroll, 0, lines.Count - 1);
        // before the first line starts, show it as "coming" rather than half-sung
        double pos = player.Position;
        int i0 = (int)Math.Floor(scroll), from = Math.Max(0, i0 - r.Before - 1), to = Math.Min(lines.Count - 1, i0 + r.After + 2);
        int n = to - from + 1;
        Span<float> centre = stackalloc float[n];
        Span<float> zoom = stackalloc float[n];
        float cursor = 0, prevHalf = 0;
        for (int i = 0; i < n; i++)
        {
            var b = SetLine(player, from + i, r);
            float focus = Math.Clamp(1f - Math.Abs(from + i - scroll), 0f, 1f);
            zoom[i] = r.Context + (1f - r.Context) * focus;
            float half = (b.Words.Length == 0 ? r.Size : b.Height) * zoom[i] / 2f;
            cursor += i == 0 ? 0 : prevHalf + r.Gap + half;
            centre[i] = cursor;
            prevHalf = half;
        }
        float f = scroll - i0;
        int k0 = i0 - from, k1 = Math.Min(k0 + 1, n - 1);
        float anchor = centre[k0] + (centre[k1] - centre[k0]) * f;
        for (int i = 0; i < n; i++)
        {
            int li = from + i;
            float d = li - scroll;
            float vis = d < 0 ? 1f - Math.Clamp(-d - r.Before, 0f, 1f) : 1f - Math.Clamp(d - r.After, 0f, 1f);
            if (vis <= 0.01f) continue;
            var b = SetLine(player, li, r);
            float focus = Math.Clamp(1f - Math.Abs(d), 0f, 1f);
            float cy = y + centre[i] - anchor;
            if (r.Bottom > 0)
            {
                float half = b.Height * zoom[i] / 2f;
                vis *= Math.Clamp(Math.Min(cy - half - r.Top, r.Bottom - cy - half) / 50f + 0.6f, 0f, 1f);
                if (vis <= 0.01f) continue;
            }
            SKColor rest = d < 0 ? r.Past : r.Next;
            SKColor sung = Glass.Mix(li < player.CurrentLineIndex || d < 0 ? rest : r.Sung, r.Sung, focus).Fade(vis * opacity);
            SKColor unsung = Glass.Mix(rest, r.Unsung, focus).Fade(vis * opacity);
            r.Row?.Invoke(li, cy, focus, vis * opacity, b, zoom[i]);
            if (b.Words.Length == 0)
            {
                float bx = r.Align == 0f ? x + b.Size * 0.5f : r.Align == 1f ? x - b.Size * 0.5f : x;
                Break(c, bx, cy, r.Size * 0.115f, player, li, r.Sung.Fade(vis * opacity * focus));
                continue;
            }
            c.Save();
            float align = b.Rtl && r.Align == 0f ? 1f : r.Align;
            float ax = r.Align == 0f && b.Rtl ? x + r.MaxW : x;
            c.Translate(ax, cy);
            c.Scale(zoom[i]);
            if (focus > 0.01f) Fill(c, b, -b.Width * align, -b.Height / 2f, pos, sung, unsung, r.Lift);
            else if (r.Depth > 0)
            {
                // between two cached blurs, so focus pulls smoothly without re-blurring every frame
                float far = Math.Abs(d);
                int near = (int)far;
                float mix = far - near;
                for (int k = 0; k < 2; k++)
                {
                    float a = k == 0 ? 1f - mix : mix;
                    if (a < 0.02f) continue;
                    SKColor ink = Stage.Secondary(rest).Fade(vis * opacity * a);
                    foreach (var word in b.Words) Soft.BlurText(c, word.Text, -b.Width * align + word.X, -b.Height / 2f + word.Base, b, r.Depth * (near + k), ink);
                }
            }
            else Flat(c, b, -b.Width * align, -b.Height / 2f, Stage.Secondary(rest).Fade(vis * opacity));
            c.Restore();
        }
    }

    public static Block SetLine(Player player, int index, RollStyle r)
    {
        var spans = player.SpansFor(index);
        var b = Set(spans, r.Face, r.Size, r.MaxW, r.Rows, r.Align, r.Leading);
        for (int guard = 0; r.MaxH > 0 && b.Height > r.MaxH && guard < 12; guard++)
            b = Set(spans, r.Face, b.Size * Math.Max(0.86f, r.MaxH / b.Height), r.MaxW, r.Rows, r.Align, r.Leading, scale: false);
        return b;
    }

    /// <summary>An instrumental gap: three dots that fill as the next line approaches.</summary>
    public static void Break(SKCanvas c, float cx, float cy, float r, Player player, int index, SKColor color)
    {
        if (color.Alpha < 4) return;
        var lines = player.Lines!;
        double from = lines[index].Start, to = index + 1 < lines.Count ? lines[index + 1].Start : from + 4;
        double p = Math.Clamp((player.Position - from) / Math.Max(to - from, 0.1), 0, 1) * 3;
        float breathe = Motion.Reduced ? 1f : 1f + 0.06f * (float)Math.Sin(Stage.Now * 2.4);
        using var paint = new SKPaint { IsAntialias = true };
        for (int i = 0; i < 3; i++)
        {
            float on = Motion.InOut(p - i);
            paint.Color = color.Fade(0.28f + 0.72f * on);
            c.DrawCircle(cx + (i - 1) * r * 3.3f, cy, r * breathe * (0.9f + 0.1f * on), paint);
        }
    }

    /// <summary>A plain string as a single static span list, cached so it can be laid out like lyrics.</summary>
    public static IReadOnlyList<WordSpan> Plain(string text)
    {
        lock (Plains)
        {
            if (Plains.TryGetValue(text, out var hit)) return hit;
            if (Plains.Count > 300) Plains.Clear();
            var list = new List<WordSpan>();
            foreach (string w in text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) list.Add(new WordSpan(-1, -1, w));
            return Plains[text] = list;
        }
    }

    private static readonly Dictionary<string, List<WordSpan>> Plains = new();

    /// <summary>Centred single-row label, truncated to fit.</summary>
    public static void Label(SKCanvas c, string text, float x, float cy, SKTypeface face, float size, SKColor color, float align = 0.5f, float maxW = 0, float tracking = 0)
    {
        if (maxW > 0) text = Glass.Fit(text, face, size, maxW);
        float w = Glass.Width(text, face, size, tracking);
        var (a, d) = Glyphs.Metrics(face, size);
        Glass.Draw(c, text, x - w * align, cy - (a + d) / 2f, face, size, color, tracking);
    }

    /// <summary>Ink width of <see cref="Label"/>.</summary>
    public static float LabelWidth(string text, SKTypeface face, float size, float maxW = 0, float tracking = 0) =>
        Glass.Width(maxW > 0 ? Glass.Fit(text, face, size, maxW) : text, face, size, tracking);
}
