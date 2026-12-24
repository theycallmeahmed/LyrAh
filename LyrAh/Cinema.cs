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
    public enum Air { None, Rain, Snow, Petals, Sparks, Stars, Lightning }

    public readonly record struct Scene(string Id, string Title, string File, Air Air, string Tagline);

    public static readonly Scene[] All =
    {
        new("vinyl", "Record Player", "vinyl.jpg", Air.None, "The song on a turning record."),
        new("sleeve", "Album Cover", "vinyl.jpg", Air.None, "Artwork like a record sleeve, lyrics beside it."),
        new("blackhole", "Black Hole", "blackhole.jpg", Air.None, "The cover falls into a dark well."),
        new("koi", "Fish Pond", "koi.jpg", Air.None, "Words float over still water."),
        new("sakura", "Cherry Blossom", "sakura.jpg", Air.Petals, "Petals drift past the line."),
        new("rain", "Rain on Glass", "rain.jpg", Air.Rain, "Lyrics behind a wet window."),
        new("fireflies", "Fireflies", "fireflies.jpg", Air.Sparks, "A field of slow sparks."),
        new("silk", "Soft Waves", "silk.jpg", Air.None, "Soft folds of colour."),
        new("inkbloom", "Ink in Water", "inkbloom.jpg", Air.None, "Ink opening in water."),
        new("neonalley", "Neon Alley", "neonalley.jpg", Air.None, "Wet pavement, neon signs."),
        new("manhattan", "Night Avenue", "manhattan.jpg", Air.None, "A city corridor at night."),
        new("city", "Night City", "city.jpg", Air.None, "Towers in the haze."),
        new("meadow", "Meadow", "meadow.jpg", Air.None, "Open grass and a wide sky."),
        new("orbit", "Orbit", "orbit.jpg", Air.None, "A slow turn around a lit world."),
        new("snow", "Snow Night", "snow.jpg", Air.Snow, "A quiet fall of snow."),
        new("storm", "Storm", "storm.jpg", Air.Lightning, "Weather rolling in."),
        new("tide", "Tide", "tide.jpg", Air.None, "The line comes in with the water."),
        new("moonsea", "Moonlit Sea", "moonsea.jpg", Air.None, "A path of light on the water."),
        new("sea", "Sailboat", "sea.jpg", Air.None, "A graphic sea under the words."),
        new("eclipse", "Eclipse", "eclipse.jpg", Air.None, "A dark disc over a bright rim."),
        new("desert", "Desert Night", "desert.jpg", Air.Stars, "Dunes and a long horizon."),
        new("glasshand", "Crystal Ball", "glasshand.jpg", Air.None, "A still life in glass."),
        new("kaleidoscope", "Kaleidoscope", "kaleidoscope.jpg", Air.None, "The frame folds on itself."),
        new("borealis", "Northern Lights", "aurora.jpg", Air.None, "A northern sky behind the line."),
        new("dream", "Daydream", "dream.jpg", Air.None, "Soft focus, slow colour."),
        new("fall", "Astronaut", "fall.jpg", Air.None, "The words drop through the frame."),
        new("lane", "Light Speed", "lane.jpg", Air.None, "Streaks of travel."),
        new("shoal", "School of Fish", "shoal.jpg", Air.None, "A school moving as one."),
        new("veil", "Skulls", "veil.jpg", Air.None, "A thin cloth of light."),
        new("orb", "Glowing Ball", "orb.jpg", Air.None, "A single lit sphere."),
        new("wall", "Glowing Wall", "wall.jpg", Air.None, "A wall of colour behind the type."),
    };

    public static IEnumerable<Scene> Catalog => All;

    public static readonly HashSet<string> Ids = new(System.Linq.Enumerable.Select(All, s => s.Id));

    /// <summary>The scene alone, for the "no lyrics" card.</summary>
    public static void Backdrop(string id, SKCanvas canvas, Player player, float w, float h, double time)
    {
        foreach (var s in All) if (s.Id == id) PaintBackground(canvas, player, s, w, h, time);
        canvas.DrawColor(new SKColor(0, 0, 0, 120), SKBlendMode.SrcOver);
    }

    public static bool TryDraw(string style, SKCanvas canvas, Player player, float w, float h, double pulse, double time)
    {
        if (!Ids.Contains(style)) return false;
        Scene scene = default;
        foreach (var s in Catalog)
            if (s.Id == style) { scene = s; break; }
        if (LyrAh.Styles.Pass != 2) PaintBackground(canvas, player, scene, w, h, time);
        if (LyrAh.Styles.Pass == 1) return true;
        switch (style)
        {
            case "vinyl": VinylLyrics(canvas, player, w, h); break;
            case "sleeve": SleeveLyrics(canvas, player, w, h, time); break;
            default: SceneLyrics(canvas, player, w, h, style); break;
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

    /// <summary>Aspect-fills a scene with a slow camera push. Photographs never rotate: that exposed their corners.</summary>
    private static SKMatrix Camera(SKImage img, float w, float h, double time, float seed)
    {
        float z = Math.Max(w / img.Width, h / img.Height) * (1.05f + 0.035f * (float)Math.Sin(time * 0.055 + seed));
        float x = w / 2f + (float)Math.Sin(time * 0.041 + seed * 2) * w * 0.012f, y = h / 2f + (float)Math.Cos(time * 0.033 + seed) * h * 0.012f;
        return SKMatrix.CreateScale(z, z).PostConcat(SKMatrix.CreateTranslation(x - img.Width * z / 2f, y - img.Height * z / 2f));
    }

    private static void PaintBackground(SKCanvas c, Player player, Scene scene, float w, float h, double time)
    {
        switch (scene.Id)
        {
            case "sleeve": Glass.Wallpaper(c, player, w, h, time, 0.5f); return;
            case "silk": Waves(c, player, w, h, time); return;
            case "tide": Ridges(c, player, w, h, time); return;
            case "wall": Wall(c, player, w, h, time); return;
            case "borealis": Curtains(c, player, w, h, time); return;
        }
        c.DrawColor(new SKColor(6, 6, 10));
        var img = Texture(scene.File);
        if (img != null)
        {
            var m = Camera(img, w, h, time, scene.Id.Length);
            c.Save();
            c.Concat(ref m);
            using (var p = new SKPaint { FilterQuality = img.Width < 1000 ? SKFilterQuality.High : SKFilterQuality.Medium }) c.DrawImage(img, 0, 0, p);
            if (scene.Id == "vinyl") Label(c, player, img, time);
            c.Restore();
        }
        if (scene.Id == "koi") Koi(c, w, h, time);
        Particles(c, scene.Air, w, h, time);
        if (scene.Id == "vinyl")
        {
            using var p = new SKPaint { IsDither = true };
            p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w * 0.72f, 0), new[] { Stage.Black(0.82f), Stage.Black(0.62f), Stage.Black(0) }, new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
            c.DrawRect(new SKRect(0, 0, w, h), p);
        }
        else LyrAh.Styles.Scrim(c, w, h, 0.62f, scene.Id == "meadow" ? 0.74f : 0.88f);
    }

    /// <summary>The playing cover, turning on the label of the photographed record.</summary>
    private static void Label(SKCanvas c, Player player, SKImage img, double time)
    {
        if (player.Cover == null) return;
        float cx = img.Width * LabelX, cy = img.Height * LabelY, r = img.Width * LabelR;
        c.Save();
        c.Translate(cx, cy);
        c.Scale(1f, 0.985f);
        c.RotateDegrees(Turn("deck", player, 200f));
        using (var clip = new SKPath()) { clip.AddCircle(0, 0, r); c.ClipPath(clip, SKClipOperation.Intersect, true); }
        using (var p = new SKPaint { FilterQuality = SKFilterQuality.Medium }) Covers.Fill(c, player.Cover, SKRect.Create(-r, -r, r * 2, r * 2), p);
        using (var p = new SKPaint { IsAntialias = true, Color = Stage.Black(0.20f) }) c.DrawCircle(0, 0, r, p);
        using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(20, 16, 14) }) c.DrawCircle(0, 0, r * 0.075f, p);
        c.Restore();
    }

    private const float LabelX = 0.7085f, LabelY = 0.5f, LabelR = 0.0465f;

    /// <summary>33⅓ rpm, easing to a stop when the music pauses.</summary>
    private static float Turn(string key, Player player, float degreesPerSecond)
    {
        float speed = Stage.S.Spring(key + "v", player.Snapshot?.Playing == true && !Motion.Reduced ? 1 : 0, 14, 7.5f);
        float a = (Stage.S.Spring(key, 0, 0, 0) + speed * degreesPerSecond * Motion.Dt) % 360f;
        Stage.S.Set(key, a);
        return a;
    }

    private static void Koi(SKCanvas c, float w, float h, double time)
    {
        var sheet = Texture("koi-fish.png");
        if (sheet == null) return;
        const int n = 5;
        float cell = sheet.Height / (float)n;
        using var p = new SKPaint { FilterQuality = SKFilterQuality.Medium };
        using var sh = new SKPaint { FilterQuality = SKFilterQuality.Low, ColorFilter = SKColorFilter.CreateBlendMode(new SKColor(0, 8, 10, 110), SKBlendMode.SrcIn) };
        for (int i = 0; i < n; i++)
        {
            // each fish keeps to its own slow loop in the open water, nose along its path
            double v = time * (0.075 + i * 0.011) + i * 1.9;
            SKPoint At(double q) => new(
                w * (0.40f + 0.20f * (float)Math.Cos(q) + 0.05f * (float)Math.Sin(q * 2 + i)),
                h * (0.36f + 0.17f * (float)Math.Sin(q + i * 0.6) + 0.04f * (float)Math.Cos(q * 3)));
            SKPoint a = At(v), b = At(v + 0.02);
            float deg = (float)(Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI) + (Motion.Reduced ? 0 : 3.5f * (float)Math.Sin(time * 2.2 + i));
            float len = 330f - i * 22f, hh = len * cell / sheet.Width;
            var src = SKRect.Create(0, i * cell, sheet.Width, cell);
            var dst = SKRect.Create(-len / 2, -hh / 2, len, hh);
            c.Save(); c.Translate(a.X + 16f, a.Y + 26f); c.RotateDegrees(deg); c.DrawImage(sheet, src, dst, sh); c.Restore();
            p.Color = Stage.White(0.93f);
            c.Save(); c.Translate(a.X, a.Y); c.RotateDegrees(deg); c.DrawImage(sheet, src, dst, p); c.Restore();
        }
    }

    // ---------- drawn scenes: sharp at any resolution, coloured by the cover ----------
    private static void Waves(SKCanvas c, Player player, float w, float h, double time)
    {
        c.DrawColor(Glass.Tone(player.Accent, 40, 6));
        Glass.Light(c, w * 0.7f, h * 0.2f, w * 0.6f, Glass.Tone(player.Accent2, 70, 40).WithAlpha(90));
        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2f };
        using var path = new SKPath();
        SKColor a = Glass.Tone(player.Accent, 80, 72), b = Glass.Tone(player.Accent2, 80, 70);
        const int rows = 46;
        for (int i = 0; i < rows; i++)
        {
            float u = i / (float)(rows - 1);
            path.Rewind();
            for (int k = 0; k <= 56; k++)
            {
                float x = -20f + (w + 40f) * k / 56f, v = x / w;
                double y = h * (0.02 + 0.86 * u) + 74 * Math.Sin(v * 3.1 + u * 2.3 + time * 0.16) + 44 * Math.Sin(v * 6.3 - u * 3.7 - time * 0.11) + 26 * Math.Sin(v * 2 + u * 9 + time * 0.09);
                if (k == 0) path.MoveTo(x, (float)y); else path.LineTo(x, (float)y);
            }
            p.Color = Glass.Mix(a, b, u).WithAlpha((byte)(60 + 130 * Math.Pow(Math.Sin(u * 3.14 + Math.Sin(time * 0.13) * 0.6), 2)));
            c.DrawPath(path, p);
        }
        LyrAh.Styles.Scrim(c, w, h, 0.66f, 0.92f);
    }

    /// <summary>Stacked ridgelines, like a printed sound map. Each ridge hides the ones behind it.</summary>
    private static void Ridges(SKCanvas c, Player player, float w, float h, double time)
    {
        c.DrawColor(new SKColor(8, 8, 11));
        SKColor a = Glass.Tone(player.Accent, 75, 76), b = Glass.Tone(player.Accent2, 75, 72);
        using var fill = new SKPaint { IsAntialias = true, Color = new SKColor(8, 8, 11) };
        using var line = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.6f, StrokeJoin = SKStrokeJoin.Round };
        using var path = new SKPath();
        const int rows = 26, n = 110;
        float x0 = w / 2f - 640f, span = 1280f;
        for (int i = 0; i < rows; i++)
        {
            float u = i / (float)(rows - 1), y0 = h * 0.17f + u * h * 0.47f;
            path.Rewind();
            for (int k = 0; k <= n; k++)
            {
                double v = k / (double)n, env = Math.Exp(-Math.Pow((v - 0.5 - 0.05 * Math.Sin(i * 0.9)) * 4.3, 2));
                double q = 0.5 + 0.5 * Math.Sin(v * 21 + i * 1.7 + time * 0.55), r = 0.5 + 0.5 * Math.Sin(v * 37 - i * 2.9 - time * 0.8), s = 0.5 + 0.5 * Math.Sin(v * 11 + i * 0.6 + time * 0.31);
                float y = y0 - (float)(env * (q * q * 74 + r * r * 34 + s * 26));
                float x = x0 + span * (float)v;
                if (k == 0) path.MoveTo(x, y); else path.LineTo(x, y);
            }
            using (var body = new SKPath(path)) { body.LineTo(x0 + span, y0 + 60f); body.LineTo(x0, y0 + 60f); body.Close(); c.DrawPath(body, fill); }
            line.Color = Glass.Mix(a, b, u).WithAlpha((byte)(120 + 120 * u));
            c.DrawPath(path, line);
        }
    }

    private static void Wall(SKCanvas c, Player player, float w, float h, double time)
    {
        SKColor a = Glass.Tone(player.Accent, 80, 66), b = Glass.Tone(player.Accent2, 80, 58);
        c.DrawColor(new SKColor(7, 7, 10));
        float cx = w / 2f, floor = h * 0.625f, ph = 460f, pw = 900f, br = 0.9f + 0.1f * (float)Math.Sin(time * 0.5);
        var panel = SKRect.Create(cx - pw / 2f, floor - ph - 40f, pw, ph);
        Glass.Light(c, cx, panel.MidY, w * 0.52f, a.WithAlpha((byte)(150 * br)));
        using (var p = new SKPaint { IsDither = true, IsAntialias = true })
        {
            p.Shader = SKShader.CreateLinearGradient(new SKPoint(panel.Left, panel.Top), new SKPoint(panel.Right, panel.Bottom), new[] { Glass.Mix(a, SKColors.White, 0.42f), a, b }, new[] { 0f, 0.5f, 1f }, SKShaderTileMode.Clamp);
            c.DrawRect(panel, p);
        }
        Glass.Light(c, cx + (float)Math.Sin(time * 0.23) * 220f, panel.MidY + (float)Math.Cos(time * 0.19) * 90f, 420f, Stage.White(0.34f));
        using (var dark = new SKPaint { Color = new SKColor(7, 7, 10) }) { c.DrawRect(new SKRect(0, floor, w, h), dark); }
        // reflection on a polished floor
        using (var p = new SKPaint { IsDither = true })
        {
            p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, floor), new SKPoint(0, floor + 250f), new[] { a.WithAlpha((byte)(120 * br)), a.WithAlpha(0) }, SKShaderTileMode.Clamp);
            c.DrawRect(new SKRect(panel.Left, floor + 40f, panel.Right, floor + 290f), p);
        }
        // a lone figure, for scale
        using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(5, 5, 8) })
        {
            float fx = panel.Left + 210f, fy = floor + 26f;
            c.DrawCircle(fx, fy - 158f, 15f, p);
            using var body = new SKPath();
            body.MoveTo(fx - 9f, fy - 142f); body.CubicTo(fx - 30f, fy - 138f, fx - 26f, fy - 100f, fx - 21f, fy - 66f); body.LineTo(fx - 16f, fy); body.LineTo(fx - 3f, fy); body.LineTo(fx, fy - 60f);
            body.LineTo(fx + 4f, fy); body.LineTo(fx + 17f, fy); body.LineTo(fx + 21f, fy - 66f); body.CubicTo(fx + 26f, fy - 100f, fx + 30f, fy - 138f, fx + 9f, fy - 142f); body.Close();
            c.DrawPath(body, p);
        }
        LyrAh.Styles.Scrim(c, w, h, 0.42f, 0.9f);
    }

    private static readonly (float X, float Y, float R, float P)[] Specks = MakeSpecks();

    private static (float, float, float, float)[] MakeSpecks()
    {
        var rnd = new Random(5);
        var s = new (float, float, float, float)[160];
        for (int i = 0; i < s.Length; i++) s[i] = ((float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble());
        return s;
    }

    private static void Curtains(SKCanvas c, Player player, float w, float h, double time)
    {
        using (var sky = new SKPaint { IsDither = true })
        {
            sky.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, h * 0.8f), new[] { new SKColor(5, 8, 22), new SKColor(10, 26, 40) }, SKShaderTileMode.Clamp);
            c.DrawRect(new SKRect(0, 0, w, h), sky);
        }
        Stars(c, w, h * 0.66f, time, 120);
        Soft.Field("borealis", c, w, h, 14f, f =>
        {
            using var p = new SKPaint { BlendMode = SKBlendMode.Plus };
            SKColor[] hue = { new(56, 240, 160), new(70, 220, 210), Glass.Mix(new SKColor(150, 90, 240), player.Accent, 0.4f) };
            for (int k = 0; k < 3; k++)
            {
                const int n = 90;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    double q = u * 5.5 + time * (0.10 + k * 0.03) + k * 2.1;
                    float x = w * (-0.05f + 1.1f * u) + 46f * (float)Math.Sin(q * 1.7);
                    float foot = h * (0.50f - k * 0.07f) + h * 0.075f * (float)Math.Sin(q) + h * 0.03f * (float)Math.Sin(q * 2.7);
                    float tall = h * (0.30f + 0.12f * (float)Math.Sin(q * 1.3 + 1));
                    float glow = (float)Math.Pow(0.5 + 0.5 * Math.Sin(q * 2.2 + k + time * 0.2), 1.4);
                    byte al = (byte)((k == 2 ? 60 : 104) * (0.25f + 0.75f * glow));
                    using var sh = SKShader.CreateLinearGradient(new SKPoint(0, foot - tall), new SKPoint(0, foot + 26f), new[] { hue[k].WithAlpha(0), hue[k].WithAlpha((byte)(al * 0.5f)), hue[k].WithAlpha(al), hue[k].WithAlpha(0) }, new[] { 0f, 0.55f, 0.9f, 1f }, SKShaderTileMode.Clamp);
                    p.Shader = sh;
                    c_Rect(f, x, foot - tall, w * 1.1f / n + 6f, tall + 26f, p);
                }
            }
        });
        using (var hill = new SKPaint { IsAntialias = true, Color = new SKColor(5, 9, 16) })
        using (var path = new SKPath())
        {
            path.MoveTo(0, h);
            for (int k = 0; k <= 80; k++)
            {
                double v = k / 80.0;
                path.LineTo(w * (float)v, h * (0.665f - 0.035f * (float)Math.Sin(v * 5.1 + 0.6) - 0.018f * (float)Math.Sin(v * 13.7) - 0.006f * (float)Math.Sin(v * 47)));
            }
            path.LineTo(w, h); path.Close();
            c.DrawPath(path, hill);
        }

        static void c_Rect(SKCanvas f, float x, float y, float ww, float hh, SKPaint p) => f.DrawRect(SKRect.Create(x, y, ww, hh), p);
    }

    private static void Stars(SKCanvas c, float w, float h, double time, int n)
    {
        using var p = new SKPaint { IsAntialias = true };
        for (int i = 0; i < n; i++)
        {
            var (x, y, r, ph) = Specks[i];
            p.Color = Stage.White(0.18f + 0.42f * r * (0.6f + 0.4f * (float)Math.Sin(time * (0.6 + ph) + ph * 40)));
            c.DrawCircle(x * w, y * h, 0.8f + r * r * 1.5f, p);
        }
    }

    /// <summary>Things in the air. Positions wrap off screen, so nothing pops into view.</summary>
    private static void Particles(SKCanvas c, Air air, float w, float h, double time)
    {
        static float Mod(double v, double m) { v %= m; return (float)(v < 0 ? v + m : v); }
        switch (air)
        {
            case Air.Rain:
                using (var p = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round })
                    for (int i = 0; i < 90; i++)
                    {
                        var (x, y, r, ph) = Specks[i];
                        float len = 26f + r * 46f, fall = Mod(y * (h + 200) + time * (900 + r * 900), h + 200) - 100;
                        p.StrokeWidth = 1f + r * 1.1f; p.Color = new SKColor(210, 226, 255, (byte)(22 + r * 44));
                        float gx = x * (w + 60f) - 30f;
                        c.DrawLine(gx, fall, gx - len * 0.07f, fall + len, p);
                    }
                break;
            case Air.Snow:
                using (var p = new SKPaint { IsAntialias = true })
                    foreach (var (x, y, r, ph) in Specks)
                    {
                        float gx = Mod(x * (w + 80) + time * (6 + r * 16) + 26 * Math.Sin(time * (0.3 + ph * 0.4) + ph * 20), w + 80) - 40;
                        float gy = Mod(y * (h + 60) + time * (22 + r * 58), h + 60) - 30;
                        p.Color = Stage.White(0.22f + 0.55f * r);
                        c.DrawCircle(gx, gy, 1.4f + r * r * 4.2f, p);
                    }
                break;
            case Air.Petals:
                using (var p = new SKPaint { IsAntialias = true })
                using (var petal = new SKPath())
                {
                    petal.MoveTo(0, -1); petal.CubicTo(0.85f, -0.7f, 0.75f, 0.6f, 0, 1); petal.CubicTo(-0.75f, 0.6f, -0.85f, -0.7f, 0, -1); petal.Close();
                    for (int i = 0; i < 42; i++)
                    {
                        var (x, y, r, ph) = Specks[i];
                        float gx = Mod(x * (w + 120) + time * (24 + r * 34) + 50 * Math.Sin(time * 0.5 + ph * 9), w + 120) - 60;
                        float gy = Mod(y * (h + 80) + time * (34 + r * 44), h + 80) - 40;
                        p.Color = Glass.Mix(new SKColor(255, 176, 206), new SKColor(255, 226, 236), ph).WithAlpha((byte)(130 + 110 * r));
                        float s = 6f + r * 8f;
                        c.Save(); c.Translate(gx, gy); c.RotateDegrees((float)(time * (24 + ph * 50) + ph * 360));
                        c.Scale(s * (0.35f + 0.65f * Math.Abs((float)Math.Sin(time * (0.9 + r) + ph * 12))), s);
                        c.DrawPath(petal, p); c.Restore();
                    }
                }
                break;
            case Air.Sparks:
                for (int i = 0; i < 26; i++)
                {
                    var (x, y, r, ph) = Specks[i];
                    float gx = w * (0.04f + 0.92f * x) + 70f * (float)Math.Sin(time * (0.21 + ph * 0.2) + ph * 30), gy = h * (0.3f + 0.5f * y) + 44f * (float)Math.Cos(time * (0.27 + r * 0.2) + ph * 17);
                    float lit = (float)Math.Pow(Math.Max(0, Math.Sin(time * (0.7 + r * 0.6) + ph * 40)), 2);
                    if (lit < 0.02f) continue;
                    Glass.Light(c, gx, gy, 16f + 20f * r, new SKColor(226, 246, 120, (byte)(150 * lit)));
                    using var p = new SKPaint { IsAntialias = true, Color = new SKColor(252, 255, 214, (byte)(240 * lit)) };
                    c.DrawCircle(gx, gy, 2.2f + r * 1.4f, p);
                }
                break;
            case Air.Stars: Stars(c, w, h * 0.42f, time, 50); break;
            case Air.Lightning when !Motion.Reduced:
                // a distant flicker inside the cloud, never a full-screen strobe
                double beat = time % 11.0;
                float flash = (float)(Math.Exp(-beat * 7) + 0.6 * Math.Exp(-Math.Max(0, beat - 0.28) * 6) * (beat > 0.28 ? 1 : 0));
                if (flash > 0.01f) Glass.Light(c, w * (0.3f + 0.4f * ((int)(time / 11) * 0.37f % 1f)), h * 0.3f, w * 0.34f, new SKColor(206, 200, 255, (byte)(Math.Min(1, flash) * 84)));
                break;
        }
    }

    // ---------- lyrics ----------
    private static void SceneLyrics(SKCanvas c, Player player, float w, float h, string id)
    {
        Type.Roll(c, player, w / 2f, h - Stage.Foot - 178f, new Type.RollStyle
        {
            Face = Gfx.Bold, Size = 92f, MaxW = Math.Min(w * 0.82f, 1640f), Rows = 2, Before = 0, After = 1, Context = 0.40f, Gap = 28f, MaxH = 204f,
            Unsung = Stage.White(0.46f), Next = Stage.White(0.60f), Past = Stage.White(0.3f)
        });
    }

    private static void VinylLyrics(SKCanvas c, Player player, float w, float h)
    {
        float x = 130f, mw = w * 0.46f;
        Type.Roll(c, player, x, (h - Stage.Foot) * 0.5f + 10f, new Type.RollStyle
        {
            Face = Gfx.Bold, Size = 92f, MaxW = mw, Align = 0f, Rows = 4, Context = 0.42f, Gap = 46f, MaxH = 420f, Leading = 1.1f, Unsung = Stage.White(0.40f)
        });
        Credit(c, player, x, h - Stage.Foot - 46f, mw);
    }

    private static void SleeveLyrics(SKCanvas c, Player player, float w, float h, double time)
    {
        const float side = 620f;
        float x = 150f, y = (h - Stage.Foot - side) / 2f + 14f, r = side * 0.475f, out_ = 236f;
        var sleeve = SKRect.Create(x, y, side, side);
        float cx = sleeve.Right - r + out_ - 14f, cy = sleeve.MidY;
        Soft.Shadow(c, SKRect.Create(cx - r, cy - r, r * 2, r * 2), r, 150, 12, 18);
        using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(17, 17, 20) }) c.DrawCircle(cx, cy, r, p);
        using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.3f, Color = Stage.White(0.05f) })
            for (float g = r * 0.42f; g < r * 0.97f; g += 7f) c.DrawCircle(cx, cy, g, p);
        using (var p = new SKPaint { IsAntialias = true })
        {
            // the light stays put while the record turns under it
            p.Shader = SKShader.CreateSweepGradient(new SKPoint(cx, cy), new[] { Stage.White(0), Stage.White(0.17f), Stage.White(0), Stage.White(0), Stage.White(0.13f), Stage.White(0), Stage.White(0) }, new[] { 0.02f, 0.1f, 0.18f, 0.52f, 0.6f, 0.68f, 1f });
            c.DrawCircle(cx, cy, r, p);
        }
        c.Save();
        c.Translate(cx, cy);
        c.RotateDegrees(Turn("sleeve", player, 200f));
        float lr = r * 0.36f;
        using (var clip = new SKPath()) { clip.AddCircle(0, 0, lr); c.ClipPath(clip, SKClipOperation.Intersect, true); }
        using (var p = new SKPaint { FilterQuality = SKFilterQuality.Medium, IsAntialias = true, Color = Glass.Tone(player.Accent, 70, 50) })
        {
            if (player.Cover != null) { p.Color = SKColors.White; Covers.Fill(c, player.Cover, SKRect.Create(-lr, -lr, lr * 2, lr * 2), p); }
            else c.DrawCircle(0, 0, lr, p);
            p.Color = new SKColor(12, 12, 15); c.DrawCircle(0, 0, 7f, p);
        }
        c.Restore();
        Soft.Shadow(c, sleeve, 12f, 170, 12, 22);
        Glass.Artwork(c, player.Cover, sleeve, 12f, Glass.Tone(player.Accent, 60, 42));
        float tx = cx + r + 74f, mw = w - tx - 110f;
        Type.Roll(c, player, tx, (h - Stage.Foot) * 0.5f, new Type.RollStyle
        {
            Face = Gfx.Bold, Size = 84f, MaxW = mw, Align = 0f, Rows = 5, Context = 0.44f, Gap = 44f, MaxH = 440f, Leading = 1.1f, Unsung = Stage.White(0.40f)
        });
        Credit(c, player, tx, h - Stage.Foot - 46f, mw);
    }

    private static void Credit(SKCanvas c, Player player, float x, float y, float maxW)
    {
        var snap = player.Snapshot;
        if (snap != null) Type.Label(c, snap.Title + "  ·  " + snap.Artist, x, y, Glass.Text, 27f, Stage.Secondary(Stage.White(0.6f)), 0f, maxW);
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
        return SKTypeface.FromFamilyName(familyFallback, style ?? SKFontStyle.Normal) ?? SKTypeface.Default;
    }

    public static readonly SKTypeface Display = Load("Static/Inter-SemiBold.ttf", "Inter", SKFontStyle.Bold);
    public static readonly SKTypeface Heavy = Load("Static/Inter-Bold.ttf", "Inter", SKFontStyle.Bold);
    public static readonly SKTypeface Body = Load("Static/Inter-Medium.ttf", "Inter", SKFontStyle.Normal);
    public static readonly SKTypeface Serif = Load("Static/LyrAhSerif-SemiBold.ttf", "Georgia", SKFontStyle.Bold);
    public static readonly SKTypeface Mono = Load("JetBrainsMono.ttf", "JetBrains Mono", SKFontStyle.Normal);
    public static readonly SKTypeface Condensed = Load("BarlowCondensed-Bold.ttf", "Barlow Condensed", SKFontStyle.Bold);
}
