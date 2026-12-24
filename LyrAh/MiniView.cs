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
    private int _lastLine = -2;
    private double _pulse;
    private float _slide, _slideV;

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
        lock (_player.FrameGate) DrawFrame(canvas);
    }

    private void DrawFrame(SKCanvas canvas)
    {
        float w = (float)Bounds.Width, h = (float)Bounds.Height;
        canvas.Clear(SKColors.Transparent);
        float m = (float)CapsuleMargin;
        var r = new SKRect(m, m, w - m, h - m);
        float rad = r.Height / 2f;

        if (_player.CurrentLineIndex != _lastLine)
        {
            _lastLine = _player.CurrentLineIndex;
            _pulse = 1.0;
            _slide = 14f; _slideV = 0;
        }
        _pulse *= 0.95;
        Glass.Spring(ref _slide, ref _slideV, 0, 200, 24);

        // breathing rim glow outside the capsule
        using (var glow = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 6f,
                   MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6f) })
        {
            glow.Shader = SKShader.CreateLinearGradient(new SKPoint(r.Left, 0), new SKPoint(r.Right, 0),
                new[] { _player.Accent, _player.Accent2, _player.Accent }, SKShaderTileMode.Clamp);
            glow.Color = SKColors.White.WithAlpha((byte)(110 + 120 * _pulse));
            canvas.DrawRoundRect(r, rad, rad, glow);
        }

        // capsule: dark glass tinted by the cover
        canvas.Save();
        canvas.ClipRoundRect(new SKRoundRect(r, rad, rad), SKClipOperation.Intersect, true);
        using (var bg = new SKPaint { Color = new SKColor(14, 14, 20, 238) }) canvas.DrawRect(r, bg);
        SKImage? frost = Glass.FrostedCover(_player.Cover, w, h * 4);
        if (frost != null)
            using (var fp = new SKPaint { Color = SKColors.White.WithAlpha(120), FilterQuality = SKFilterQuality.Medium })
                canvas.DrawImage(frost, new SKRect(0, -h * 1.5f, w, h * 2.5f), fp);
        using (var dim = new SKPaint { Color = new SKColor(8, 8, 12, 120) }) canvas.DrawRect(r, dim);
        using (var sheen = new SKPaint())
        {
            sheen.Shader = SKShader.CreateLinearGradient(new SKPoint(0, r.Top), new SKPoint(0, r.MidY),
                new[] { new SKColor(255, 255, 255, 30), SKColors.Transparent }, SKShaderTileMode.Clamp);
            canvas.DrawRect(r, sheen);
        }
        canvas.Restore();
        using (var edge = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1f, Color = new SKColor(255, 255, 255, 46) })
            canvas.DrawRoundRect(r, rad, rad, edge);

        TrackSnapshot? snap = _player.Snapshot;
        float pad = r.Height * 0.16f;
        float art = r.Height - pad * 2;
        var artR = SKRect.Create(r.Left + pad, r.Top + pad, art, art);
        Glass.Artwork(canvas, _player.Cover, artR, art / 2f, _player.Accent);
        float tx = artR.Right + pad * 1.1f;
        float maxW = r.Right - rad - tx;
        List<LyricLine>? lines = _player.Lines;
        int idx = _player.CurrentLineIndex;

        if (snap == null)
        {
            Glass.Draw(canvas, "Play something on this PC", tx, r.MidY + 6, Glass.Semibold, 17f, new SKColor(235, 235, 240));
        }
        else
        {
            float lyricSize = 19f;
            float small = 12.5f;
            Glass.Draw(canvas, Glass.Fit(snap.Title + "  ·  " + snap.Artist, Glass.Text, small, maxW), tx, r.Top + r.Height * 0.36f, Glass.Text, small, new SKColor(255, 255, 255, 150));
            float baseY = r.Top + r.Height * 0.70f + _slide;
            byte alpha = (byte)Math.Clamp(255 - _slide * 14, 0, 255);
            if (lines != null && idx >= 0 && idx < lines.Count)
            {
                SKColor sung = snap.Playing ? SKColors.White : new SKColor(170, 168, 175);
                canvas.Save();
                canvas.ClipRect(new SKRect(tx, r.Top, r.Right - pad, r.Bottom));
                Glass.Karaoke(canvas, _player.SpansFor(idx), _player.Position, tx, baseY, Glass.Heavy, lyricSize,
                    sung.WithAlpha(alpha), new SKColor(255, 255, 255, (byte)(alpha * 0.4)), maxW);
                canvas.Restore();
            }
            else
            {
                string status = _player.LyricsLoading ? "Finding lyrics…" : "♪";
                Glass.Draw(canvas, status, tx, baseY, Glass.Heavy, lyricSize, new SKColor(255, 255, 255, 190));
            }
            // progress hairline along the bottom of the capsule
            double dur = Math.Max(1, snap.DurationSec);
            float pr = (float)Math.Clamp(_player.Position / dur, 0, 1);
            var bar = new SKRect(tx, r.Bottom - pad * 0.75f, r.Right - rad, r.Bottom - pad * 0.75f + 2.5f);
            Glass.Capsule(canvas, bar, new SKColor(255, 255, 255, 40), Glass.Tone(_player.Accent, 85, 70), pr);
            // play state glyph at the right
            Glass.Play(canvas, r.Right - rad * 0.95f, r.MidY - 3, 13f, new SKColor(255, 255, 255, 220), snap.Playing);
        }
    }
}
