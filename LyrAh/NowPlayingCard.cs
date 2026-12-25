using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>Compact glass now-playing banner used at the top of the Poster style.</summary>
internal static class NowPlayingCard
{
    /// <summary>Draws the banner and returns its bottom edge.</summary>
    public static float Draw(SKCanvas c, Player player, TrackSnapshot snap, float w, float h)
    {
        const float ch = 108f, y = 46f, pad = 15f;
        string sub = snap.DurationSec > 0 ? snap.Artist + "  ·  " + Glass.Clock(snap.DurationSec) : snap.Artist;
        float text = Math.Max(Type.LabelWidth(snap.Title, Glass.Semibold, 31f, 620f), Type.LabelWidth(sub, Glass.Text, 25f, 620f));
        float cw = text + ch + 42f;
        var r = SKRect.Create((w - cw) / 2f, y, cw, ch);
        Glass.Panel(c, r, 32f, w, h, Glass.FrostedCover(player.Cover, w, h), SKColors.White, 1f, true, 0.9f);
        var art = SKRect.Create(r.Left + pad, r.Top + pad, ch - pad * 2, ch - pad * 2);
        Glass.Artwork(c, player.Cover, art, 18f, Glass.Tone(player.Accent, 60, 42));
        float tx = art.Right + 22f;
        Type.Label(c, snap.Title, tx, r.MidY - 17f, Glass.Semibold, 31f, SKColors.White, 0f, 620f);
        Type.Label(c, sub, tx, r.MidY + 21f, Glass.Text, 25f, Stage.White(0.66f), 0f, 620f);
        return r.Bottom;
    }
}
