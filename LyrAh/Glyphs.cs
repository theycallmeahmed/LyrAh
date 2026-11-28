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

    public readonly struct Run
    {
        public readonly string Text;
        public readonly SKTypeface Face;
        public readonly bool Shape;
        public Run(string text, SKTypeface face, bool shape) { Text = text; Face = face; Shape = shape; }
    }

    public static List<Run> Runs(string text, SKTypeface preferred)
    {
        var list = new List<Run>();
        if (string.IsNullOrEmpty(text)) return list;
        preferred ??= SKTypeface.Default;
        EnsureLoaded();
        var buf = new System.Text.StringBuilder();
        SKTypeface? cur = null;
        bool shape = false;
        foreach (var rune in text.EnumerateRunes())
        {
            int cp = rune.Value;
            var face = For(preferred, cp);
            bool sh = NeedsShaping(cp);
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
            buf.Append(rune.ToString());
        }
        if (buf.Length > 0 && cur != null) list.Add(new Run(buf.ToString(), cur, shape));
        return list;
    }

    public static float Measure(string text, SKTypeface face, float size)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        float w = 0;
        foreach (var run in Runs(text, face))
            w += MeasureRun(run, size);
        return w;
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
        using var paint = new SKPaint { Typeface = runs[0].Face, TextSize = size, IsAntialias = true };
        var bounds = new SKRect();
        paint.MeasureText(runs[0].Text, ref bounds);
        return (bounds.Width, bounds.Left);
    }

    public static float MeasureRun(Run run, float size)
    {
        using var paint = new SKPaint { Typeface = run.Face, TextSize = size, IsAntialias = true };
        if (run.Shape)
        {
            try
            {
                using var shaper = new SKShaper(run.Face);
                return shaper.Shape(run.Text, paint).Width;
            }
            catch { }
        }
        return paint.MeasureText(run.Text);
    }

    public static void Draw(SKCanvas canvas, string text, float x, float baseline, SKTypeface face, float size, SKColor color, float trackingEm = 0)
    {
        if (string.IsNullOrEmpty(text)) return;
        float x0 = x;
        int totalChars = text.Length;
        int drawn = 0;
        foreach (var run in Runs(text, face))
        {
            using var paint = new SKPaint { Typeface = run.Face, TextSize = size, IsAntialias = true, Color = color, SubpixelText = true };
            using var font = new SKFont(run.Face, size) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            if (run.Shape)
            {
                try
                {
                    using var shaper = new SKShaper(run.Face);
                    canvas.DrawShapedText(shaper, run.Text, x0, baseline, paint);
                    x0 += shaper.Shape(run.Text, paint).Width;
                    drawn += run.Text.Length;
                    continue;
                }
                catch { }
            }
            canvas.DrawText(run.Text, x0, baseline, font, paint);
            x0 += paint.MeasureText(run.Text);
            if (trackingEm != 0 && drawn + run.Text.Length < totalChars)
                x0 += trackingEm * size * Math.Max(0, run.Text.Length);
            drawn += run.Text.Length;
        }
    }

    public static (float Ascent, float Descent) Metrics(SKTypeface face, float size)
    {
        using var p = new SKPaint { Typeface = face ?? SKTypeface.Default, TextSize = size };
        return (p.FontMetrics.Ascent, p.FontMetrics.Descent);
    }
}
