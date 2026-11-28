using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace LyrAh;

/// <summary>
/// Records on-thread frame times in demo/bench mode. Writes a short report when enough
/// samples have been collected (after a warmup). Times are wall-clock between StageWindow
/// animation ticks, so they include draw + present on the current backend.
/// </summary>
internal static class FrameMeter
{
    public static bool Enabled { get; set; }
    public static int Warmup { get; set; } = 90;
    public static int Samples { get; set; } = 240;
    public static string Style { get; set; } = "";
    public static string Size { get; set; } = "";
    public static string OutPath { get; set; } = "";

    private static readonly Stopwatch Clock = new();
    private static double[]? _ms;
    private static int _n;
    private static int _warmed;
    private static bool _written;

    public static void Tick()
    {
        if (!Enabled || _written) return;
        if (!Clock.IsRunning)
        {
            Clock.Start();
            return;
        }
        double ms = Clock.Elapsed.TotalMilliseconds;
        Clock.Restart();
        if (_warmed < Warmup)
        {
            _warmed++;
            return;
        }
        _ms ??= new double[Samples];
        if (_n < Samples)
        {
            _ms[_n++] = ms;
            return;
        }
        Write();
    }

    public static string Write()
    {
        if (_written) return OutPath;
        _written = true;
        int n = _n;
        if (n < 8) return "";
        var copy = new double[n];
        Array.Copy(_ms!, copy, n);
        Array.Sort(copy);
        double sum = 0, worst = 0;
        for (int i = 0; i < n; i++) { sum += copy[i]; if (copy[i] > worst) worst = copy[i]; }
        double avg = sum / n;
        double p50 = copy[n * 50 / 100];
        double p95 = copy[Math.Min(n - 1, n * 95 / 100)];
        double p99 = copy[Math.Min(n - 1, n * 99 / 100)];
        double fps = avg > 0.01 ? 1000.0 / avg : 0;
        var sb = new StringBuilder();
        sb.AppendLine($"style={Style}");
        sb.AppendLine($"size={Size}");
        sb.AppendLine($"samples={n}");
        sb.AppendLine($"avg_ms={avg.ToString("0.000", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"p50_ms={p50.ToString("0.000", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"p95_ms={p95.ToString("0.000", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"p99_ms={p99.ToString("0.000", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"max_ms={worst.ToString("0.000", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"avg_fps={fps.ToString("F2", CultureInfo.InvariantCulture)}");
        string path = string.IsNullOrWhiteSpace(OutPath)
            ? Path.Combine(Path.GetTempPath(), $"lyrah-bench-{Style}.txt")
            : OutPath;
        try { File.WriteAllText(path, sb.ToString()); } catch { }
        Console.Write(sb.ToString());
        return path;
    }

    public static bool Done => _written;
}
