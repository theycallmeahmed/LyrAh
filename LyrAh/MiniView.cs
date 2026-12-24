using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Mini player: a floating glass capsule with the artwork, the live karaoke line,
/// a progress hairline and a soft album-coloured rim that breathes with each line.
/// </summary>
public sealed class MiniView : Control
{
    public const double CapsuleMargin = 14;

    private readonly Player _player;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly StageState _state = new();

    public MiniView(Player player)
    {
        _player = player;
    }

    public override void Render(DrawingContext context)
    {
        context.Custom(new SkiaOp(Bounds, DrawSkia));
    }

    private void DrawSkia(SKCanvas canvas)
    {
        lock (_player.FrameGate)
        lock (Glyphs.DrawGate) DrawFrame(canvas);
    }

    private void DrawFrame(SKCanvas c)
    {
        Stage.S = _state;
        _state.Begin(_player, "mini");
        double t = Motion.Ambient(_clock.Elapsed.TotalSeconds);
        float w = (float)Bounds.Width, h = (float)Bounds.Height, m = (float)CapsuleMargin;
        c.Clear(SKColors.Transparent);
        var r = new SKRect(m, m, w - m, h - m);
        float rad = r.Height / 2f;

        // a halo in the cover's colours, brighter for a moment on each new line
        using (var halo = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke })
        {
            using var sh = SKShader.CreateLinearGradient(new SKPoint(r.Left, 0), new SKPoint(r.Right, 0), new[] { _player.Accent, _player.Accent2, _player.Accent }, SKShaderTileMode.Clamp);
            halo.Shader = sh;
            float lit = 0.5f + 0.5f * (float)_state.Pulse;
            for (int i = 0; i < 5; i++)
            {
                halo.StrokeWidth = 3f + i * 4f;
                halo.Color = Stage.White(lit * 0.20f * (1f - i / 5.5f));
                c.DrawRoundRect(r, rad, rad, halo);
            }
        }

        c.Save();
        using (var shape = new SKRoundRect(r, rad, rad)) c.ClipRoundRect(shape, SKClipOperation.Intersect, true);
        using (var bg = new SKPaint { Color = new SKColor(16, 15, 22) }) c.DrawRect(r, bg);
        SKImage? frost = Glass.FrostedCover(_player.Cover, w, w);
        if (frost != null)
            using (var fp = new SKPaint { Color = Stage.White(0.5f), FilterQuality = SKFilterQuality.Medium }) c.DrawImage(frost, SKRect.Create(0, h / 2f - w / 2f, w, w), fp);
        using (var dim = new SKPaint { Color = new SKColor(10, 9, 15, 110) }) c.DrawRect(r, dim);
        c.Restore();
        using (var edge = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1f, Color = Stage.White(0.18f) })
            c.DrawRoundRect(SKRect.Inflate(r, -0.5f, -0.5f), rad, rad, edge);

        const float pad = 9f;
        float art = r.Height - pad * 2;
        var artR = SKRect.Create(r.Left + pad, r.Top + pad, art, art);
        Glass.Artwork(c, _player.Cover, artR, art / 2f, Glass.Tone(_player.Accent, 60, 45));
        float x0 = artR.Right + 16f, x1 = r.Right - 64f, maxW = x1 - x0;
        var snap = _player.Snapshot;
        if (snap == null)
        {
            Type.Label(c, "Play something on this PC", x0, r.MidY, Glass.Semibold, 18f, Stage.White(0.92f), 0f, maxW);
            Attract.Bars(c, r.Right - 36f, r.MidY, 18f, t, 1f, Stage.White(0.6f));
            return;
        }
        Type.Label(c, snap.Title + "  ·  " + snap.Artist, x0, r.Top + 20f, Glass.Text, 12.5f, Stage.White(0.62f), 0f, maxW);
        Attract.Bars(c, r.Right - 36f, r.MidY, 18f, t, _state.Spring("live", snap.Playing ? 1 : 0, 60, 15), Glass.Tone(_player.Accent, 80, 78));

        float ly = r.Top + 43f;
        c.Save();
        c.ClipRect(new SKRect(x0 - 2f, r.Top + 28f, x1 + 2f, r.Bottom - 12f));
        var lines = _player.Lines;
        if (lines is { Count: > 0 })
        {
            int idx = Math.Clamp(_player.CurrentLineIndex, 0, lines.Count - 1);
            float into = _state.Ease(0.45);
            int prev = _state.Previous;
            if (into < 0.99f && prev >= 0 && prev < lines.Count) Line(prev, -26f * into, 1f - into, double.MaxValue);
            Line(idx, 26f * (1f - into), into, _player.CurrentLineIndex < 0 ? -1 : _player.Position);
        }
        else
        {
            string status = _player.LyricsLoading ? "Finding lyrics" : _player.LyricsOffline ? "No internet connection" : "No synced lyrics for this song";
            Type.Label(c, status, x0, ly, Glass.Semibold, 18f, Stage.White(0.8f), 0f, maxW);
        }
        c.Restore();

        double dur = Math.Max(1, snap.DurationSec);
        Glass.Capsule(c, new SKRect(x0, r.Bottom - 10f, x1, r.Bottom - 7.5f), Stage.White(0.16f), Glass.Tone(_player.Accent, 85, 74), (float)Math.Clamp(_player.Position / dur, 0, 1));

        void Line(int li, float dy, float alpha, double pos)
        {
            var b = Type.Set(_player.SpansFor(li), Glass.Heavy, 20f, 4000f, 1, 0f, 1.2f, scale: false);
            if (b.Words.Length == 0) { Type.Break(c, x0 + 14f, ly + dy, 3.4f, _player, li, Stage.White(alpha)); return; }
            // a line wider than the capsule scrolls to keep the sung word in view
            float shift = 0;
            if (b.Width > maxW)
            {
                int cur = Math.Max(0, LyrAh.Styles.Active(b, pos));
                float want = Math.Clamp(b.Words[cur].X + b.Words[cur].W / 2f - maxW * 0.45f, 0, b.Width - maxW);
                shift = _state.Spring("shift" + li, want, 60, 15, b.Rtl ? b.Width - maxW : 0);
            }
            Type.Fill(c, b, x0 - shift, ly + dy - b.Height / 2f, pos, Stage.White(alpha), Stage.White(0.42f * alpha), 0f);
        }
    }
}
