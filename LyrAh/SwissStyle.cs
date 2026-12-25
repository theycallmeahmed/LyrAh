using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Colour Block: one flat field of the cover's colour, one shape, and the line set huge and flush left.
/// The shape moves to a new place on the grid with every line.
/// </summary>
internal static class SwissStyle
{
    private static float Luma(SKColor c) => (0.299f * c.Red + 0.587f * c.Green + 0.114f * c.Blue) / 255f;

    public static SKColor Field(Player p) => Glass.Tone(p.Accent, 82, 56);

    public static bool IsLight(Player p) => Luma(Field(p)) > 0.56f;

    public static void Draw(SKCanvas c, Player p, float w, float h)
    {
        SKColor field = Field(p), ink = IsLight(p) ? new SKColor(17, 16, 20) : SKColors.White;
        const float m = 96f;
        if (Styles.Pass != 2)
        {
            c.DrawColor(field);
            // three shapes on a 4 by 2 grid, taking turns
            int n = Math.Max(0, p.CurrentLineIndex);
            float cell = w / 4f;
            int col = (n * 5 + 2) % 4, row = n % 2;
            float x = Stage.S.Spring("sx", cell * (col + 0.5f), 38, 11), y = Stage.S.Spring("sy", h * (row == 0 ? 0.30f : 0.62f), 38, 11);
            float round = Stage.S.Spring("sr", n % 3 == 0 ? 1f : n % 3 == 1 ? 0f : 0.36f, 46, 13), turn = Stage.S.Spring("st", n * 45f, 40, 12);
            using var s = new SKPaint { IsAntialias = true, Color = Glass.Mix(field, IsLight(p) ? SKColors.White : SKColors.Black, 0.17f) };
            float r = h * 0.40f;
            c.Save();
            c.Translate(x, y);
            c.RotateDegrees(turn);
            c.DrawRoundRect(SKRect.Create(-r, -r, r * 2, r * 2), r * Math.Clamp(round, 0, 1), r * Math.Clamp(round, 0, 1), s);
            c.Restore();
        }
        if (Styles.Pass == 1) return;
        var snap = p.Snapshot;
        using (var rule = new SKPaint { Color = ink }) c.DrawRect(SKRect.Create(m, 132f, w - m * 2, 4f), rule);
        if (snap != null)
        {
            float third = (w - m * 2) / 3f;
            Type.Label(c, snap.Title, m, 92f, Glass.Semibold, 32f, ink, 0f, third * 1.4f, -0.015f);
            Type.Label(c, snap.Artist, m + third * 1.5f, 92f, Glass.Semibold, 32f, ink, 0f, third, -0.015f);
            Type.Label(c, Glass.Clock(p.Position), w - m, 92f, Glass.Semibold, 32f, ink, 1f);
        }
        Type.Roll(c, p, m - 6f, 136f + (h - Stage.Foot - 136f) / 2f, new Type.RollStyle
        {
            Face = Looks.Heavy, Size = 214f, MaxW = w - m * 2, Align = 0f, Rows = 4, Before = 0, After = 0, Gap = 160f, Context = 0.94f, Leading = 0.98f, MaxH = h - Stage.Foot - 210f, Lift = 0f,
            Sung = ink, Unsung = ink.Fade(0.40f)
        });
    }
}
