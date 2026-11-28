using System;
using System.Linq;

namespace LyrAh;

/// <summary>Command-line switches (useful for previews and testing).</summary>
internal static class LaunchOptions
{
    public static bool Setup { get; private set; }
    public static bool Gallery { get; private set; }
    public static bool Settings { get; private set; }
    public static bool Windowed { get; private set; }
    public static bool Mini { get; private set; }
    public static string? Style { get; private set; }
    public static string? Scene { get; private set; }
    public static int? PixelWidth { get; private set; }
    public static int? PixelHeight { get; private set; }
    public static bool Bench { get; private set; }

    public static void Parse(string[] args)
    {
        foreach (string raw in args)
        {
            string a = raw.Trim();
            if (a == "--demo") Demo.Enabled = true;
            else if (a.StartsWith("--demo-at=") && double.TryParse(a.Substring(10), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double at))
            { Demo.Enabled = true; Demo.StartOffset = at; }
            else if (a == "--setup") Setup = true;
            else if (a == "--gallery") Gallery = true;
            else if (a == "--settings") Settings = true;
            else if (a == "--windowed") Windowed = true;
            else if (a == "--mini") Mini = true;
            else if (a.StartsWith("--style=")) Style = a.Substring(8);
            else if (a.StartsWith("--scene=")) Scene = a.Substring(8);
            else if (a.StartsWith("--size=") && a.Contains('x'))
            {
                var parts = a.Substring(7).Split('x');
                if (parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h))
                { PixelWidth = w; PixelHeight = h; Windowed = true; }
            }
            else if (a.StartsWith("--bench"))
            {
                Bench = true;
                Demo.Enabled = true;
                Windowed = true;
                FrameMeter.Enabled = true;
                if (a.StartsWith("--bench-out=")) FrameMeter.OutPath = a.Substring(12);
            }
        }
        if (Environment.GetEnvironmentVariable("LYRAH_DEMO") == "1") Demo.Enabled = true;
    }
}
