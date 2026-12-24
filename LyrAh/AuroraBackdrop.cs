using System;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Slow-moving coloured light behind LyrAh's windows (onboarding, settings, gallery).
/// When a player is supplied the colours follow the current album art.
/// </summary>
public sealed class AuroraBackdrop : Control
{
    private readonly Player? _player;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer;
    private static readonly SKColor DefaultA = new(122, 92, 255);
    private static readonly SKColor DefaultB = new(255, 94, 168);

    public AuroraBackdrop(Player? player = null)
    {
        _player = player;
        IsHitTestVisible = false;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) => InvalidateVisual();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    public override void Render(DrawingContext context) => context.Custom(new SkiaOp(new Avalonia.Rect(Bounds.Size), Draw));

    private void Draw(SKCanvas c)
    {
        lock (Glyphs.DrawGate) Paint(c);
    }

    private void Paint(SKCanvas c)
    {
        float w = (float)Bounds.Width, h = (float)Bounds.Height;
        double t = Motion.Ambient(_clock.Elapsed.TotalSeconds);
        SKColor a = _player?.Snapshot != null ? _player.Accent : DefaultA;
        SKColor b = _player?.Snapshot != null ? _player.Accent2 : DefaultB;
        using (var bg = new SKPaint())
        {
            bg.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, h),
                new[] { new SKColor(16, 14, 26), new SKColor(9, 8, 14) }, SKShaderTileMode.Clamp);
            c.DrawRect(0, 0, w, h, bg);
        }
        float m = Math.Max(w, h);
        Glass.Light(c, w * (0.15f + 0.1f * (float)Math.Sin(t * 0.13)), h * (0.05f + 0.05f * (float)Math.Cos(t * 0.1)), m * 0.65f, a.WithAlpha(70));
        Glass.Light(c, w * (0.95f + 0.06f * (float)Math.Cos(t * 0.09)), h * (0.35f + 0.1f * (float)Math.Sin(t * 0.12)), m * 0.55f, b.WithAlpha(55));
        Glass.Light(c, w * (0.4f + 0.2f * (float)Math.Sin(t * 0.07 + 1)), h * 1.0f, m * 0.6f, Glass.Mix(a, b, 0.5f).WithAlpha(45));
        // fine grain so the gradients do not band
        using var grain = new SKPaint { Shader = Grain.Value, BlendMode = SKBlendMode.Plus };
        c.DrawRect(0, 0, w, h, grain);
    }

    private static readonly Lazy<SKShader> Grain = new(() =>
    {
        const int n = 128;
        using var bmp = new SKBitmap(n, n);
        var rnd = new Random(7);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++) bmp.SetPixel(x, y, new SKColor(255, 255, 255, (byte)rnd.Next(0, 4)));
        using var img = SKImage.FromBitmap(bmp);
        return img.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat);
    });
}
