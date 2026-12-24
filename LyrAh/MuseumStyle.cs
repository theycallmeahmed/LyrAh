using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>Museum Wall: the cover hung and lit in a quiet gallery, the lyric set on the wall beside it.</summary>
internal static class MuseumStyle
{
    public static void Draw(SKCanvas c, Player p, float w, float h)
    {
        SKColor ink = new(34, 31, 29), soft = new(112, 106, 100);
        const float art = 480f, mat = 58f, bar = 15f;
        float span = Math.Min(w, 2200f), left = (w - span) / 2f + 190f, outer = art + (mat + bar) * 2, floor = h - 176f;
        float top = (floor - outer) / 2f - 8f;
        var frame = SKRect.Create(left, top, outer, outer);
        if (Styles.Pass != 2)
        {
            using var f = new SKPaint { IsAntialias = true, IsDither = true };
            f.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, floor), new[] { new SKColor(214, 209, 202), new SKColor(233, 229, 223) }, SKShaderTileMode.Clamp);
            c.DrawRect(new SKRect(0, 0, w, floor), f);
            f.Shader = SKShader.CreateLinearGradient(new SKPoint(0, floor), new SKPoint(0, h), new[] { new SKColor(168, 158, 146), new SKColor(198, 190, 179) }, SKShaderTileMode.Clamp);
            c.DrawRect(new SKRect(0, floor, w, h), f);
            f.Shader = null;
            // skirting board
            f.Color = new SKColor(244, 241, 236); c.DrawRect(new SKRect(0, floor - 26f, w, floor), f);
            f.Color = new SKColor(0, 0, 0, 34); c.DrawRect(new SKRect(0, floor - 27.5f, w, floor - 26f), f);
            f.Color = new SKColor(0, 0, 0, 60); c.DrawRect(new SKRect(0, floor, w, floor + 3f), f);
            // two spotlights: one on the picture, one on the words
            Glass.Light(c, frame.MidX, frame.MidY - 60f, 760f, new SKColor(255, 252, 244, 190));
            Glass.Light(c, frame.Right + (w - frame.Right) * 0.42f, frame.MidY - 80f, 820f, new SKColor(255, 252, 244, 150));
            Glass.Light(c, frame.MidX, floor + 60f, 420f, new SKColor(255, 250, 240, 90));

            Soft.Shadow(c, frame, 3f, 110, 16f, 30f);
            f.Color = new SKColor(30, 27, 25); c.DrawRect(frame, f);
            f.Style = SKPaintStyle.Stroke; f.StrokeWidth = 1.5f; f.Color = Stage.White(0.22f); c.DrawRect(SKRect.Inflate(frame, -1f, -1f), f);
            f.Style = SKPaintStyle.Fill;
            var inner = SKRect.Inflate(frame, -bar, -bar);
            f.Color = new SKColor(250, 248, 244); c.DrawRect(inner, f);
            f.Shader = SKShader.CreateLinearGradient(new SKPoint(0, inner.Top), new SKPoint(0, inner.Top + 22f), new[] { new SKColor(0, 0, 0, 52), new SKColor(0, 0, 0, 0) }, SKShaderTileMode.Clamp);
            c.DrawRect(SKRect.Create(inner.Left, inner.Top, inner.Width, 22f), f);
            f.Shader = null;
            var pic = SKRect.Inflate(inner, -mat, -mat);
            float fade = (float)p.CoverFade;
            f.Color = Glass.Tone(p.Accent, 50, 50); c.DrawRect(pic, f);
            f.FilterQuality = SKFilterQuality.Medium;
            f.Color = SKColors.White;
            c.Save(); c.ClipRect(pic);
            if (fade < 1f && p.PrevCover != null) Covers.Fill(c, p.PrevCover, pic, f);
            f.Color = Stage.White(p.PrevCover != null ? fade : 1f);
            if (p.Cover != null) Covers.Fill(c, p.Cover, pic, f);
            else Glass.Note(c, pic.MidX, pic.MidY, 150f, Stage.White(0.9f));
            c.Restore();
            // the bevel cut into the mount
            f.Style = SKPaintStyle.Stroke; f.StrokeWidth = 3f; f.Color = new SKColor(226, 221, 213); c.DrawRect(SKRect.Inflate(pic, 1.5f, 1.5f), f);
            f.Style = SKPaintStyle.Fill;
        }
        if (Styles.Pass == 1) return;
        float x = frame.Right + 120f, mw = w - x - Math.Max(130f, (w - span) / 2f + 130f);
        var snap = p.Snapshot;
        const float labelH = 132f;
        Type.Roll(c, p, x, frame.Top + (frame.Height - labelH) / 2f - 10f, new Type.RollStyle
        {
            Face = Looks.Serif, Size = 96f, MaxW = mw, Align = 0f, Rows = 5, Before = 0, After = 1, Context = 0.42f, Gap = 40f, Leading = 1.12f, MaxH = 440f, Lift = 0f, Top = -400f, Bottom = frame.Bottom - labelH - 34f,
            Sung = ink, Unsung = ink.Fade(0.30f), Past = ink.Fade(0.4f), Next = ink.Fade(0.52f)
        });
        if (snap == null) return;
        // the caption card beside every work
        float cw = Math.Min(mw, Math.Max(Type.LabelWidth(snap.Title, Glass.Semibold, 27f), Type.LabelWidth(snap.Artist, Glass.Text, 23f)) + 60f);
        cw = Math.Max(cw, 300f);
        var card = SKRect.Create(x, frame.Bottom - labelH, cw, labelH);
        Soft.Shadow(c, card, 2f, 60, 6f, 5f);
        using (var f = new SKPaint { IsAntialias = true, Color = new SKColor(253, 252, 249) }) c.DrawRect(card, f);
        Type.Label(c, snap.Title, card.Left + 30f, card.Top + 40f, Glass.Semibold, 27f, ink, 0f, cw - 60f);
        Type.Label(c, snap.Artist, card.Left + 30f, card.Top + 72f, Glass.Text, 23f, ink, 0f, cw - 60f);
        Type.Label(c, Glass.Clock(p.Position) + " of " + Glass.Clock(snap.DurationSec), card.Left + 30f, card.Top + 101f, Glass.Text, 20f, soft, 0f, cw - 60f);
    }
}
