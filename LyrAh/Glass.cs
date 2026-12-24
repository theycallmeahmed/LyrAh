using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// LyrAh's glass design system: frosted album-art wallpaper, glass panels with
/// specular edges and soft shadows, display typography and small vector glyphs.
/// Everything is drawn with Skia so it looks identical on every Windows build.
/// </summary>
internal static class Glass
{
    // ---------- typography ----------
    private static SKTypeface Pick(SKFontStyle style, params string[] families)
    {
        foreach (string f in families)
        {
            SKTypeface t = SKTypeface.FromFamilyName(f, style);
            if (t != null && string.Equals(t.FamilyName, f, StringComparison.OrdinalIgnoreCase))
                return t;
        }
        return SKTypeface.FromFamilyName(null, style) ?? SKTypeface.Default;
    }

    private static readonly string[] DisplayFamilies = { "Segoe UI Variable Display", "Segoe UI Variable", "Segoe UI", "Inter", "Noto Sans", "DejaVu Sans" };
    private static readonly string[] TextFamilies = { "Segoe UI Variable Text", "Segoe UI Variable", "Segoe UI", "Inter", "Noto Sans", "DejaVu Sans" };

    public static readonly SKTypeface ClockThin = Pick(new SKFontStyle(SKFontStyleWeight.Light, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright), DisplayFamilies);
    public static readonly SKTypeface ClockBold = Pick(new SKFontStyle(SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright), DisplayFamilies);
    public static readonly SKTypeface Semibold = Pick(new SKFontStyle(SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright), TextFamilies);
    public static readonly SKTypeface Text = Pick(SKFontStyle.Normal, TextFamilies);
    public static readonly SKTypeface Heavy = Pick(SKFontStyle.Bold, DisplayFamilies);

    // ---------- colour helpers ----------
    public static SKColor Mix(SKColor a, SKColor b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new SKColor((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t),
            (byte)(a.Blue + (b.Blue - a.Blue) * t), (byte)(a.Alpha + (b.Alpha - a.Alpha) * t));
    }

    /// <summary>Same hue, pushed to a lightness/saturation that reads well as a UI tint.</summary>
    public static SKColor Tone(SKColor c, float sat, float light)
    {
        c.ToHsl(out float h, out float s, out float l);
        return SKColor.FromHsl(h, Math.Clamp(Math.Max(s, sat * 0.6f), 0, sat), light);
    }

    public static bool IsLight(SKColor c) => (0.299 * c.Red + 0.587 * c.Green + 0.114 * c.Blue) > 165;

    // ---------- blurred cover cache ----------
    private static readonly System.Collections.Generic.Dictionary<(int, int, int), SKImage> _frostCache = new();
    private static readonly object _frostLock = new();
    private static readonly System.Collections.Generic.Dictionary<(int, int, int), SKPath> _sqCache = new();
    private static readonly object _sqLock = new();

    private static SKPath CachedSquircle(SKRect r, float radius)
    {
        int iw = Math.Max(1, (int)Math.Round(r.Width * 2));
        int ih = Math.Max(1, (int)Math.Round(r.Height * 2));
        int ir = (int)Math.Round(radius * 4);
        var key = (iw, ih, ir);
        lock (_sqLock)
        {
            if (_sqCache.TryGetValue(key, out var hit)) return hit;
            if (_sqCache.Count > 96)
            {
                foreach (var path in _sqCache.Values) path.Dispose();
                _sqCache.Clear();
            }
            var local = new SKRect(0, 0, iw / 2f, ih / 2f);
            var made = MakeSquircleRaw(local, radius);
            _sqCache[key] = made;
            return made;
        }
    }

    /// <summary>The current cover, aspect-filled to w×h, heavily blurred and saturated. Cached per cover and size.</summary>
    public static SKImage? FrostedCover(SKBitmap? cover, float w, float h)
    {
        if (cover == null || w < 4 || h < 4) return null;
        int iw = Math.Max(4, (int)(w / 4)), ih = Math.Max(4, (int)(h / 4)); // blur at quarter res, it's blurry anyway
        var key = (System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(cover), iw, ih);
        lock (_frostLock)
        {
            if (_frostCache.TryGetValue(key, out var hit)) return hit;
            if (_frostCache.Count > 8)
            {
                foreach (var img in _frostCache.Values) img.Dispose();
                _frostCache.Clear();
            }
            using var surface = SKSurface.Create(new SKImageInfo(iw, ih, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (surface == null) return null;
            SKCanvas c = surface.Canvas;
            float s = Math.Max(iw / (float)cover.Width, ih / (float)cover.Height) * 1.15f;
            float dw = cover.Width * s, dh = cover.Height * s;
            using (var p = new SKPaint
            {
                FilterQuality = SKFilterQuality.Medium,
                ImageFilter = SKImageFilter.CreateBlur(14, 14, SKShaderTileMode.Clamp),
                ColorFilter = Saturation(1.45f)
            })
            {
                c.DrawImage(Covers.Of(cover), new SKRect((iw - dw) / 2, (ih - dh) / 2, (iw + dw) / 2, (ih + dh) / 2), p);
            }
            var snap = surface.Snapshot();
            _frostCache[key] = snap;
            return snap;
        }
    }

    private static readonly System.Collections.Generic.Dictionary<float, SKColorFilter> _satCache = new();

    public static SKColorFilter Saturation(float s)
    {
        // Cached: Materials.Atmosphere asks for the 0.9 filter on every
        // frame; creating a native color filter per call is pure churn.
        lock (_satCache)
        {
            if (_satCache.TryGetValue(s, out var hit)) return hit;
            float r = 0.2126f * (1 - s), g = 0.7152f * (1 - s), b = 0.0722f * (1 - s);
            var made = SKColorFilter.CreateColorMatrix(new[]
            {
                r + s, g, b, 0, 0,
                r, g + s, b, 0, 0,
                r, g, b + s, 0, 0,
                0, 0, 0, 1, 0,
            });
            _satCache[s] = made;
            return made;
        }
    }

    /// <summary>
    /// Lock-screen style wallpaper: frosted album art, drifting light, gentle vignette. Drawn live from
    /// one cached quarter-size image. It used to be re-rendered on the CPU at half resolution and
    /// re-uploaded six times a second, which is a dropped frame every ~170 ms on a 4K TV.
    /// </summary>
    public static void Wallpaper(SKCanvas canvas, Player player, float w, float h, double t, float dim = 0.38f)
    {
        t = Motion.Ambient(t);
        var full = new SKRect(0, 0, w, h);
        using var p = new SKPaint { IsDither = true };
        p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h),
            new[] { Tone(player.Accent, 60, 20), Tone(player.Accent2, 60, 9) }, SKShaderTileMode.Clamp);
        // skip the underlay once an opaque cover fills the screen: fewer full-screen passes at 4K
        if (player.Cover == null || player.CoverFade < 1.0) canvas.DrawRect(full, p);
        p.Shader = null;
        p.FilterQuality = SKFilterQuality.Low;
        float zoom = 1.04f + 0.02f * (float)Math.Sin(t * 0.12);
        float dx = (float)Math.Sin(t * 0.07) * w * 0.012f, dy = (float)Math.Cos(t * 0.09) * h * 0.012f;
        var dst = new SKRect(w / 2 - w * zoom / 2 + dx, h / 2 - h * zoom / 2 + dy, w / 2 + w * zoom / 2 + dx, h / 2 + h * zoom / 2 + dy);
        SKBitmap? cover = player.Cover, prev = player.PrevCover;
        float fade = (float)player.CoverFade;
        if (fade < 1f && prev != null && prev != cover && FrostedCover(prev, w, h) is SKImage old)
        {
            p.Color = SKColors.White;
            canvas.DrawImage(old, dst, p);
        }
        if (FrostedCover(cover, w, h) is SKImage now)
        {
            p.Color = SKColors.White.WithAlpha((byte)(255 * fade));
            canvas.DrawImage(now, dst, p);
        }
        float m = Math.Max(w, h);
        Light(canvas, w * (0.22f + 0.08f * (float)Math.Sin(t * 0.11)), h * 0.2f, m * 0.45f, player.Accent.WithAlpha(60));
        Light(canvas, w * (0.82f + 0.06f * (float)Math.Cos(t * 0.08)), h * 0.85f, m * 0.4f, player.Accent2.WithAlpha(50));
        Vignette(canvas, w, h, dim, 0.42f);
    }

    /// <summary>Even dimming plus a soft falloff to the corners, in one draw.</summary>
    public static void Vignette(SKCanvas canvas, float w, float h, float dim, float corners)
    {
        using var p = new SKPaint { IsDither = true };
        byte a = (byte)(255 * Math.Clamp(dim, 0, 1)), b = (byte)(255 * Math.Clamp(dim + corners * (1 - dim), 0, 1));
        p.Shader = SKShader.CreateRadialGradient(new SKPoint(w / 2, h * 0.46f), Math.Max(w, h) * 0.72f,
            new[] { new SKColor(0, 0, 0, a), new SKColor(0, 0, 0, a), new SKColor(0, 0, 0, b) }, new[] { 0f, 0.35f, 1f }, SKShaderTileMode.Clamp);
        canvas.DrawRect(new SKRect(0, 0, w, h), p);
    }

    public static void Light(SKCanvas canvas, float cx, float cy, float r, SKColor color)
    {
        using var p = new SKPaint { IsAntialias = true, IsDither = true };
        // eased falloff: a straight two-stop fade shows a visible disc on a TV
        p.Shader = SKShader.CreateRadialGradient(new SKPoint(cx, cy), r,
            new[] { color, color.WithAlpha((byte)(color.Alpha * 0.52f)), color.WithAlpha((byte)(color.Alpha * 0.14f)), color.WithAlpha(0) },
            new[] { 0f, 0.35f, 0.7f, 1f }, SKShaderTileMode.Clamp);
        canvas.DrawCircle(cx, cy, r, p);
    }

    // ---------- glass panel ----------
    /// <summary>
    /// A frosted glass card. If <paramref name="backdrop"/> is the full-screen frosted cover, the slice behind the
    /// card is re-drawn inside it brighter and more saturated, which reads as real backdrop blur.
    /// </summary>
    public static void Panel(SKCanvas canvas, SKRect r, float radius, float w, float h, SKImage? backdrop,
        SKColor? tint = null, float opacity = 1f, bool shadow = true, float strength = 1f)
    {
        byte A(float a) => (byte)Math.Clamp(a * opacity, 0, 255);
        if (shadow)
        {
            // Cached bitmaps, blur capped — never a live MaskFilter on the 1080p/4K frame.
            Soft.Shadow(canvas, r, radius, A(50), 6, 2);
            Soft.Shadow(canvas, r, radius, A(70), 8, 8);
        }
        canvas.Save();
        ClipSquircle(canvas, r, radius);
        if (backdrop != null)
        {
            using var p = new SKPaint { FilterQuality = SKFilterQuality.Low, Color = SKColors.White.WithAlpha(A(255)), ColorFilter = Saturation(1.3f) };
            canvas.DrawImage(backdrop, new SKRect(0, 0, w, h), p);
        }
        SKColor baseTint = tint ?? new SKColor(255, 255, 255);
        using (var fill = new SKPaint { IsAntialias = true })
        {
            fill.Shader = SKShader.CreateLinearGradient(new SKPoint(r.Left, r.Top), new SKPoint(r.Left, r.Bottom),
                new[] { baseTint.WithAlpha(A(46 * strength)), baseTint.WithAlpha(A(22 * strength)) }, SKShaderTileMode.Clamp);
            canvas.DrawRect(r, fill);
        }
        using (var dark = new SKPaint { Color = new SKColor(10, 10, 16, A(backdrop != null ? 40 : 120)) })
            canvas.DrawRect(r, dark);
        // specular sheen across the top
        using (var sheen = new SKPaint { IsAntialias = true })
        {
            sheen.Shader = SKShader.CreateLinearGradient(new SKPoint(r.Left, r.Top), new SKPoint(r.Left, r.Top + Math.Min(r.Height, 60)),
                new[] { new SKColor(255, 255, 255, A(26)), SKColors.Transparent }, SKShaderTileMode.Clamp);
            canvas.DrawRect(r, sheen);
        }
        canvas.Restore();
        // 1px highlight: brighter along the top edge, almost quiet on the sides — Apple material language.
        using (var edge = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1f })
        {
            edge.Shader = SKShader.CreateLinearGradient(new SKPoint(r.Left, r.Top), new SKPoint(r.Left, r.Bottom),
                new[] { new SKColor(255, 255, 255, A(72)), new SKColor(255, 255, 255, A(14)), new SKColor(255, 255, 255, A(28)) },
                new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
            DrawSquircle(canvas, SKRect.Inflate(r, -0.5f, -0.5f), Math.Max(0.5f, radius - 0.5f), edge);
        }
    }

    // ---------- artwork ----------
    public static void Artwork(SKCanvas canvas, SKBitmap? cover, SKRect r, float radius, SKColor fallback)
    {
        Soft.Shadow(canvas, r, radius, 90, 8, 4);
        canvas.Save();
        ClipSquircle(canvas, r, radius);
        if (cover != null)
        {
            float s = Math.Max(r.Width / cover.Width, r.Height / cover.Height);
            float dw = cover.Width * s, dh = cover.Height * s;
            using var p = new SKPaint { FilterQuality = SKFilterQuality.Medium };
            canvas.DrawImage(Covers.Of(cover), new SKRect(r.MidX - dw / 2, r.MidY - dh / 2, r.MidX + dw / 2, r.MidY + dh / 2), p);
        }
        else
        {
            using var p = new SKPaint { Color = fallback };
            canvas.DrawRect(r, p);
            Note(canvas, r.MidX, r.MidY, r.Height * 0.36f, SKColors.White.WithAlpha(200));
        }
        canvas.Restore();
        using var edge = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = new SKColor(255, 255, 255, 36) };
        DrawSquircle(canvas, r, radius, edge);
    }

    /// <summary>LyrAh's app badge: a rounded square in the album gradient with a music note.</summary>
    public static void AppBadge(SKCanvas canvas, SKRect r, SKColor a, SKColor b)
    {
        float rad = r.Width * 0.24f;
        using (var p = new SKPaint { IsAntialias = true })
        {
            p.Shader = SKShader.CreateLinearGradient(new SKPoint(r.Left, r.Top), new SKPoint(r.Right, r.Bottom),
                new[] { Tone(a, 70, 58), Tone(b, 70, 44) }, SKShaderTileMode.Clamp);
            DrawSquircle(canvas, r, rad, p);
        }
        using (var hi = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = new SKColor(255, 255, 255, 50) })
            DrawSquircle(canvas, SKRect.Inflate(r, -0.5f, -0.5f), Math.Max(0.5f, rad - 0.5f), hi);
        Note(canvas, r.MidX, r.MidY, r.Height * 0.5f, SKColors.White);
    }

    // ---------- text ----------
    /// <summary>Optical tracking in ems. Large display type is tightened, body type is left alone — SF-style.</summary>
    public static float TrackingFor(float size) =>
        size >= 80 ? -0.040f : size >= 48 ? -0.028f : size >= 32 ? -0.018f : size >= 22 ? -0.010f : 0f;

    public static float Width(string s, SKTypeface f, float size, float? trackingEm = null)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        float w = Glyphs.Measure(s, f, size);
        float tr = trackingEm ?? TrackingFor(size);
        if (s.Length > 1 && tr != 0) w += tr * size * (s.Length - 1);
        return w;
    }

    public static void Draw(SKCanvas canvas, string s, float x, float baseline, SKTypeface f, float size, SKColor c, float? trackingEm = null)
    {
        Glyphs.Draw(canvas, s, x, baseline, f, size, c, trackingEm ?? TrackingFor(size));
    }

    public static void DrawCentered(SKCanvas canvas, string s, float cx, float cy, SKTypeface f, float size, SKColor c, float? trackingEm = null)
    {
        var (asc, desc) = Gfx.Metrics(f, size);
        Draw(canvas, s, cx - Width(s, f, size, trackingEm) / 2, cy - (asc + desc) / 2, f, size, c, trackingEm);
    }

    /// <summary>Middle-ellipsis free truncation with "…".</summary>
    public static string Fit(string s, SKTypeface f, float size, float maxW)
    {
        if (Width(s, f, size) <= maxW) return s;
        while (s.Length > 1 && Width(s + "…", f, size) > maxW) s = s.Substring(0, s.Length - 1);
        return s.TrimEnd() + "…";
    }

    /// <summary>Karaoke-filled line, left aligned, returns the drawn width.</summary>
    public static float Karaoke(SKCanvas canvas, System.Collections.Generic.IReadOnlyList<WordSpan> spans, double pos,
        float x, float baseline, SKTypeface f, float size, SKColor sung, SKColor unsung, float maxW = 0)
    {
        float space = Width(" ", f, size);
        float total = 0;
        foreach (var s in spans) total += Width(s.Text, f, size) + space;
        if (maxW > 0 && total > maxW) { size *= maxW / total; space = Width(" ", f, size); }
        float cx = x;
        foreach (var s in spans)
        {
            float ww = Width(s.Text, f, size);
            double pr = Gfx.Prog(s, pos);
            Draw(canvas, s.Text, cx, baseline, f, size, unsung);
            if (pr > 0)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(cx - 2, baseline - size * 1.4f, cx + ww * (float)pr, baseline + size * 0.5f));
                Draw(canvas, s.Text, cx, baseline, f, size, sung);
                canvas.Restore();
            }
            cx += ww + space;
        }
        return cx - x;
    }

    // ---------- glyphs ----------
    public static void Note(SKCanvas canvas, float cx, float cy, float size, SKColor c)
    {
        using var p = new SKPaint { IsAntialias = true, Color = c };
        float s = size;
        canvas.DrawOval(new SKRect(cx - s * 0.42f, cy + s * 0.12f, cx - s * 0.02f, cy + s * 0.44f), p);
        canvas.DrawOval(new SKRect(cx + s * 0.14f, cy + s * 0.02f, cx + s * 0.52f, cy + s * 0.34f), p);
        using var st = new SKPaint { IsAntialias = true, Color = c, StrokeWidth = s * 0.09f, Style = SKPaintStyle.Stroke };
        canvas.DrawLine(cx - s * 0.06f, cy + s * 0.28f, cx - s * 0.06f, cy - s * 0.42f, st);
        canvas.DrawLine(cx + s * 0.48f, cy + s * 0.18f, cx + s * 0.48f, cy - s * 0.52f, st);
        using var beam = new SKPath();
        beam.MoveTo(cx - s * 0.1f, cy - s * 0.46f); beam.LineTo(cx + s * 0.52f, cy - s * 0.58f);
        beam.LineTo(cx + s * 0.52f, cy - s * 0.4f); beam.LineTo(cx - s * 0.1f, cy - s * 0.28f); beam.Close();
        canvas.DrawPath(beam, p);
    }

    public static void Play(SKCanvas canvas, float cx, float cy, float s, SKColor c, bool playing)
    {
        using var p = new SKPaint { IsAntialias = true, Color = c };
        if (playing)
        {
            canvas.DrawRoundRect(new SKRect(cx - s * 0.42f, cy - s * 0.5f, cx - s * 0.12f, cy + s * 0.5f), s * 0.08f, s * 0.08f, p);
            canvas.DrawRoundRect(new SKRect(cx + s * 0.12f, cy - s * 0.5f, cx + s * 0.42f, cy + s * 0.5f), s * 0.08f, s * 0.08f, p);
        }
        else
        {
            using var path = new SKPath();
            path.MoveTo(cx - s * 0.36f, cy - s * 0.52f); path.LineTo(cx + s * 0.5f, cy); path.LineTo(cx - s * 0.36f, cy + s * 0.52f); path.Close();
            canvas.DrawPath(path, p);
        }
    }

    public static void Skip(SKCanvas canvas, float cx, float cy, float s, SKColor c, bool forward)
    {
        using var p = new SKPaint { IsAntialias = true, Color = c };
        float d = forward ? 1 : -1;
        for (int i = 0; i < 2; i++)
        {
            float ox = cx + d * (i == 0 ? -s * 0.42f : s * 0.02f);
            using var path = new SKPath();
            path.MoveTo(ox, cy - s * 0.38f); path.LineTo(ox + d * s * 0.42f, cy); path.LineTo(ox, cy + s * 0.38f); path.Close();
            canvas.DrawPath(path, p);
        }
    }

    public static void Capsule(SKCanvas canvas, SKRect r, SKColor track, SKColor fill, float progress)
    {
        float rad = r.Height / 2;
        using var p = new SKPaint { IsAntialias = true, Color = track };
        canvas.DrawRoundRect(r, rad, rad, p);
        if (progress > 0)
        {
            p.Color = fill;
            canvas.DrawRoundRect(new SKRect(r.Left, r.Top, r.Left + Math.Max(r.Height, r.Width * Math.Clamp(progress, 0, 1)), r.Bottom), rad, rad, p);
        }
    }

    public static string Clock(double sec)
    {
        if (sec < 0) sec = 0;
        return $"{(int)sec / 60}:{(int)sec % 60:00}";
    }

    /// <summary>Critically-damped spring step used by the native-design scenes.</summary>
    public static float Spring(ref float x, ref float v, float target, float stiffness = 180f, float damping = 22f)
    {
        if (Motion.Reduced) { x = target; v = 0; return x; }
        // fixed 1/240 s sub-steps: identical motion at any refresh rate, and stable after a hitch
        float left = Motion.Dt;
        while (left > 0f)
        {
            float dt = Math.Min(left, 1f / 240f);
            v += (stiffness * (target - x) - damping * v) * dt;
            x += v * dt;
            left -= dt;
        }
        return x;
    }

    // ---------- 8pt grid + continuous corners ----------
    public static class Space
    {
        public const float S = 8, M = 16, L = 24, XL = 32, XXL = 40, XXXL = 48;
    }

    /// <summary>Snap a radius onto the 8pt grid, with a 12pt half-step for compact controls.</summary>
    public static float RadiusOnGrid(float radius)
    {
        float[] steps = { 8, 12, 16, 20, 24, 28, 32, 40 };
        float best = steps[0];
        float d = Math.Abs(radius - best);
        foreach (float s in steps)
        {
            float n = Math.Abs(radius - s);
            if (n < d) { d = n; best = s; }
        }
        return best;
    }

    /// <summary>
    /// Continuous-curvature corner (squircle). Corners are a quarter superellipse (n = 5),
    /// which reads closer to Apple's continuous corners than a circular rounded-rect.
    /// True capsules (radius ≥ half the short side) stay stadium shapes.
    /// </summary>
    public static SKPath MakeSquircle(SKRect r, float radius) => MakeSquircleRaw(r, radius);

    private static SKPath MakeSquircleRaw(SKRect r, float radius)
    {
        var path = new SKPath();
        float w = r.Width, h = r.Height;
        if (w <= 0.5f || h <= 0.5f)
        {
            path.AddRect(r);
            return path;
        }
        float cap = Math.Min(w, h) * 0.5f;
        float rr = Math.Max(0.5f, Math.Min(radius, cap));
        if (rr >= cap * 0.96f)
        {
            path.AddRoundRect(new SKRoundRect(r, rr, rr));
            return path;
        }
        const float n = 5f;
        const int segs = 8;
        void Corner(float cx, float cy, double a0, double a1, float rx, float ry)
        {
            for (int i = 0; i <= segs; i++)
            {
                double t = a0 + (a1 - a0) * i / segs;
                double ca = Math.Cos(t), sa = Math.Sin(t);
                float x = cx + rx * Math.Sign(ca) * (float)Math.Pow(Math.Abs(ca), 2.0 / n);
                float y = cy + ry * Math.Sign(sa) * (float)Math.Pow(Math.Abs(sa), 2.0 / n);
                if (path.PointCount == 0) path.MoveTo(x, y);
                else path.LineTo(x, y);
            }
        }
        Corner(r.Right - rr, r.Top + rr, -Math.PI / 2, 0, rr, rr);
        Corner(r.Right - rr, r.Bottom - rr, 0, Math.PI / 2, rr, rr);
        Corner(r.Left + rr, r.Bottom - rr, Math.PI / 2, Math.PI, rr, rr);
        Corner(r.Left + rr, r.Top + rr, Math.PI, 3 * Math.PI / 2, rr, rr);
        path.Close();
        return path;
    }

    public static void DrawSquircle(SKCanvas canvas, SKRect r, float radius, SKPaint paint)
    {
        var path = CachedSquircle(r, radius);
        canvas.Save();
        canvas.Translate(r.Left, r.Top);
        canvas.DrawPath(path, paint);
        canvas.Restore();
    }

    public static void ClipSquircle(SKCanvas canvas, SKRect r, float radius, bool antialias = true)
    {
        var src = CachedSquircle(r, radius);
        using var shifted = new SKPath(src);
        shifted.Offset(r.Left, r.Top);
        canvas.ClipPath(shifted, SKClipOperation.Intersect, antialias);
    }

    /// <summary>Unit-interval spring (tiny overshoot, settled by t = 1). Use instead of linear fades.</summary>
    public static float SpringT(float t)
    {
        if (t <= 0) return 0;
        if (t >= 1) return 1;
        const float omega = 14f, zeta = 0.84f;
        float wd = omega * (float)Math.Sqrt(Math.Max(0.0001, 1 - zeta * zeta));
        float env = (float)Math.Exp(-zeta * omega * t);
        float v = 1 - env * (float)Math.Cos(wd * t);
        return Math.Clamp(v, 0, 1.08f);
    }
}

