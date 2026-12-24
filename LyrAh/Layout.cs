using System;

namespace LyrAh;

/// <summary>
/// Responsive layout. Styles are authored against a 1920×1080, 16:9 frame.
/// ContentScale shrinks on 1366×768 (and portrait) so lines and widgets stay on screen,
/// and is capped on 4K so type does not become enormous. DPI is handled by Avalonia
/// (Bounds are in device-independent pixels); we also behave if Bounds are physical pixels.
/// </summary>
internal static class Layout
{
    public const float DesignW = 1920f;
    public const float DesignH = 1080f;

    public static float ContentScale(float w, float h)
    {
        if (w < 8 || h < 8) return 1f;
        float s = Math.Min(w / DesignW, h / DesignH);
        // 1366×768 → 0.71; 1920×1080 → 1; 2560×1440 → 1.25 (capped 1.35); 3840×2160 → 1.35
        return Math.Clamp(s, 0.55f, 1.35f);
    }

    /// <summary>Shorter-side unit, 1/9 of the height on a 16:9 display. Native scenes use this.</summary>
    public static float Unit(float w, float h) => Math.Min(w / 16f, h / 9f);

    /// <summary>
    /// The exact scale LyricsView applies to its foreground pass
    /// (Translate to centre, Scale, Translate back). Anything drawn in that pass —
    /// including the lock-screen transport buttons — lands at centre + (p - centre) * scale,
    /// NOT at its design coordinates, whenever this differs from 1.
    /// </summary>
    public static float StageTextScale(double cfgTextScale, float w, float h) =>
        (float)cfgTextScale * ContentScale(w, h);

    /// <summary>
    /// Inverse of the stage's centre-scale: maps a raw view (pointer) point back into the
    /// design coordinates the styles draw in and hit targets are recorded in.
    /// </summary>
    public static (float X, float Y) ViewToDesign(float x, float y, float w, float h, float scale)
    {
        if (w < 8 || h < 8 || Math.Abs(scale - 1f) < 0.001f) return (x, y);
        return (w / 2f + (x - w / 2f) / scale, h / 2f + (y - h / 2f) / scale);
    }

    public static float Font(float designed, float w, float h) => designed * ContentScale(w, h);

    public static float Pad(float w, float h) => Math.Max(8f, Math.Min(w, h) * 0.03f);
}
