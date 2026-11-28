using System;
using System.Collections.Generic;
using System.Diagnostics;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Offline demo track. Start LyrAh with <c>--demo</c> to preview every style,
/// the onboarding and the glass UI without a music app playing.
/// The lyrics below are original placeholder text written for LyrAh.
/// </summary>
internal static class Demo
{
    public static bool Enabled { get; set; }

    public const string TrackId = "lyrah-demo-track";
    public const string Title = "Midnight in Lahore";
    public const string Artist = "LyrAh Demo";
    public const double Duration = 120.0;

    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    public static double StartOffset { get; set; } = 7.5;

    private static readonly (double At, string Text)[] Script =
    {
        (0.0,  "Streetlights hum a quiet song"),
        (4.0,  "The city breathes the whole night long"),
        (8.0,  "Your name is written in the rain"),
        (12.0, "I trace it on the window pane"),
        (16.0, "Turn the radio up, let it glow"),
        (20.0, "Every word is a star we know"),
        (24.0, "Hold the moment, hold it tight"),
        (28.0, "We are dancing with the light"),
        (32.0, "Midnight colours on the wall"),
        (36.0, "Heartbeat drumming through it all"),
        (40.0, "Take the long road, drive me home"),
        (44.0, "Never felt so far from alone"),
        (48.0, "سلام دنیا  ·  hello  ·  🎵"),
        (52.0, "你好世界  ·  こんにちは  ·  ★"),
        (56.0, "✨ قلب  ·  streets of لاہور"),
    };

    public static TrackSnapshot Snapshot()
    {
        double p = (Clock.Elapsed.TotalSeconds + StartOffset) % 60.0;
        return new TrackSnapshot(TrackId, Title, Artist, Duration, p, true, null);
    }

    public static List<LyricLine> Lines()
    {
        var list = new List<LyricLine>();
        for (int i = 0; i < Script.Length; i++)
        {
            double start = Script[i].At;
            double end = i + 1 < Script.Length ? Script[i + 1].At - 0.4 : start + 3.6;
            string[] words = Script[i].Text.Split(' ');
            double per = (end - start) / words.Length;
            var spans = new List<WordSpan>();
            for (int k = 0; k < words.Length; k++)
                spans.Add(new WordSpan(start + k * per, start + (k + 1) * per, words[k]));
            list.Add(new LyricLine { Start = start, Text = Script[i].Text, Words = spans });
        }
        return list;
    }

    /// <summary>Procedurally painted "album cover" so the palette code has something to read.</summary>
    public static SKBitmap Cover()
    {
        const int n = 640;
        var bmp = new SKBitmap(n, n);
        using var c = new SKCanvas(bmp);
        using (var p = new SKPaint())
        {
            p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(n, n),
                new[] { new SKColor(255, 92, 120), new SKColor(120, 60, 220), new SKColor(20, 24, 70) },
                new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
            c.DrawRect(0, 0, n, n, p);
        }
        using (var p = new SKPaint { IsAntialias = true })
        {
            p.Shader = SKShader.CreateRadialGradient(new SKPoint(n * 0.68f, n * 0.34f), n * 0.22f,
                new[] { new SKColor(255, 214, 140), new SKColor(255, 140, 90, 0) }, SKShaderTileMode.Clamp);
            c.DrawCircle(n * 0.68f, n * 0.34f, n * 0.22f, p);
        }
        using (var p = new SKPaint { IsAntialias = true, Color = new SKColor(10, 10, 30, 230) })
        {
            using var path = new SKPath();
            path.MoveTo(0, n * 0.78f);
            for (int x = 0; x <= n; x += 40)
            {
                float hgt = (float)(n * (0.62 + 0.12 * Math.Abs(Math.Sin(x * 0.037)) + ((x / 40) % 3 == 0 ? -0.08 : 0)));
                path.LineTo(x, hgt);
                path.LineTo(x + 40, hgt);
            }
            path.LineTo(n, n);
            path.LineTo(0, n);
            path.Close();
            c.DrawPath(path, p);
        }
        return bmp;
    }
}
