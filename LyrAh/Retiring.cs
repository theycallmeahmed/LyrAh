using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace LyrAh;

internal static partial class Styles
{
	private static void OldFisheye(SKCanvas canvas, Player player, float w, float h, bool icons)
	{
		List<LyricLine> lines = player.Lines;
		int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		List<WordSpan> list = Spans(player, idx);
		double position = player.Position;
		float[] array = list.Select((WordSpan s) => Gfx.Measure(s.Text, Gfx.Bold, 46f)).ToArray();
		float num = Gfx.Measure(" ", Gfx.Bold, 46f);
		float num2 = array.Sum() + num * (float)Math.Max(list.Count - 1, 0);
		float[] array2 = new float[list.Count];
		float[] array3 = new float[list.Count];
		float num3 = 0f;
		float num4 = (w - num2) / 2f;
		for (int i = 0; i < list.Count; i++)
		{
			float num5 = Math.Abs(num4 + array[i] / 2f - w / 2f) / Math.Max(w / 2f, 1f);
			array2[i] = (float)(1.0 + 0.95 * (double)(1f - num5 * num5));
			array3[i] = Gfx.Measure(list[i].Text, Gfx.Bold, 46f * array2[i]);
			num3 += array3[i] + 13.8f;
			num4 += array[i] + num;
		}
		num3 -= 13.8f;
		float num6 = ((num3 > w * 0.95f) ? (w * 0.95f / num3) : 1f);
		float num7 = (w - num3 * num6) / 2f;
		float num8 = h * 0.5f;
		for (int j = 0; j < list.Count; j++)
		{
			float num9 = 46f * array2[j] * num6;
			float num10 = array3[j] * num6;
			float num11 = num7 + num10 / 2f;
			float num12 = Math.Abs(num11 - w / 2f) / Math.Max(w / 2f, 1f);
			float num13 = num8 + num12 * num12 * 52f;
			(float Ascent, float Descent) tuple = Gfx.Metrics(Gfx.Bold, num9);
			float item = tuple.Ascent;
			float item2 = tuple.Descent;
			float num14 = num13 - (item + item2) / 2f;
			double num15 = Gfx.Prog(list[j], position);
			Gfx.Text(canvas, list[j].Text, num7, num14, Gfx.Bold, num9, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)((num15 >= 1.0) ? 240u : 96u)));
			if (num15 > 0.0 && num15 < 1.0)
			{
				canvas.Save();
				canvas.ClipRect(new SKRect(num7, 0f, num7 + num10 * (float)num15, h));
				Gfx.Text(canvas, list[j].Text, num7, num14, Gfx.Bold, num9, SKColors.White);
				canvas.Restore();
			}
			if (icons && num15 > 0.0)
			{
				string text = IconMap.For(list[j].Text);
				if (text != null)
				{
					float size = num9 * 0.5f;
					float num16 = Gfx.Measure(text, Gfx.Emoji, size);
					var (num17, num18) = Gfx.Metrics(Gfx.Emoji, size);
					Gfx.Text(canvas, text, num11 - num16 / 2f, num14 - num9 * 0.95f - (num17 + num18) / 2f, Gfx.Emoji, size, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 235));
				}
			}
			num7 += num10 + 13.8f * num6;
		}
	}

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
