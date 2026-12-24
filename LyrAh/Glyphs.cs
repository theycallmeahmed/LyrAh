using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Avalonia.Platform;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace LyrAh;

/// <summary>
/// Per-character font fallback. Prefers the requested face; otherwise a bundled OFL Noto
/// family (emoji, Arabic/Urdu, symbols, Latin); otherwise SKFontManager.MatchCharacter
/// (system CJK, etc.). Arabic runs are shaped with HarfBuzz so letters join.
/// </summary>
internal static class Glyphs
{
    private static readonly List<SKTypeface> Bundled = new();
    private static SKTypeface? _emoji;
    private static SKTypeface? _arabic;
    private static SKTypeface? _naskh;
    private static SKTypeface? _symbols;
    private static SKTypeface? _sans;
    private static SKTypeface? _nastaliq;
    private static bool _loaded;
    private static readonly Dictionary<(IntPtr, int), SKTypeface> Cache = new();
    private static readonly SKFontManager Managers = SKFontManager.Default;

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        TryLoad("NotoColorEmoji.ttf", t => _emoji = t);
        TryLoad("NotoSansArabic-Variable.ttf", t => _arabic = t);
        TryLoad("NotoNaskhArabic-Variable.ttf", t => _naskh = t);
        TryLoad("NotoSansSymbols-Variable.ttf", t => _symbols = t);
        TryLoad("NotoSans-Variable.ttf", t => _sans = t);
        TryLoad("NotoNastaliqUrdu.ttf", t => _nastaliq = t);
        foreach (var t in new[] { _emoji, _arabic, _naskh, _symbols, _sans })
            if (t != null) Bundled.Add(t);
    }

    private static void TryLoad(string file, Action<SKTypeface> set)
    {
        try
        {
            foreach (Stream? s in OpenFont(file))
            {
                if (s == null) continue;
                using (s)
                {
                    var tf = SKTypeface.FromStream(s);
                    if (tf != null) { set(tf); return; }
                }
            }
        }
        catch { }
    }

    private static IEnumerable<Stream?> OpenFont(string file)
    {
        var list = new List<Stream?>();
        string disk = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", file);
        if (File.Exists(disk)) list.Add(File.OpenRead(disk));
        string disk2 = Path.Combine(AppContext.BaseDirectory, "Fonts", file);
        if (File.Exists(disk2)) list.Add(File.OpenRead(disk2));
        try
        {
            var uri = new Uri($"avares://LyrAh/Assets/Fonts/{file}");
            if (AssetLoader.Exists(uri)) list.Add(AssetLoader.Open(uri));
        }
        catch { }
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            var s = asm.GetManifestResourceStream($"LyrAh.Assets.Fonts.{file}");
            if (s != null) list.Add(s);
        }
        catch { }
        return list;
    }

    public static SKTypeface For(SKTypeface preferred, int codepoint)
    {
        EnsureLoaded();
        preferred ??= SKTypeface.Default;
        if (HasGlyph(preferred, codepoint)) return preferred;
        var key = (preferred.Handle, codepoint);
        lock (Cache)
            if (Cache.TryGetValue(key, out var hit)) return hit;
        SKTypeface? found = null;
        if (IsEmoji(codepoint) && _emoji != null && HasGlyph(_emoji, codepoint)) found = _emoji;
        if (found == null && IsArabic(codepoint))
        {
            if (_naskh != null && HasGlyph(_naskh, codepoint)) found = _naskh;
            else if (_arabic != null && HasGlyph(_arabic, codepoint)) found = _arabic;
        }
        if (found == null)
        {
            foreach (var t in Bundled)
            {
                // Noto Color Emoji maps missing characters to a "NO EMOJI" .notdef.
                if (t == null || t == _emoji) continue;
                if (HasGlyph(t, codepoint)) { found = t; break; }
            }
        }
        if (found == null)
        {
            try
            {
                var m = Managers.MatchCharacter(codepoint);
                if (m != null && !(m == _emoji && !IsEmoji(codepoint)) && HasGlyph(m, codepoint))
                    found = m;
            }
            catch { }
        }
        found ??= preferred;
        lock (Cache) Cache[key] = found;
        return found;
    }

    public static SKTypeface Arabic
    {
        get { EnsureLoaded(); return _naskh ?? _arabic ?? SKTypeface.FromFamilyName("Noto Nastaliq Urdu") ?? SKTypeface.Default; }
    }

    /// <summary>The hanging Urdu script. Bundled, so it no longer depends on an optional Windows font.</summary>
    public static SKTypeface Nastaliq
    {
        get { EnsureLoaded(); return _nastaliq ?? Arabic; }
    }

    public static bool HasGlyph(SKTypeface face, int codepoint)
    {
        if (face == null) return false;
        using var font = new SKFont(face, 24);
        return font.GetGlyph(codepoint) != 0;
    }

    public static bool IsArabic(int cp) =>
        (cp >= 0x0600 && cp <= 0x06FF) || (cp >= 0x0750 && cp <= 0x077F) ||
        (cp >= 0x08A0 && cp <= 0x08FF) || (cp >= 0xFB50 && cp <= 0xFDFF) ||
        (cp >= 0xFE70 && cp <= 0xFEFF);

    public static bool IsEmoji(int cp) =>
        cp == 0x200D || cp == 0xFE0F || cp == 0x20E3 ||
        (cp >= 0x1F000 && cp <= 0x1FAFF) || (cp >= 0x2600 && cp <= 0x27BF) ||
        (cp >= 0x2300 && cp <= 0x23FF) || (cp >= 0x1F300 && cp <= 0x1F9FF);

    public static bool NeedsShaping(int cp) => IsArabic(cp) || (cp >= 0x0590 && cp <= 0x05FF);

    /// <summary>True when the first strongly directional character reads right to left (Urdu, Arabic, Hebrew).</summary>
    public static bool IsRtl(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (NeedsShaping(rune.Value)) return true;
            if (System.Text.Rune.IsLetter(rune)) return false;
        }
        return false;
    }

    public readonly struct Run
    {
        public readonly string Text;
        public readonly SKTypeface Face;
        public readonly bool Shape;
        public Run(string text, SKTypeface face, bool shape) { Text = text; Face = face; Shape = shape; }
    }

    // Everything below is cached: splitting a string into runs, measuring it and turning it into
    // glyphs used to happen from scratch several times per word per frame (with a new HarfBuzz
    // shaper for every Arabic word), which was most of the render loop's garbage.
    private const float Unit = 100f;
    /// <summary>One frame at a time: the stage, the gallery preview and thumbnails share style state.</summary>
    public static readonly object DrawGate = new();

    private static readonly object TextGate = new();
    private static readonly Dictionary<(string, IntPtr), List<Run>> RunCache = new();
    private static readonly Dictionary<(string, IntPtr), float> WidthCache = new();
    private static readonly Dictionary<(string, IntPtr, int, int), (SKTextBlob Blob, long Used)> BlobCache = new();
    private static readonly Dictionary<IntPtr, SKShaper> Shapers = new();
    private static readonly Dictionary<IntPtr, (float Asc, float Desc)> MetricCache = new();
    private static long _tick;

    /// <summary>Visual-order runs. Spaces between two right-to-left words stay in their run, and a
    /// right-to-left line lays its runs out from the right, so Urdu reads in the right order.</summary>
    public static List<Run> Runs(string text, SKTypeface preferred)
    {
        preferred ??= SKTypeface.Default;
        if (string.IsNullOrEmpty(text)) return new List<Run>();
        lock (TextGate)
        {
            var key = (text, preferred.Handle);
            if (RunCache.TryGetValue(key, out var hit)) return hit;
            if (RunCache.Count > 2000) RunCache.Clear();
            return RunCache[key] = BuildRuns(text, preferred);
        }
    }

    private static List<Run> BuildRuns(string text, SKTypeface preferred)
    {
        var list = new List<Run>();
        EnsureLoaded();
        var runes = new List<int>();
        foreach (var rune in text.EnumerateRunes()) runes.Add(rune.Value);
        var shaped = new bool[runes.Count];
        for (int i = 0; i < runes.Count; i++) shaped[i] = NeedsShaping(runes[i]);
        // neutrals enclosed by right-to-left text join it
        for (int i = 0; i < runes.Count; i++)
        {
            if (shaped[i] || i == 0 || !shaped[i - 1]) continue;
            int j = i;
            while (j < runes.Count && !NeedsShaping(runes[j]) && !System.Text.Rune.IsLetterOrDigit(new System.Text.Rune(runes[j])) && !IsEmoji(runes[j])) j++;
            if (j < runes.Count && NeedsShaping(runes[j]))
                for (int k = i; k < j; k++) shaped[k] = true;
        }
        var buf = new System.Text.StringBuilder();
        SKTypeface? cur = null;
        bool shape = false;
        for (int i = 0; i < runes.Count; i++)
        {
            int cp = runes[i];
            bool sh = shaped[i];
            SKTypeface face = sh && !NeedsShaping(cp) && cur != null && shape && HasGlyph(cur, cp) ? cur : For(preferred, cp);
            // keep emoji ZWJ sequences on the emoji face
            if (IsEmoji(cp) && _emoji != null && HasGlyph(_emoji, cp)) face = _emoji;
            if (cur == null) { cur = face; shape = sh; }
            if (face != cur || sh != shape)
            {
                if (buf.Length > 0) list.Add(new Run(buf.ToString(), cur, shape));
                buf.Clear();
                cur = face;
                shape = sh;
            }
            buf.Append(char.ConvertFromUtf32(cp));
        }
        if (buf.Length > 0 && cur != null) list.Add(new Run(buf.ToString(), cur, shape));
        if (list.Count > 1 && IsRtl(text)) list.Reverse();
        return list;
    }

    private static SKFont FontFor(SKTypeface face, float size) => new SKFont(face, size)
    {
        Subpixel = true,
        LinearMetrics = true,
        Hinting = SKFontHinting.None,
        // Greyscale: ClearType fringes are visible on a TV and wrong over moving artwork.
        Edging = SKFontEdging.Antialias
    };

    private static SKShaper ShaperFor(SKTypeface face)
    {
        if (!Shapers.TryGetValue(face.Handle, out var s)) Shapers[face.Handle] = s = new SKShaper(face);
        return s;
    }

    public static float Measure(string text, SKTypeface face, float size)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        face ??= SKTypeface.Default;
        lock (TextGate)
        {
            var key = (text, face.Handle);
            if (!WidthCache.TryGetValue(key, out float unit))
            {
                if (WidthCache.Count > 4000) WidthCache.Clear();
                unit = 0;
                foreach (var run in Runs(text, face)) unit += MeasureRun(run, Unit);
                WidthCache[key] = unit;
            }
            return unit * size / Unit;
        }
    }

    /// <summary>Tight ink bounds of a string: the width actually painted and
    /// the left bearing of the first glyph, so callers can hug text exactly
    /// instead of advance-width sizing (which leaves bearing-sized dead space
    /// inside bubbles). Multi-run (mixed-script) or shaped strings fall back
    /// to advance metrics.</summary>
    public static (float Width, float Left) MeasureInk(string text, SKTypeface face, float size)
    {
        if (string.IsNullOrEmpty(text)) return (0f, 0f);
        var runs = Runs(text, face);
        if (runs.Count != 1 || runs[0].Shape)
            return (Measure(text, face, size), 0f);
        using var font = FontFor(runs[0].Face, size);
        font.MeasureText(runs[0].Face.GetGlyphs(runs[0].Text), out SKRect bounds);
        return (bounds.Width, bounds.Left);
    }

    public static float MeasureRun(Run run, float size)
    {
        if (run.Shape)
        {
            try
            {
                using var paint = new SKPaint { Typeface = run.Face, TextSize = size, SubpixelText = true };
                return ShaperFor(run.Face).Shape(run.Text, paint).Width;
            }
            catch { }
        }
        using var font = FontFor(run.Face, size);
        return font.MeasureText(run.Face.GetGlyphs(run.Text));
    }

    [ThreadStatic] private static SKPaint? _fill;

    public static void Draw(SKCanvas canvas, string text, float x, float baseline, SKTypeface face, float size, SKColor color, float trackingEm = 0)
    {
        _fill ??= new SKPaint { IsAntialias = true };
        _fill.Color = color;
        Draw(canvas, text, x, baseline, face, size, _fill, trackingEm);
    }

    /// <summary>Draws with a caller-supplied paint, so text can carry a gradient or a blur.</summary>
    public static void Draw(SKCanvas canvas, string text, float x, float baseline, SKTypeface face, float size, SKPaint paint, float trackingEm = 0)
    {
        if (string.IsNullOrEmpty(text) || size < 0.5f || paint.Color.Alpha == 0) return;
        // Quarter-pixel size steps keep springing text smooth while letting the glyphs be reused.
        float q = Math.Max(1f, (float)Math.Round(size * 4f) / 4f);
        float k = size / q;
        SKTextBlob? blob = Blob(text, face ?? SKTypeface.Default, q, trackingEm);
        if (blob == null) return;
        canvas.Save();
        canvas.Translate(x, baseline);
        if (Math.Abs(k - 1f) > 0.0005f) canvas.Scale(k);
        canvas.DrawText(blob, 0, 0, paint);
        canvas.Restore();
    }

    private static SKTextBlob? Blob(string text, SKTypeface face, float size, float tracking)
    {
        lock (TextGate)
        {
            var key = (text, face.Handle, (int)Math.Round(size * 4f), (int)Math.Round(tracking * 10000f));
            _tick++;
            if (BlobCache.TryGetValue(key, out var hit))
            {
                BlobCache[key] = (hit.Blob, _tick);
                return hit.Blob;
            }
            if (BlobCache.Count > 1500)
            {
                // drop everything not drawn recently; blobs still referenced by the GPU stay alive natively
                long old = _tick - 600;
                var dead = new List<(string, IntPtr, int, int)>();
                foreach (var kv in BlobCache) if (kv.Value.Used < old) dead.Add(kv.Key);
                foreach (var d in dead) { BlobCache[d].Blob.Dispose(); BlobCache.Remove(d); }
            }
            using var builder = new SKTextBlobBuilder();
            float pen = 0;
            float gap = tracking * size;
            foreach (var run in Runs(text, face))
            {
                using var font = FontFor(run.Face, size);
                if (run.Shape)
                {
                    try
                    {
                        using var paint = new SKPaint { Typeface = run.Face, TextSize = size, SubpixelText = true };
                        var res = ShaperFor(run.Face).Shape(run.Text, paint);
                        var ids = new ushort[res.Codepoints.Length];
                        var pts = new SKPoint[ids.Length];
                        for (int i = 0; i < ids.Length; i++)
                        {
                            ids[i] = (ushort)res.Codepoints[i];
                            pts[i] = new SKPoint(res.Points[i].X + pen, res.Points[i].Y);
                        }
                        if (ids.Length > 0)
                        {
                            var pb = builder.AllocatePositionedRun(font, ids.Length);
                            pb.SetGlyphs(ids);
                            pb.SetPositions(pts);
                        }
                        pen += res.Width;
                        continue;
                    }
                    catch { }
                }
                ushort[] glyphs = run.Face.GetGlyphs(run.Text);
                if (glyphs.Length == 0) continue;
                var adv = new float[glyphs.Length];
                font.GetGlyphWidths(glyphs, adv, Span<SKRect>.Empty);
                var xs = new float[glyphs.Length];
                for (int i = 0; i < glyphs.Length; i++) { xs[i] = pen; pen += adv[i] + gap; }
                var hb = builder.AllocateHorizontalRun(font, glyphs.Length, 0f);
                hb.SetGlyphs(glyphs);
                hb.SetPositions(xs);
            }
            SKTextBlob? blob = builder.Build();
            if (blob != null) BlobCache[key] = (blob, _tick);
            return blob;
        }
    }

    public static (float Ascent, float Descent) Metrics(SKTypeface face, float size)
    {
        face ??= SKTypeface.Default;
        lock (TextGate)
        {
            if (!MetricCache.TryGetValue(face.Handle, out var m))
            {
                using var font = FontFor(face, Unit);
                var fm = font.Metrics;
                MetricCache[face.Handle] = m = (fm.Ascent / Unit, fm.Descent / Unit);
            }
            return (m.Asc * size, m.Desc * size);
        }
    }
}
