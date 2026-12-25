using System;
using SkiaSharp;

namespace LyrAh;

/// <summary>Poster: the line set as large as it will go, with a colour block that jumps from word to word.</summary>
internal static class PosterStyle
{
	public static void Draw(SKCanvas c, Player player, float w, float h)
	{
		var (lines, idx) = Stage.Current(player);
		var snap = player.Snapshot;
		float top = 0f;
		if (snap != null) top = NowPlayingCard.Draw(c, player, snap, w, h);
		float cy = top + (h - Stage.Foot - top) / 2f, maxH = h - Stage.Foot - top - 50f;
		float into = Stage.S.Ease(0.6);
		int prev = Stage.S.Previous;
		if (into < 0.99f && prev >= 0 && prev < lines.Count) Sheet(prev, 1f - Math.Min(1f, into * 1.6f), -46f * into, true);
		Sheet(idx, into, 60f * (1f - into), false);

		void Sheet(int li, float alpha, float dy, bool old)
		{
			if (alpha <= 0.01f) return;
			var b = Type.Set(player.SpansFor(li), Gfx.Bold, 190f, Math.Min(w * 0.86f, 1700f), 4, 0.5f, 1.1f);
			for (int g = 0; g < 10 && b.Height > maxH; g++) b = Type.Set(player.SpansFor(li), Gfx.Bold, b.Size * 0.9f, Math.Min(w * 0.86f, 1700f), 5, 0.5f, 1.1f, scale: false);
			if (b.Words.Length == 0) { Type.Break(c, w / 2f, cy, 12f, player, li, Stage.White(alpha)); return; }
			float x = w / 2f - b.Width / 2f, y = cy - b.Height / 2f + dy;
			double pos = player.Position;
			int cur = old ? -1 : Styles.Active(b, pos);
			if (cur >= 0 && player.CurrentLineIndex >= 0)
			{
				ref readonly var a = ref b.Words[cur];
				// slides along a row; on a new row it opens afresh from the word's own edge
				string k = $"bar{li}:{a.Row}";
				float edge = a.Rtl ? a.X + a.W : a.X;
				float l = Stage.S.Spring(k + "l", a.X, 900, 58, edge), r = Stage.S.Spring(k + "r", a.X + a.W, 900, 58, edge), m = a.Row * b.RowH + b.RowH / 2f;
				float px = b.Size * 0.13f, hh = b.Size * 0.53f;
				using var p = new SKPaint { IsAntialias = true, Color = Glass.Tone(player.Accent, 82, 50).Fade(alpha) };
				var bar = new SKRect(x + Math.Min(l, r) - px, y + m - hh, x + Math.Max(l, r) + px, y + m + hh);
				c.DrawRoundRect(bar, b.Size * 0.12f, b.Size * 0.12f, p);
			}
			for (int i = 0; i < b.Words.Length; i++)
			{
				ref readonly var word = ref b.Words[i];
				float on = old ? 1f : Motion.OutCubic((pos - word.Start) / 0.18);
				SKColor ink = Glass.Mix(Stage.Unsung(Stage.White(0.36f)), Stage.Sung(SKColors.White), on);
				Glyphs.Draw(c, word.Text, x + word.X, y + word.Base, b.Face, b.Size, ink.Fade(alpha), b.Tracking);
			}
		}
	}
}
