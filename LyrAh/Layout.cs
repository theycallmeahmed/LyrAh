using System;

namespace LyrAh;

/// <summary>
/// The stage is designed once at 1920×1080 and scaled as a whole. Windows reports sizes in
/// device-independent units, so a 4K TV at 300 % is "1280×720" and at 100 % "3840×2160"; both must
/// look the same. (Until 1.4.3 only the lyrics were scaled, about the screen centre, which pulled the
/// lock-screen clock towards the middle on a scaled TV and pushed the date off the top at 100 %.)
/// </summary>
internal static class Layout
{
    public const float DesignW = 1920f;
    public const float DesignH = 1080f;

    /// <summary>View units per design unit. The frame drawn is (w / scale) × (h / scale), never smaller than 1920×1080.</summary>
    public static float Scale(float w, float h) => Math.Max(0.05f, Math.Min(w / DesignW, h / DesignH));

    /// <summary>Maps a pointer position in the view to the design space the styles draw and hit-test in.</summary>
    public static (float X, float Y) ViewToDesign(float x, float y, float w, float h)
    {
        float s = Scale(w, h);
        return (x / s, y / s);
    }
}
