using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace LyrAh;

internal static partial class Styles
{
	private static void OldCode(SKCanvas canvas, Player player, float w, float h, bool icons, double time)
	{
		SKCanvas canvas2 = canvas;
		Player player2 = player;
		float margin = w * 0.07f;
		if (PaintBg)
		{
		canvas2.DrawColor(new SKColor(13, 17, 23));
		SKColor[] array = new SKColor[3]
		{
			new SKColor(byte.MaxValue, 95, 86),
			new SKColor(byte.MaxValue, 189, 46),
			new SKColor(39, 201, 63)
		};
		for (int i = 0; i < 3; i++)
		{
			using SKPaint paint = new SKPaint
			{
				Color = array[i],
				IsAntialias = true
			};
			canvas2.DrawCircle(margin + 12f + (float)(i * 30), h * 0.075f, 8f, paint);
		}
		Gfx.Text(canvas2, "now_playing.txt", margin + 120f, h * 0.082f, Gfx.Mono, 19f, new SKColor(139, 148, 158));
		}
		if (!PaintFg)
		{
			return;
		}
		List<LyricLine> lines = player2.Lines;
		int num = Math.Clamp(player2.CurrentLineIndex, 0, lines.Count - 1);
		double pos = player2.Position;
		SKColor grey = new SKColor(110, 118, 129);
		SKColor dim = new SKColor(139, 148, 158);
		SKColor green = new SKColor(126, 231, 135);
		SKColor baseCol = new SKColor(201, 209, 217);
		(float, float) tuple = Gfx.Metrics(Gfx.Mono, 34f);
		float asc = tuple.Item1;
		float desc = tuple.Item2;
		float num2 = 64.6f;
		float num3 = h * 0.5f - num2 * 1.5f;
		if (num > 0)
		{
			Row(num - 1, num3 + num2 * 0.5f, current: false);
		}
		Row(num, num3 + num2 * 1.5f, current: true);
		if (num + 1 < lines.Count)
		{
			Row(num + 1, num3 + num2 * 2.5f, current: false);
		}
		void Row(int li, float cy, bool current)
		{
			float num4 = cy - (asc + desc) / 2f;
			Gfx.Text(canvas2, (li + 1).ToString(), margin, num4, Gfx.Mono, 34f, grey);
			float num5 = margin + 90f;
			if (!current)
			{
				Gfx.Text(canvas2, "// " + lines[li].Text, num5, num4, Gfx.Mono, 34f, dim);
			}
			else
			{
				Gfx.Text(canvas2, "> ", num5, num4, Gfx.Mono, 34f, green);
				num5 += Gfx.Measure("> ", Gfx.Mono, 34f);
				List<WordSpan> list = Spans(player2, li);
				float num6 = Gfx.Measure(" ", Gfx.Mono, 34f);
				for (int j = 0; j < list.Count; j++)
				{
					float num7 = Gfx.Measure(list[j].Text, Gfx.Mono, 34f);
					double num8 = Gfx.Prog(list[j], pos);
					SKColor color = ((num8 >= 1.0) ? green : baseCol);
					if (num8 > 0.0 && num8 < 1.0)
					{
						using SKPaint paint2 = new SKPaint
						{
							Color = new SKColor(33, 38, 45)
						};
						canvas2.DrawRect(new SKRect(num5 - 3f, num4 + asc - 6f, num5 + num7 + 3f, num4 + desc + 6f), paint2);
						color = SKColors.White;
					}
					Gfx.Text(canvas2, list[j].Text, num5, num4, Gfx.Mono, 34f, color);
					num5 += num7;
					if (icons)
					{
						string text = IconMap.For(list[j].Text);
						if (text != null && num8 > 0.0)
						{
							Gfx.Text(canvas2, text, num5 + 4f, num4, Gfx.Emoji, 31.28f, SKColors.White);
							num5 += Gfx.Measure(text, Gfx.Emoji, 31.28f) + 6f;
						}
					}
					num5 += num6;
					if (num8 > 0.0 && num8 < 1.0 && (long)(time * 2.0) % 2 == 0L)
					{
						using SKPaint paint3 = new SKPaint
						{
							Color = new SKColor(88, 166, byte.MaxValue)
						};
						canvas2.DrawRect(new SKRect(num5 - num6 + 2f, num4 + asc - 4f, num5 - num6 + 12f, num4 + desc + 4f), paint3);
					}
				}
			}
		}
	}

}
