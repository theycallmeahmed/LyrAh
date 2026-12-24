using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>Flow: the whole song scrolling past, large and flush left, falling out of focus with distance.</summary>
internal static class FlowStyle
{
    public static void Draw(SKCanvas c, Player p, float w, float h, double t)
    {
        if (Styles.Pass != 2)
        {
            SKColor a = Glass.Tone(p.Accent, 68, 38), b = Glass.Tone(p.Accent2, 68, 34);
            SKColor[] e = p.EdgeColors;
            Soft.Field("flow", c, w, h, 90f, f =>
            {
                f.DrawColor(Glass.Mix(a, b, 0.5f));
                using var s = new SKPaint { IsAntialias = true };
                float r = Math.Max(w, h) * 0.34f;
                Pool(a, 0.16, 0.20, 0.11, 0.0);
                Pool(Glass.Tone(e[1], 72, 44), 0.84, 0.24, 0.09, 1.7);
                Pool(b, 0.76, 0.88, 0.10, 3.1);
                Pool(Glass.Tone(e[2], 64, 24), 0.24, 0.90, 0.08, 4.4);
                Pool(Glass.Tone(p.Accent, 78, 52), 0.54, 0.48, 0.13, 5.6);
                void Pool(SKColor k, double x, double y, double speed, double at)
                {
                    s.Color = k;
                    f.DrawOval((float)(w * (x + 0.11 * Math.Sin(t * speed + at))), (float)(h * (y + 0.13 * Math.Cos(t * speed * 0.8 + at))), r, r * 0.7f, s);
                }
            });
            c.DrawColor(Stage.Black(0.24f), SKBlendMode.SrcOver);
        }
        if (Styles.Pass == 1) return;
        float x = Math.Max(150f, w * 0.085f);
        Type.Roll(c, p, x, (h - Stage.Foot) * 0.36f, new Type.RollStyle
        {
            Face = Looks.Heavy, Size = 118f, MaxW = w * 0.74f, Align = 0f, Rows = 3, Before = 2, After = 5, Context = 0.80f, Gap = 46f, Leading = 1.1f, Depth = 2.6f,
            Unsung = Stage.White(0.42f), Past = Stage.White(0.34f), Next = Stage.White(0.46f), Top = -260f, Bottom = h - Stage.Foot + 90f
        });
    }
}
