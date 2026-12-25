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
    private static SKImage? _mask;
    private static (int W, int H, int Glow) _maskKey;

    public static void Draw(SKCanvas canvas, Player player, Config cfg, BeatEngine beat, RimState state, float w, float h, float strength = 1f)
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
        state.Pulse *= Motion.Decay(0.93);
        double beatPulse = beat.Pulse;
        double target = playing
            ? Math.Clamp(0.34 + 0.26 * state.Pulse + 0.52 * beatPulse + 0.22 * beat.BassLevel + 0.14 * beat.FullLevel, 0.0, 1.12)
            : 0.24;
        state.Level += (target - state.Level) * Motion.Ease(0.09);
        if (state.Level <= 0.02) return;
        float level = (float)Math.Clamp(state.Level, 0.0, 1.1) * strength;

        SKColor[] e = player.EdgeColors;
        float m = Math.Min(w, h);
        float corner = m * 0.028f;
        float core = Math.Max(2.5f, (float)(m * 0.006f * cfg.RimThickness * (1.0 + beatPulse * 0.35)));

        // slow drift so the colours feel alive even on a static cover
        if (!Motion.Reduced)
            _spin = (_spin + (playing ? 5f + 15f * (float)beatPulse : 1.2f) * Motion.Dt) % 2400f;
        SKColor top = Lift(e[0]), right = Lift(e[1]), bottom = Lift(e[2]), left = Lift(e[3]);
        var colors = new[] { right, bottom, bottom, left, left, top, top, right, right };
        var stops = new[] { 0f, 0.20f, 0.30f, 0.45f, 0.55f, 0.70f, 0.80f, 0.95f, 1f };
        var centre = new SKPoint(w / 2, h / 2);
        using SKShader sweep = SKShader.CreateSweepGradient(centre, colors, stops, SKShaderTileMode.Clamp, 0, 360,
            SKMatrix.CreateRotationDegrees(_spin * 0.15f, centre.X, centre.Y));

        // Bloom: a colourless falloff mask baked once per size, tinted live by the sweep gradient.
        // The blurred bloom itself used to be re-rendered on the CPU whenever the beat moved it.
        SKImage? mask = Mask(w, h, (float)(m * 0.085 * cfg.RimGlow));
        if (mask != null)
        {
            using SKShader falloff = mask.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp,
                SKMatrix.CreateScale(w / mask.Width, h / mask.Height));
            using SKShader tinted = SKShader.CreateCompose(sweep, falloff, SKBlendMode.DstIn);
            using var p = new SKPaint { Shader = tinted, FilterQuality = SKFilterQuality.Low, IsDither = true,
                Color = SKColors.White.WithAlpha((byte)Math.Clamp(235 * level, 0, 255)) };
            // only the four edge bands carry light; leave the middle of a 4K frame alone
            float band = Math.Min(m * 0.5f, (float)(m * 0.085 * cfg.RimGlow) * 1.9f);
            canvas.DrawRect(new SKRect(0, 0, w, band), p);
            canvas.DrawRect(new SKRect(0, h - band, w, h), p);
            canvas.DrawRect(new SKRect(0, band, band, h - band), p);
            canvas.DrawRect(new SKRect(w - band, band, w, h - band), p);
        }
        // Crisp core at full resolution — no blur.
        using var inner = new SKRoundRect(SKRect.Inflate(new SKRect(0, 0, w, h), -core * 0.5f, -core * 0.5f), corner, corner);
        using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = core, Shader = sweep,
                   Color = SKColors.White.WithAlpha((byte)Math.Clamp(255 * Math.Min(1f, level + 0.1f), 0, 255)) })
            canvas.DrawRoundRect(inner, p);
        if (beatPulse > 0.05)
            using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = core * 0.45f,
                       Color = SKColors.White.WithAlpha((byte)(120 * beatPulse * level)) })
                canvas.DrawRoundRect(inner, p);
    }

    /// <summary>Alpha falls smoothly from the screen edge inwards, with rounded inner corners and no visible seam.</summary>
    private static SKImage? Mask(float w, float h, float glow)
    {
        int mw = Math.Clamp((int)(w / 8f), 16, 480), mh = Math.Clamp((int)(h / 8f), 16, 480);
        var key = (mw, mh, (int)(glow * 2f));
        if (_mask != null && _maskKey == key) return _mask;
        using var bmp = new SKBitmap(new SKImageInfo(mw, mh, SKColorType.Rgba8888, SKAlphaType.Premul));
        float sx = w / mw, sy = h / mh, r = glow * 1.6f;
        var px = new SKColor[mw * mh];
        for (int y = 0; y < mh; y++)
        for (int x = 0; x < mw; x++)
        {
            float dx = Math.Min((x + 0.5f) * sx, w - (x + 0.5f) * sx), dy = Math.Min((y + 0.5f) * sy, h - (y + 0.5f) * sy);
            // distance to the frame, rounded where two edges meet
            float ix = Math.Max(0, r - dx), iy = Math.Max(0, r - dy);
            float d = r - (float)Math.Sqrt(ix * ix + iy * iy);
            float t = Math.Clamp(1f - d / (glow * 1.8f), 0f, 1f);
            if (ix == 0 && iy == 0) t = Math.Clamp(1f - Math.Min(dx, dy) / (glow * 1.8f), 0f, 1f);
            t = Math.Min(1f, t);
            px[y * mw + x] = SKColors.White.WithAlpha((byte)(255f * t * t * t * 0.92f));
        }
        bmp.Pixels = px;
        _mask?.Dispose();
        _mask = SKImage.FromBitmap(bmp);
        _maskKey = key;
        return _mask;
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
