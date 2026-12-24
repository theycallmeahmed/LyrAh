using System;
using System.Collections.Generic;
using SkiaSharp;

namespace LyrAh;

/// <summary>Typography and motion lyric looks: big type, glass, chrome, terminal, spiral, and the rest.</summary>
internal static class LyricLooks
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

    private static void PaintBg(SKCanvas canvas, Player player, float w, float h, double time, string style)
    {
        var a = Glass.Tone(player.Accent, 50, 10);
        var b = Glass.Tone(player.Accent2, 40, 6);
        using var p = new SKPaint();
        p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h), new[] { a, b }, SKShaderTileMode.Clamp);
        canvas.DrawRect(new SKRect(0, 0, w, h), p);
        if (style == "typoglass")
        {
            var frost = Glass.FrostedCover(player.Cover, w, h);
            if (frost != null)
            {
                using var t = new SKPaint { Color = SKColors.White.WithAlpha(160), FilterQuality = SKFilterQuality.Low };
                canvas.DrawImage(frost, new SKRect(0, 0, w, h), t);
            }
            using var d = new SKPaint { Color = new SKColor(0, 0, 0, 120) };
            canvas.DrawRect(new SKRect(0, 0, w, h), d);
        }
        else if (style is "terminal")
        {
            canvas.DrawRect(new SKRect(0, 0, w, h), new SKPaint { Color = new SKColor(8, 12, 10) });
        }
        else if (style is "metro")
        {
            canvas.DrawRect(new SKRect(0, 0, w, h), new SKPaint { Color = new SKColor(16, 16, 18) });
        }
        else
        {
            Soft.Blob(canvas, new SKRect(w * 0.1f, h * 0.15f, w * 0.7f, h * 0.7f), player.Accent.WithAlpha(50), 90);
            Materials.Atmosphere(canvas, w, h, 14);
            using var d = new SKPaint { Color = new SKColor(0, 0, 0, 80) };
            canvas.DrawRect(new SKRect(0, 0, w, h), d);
        }
    }

    private static void PaintFg(SKCanvas canvas, Player player, float w, float h, double pulse, double time, string style)
    {
        var lines = player.Lines;
        int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
        var spans = player.SpansFor(idx);
        string text = lines[idx].Text;
        float cx = w / 2f, cy = h * 0.5f;

        switch (style)
        {
            case "bigwords":
            {
                // current word huge, neighbours small
                int cur = CurrentWord(spans, player.Position);
                float x = w * 0.08f;
                float baseSize = Math.Clamp(h * 0.12f, 48f, 140f);
                for (int i = 0; i < spans.Count; i++)
                {
                    float s = i == cur ? baseSize : baseSize * 0.34f;
                    var face = Looks.Display;
                    float ww = Glyphs.Measure(spans[i].Text, face, s);
                    if (x + ww > w * 0.94f) { /* stay on one line by shrinking */ }
                    SKColor col = i == cur ? SKColors.White : new SKColor(255, 255, 255, 90);
                    Glyphs.Draw(canvas, spans[i].Text, x, cy + s * 0.35f, face, s, col);
                    x += ww + s * 0.18f;
                }
                break;
            }
            case "lens":
            {
                int cur = CurrentWord(spans, player.Position);
                float x = w * 0.1f;
                float s0 = Math.Clamp(h * 0.07f, 28f, 80f);
                for (int i = 0; i < spans.Count; i++)
                {
                    float s = i == cur ? s0 * 1.55f : s0 * 0.7f;
                    float ww = Glyphs.Measure(spans[i].Text, Looks.Display, s);
                    Glyphs.Draw(canvas, spans[i].Text, x, cy + s * 0.35f, Looks.Display, s,
                        i == cur ? SKColors.White : new SKColor(255, 255, 255, 80));
                    x += ww + s0 * 0.2f;
                }
                break;
            }
            case "terminal":
            {
                float s = Math.Clamp(h * 0.04f, 18f, 32f);
                float y = h * 0.22f;
                Glyphs.Draw(canvas, "> " + (player.Snapshot?.Title ?? "track"), w * 0.1f, y, Looks.Mono, s * 0.7f, new SKColor(80, 200, 120));
                y += s * 1.4f;
                int from = Math.Max(0, idx - 6);
                for (int i = from; i <= idx && i < lines.Count; i++)
                {
                    var col = i == idx ? new SKColor(180, 255, 200) : new SKColor(80, 200, 120, 120);
                    string prefix = i == idx ? " $ " : "   ";
                    Glyphs.Draw(canvas, prefix + lines[i].Text, w * 0.1f, y, Looks.Mono, s, col);
                    y += s * 1.35f;
                }
                if ((int)(time * 2) % 2 == 0)
                    Glyphs.Draw(canvas, "█", w * 0.1f, y, Looks.Mono, s, new SKColor(180, 255, 200));
                break;
            }
            case "typoglass":
            {
                float s = Math.Clamp(h * 0.06f, 28f, 70f);
                var card = SKRect.Create(w * 0.1f, h * 0.38f, w * 0.8f, s * 2.4f);
                Glass.Panel(canvas, card, 28, w, h, Glass.FrostedCover(player.Cover, w, h), SKColors.White, 0.9f);
                Gfx.KaraokeLine(canvas, spans, player.Position, w / 2f, h * 0.5f, Looks.Display, s, SKColors.White, new SKColor(255, 255, 255, 110), false, w * 0.72f);
                break;
            }
            case "chrome":
            {
                float s = Math.Clamp(h * 0.08f, 36f, 96f);
                DrawChrome(canvas, text, cx, cy, s);
                break;
            }
            case "particles":
            {
                float s = Math.Clamp(h * 0.06f, 28f, 72f);
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy, Looks.Display, s, SKColors.White, new SKColor(255, 255, 255, 40), false, w * 0.9f);
                var rng = new Random(idx + 4);
                using var dot = new SKPaint { IsAntialias = true, Color = player.Accent.WithAlpha(180) };
                for (int i = 0; i < 50; i++)
                {
                    float t = (float)((time * 0.25 + rng.NextDouble()) % 1.0);
                    float x = (float)rng.NextDouble() * w;
                    float y = cy + (t - 0.5f) * h * 0.4f;
                    canvas.DrawCircle(x, y, 1.5f * (1 - t), dot);
                }
                break;
            }
            case "reveal":
            {
                float s = Math.Clamp(h * 0.065f, 28f, 76f);
                float total = 0;
                foreach (var sp in spans) total += Glyphs.Measure(sp.Text + " ", Looks.Display, s);
                float x = cx - total / 2f;
                foreach (var sp in spans)
                {
                    double pr = Gfx.Prog(sp, player.Position);
                    byte a = (byte)(30 + 225 * pr);
                    Glyphs.Draw(canvas, sp.Text, x, cy, Looks.Display, s, SKColors.White.WithAlpha(a));
                    x += Glyphs.Measure(sp.Text + " ", Looks.Display, s);
                }
                break;
            }
            case "breath":
            {
                float s = Math.Clamp(h * 0.07f, 30f, 84f) * (1f + 0.06f * (float)pulse);
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy, Looks.Display, s, SKColors.White, new SKColor(255, 255, 255, 110), false, w * 0.9f);
                break;
            }
            case "flythrough":
            {
                float s = Math.Clamp(h * 0.06f, 28f, 70f);
                if (idx > 0)
                {
                    canvas.Save();
                    canvas.Translate(cx, cy);
                    canvas.Scale(0.55f);
                    canvas.Translate(-cx, -cy + s * 2);
                    Gfx.CentreLine(canvas, lines[idx - 1].Text, cx, cy, Looks.Body, s * 0.7f, new SKColor(255, 255, 255, 50));
                    canvas.Restore();
                }
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy, Looks.Display, s, SKColors.White, new SKColor(255, 255, 255, 100), false, w * 0.9f);
                if (idx + 1 < lines.Count)
                {
                    canvas.Save();
                    canvas.Translate(cx, cy);
                    canvas.Scale(1.5f);
                    canvas.Translate(-cx, -cy - s);
                    Gfx.CentreLine(canvas, lines[idx + 1].Text, cx, cy, Looks.Body, s * 0.5f, new SKColor(255, 255, 255, 30));
                    canvas.Restore();
                }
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
            case "slot":
            {
                float s = Math.Clamp(h * 0.08f, 32f, 88f);
                int cur = CurrentWord(spans, player.Position);
                string word = (cur >= 0 && cur < spans.Count) ? spans[cur].Text : text;
                var box = SKRect.Create(cx - w * 0.28f, cy - s, w * 0.56f, s * 2);
                Glass.Panel(canvas, box, 16, w, h, null, SKColors.White, 0.7f, true);
                Glass.DrawCentered(canvas, word, cx, cy, Looks.Condensed, s, SKColors.White);
                break;
            }
            case "typwall":
            {
                float s = Math.Clamp(h * 0.038f, 16f, 28f);
                float y = h * 0.16f;
                int from = Math.Max(0, idx - 4);
                int to = Math.Min(lines.Count - 1, idx + 8);
                for (int i = from; i <= to; i++)
                {
                    var col = i == idx ? SKColors.White : new SKColor(255, 255, 255, (byte)(40 + 40 * (i < idx ? 1 : 0)));
                    if (i == idx)
                        Gfx.KaraokeLine(canvas, player.SpansFor(i), player.Position, cx, y, Looks.Display, s * 1.45f, SKColors.White, new SKColor(255, 255, 255, 80), false, w * 0.9f);
                    else
                        Gfx.CentreLine(canvas, lines[i].Text, cx, y, Looks.Body, s, col);
                    y += s * (i == idx ? 2.2f : 1.5f);
                }
                break;
            }
            case "metro":
            {
                float s = Math.Clamp(h * 0.09f, 36f, 100f);
                canvas.DrawRect(new SKRect(0, cy - s * 1.3f, w, cy + s * 1.3f), new SKPaint { Color = new SKColor(28, 28, 32) });
                using (var line = new SKPaint { Color = player.Accent, StrokeWidth = 8, Style = SKPaintStyle.Stroke })
                    canvas.DrawLine(0, cy - s * 1.3f, w, cy - s * 1.3f, line);
                Glass.DrawCentered(canvas, text.ToUpperInvariant(), cx, cy, Looks.Condensed, s, SKColors.White, 0.04f);
                break;
            }
            case "waveform":
            {
                float mid = cy + h * 0.08f;
                using var wp = new SKPaint { IsAntialias = true, StrokeWidth = 2, Color = player.Accent.WithAlpha(180), Style = SKPaintStyle.Stroke };
                using var path = new SKPath();
                for (int i = 0; i <= 80; i++)
                {
                    float x = w * i / 80f;
                    float y = mid + (float)Math.Sin(i * 0.35 + time * 6) * (18 + 22 * (float)pulse) * (float)Math.Sin(Math.PI * i / 80.0);
                    if (i == 0) path.MoveTo(x, y); else path.LineTo(x, y);
                }
                canvas.DrawPath(path, wp);
                float s = Math.Clamp(h * 0.06f, 28f, 72f);
                Gfx.KaraokeLine(canvas, spans, player.Position, cx, cy - s * 0.4f, Looks.Display, s, SKColors.White, new SKColor(255, 255, 255, 110), false, w * 0.9f);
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
