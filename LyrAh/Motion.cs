using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LyrAh;

/// <summary>
/// One clock for every animation. Each view calls <see cref="Step"/> at the start of its frame;
/// springs, decays and eases then advance by real elapsed time, so motion runs at the same speed
/// on a 30 Hz TV, a 60 Hz panel and a 144 Hz monitor.
/// </summary>
internal static class Motion
{
    /// <summary>Seconds since this view's previous frame. Clamped so a hitch never becomes a leap.</summary>
    public static float Dt { get; private set; } = 1f / 60f;

    /// <summary>Windows "Show animations" is off: springs settle at once and ambient movement stops.</summary>
    public static bool Reduced { get; } = ReadReduced();

    private static readonly Stopwatch Wall = Stopwatch.StartNew();

    public static double Now => Wall.Elapsed.TotalSeconds;

    public static void Step(ref double last)
    {
        double now = Now;
        Dt = last <= 0 ? 1f / 60f : (float)Math.Clamp(now - last, 0.0005, 0.05);
        last = now;
    }

    /// <summary>Converts a per-frame multiplier authored at 60 fps to this frame's duration.</summary>
    public static double Decay(double perFrame) => Math.Pow(perFrame, Dt * 60.0);

    /// <summary>Converts a "move this fraction of the way each frame" ease authored at 60 fps.</summary>
    public static float Ease(double perFrame) => Reduced ? 1f : (float)(1.0 - Math.Pow(1.0 - perFrame, Dt * 60.0));

    /// <summary>Ambient time: frozen when the user asked Windows for less motion.</summary>
    public static double Ambient(double t) => Reduced ? 12.0 : t;

    public static float OutCubic(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        double u = 1.0 - t;
        return (float)(1.0 - u * u * u);
    }

    public static float OutQuint(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        double u = 1.0 - t;
        return (float)(1.0 - u * u * u * u * u);
    }

    public static float InOut(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return (float)(t * t * (3.0 - 2.0 * t));
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);

    private static bool ReadReduced()
    {
        try
        {
            const uint SPI_GETCLIENTAREAANIMATION = 0x1042;
            return OperatingSystem.IsWindows()
                && SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, out int on, 0)
                && on == 0;
        }
        catch
        {
            return false;
        }
    }
}
