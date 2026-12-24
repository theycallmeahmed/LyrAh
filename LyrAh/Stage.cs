using System;
using System.Collections.Generic;
using SkiaSharp;

namespace LyrAh;

/// <summary>
/// Everything a frame needs to know about time and place. Each view (stage, gallery preview,
/// thumbnails) owns one, so two views never fight over the same springs.
/// </summary>
internal sealed class StageState
{
    private readonly Dictionary<string, (float X, float V)> _springs = new();

    /// <summary>True for the stage itself; false for gallery previews and thumbnails.</summary>
    public bool Main { get; init; }
    private double _last;

    public int Line { get; private set; } = int.MinValue;
    public int Previous { get; private set; } = -1;
    public double ChangedAt { get; private set; } = -10;
    public double Now { get; private set; }
    public string Track { get; private set; } = "";
    public double TrackAt { get; private set; } = -10;

    /// <summary>Position of the lyric roll: eases from the old line index to the new one.</summary>
    public float Scroll { get; private set; }
    private float _from;

    /// <summary>1 at the start of a line, falling to 0. Same speed on every display.</summary>
    public double Pulse { get; private set; }

    public void Begin(Player player, string style)
    {
        Motion.Step(ref _last);
        Now = Motion.Now;
        string track = player.Snapshot?.TrackId ?? player.Snapshot?.Title ?? "";
        int line = player.CurrentLineIndex;
        if (track != Track || style != _style)
        {
            if (track != Track) TrackAt = Now;
            Track = track;
            _style = style;
            _springs.Clear();
            Line = line;
            Previous = -1;
            ChangedAt = Now;
            _from = Scroll = line;
        }
        else if (line != Line)
        {
            // a long seek cuts; the next line glides
            _from = Math.Abs(line - Scroll) > 2.5f ? line - Math.Sign(line - Scroll) : Scroll;
            Previous = Line;
            Line = line;
            ChangedAt = Now;
            Pulse = 1;
        }
        Scroll = _from + (line - _from) * Ease(0.62);
        Pulse *= Motion.Decay(0.94);
        if (Motion.Reduced) Pulse = 0;
    }

    private string _style = "";

    /// <summary>Seconds since the current line began on screen.</summary>
    public double Age => Now - ChangedAt;

    /// <summary>0→1 eased progress of the line change, over <paramref name="seconds"/>.</summary>
    public float Ease(double seconds, double delay = 0) => Motion.Reduced ? 1f : Motion.OutQuint((Age - delay) / seconds);

    /// <summary>A named spring that belongs to this view.</summary>
    public float Spring(string key, float target, float stiffness = 170, float damping = 24, float? start = null)
    {
        if (!_springs.TryGetValue(key, out var s))
        {
            if (_springs.Count > 400) _springs.Clear();
            s = (start ?? target, 0);
        }
        Glass.Spring(ref s.X, ref s.V, target, stiffness, damping);
        _springs[key] = s;
        return s.X;
    }

    public bool Has(string key) => _springs.ContainsKey(key);

    public void Set(string key, float value) => _springs[key] = (value, 0);
}

/// <summary>
/// The virtual stage. Every style is drawn in a space whose short side matches a 1920×1080 design,
/// whatever the real size or Windows scaling, so a layout checked once is right everywhere.
/// </summary>
internal static class Stage
{
    public static StageState S { get; set; } = new();

    /// <summary>User text size from Settings. Applied to lyrics before wrapping, never to the layout.</summary>
    public static float TextScale { get; set; } = 1f;

    /// <summary>Height kept clear at the bottom for the credit.</summary>
    public const float Foot = 92f;

    public static double Now => S.Now;

    public static (List<LyricLine> Lines, int Index) Current(Player p)
    {
        var lines = p.Lines!;
        return (lines, Math.Clamp(p.CurrentLineIndex, 0, lines.Count - 1));
    }

    public static SKColor White(float a) => new(255, 255, 255, (byte)Math.Clamp(a * 255f, 0, 255));

    public static SKColor Black(float a) => new(0, 0, 0, (byte)Math.Clamp(a * 255f, 0, 255));

    public static SKColor Fade(this SKColor c, float a) => c.WithAlpha((byte)Math.Clamp(c.Alpha * a, 0, 255));

    /// <summary>Lyric colours, honouring the user's own colours when "Match the album cover" is off.</summary>
    public static SKColor Sung(SKColor designed) => !Gfx.Theme.MatchCover && Gfx.Theme.Highlight is SKColor c ? c.WithAlpha(designed.Alpha) : designed;

    public static SKColor Unsung(SKColor designed) => !Gfx.Theme.MatchCover && Gfx.Theme.Lyric is SKColor c ? c.WithAlpha((byte)Math.Max((int)designed.Alpha, 110)) : designed;

    public static SKColor Secondary(SKColor designed) => !Gfx.Theme.MatchCover && Gfx.Theme.Secondary is SKColor c ? c.WithAlpha(designed.Alpha) : designed;
}
