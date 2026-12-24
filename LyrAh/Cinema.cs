using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Platform;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Record-player and cinema scenes: a still (or spinning vinyl) plus lyric typography.
/// Textures live under Assets/Media/Scenes.
/// </summary>
internal static class Cinema
{
    public enum Motion { Drift, Spin, Rain, Snow, Sparks, Silk, Ripple, Tunnel }

    public readonly record struct Scene(string Id, string Title, string File, Motion Motion, string Tagline);

    public static readonly Scene[] All =
    {
        new("vinyl", "Record Player", "vinyl.jpg", Motion.Spin, "The song on a turning record."),
        new("sleeve", "Album Cover", "vinyl.jpg", Motion.Drift, "Artwork like a record sleeve, lyrics beside it."),
        new("blackhole", "Black Hole", "blackhole.jpg", Motion.Spin, "The cover falls into a dark well."),
        new("koi", "Fish Pond", "koi.jpg", Motion.Ripple, "Words float over still water."),
        new("sakura", "Cherry Blossom", "sakura.jpg", Motion.Snow, "Petals drift past the line."),
        new("rain", "Rain on Glass", "rain.jpg", Motion.Rain, "Lyrics behind a wet window."),
        new("fireflies", "Fireflies", "fireflies.jpg", Motion.Sparks, "A field of slow sparks."),
        new("silk", "Soft Waves", "silk.jpg", Motion.Silk, "Soft folds of colour."),
        new("inkbloom", "Ink in Water", "inkbloom.jpg", Motion.Silk, "Ink opening in water."),
        new("neonalley", "Neon Alley", "neonalley.jpg", Motion.Drift, "Wet pavement, neon signs."),
        new("manhattan", "Night Avenue", "manhattan.jpg", Motion.Drift, "A city corridor at night."),
        new("city", "Night City", "city.jpg", Motion.Drift, "Towers in the haze."),
        new("meadow", "Meadow", "meadow.jpg", Motion.Drift, "Open grass and a wide sky."),
        new("orbit", "Orbit", "orbit.jpg", Motion.Spin, "A slow turn around a lit world."),
        new("snow", "Snow Night", "snow.jpg", Motion.Snow, "A quiet fall of snow."),
        new("storm", "Storm", "storm.jpg", Motion.Rain, "Weather rolling in."),
        new("tide", "Tide", "tide.jpg", Motion.Ripple, "The line comes in with the water."),
        new("moonsea", "Moonlit Sea", "moonsea.jpg", Motion.Ripple, "A path of light on the water."),
        new("sea", "Sailboat", "sea.jpg", Motion.Ripple, "A graphic sea under the words."),
        new("eclipse", "Eclipse", "eclipse.jpg", Motion.Spin, "A dark disc over a bright rim."),
        new("desert", "Desert Night", "desert.jpg", Motion.Drift, "Dunes and a long horizon."),
        new("glasshand", "Crystal Ball", "glasshand.jpg", Motion.Drift, "A still life in glass."),
        new("kaleidoscope", "Kaleidoscope", "kaleidoscope.jpg", Motion.Spin, "The frame folds on itself."),
        new("borealis", "Northern Lights", "aurora.jpg", Motion.Silk, "A northern sky behind the line."),
        new("dream", "Daydream", "dream.jpg", Motion.Silk, "Soft focus, slow colour."),
        new("fall", "Astronaut", "fall.jpg", Motion.Tunnel, "The words drop through the frame."),
        new("lane", "Light Speed", "lane.jpg", Motion.Tunnel, "Streaks of travel."),
        new("shoal", "School of Fish", "shoal.jpg", Motion.Ripple, "A school moving as one."),
        new("veil", "Skulls", "veil.jpg", Motion.Silk, "A thin cloth of light."),
        new("orb", "Glowing Ball", "orb.jpg", Motion.Spin, "A single lit sphere."),
        new("wall", "Glowing Wall", "wall.jpg", Motion.Drift, "A wall of colour behind the type."),
        new("silkroad", "Orbit Dawn", "orbit.jpg", Motion.Drift, "Reserved"), // unused, keep catalog tight
    };

    // drop the unused reserved entry from public list
    public static IEnumerable<Scene> Catalog
    {
        get
        {
            foreach (var s in All)
                if (s.Id != "silkroad") yield return s;
        }
    }

    public static readonly HashSet<string> Ids = new(CatalogIds());

    private static IEnumerable<string> CatalogIds()
    {
        foreach (var s in All)
            if (s.Id != "silkroad") yield return s.Id;
    }

    public static bool TryDraw(string style, SKCanvas canvas, Player player, float w, float h, double pulse, double time)
    {
        if (!Ids.Contains(style)) return false;
        Scene scene = default;
        foreach (var s in Catalog)
            if (s.Id == style) { scene = s; break; }
        if (LyrAh.Styles.Pass != 2)
            PaintBackground(canvas, player, scene, w, h, time, pulse);
        if (LyrAh.Styles.Pass != 1 && player.Lines != null && player.Lines.Count > 0)
        {
            if (style == "vinyl" || style == "sleeve")
                DrawSleeveLyrics(canvas, player, w, h, style == "vinyl");
            else
                DrawSceneLyrics(canvas, player, w, h);
        }
        return true;
    }

    private static readonly Dictionary<string, SKImage> Tex = new();
    private static readonly object Gate = new();

    public static SKImage? Texture(string file)
    {
        lock (Gate)
        {
            if (Tex.TryGetValue(file, out var hit)) return hit;
            foreach (var path in OpenPaths(file))
            {
                try
                {
                    if (path.StartsWith("avares:"))
                    {
                        var uri = new Uri(path);
                        if (!AssetLoader.Exists(uri)) continue;
                        using var s = AssetLoader.Open(uri);
                        using var bmp = SKBitmap.Decode(s);
                        if (bmp == null) continue;
                        var img = SKImage.FromBitmap(bmp);
                        Tex[file] = img;
                        return img;
                    }
                    if (File.Exists(path))
                    {
                        var img = SKImage.FromEncodedData(path);
                        if (img == null) continue;
                        Tex[file] = img;
                        return img;
                    }
                }
                catch { }
            }
            return null;
        }
    }

    private static IEnumerable<string> OpenPaths(string file)
    {
        yield return Path.Combine(AppContext.BaseDirectory, "Assets", "Media", "Scenes", file);
        yield return $"avares://LyrAh/Assets/Media/Scenes/{file}";
    }

    private static void PaintBackground(SKCanvas canvas, Player player, Scene scene, float w, float h, double time, double pulse)
    {
        canvas.DrawRect(new SKRect(0, 0, w, h), new SKPaint { Color = new SKColor(6, 6, 10) });
        var img = Texture(scene.File);
        if (img != null)
        {
            float zoom = scene.Motion == Motion.Spin ? 1.12f : 1.06f + 0.03f * (float)Math.Sin(time * 0.07);
            float dx = scene.Motion == Motion.Spin ? 0 : (float)Math.Sin(time * 0.05) * w * 0.02f;
            float dy = (float)Math.Cos(time * 0.04) * h * 0.015f;
            float angle = scene.Motion == Motion.Spin ? (float)(time * (player.Snapshot?.Playing == true ? 8 : 2)) : 0;
            canvas.Save();
            canvas.Translate(w / 2 + dx, h / 2 + dy);
            if (angle != 0) canvas.RotateDegrees(angle);
            canvas.Scale(zoom);
            float rw = w, rh = h;
            float s = Math.Max(rw / img.Width, rh / img.Height);
            float dw = img.Width * s, dh = img.Height * s;
            using var p = new SKPaint { FilterQuality = SKFilterQuality.Low, Color = SKColors.White.WithAlpha(230) };
            canvas.DrawImage(img, new SKRect(-dw / 2, -dh / 2, dw / 2, dh / 2), p);
            canvas.Restore();
        }
        if (scene.Id == "vinyl")
            DrawTurntable(canvas, player, w, h, time);
        if (scene.Id == "sleeve")
            DrawSleeveArt(canvas, player, w, h);
        if (scene.Id == "koi")
            DrawKoi(canvas, w, h, time);
        Overlay(canvas, scene.Motion, w, h, time, pulse, player);
        using (var dim = new SKPaint { Color = new SKColor(0, 0, 0, scene.Id is "vinyl" or "sleeve" ? (byte)80 : (byte)110) })
            canvas.DrawRect(new SKRect(0, 0, w, h), dim);
    }

    private static void DrawTurntable(SKCanvas canvas, Player player, float w, float h, double time)
    {
        float cx = w * 0.34f, cy = h * 0.52f;
        float r = Math.Min(w, h) * 0.32f;
        float spin = (float)(time * (player.Snapshot?.Playing == true ? 24 : 3));
        // platter
        using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(18, 18, 20) })
            canvas.DrawCircle(cx, cy, r + 10, p);
        canvas.Save();
        canvas.Translate(cx, cy);
        canvas.RotateDegrees(spin);
        if (player.Cover != null)
        {
            float s = Math.Max((r * 2) / player.Cover.Width, (r * 2) / player.Cover.Height);
            float dw = player.Cover.Width * s, dh = player.Cover.Height * s;
            canvas.Save();
            using (var clip = new SKPath()) { clip.AddCircle(0, 0, r); canvas.ClipPath(clip, SKClipOperation.Intersect, true); }
            using var p = new SKPaint { FilterQuality = SKFilterQuality.Low };
            canvas.DrawImage(Covers.Of(player.Cover), new SKRect(-dw / 2, -dh / 2, dw / 2, dh / 2), p);
            canvas.Restore();
        }
        else
        {
            using var p = new SKPaint { IsAntialias = true, Color = player.Accent };
            canvas.DrawCircle(0, 0, r, p);
        }
        // grooves
        using (var groove = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = new SKColor(0, 0, 0, 50) })
        {
            for (float g = r * 0.22f; g < r * 0.96f; g += 5f)
                canvas.DrawCircle(0, 0, g, groove);
        }
        // sheen
        using (var sheen = new SKPaint { IsAntialias = true })
        {
            sheen.Shader = SKShader.CreateLinearGradient(new SKPoint(-r, -r), new SKPoint(r, r),
                new[] { new SKColor(255, 255, 255, 50), SKColors.Transparent, new SKColor(255, 255, 255, 20) },
                new[] { 0f, 0.45f, 1f }, SKShaderTileMode.Clamp);
            canvas.DrawCircle(0, 0, r, sheen);
        }
        using (var hole = new SKPaint { IsAntialias = true, Color = new SKColor(12, 12, 14) })
            canvas.DrawCircle(0, 0, r * 0.08f, hole);
        using (var rim = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2, Color = new SKColor(255, 255, 255, 30) })
            canvas.DrawCircle(0, 0, r, rim);
        canvas.Restore();
        // tonearm
        using (var arm = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeWidth = 5, Color = new SKColor(200, 200, 210), Style = SKPaintStyle.Stroke })
        {
            float ax = cx + r * 0.85f, ay = cy - r * 1.05f;
            canvas.DrawLine(ax, ay, cx + r * 0.55f, cy - r * 0.15f, arm);
            using var head = new SKPaint { IsAntialias = true, Color = new SKColor(230, 230, 235) };
            canvas.DrawCircle(cx + r * 0.55f, cy - r * 0.15f, 7, head);
            canvas.DrawCircle(ax, ay, 8, head);
        }
    }

    private static void DrawSleeveArt(SKCanvas canvas, Player player, float w, float h)
    {
        float side = Math.Min(w, h) * 0.58f;
        var r = SKRect.Create(w * 0.07f, (h - side) / 2f, side, side);
        Glass.Artwork(canvas, player.Cover, r, 8, player.Accent);
    }

    private static void DrawKoi(SKCanvas canvas, float w, float h, double time)
    {
        var water = Texture("koi-water.png");
        if (water != null)
        {
            using var p = new SKPaint { Color = SKColors.White.WithAlpha(80), FilterQuality = SKFilterQuality.Low };
            canvas.DrawImage(water, new SKRect(0, 0, w, h), p);
        }
        var fish = Texture("koi-fish.png");
        if (fish != null)
        {
            float fx = w * (0.35f + 0.2f * (float)Math.Sin(time * 0.25));
            float fy = h * (0.45f + 0.1f * (float)Math.Cos(time * 0.2));
            float fw = w * 0.22f, fh = fw * fish.Height / Math.Max(1, fish.Width);
            canvas.Save();
            canvas.Translate(fx, fy);
            canvas.RotateDegrees((float)Math.Sin(time * 0.25) * 12);
            using var p = new SKPaint { Color = SKColors.White.WithAlpha(200), FilterQuality = SKFilterQuality.Low };
            canvas.DrawImage(fish, new SKRect(-fw / 2, -fh / 2, fw / 2, fh / 2), p);
            canvas.Restore();
        }
    }

    private static void Overlay(SKCanvas canvas, Motion motion, float w, float h, double time, double pulse, Player player)
    {
        switch (motion)
        {
            case Motion.Rain:
                using (var p = new SKPaint { Color = new SKColor(220, 230, 255, 70), StrokeWidth = 1.2f, IsAntialias = true })
                {
                    var rng = new Random(7);
                    for (int i = 0; i < 70; i++)
                    {
                        float x = (float)((rng.NextDouble() * w + time * (180 + rng.NextDouble() * 80)) % (w + 20) - 10);
                        float y0 = (float)((rng.NextDouble() * h + time * (420 + rng.NextDouble() * 200)) % (h + 40) - 20);
                        canvas.DrawLine(x, y0, x + 4, y0 + 22, p);
                    }
                }
                break;
            case Motion.Snow:
                using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(255, 255, 255, 160) })
                {
                    var rng = new Random(11);
                    for (int i = 0; i < 60; i++)
                    {
                        float x = (float)((rng.NextDouble() * w + Math.Sin(time + i) * 20 + time * 12) % w);
                        float y = (float)((rng.NextDouble() * h + time * (30 + rng.NextDouble() * 50)) % h);
                        canvas.DrawCircle(x, y, 1.2f + (float)rng.NextDouble() * 2.2f, p);
                    }
                }
                break;
            case Motion.Sparks:
                using (var p = new SKPaint { IsAntialias = true })
                {
                    var rng = new Random(3);
                    for (int i = 0; i < 40; i++)
                    {
                        float x = (float)(rng.NextDouble() * w);
                        float y = (float)(rng.NextDouble() * h);
                        float tw = 0.4f + 0.6f * (float)(0.5 + 0.5 * Math.Sin(time * 3 + i));
                        p.Color = player.Accent.WithAlpha((byte)(40 + 160 * tw));
                        canvas.DrawCircle(x, y, 1.5f + 2f * tw, p);
                    }
                }
                break;
            case Motion.Silk:
                Soft.Blob(canvas, new SKRect(w * 0.1f, h * 0.1f, w * 0.7f, h * 0.7f), player.Accent.WithAlpha(40), 80);
                Soft.Blob(canvas, new SKRect(w * 0.4f, h * 0.3f, w * 1.0f, h * 1.0f), player.Accent2.WithAlpha(30), 90);
                break;
            case Motion.Ripple:
                using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, Color = new SKColor(255, 255, 255, 28) })
                {
                    float cx = w * 0.5f, cy = h * 0.55f;
                    for (int i = 0; i < 5; i++)
                    {
                        float rad = (float)((time * 40 + i * 50) % (Math.Min(w, h) * 0.6));
                        canvas.DrawCircle(cx, cy, rad, p);
                    }
                }
                break;
            case Motion.Tunnel:
                using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2, Color = new SKColor(255, 255, 255, 24) })
                {
                    float cx = w / 2, cy = h / 2;
                    for (int i = 0; i < 8; i++)
                    {
                        float t = (float)((time * 0.15 + i / 8.0) % 1.0);
                        float s = 0.08f + t * 1.2f;
                        canvas.DrawRect(new SKRect(cx - w * s / 2, cy - h * s / 2, cx + w * s / 2, cy + h * s / 2), p);
                    }
                }
                break;
        }
    }

    private static void DrawSceneLyrics(SKCanvas canvas, Player player, float w, float h)
    {
        var lines = player.Lines;
        int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
        float size = Math.Clamp(h * 0.055f, 28f, 64f);
        Gfx.KaraokeLine(canvas, player.SpansFor(idx), player.Position, w / 2f, h * 0.78f, Looks.Display, size, SKColors.White, new SKColor(255, 255, 255, 120), icons: false, w * 0.86f);
        if (idx + 1 < lines.Count)
            Gfx.CentreLine(canvas, lines[idx + 1].Text, w / 2f, h * 0.78f + size * 1.35f, Looks.Body, size * 0.42f, new SKColor(255, 255, 255, 90));
    }

    private static void DrawSleeveLyrics(SKCanvas canvas, Player player, float w, float h, bool vinyl)
    {
        var lines = player.Lines;
        int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
        float x = vinyl ? w * 0.68f : w * 0.72f;
        float size = Math.Clamp(h * 0.048f, 24f, 52f);
        float y = h * 0.42f;
        if (idx > 0)
            Glass.DrawCentered(canvas, Glass.Fit(lines[idx - 1].Text, Looks.Body, size * 0.4f, w * 0.4f), x, y - size * 1.2f, Looks.Body, size * 0.4f, new SKColor(255, 255, 255, 90));
        Gfx.KaraokeLine(canvas, player.SpansFor(idx), player.Position, x, y, Looks.Display, size, SKColors.White, new SKColor(255, 255, 255, 130), icons: false, w * 0.46f);
        if (idx + 1 < lines.Count)
            Glass.DrawCentered(canvas, Glass.Fit(lines[idx + 1].Text, Looks.Body, size * 0.4f, w * 0.4f), x, y + size * 1.25f, Looks.Body, size * 0.4f, new SKColor(255, 255, 255, 80));
        var snap = player.Snapshot;
        if (snap != null)
            Glass.DrawCentered(canvas, Glass.Fit(snap.Title + "  ·  " + snap.Artist, Looks.Body, 16, w * 0.4f), x, h * 0.82f, Looks.Body, 16, new SKColor(255, 255, 255, 140));
    }
}

/// <summary>Display faces bundled under Assets/Fonts (Inter, Source Serif, JetBrains Mono, Barlow).</summary>
internal static class Looks
{
    private static SKTypeface Load(string file, string familyFallback, SKFontStyle? style = null)
    {
        try
        {
            string disk = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", file.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(disk))
            {
                var t = SKTypeface.FromFile(disk);
                if (t != null) return t;
            }
        }
        catch { }
        try
        {
            var uri = new Uri($"avares://LyrAh/Assets/Fonts/{file}");
            if (AssetLoader.Exists(uri))
            {
                using var s = AssetLoader.Open(uri);
                var t = SKTypeface.FromStream(s);
                if (t != null) return t;
            }
        }
        catch { }
        return SKTypeface.FromFamilyName(familyFallback, style ?? SKFontStyle.Normal) ?? Glass.Heavy;
    }

    public static readonly SKTypeface Display = Load("Static/Inter-SemiBold.ttf", "Inter", SKFontStyle.Bold);
    public static readonly SKTypeface Body = Load("Static/Inter-Medium.ttf", "Inter", SKFontStyle.Normal);
    public static readonly SKTypeface Serif = Load("Static/LyrAhSerif-SemiBold.ttf", "Georgia", SKFontStyle.Bold);
    public static readonly SKTypeface Mono = Load("JetBrainsMono.ttf", "JetBrains Mono", SKFontStyle.Normal);
    public static readonly SKTypeface Condensed = Load("BarlowCondensed-Bold.ttf", "Barlow Condensed", SKFontStyle.Bold);
}
