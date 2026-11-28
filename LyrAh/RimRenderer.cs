using System;
using System.Collections.Generic;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Ambient rim light. A continuous light band follows the edges of the display with
/// rounded corners. Its colours come from the four edges of the album art and blend
/// smoothly around the frame. Brightness and depth breathe with the beat (WASAPI
/// loopback) and with each sung word. Three passes: wide bloom, soft glow, crisp core.
/// </summary>
public static class RimRenderer
{
    private static float _spin;
    private static SKBitmap? _bloomBmp;
    private static int _bloomW, _bloomH, _bloomKey;

    public static void Draw(SKCanvas canvas, Player player, Config cfg, BeatEngine beat, RimState state, float w, float h)
    {
        if (w < 10f || h < 10f) return;
        bool playing = player.Snapshot?.Playing ?? false;
        if (player.CurrentLineIndex != state.LastLine)
        {
            state.LastLine = player.CurrentLineIndex;
            state.LastWord = -2;
            state.Pulse = 1.0;
        }
        int word = CurrentWordIndex(player);
        if (word != state.LastWord)
        {
            state.LastWord = word;
            if (word >= 0) state.Pulse = Math.Max(state.Pulse, 0.55);
        }
        state.Pulse *= 0.93;
        double beatPulse = beat.Pulse;
        double target = playing
            ? Math.Clamp(0.34 + 0.26 * state.Pulse + 0.52 * beatPulse + 0.22 * beat.BassLevel + 0.14 * beat.FullLevel, 0.0, 1.12)
            : 0.24;
        state.Level += (target - state.Level) * 0.09;
        if (state.Level <= 0.02) return;
        float level = (float)Math.Clamp(state.Level, 0.0, 1.1);

        SKColor[] e = player.EdgeColors;
        float m = Math.Min(w, h);
        float corner = m * 0.028f;
        float core = Math.Max(2.5f, (float)(m * 0.006f * cfg.RimThickness * (1.0 + beatPulse * 0.35)));
        float glow = (float)(m * 0.06 * cfg.RimGlow * (0.75 + 0.45 * level));

        // slow drift so the colours feel alive even on a static cover
        _spin = (_spin + (playing ? 0.08f + 0.25f * (float)beatPulse : 0.02f)) % 360f;
        SKColor top = Lift(e[0]), right = Lift(e[1]), bottom = Lift(e[2]), left = Lift(e[3]);
        var colors = new[] { right, bottom, bottom, left, left, top, top, right, right };
        var stops = new[] { 0f, 0.20f, 0.30f, 0.45f, 0.55f, 0.70f, 0.80f, 0.95f, 1f };
        var centre = new SKPoint(w / 2, h / 2);
        SKShader Sweep() => SKShader.CreateSweepGradient(centre, colors, stops, SKShaderTileMode.Clamp, 0, 360,
            SKMatrix.CreateRotationDegrees(_spin * 0.15f, centre.X, centre.Y));

        var frame = new SKRoundRect(new SKRect(0, 0, w, h), corner, corner);

        canvas.Save();
        canvas.ClipRect(new SKRect(0, 0, w, h));
        // Bloom at quarter resolution, blur capped. Full-res MaskFilter on a 1080p/4K
        // stroke was the main reason Messages and the other glass styles felt stuck at ~10 fps.
        int qw = Math.Max(8, (int)(w / 4f)), qh = Math.Max(8, (int)(h / 4f));
        float qGlow = Soft.Cap(glow / 4f);
        int spinQ = (int)_spin; // rebuild about once per degree
        int colorKey = (top.Red << 24) ^ (right.Green << 16) ^ (bottom.Blue << 8) ^ left.Red;
        int key = HashCode.Combine(qw, qh, spinQ, colorKey, (int)(glow * 4), (int)(core * 8));
        if (_bloomBmp == null || _bloomW != qw || _bloomH != qh)
        {
            _bloomBmp?.Dispose();
            _bloomBmp = new SKBitmap(qw, qh, SKColorType.Rgba8888, SKAlphaType.Premul);
            _bloomW = qw; _bloomH = qh;
            _bloomKey = int.MinValue;
        }
        if (_bloomKey != key)
        {
            _bloomKey = key;
            using var qc = new SKCanvas(_bloomBmp);
            qc.Clear(SKColors.Transparent);
            qc.Scale(qw / w, qh / h);
            // Bake at a fixed mid intensity; live brightness is applied when we blit.
            using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = glow * 2.2f, Shader = Sweep(),
                       Color = SKColors.White.WithAlpha(110),
                       MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, qGlow) })
                qc.DrawRoundRect(frame, p);
            using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = glow * 0.9f, Shader = Sweep(),
                       Color = SKColors.White.WithAlpha(190),
                       MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, Soft.Cap(glow * 0.22f / 4f)) })
                qc.DrawRoundRect(frame, p);
        }
        using (var blit = new SKPaint { FilterQuality = SKFilterQuality.Low, Color = SKColors.White.WithAlpha((byte)Math.Clamp(255 * level, 0, 255)) })
            canvas.DrawBitmap(_bloomBmp, new SKRect(0, 0, w, h), blit);
        // Crisp core at full resolution — no blur.
        var inner = new SKRoundRect(SKRect.Inflate(new SKRect(0, 0, w, h), -core * 0.5f, -core * 0.5f), corner, corner);
        using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = core, Shader = Sweep(),
                   Color = SKColors.White.WithAlpha((byte)Math.Clamp(255 * Math.Min(1f, level + 0.1f), 0, 255)) })
            canvas.DrawRoundRect(inner, p);
        if (beatPulse > 0.05)
            using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = core * 0.45f,
                       Color = SKColors.White.WithAlpha((byte)(120 * beatPulse * level)) })
                canvas.DrawRoundRect(inner, p);
        canvas.Restore();
    }

    /// <summary>Edge colours from album art can be muddy; keep the hue, lift saturation and lightness.</summary>
    private static SKColor Lift(SKColor c)
    {
        c.ToHsl(out float hue, out float s, out float l);
        return SKColor.FromHsl(hue, Math.Clamp(s * 1.25f + 10, 0, 100), Math.Clamp(l, 52, 72));
    }

    private static int CurrentWordIndex(Player player)
    {
        List<LyricLine>? lines = player.Lines;
        int idx = player.CurrentLineIndex;
        if (lines == null || idx < 0 || idx >= lines.Count) return -1;
        List<WordSpan> spans = player.SpansFor(idx);
        double pos = player.Position;
        for (int i = 0; i < spans.Count; i++)
            if (pos >= spans[i].Start && pos <= spans[i].End) return i;
        return -1;
    }
}
