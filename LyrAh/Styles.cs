using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace LyrAh;

internal static class Styles
{
	private static float _msgScroll = -1f;

	private static readonly System.Diagnostics.Stopwatch _msgClock =
		System.Diagnostics.Stopwatch.StartNew();

	private static double _msgLastT;

	private static string _msgCacheTrack = "";

	private static readonly Dictionary<(string Text, int Size, int MaxW), (List<string> wrapped, float bw, float bh, float inkShift)> _msgLay = new();

	/// <summary>0 = everything, 1 = background only, 2 = lyrics only.</summary>
	public static int Pass;

	private static bool PaintBg => Pass != 2;

	private static bool PaintFg => Pass != 1;

	public static void Draw(string style, SKCanvas canvas, Player player, float w, float h, double pulse, double time)
	{
		List<LyricLine> lines = player.Lines;
		if (lines == null || lines.Count == 0)
		{
			return;
		}
		Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		_ = player.Position;
		if (style == null)
		{
			return;
		}
		if (NativeStyles.TryDraw(style, canvas, player, w, h, pulse, time))
		{
			return;
		}
		if (Cinema.TryDraw(style, canvas, player, w, h, pulse, time))
		{
			return;
		}
		if (LyricLooks.TryDraw(style, canvas, player, w, h, pulse, time))
		{
			return;
		}
		switch (style.Length)
		{
		case 6:
			switch (style[0])
			{
			case 'a':
				if (style == "aurora")
				{
					Aurora(canvas, player, w, h, time, withLines: true);
				}
				break;
			case 'c':
				if (style == "canvas")
				{
					LivingCanvas(canvas, player, w, h);
				}
				break;
			case 'p':
				if (style == "poster")
				{
					Poster(canvas, player, w, h);
				}
				break;
			}
			break;
		case 4:
			switch (style[0])
			{
			case 'g':
				if (style == "glow")
				{
					Glow(canvas, player, w, h, pulse, time);
				}
				break;
			case 'u':
				if (style == "urdu")
				{
					Urdu(canvas, player, w, h, time);
				}
				break;
			case 's':
				if (style == "ship")
				{
					Ship(canvas, player, w, h);
				}
				break;
			}
			break;
		case 7:
			switch (style[0])
			{
			case 'i':
				if (style == "inkfall")
				{
					Inkfall(canvas, player, w, h);
				}
				break;
			case 'f':
				if (style == "fisheye")
				{
					Fisheye(canvas, player, w, h, icons: false);
				}
				break;
			}
			break;
		case 9:
			switch (style[0])
			{
			case 'e':
				if (style == "editorial")
				{
					Editorial(canvas, player, w, h);
				}
				break;
			case 'c':
				if (style == "codestyle")
				{
					Codestyle(canvas, player, w, h, icons: false, time);
				}
				break;
			}
			break;
		case 8:
			switch (style[0])
			{
			case 'i':
				if (style == "imessage")
				{
					Imessage(canvas, player, w, h);
				}
				break;
			case 'b':
				if (style == "branches")
				{
					Branches(canvas, player, w, h);
				}
				break;
			}
			break;
		case 13:
			if (style == "fisheyevisual")
			{
				Fisheye(canvas, player, w, h, icons: true);
			}
			break;
		case 15:
			if (style == "codestylevisual")
			{
				Codestyle(canvas, player, w, h, icons: true, time);
			}
			break;
		case 5:
			if (style == "stack")
			{
				Stack(canvas, player, w, h);
			}
			break;
		case 3:
			if (style == "web")
			{
				Web(canvas, player, w, h);
			}
			break;
		case 10:
		case 11:
		case 12:
		case 14:
			break;
		}
	}

	private static List<WordSpan> Spans(Player p, int idx)
	{
		return p.SpansFor(idx);
	}

	public static void Aurora(SKCanvas canvas, Player player, float w, float h, double time, bool withLines)
	{
		if (PaintBg)
		{
		using (SKPaint sKPaint = new SKPaint())
		{
			sKPaint.Shader = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(w, h), new SKColor[3]
			{
				new SKColor(8, 10, 26),
				new SKColor(10, 6, 20),
				new SKColor(4, 4, 10)
			}, SKShaderTileMode.Clamp);
			canvas.DrawRect(new SKRect(0f, 0f, w, h), sKPaint);
		}
		SKColor[] array = new SKColor[3] { player.Accent, player.Accent2, player.Accent };
		for (int i = 0; i < 3; i++)
		{
			using SKPath sKPath = new SKPath();
			float num = h * (0.22f + (float)i * 0.16f);
			sKPath.MoveTo(-50f, num);
			for (float num2 = -50f; num2 <= w + 50f; num2 += 60f)
			{
				float y = num + (float)Math.Sin((double)num2 * 0.004 + time * (0.24 + (double)i * 0.07) + (double)i * 2.1) * 52f;
				sKPath.LineTo(num2, y);
			}
			for (float num3 = w + 50f; num3 >= -50f; num3 -= 60f)
			{
				float y2 = num + 130f + (float)Math.Sin((double)num3 * 0.004 + time * (0.24 + (double)i * 0.07) + (double)i * 2.1) * 52f;
				sKPath.LineTo(num3, y2);
			}
			sKPath.Close();
			using SKPaint paint = new SKPaint
			{
				Color = array[i].WithAlpha(46),
				MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, Soft.Cap(12f)),

				IsAntialias = true
			};
			canvas.DrawPath(sKPath, paint);
		}
		}
		if (!PaintFg || !withLines)
		{
			return;
		}
		{
			List<LyricLine> lines = player.Lines;
			int num4 = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
			double position = player.Position;
			if (num4 > 0)
			{
				Gfx.CentreLine(canvas, lines[num4 - 1].Text, w / 2f, h * 0.5f - 64f, Gfx.Regular, 28f, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 80));
			}
			Gfx.KaraokeLine(canvas, Spans(player, num4), position, w / 2f, h * 0.5f, Gfx.Bold, 56f, SKColors.White, new SKColor(150, 148, 160), icons: false, w * 0.94f);
			if (num4 + 1 < lines.Count)
			{
				Gfx.CentreLine(canvas, lines[num4 + 1].Text, w / 2f, h * 0.5f + 64f, Gfx.Regular, 28f, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 64));
			}
		}
	}

	private static void LivingCanvas(SKCanvas canvas, Player player, float w, float h)
	{
		if (PaintBg)
		{
		SKBitmap cover = player.Cover;
		if (cover != null)
		{
			float num = Math.Max(w / (float)cover.Width, h / (float)cover.Height);
			float num2 = (float)cover.Width * num;
			float num3 = (float)cover.Height * num;
			using SKPaint paint = new SKPaint
			{
				Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 225)
			};
			canvas.DrawBitmap(cover, new SKRect((w - num2) / 2f, (h - num3) / 2f, (w + num2) / 2f, (h + num3) / 2f), paint);
		}
		using (SKPaint sKPaint = new SKPaint())
		{
			sKPaint.Shader = SKShader.CreateLinearGradient(new SKPoint(0f, h * 0.35f), new SKPoint(0f, h), new SKColor[2]
			{
				new SKColor(0, 0, 0, 0),
				new SKColor(0, 0, 0, 215)
			}, SKShaderTileMode.Clamp);
			canvas.DrawRect(new SKRect(0f, h * 0.35f, w, h), sKPaint);
		}
		}
		if (!PaintFg)
		{
			return;
		}
		List<LyricLine> lines = player.Lines;
		int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		TrackSnapshot snapshot = player.Snapshot;
		if ((object)snapshot != null)
		{
			Gfx.CentreLine(canvas, snapshot.Title + " — " + snapshot.Artist, w / 2f, h * 0.8f, Gfx.Regular, 22f, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 170));
		}
		Gfx.KaraokeLine(canvas, Spans(player, idx), player.Position, w / 2f, h * 0.885f, Gfx.Bold, 47f, SKColors.White, new SKColor(168, 165, 160), icons: false, w * 0.94f);
	}

	private static void Glow(SKCanvas canvas, Player player, float w, float h, double pulse, double time)
	{
		if (PaintBg)
		{
		canvas.DrawRect(new SKRect(0f, 0f, w, h), new SKPaint
		{
			Color = new SKColor(8, 8, 12)
		});
		double num = 0.72 + 0.28 * Math.Sin(time * 0.8);
		byte b = (byte)(120.0 * num * (0.55 + 0.45 * pulse) + 30.0);
		Soft.Blob(canvas, new SKRect(w * 0.16f, h * 0.14f, w * 0.84f, h * 0.86f), player.Accent.WithAlpha(b), 130f);
		Soft.Blob(canvas, new SKRect(w * 0.3f, h * 0.3f, w * 0.98f, h * 1.02f), player.Accent2.WithAlpha((byte)((double)(int)b * 0.55)), 150f);
		}
		if (!PaintFg)
		{
			return;
		}
		List<LyricLine> lines = player.Lines;
		int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		Gfx.KaraokeLine(canvas, Spans(player, idx), player.Position, w / 2f, h * 0.5f, Gfx.Bold, 58f, SKColors.White, new SKColor(140, 138, 145), icons: false, w * 0.94f);
	}

	private static void Inkfall(SKCanvas canvas, Player player, float w, float h)
	{
		List<LyricLine> lines = player.Lines;
		int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		List<WordSpan> list = Spans(player, idx);
		double position = player.Position;
		float[] array = list.Select((WordSpan s) => Gfx.Measure(s.Text, Gfx.Bold, 54f)).ToArray();
		float num = Gfx.Measure(" ", Gfx.Bold, 54f);
		float num2 = array.Sum() + num * (float)Math.Max(list.Count - 1, 0);
		float num3 = (w - num2) / 2f;
		float num4 = h * 0.52f;
		(float Ascent, float Descent) tuple = Gfx.Metrics(Gfx.Bold, 54f);
		float item = tuple.Ascent;
		float item2 = tuple.Descent;
		float num5 = num4 - (item + item2) / 2f;
		for (int i = 0; i < list.Count; i++)
		{
			double num6 = (position - list[i].Start) / 0.45;
			if (num6 > 0.0)
			{
				double num7 = 1.0 - Math.Pow(1.0 - Math.Min(num6, 1.0), 3.0);
				float num8 = (float)((1.0 - num7) * -170.0);
				byte alpha = (byte)(255.0 * Math.Min(num6 * 1.6, 1.0));
				bool num9 = position > list[i].End;
				Gfx.Text(color: num9 ? new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, alpha) : player.Accent.WithAlpha(alpha), canvas: canvas, text: list[i].Text, x: num3, baseline: num5 + num8, face: Gfx.Bold, size: 54f);
				if (!num9 && num6 < 1.0)
				{
					using SKPaint paint = new SKPaint
					{
						Color = player.Accent.WithAlpha((byte)(120.0 * (1.0 - num6))),
						MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6f)
					};
					canvas.DrawCircle(num3 + array[i] / 2f, num5 + num8 + 44f, 5f, paint);
				}
			}
			num3 += array[i] + num;
		}
	}

	private static void Fisheye(SKCanvas canvas, Player player, float w, float h, bool icons)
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

	private static void Editorial(SKCanvas canvas, Player player, float w, float h)
	{
		SKColor color = new SKColor(20, 16, 12);
		SKColor color2 = new SKColor(168, 156, 138);
		float num = w * 0.08f;
		if (PaintBg)
		{
		canvas.DrawRect(new SKRect(0f, 0f, w, h), new SKPaint
		{
			Color = new SKColor(244, 239, 230)
		});
		using (SKPaint paint = new SKPaint
		{
			Color = color,
			StrokeWidth = 2f
		})
		{
			canvas.DrawLine(num, h * 0.13f, w - num, h * 0.13f, paint);
		}
		TrackSnapshot snapshot = player.Snapshot;
		if ((object)snapshot != null)
		{
			Gfx.Text(canvas, "NOW PLAYING", num, h * 0.105f, Gfx.Bold, 17f, new SKColor(140, 60, 40));
			string text = (snapshot.Title + " — " + snapshot.Artist).ToUpperInvariant();
			float num2 = Gfx.Measure(text, Gfx.Regular, 17f);
			Gfx.Text(canvas, text, w - num - num2, h * 0.105f, Gfx.Regular, 17f, color2);
		}
		}
		if (!PaintFg)
		{
			return;
		}
		List<LyricLine> lines = player.Lines;
		int num3 = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		double position = player.Position;
		if (num3 > 0)
		{
			Gfx.Text(canvas, lines[num3 - 1].Text, num, h * 0.4f, Gfx.Serif, 30f, color2);
		}
		List<WordSpan> list = Spans(player, num3);
		float num4 = num;
		(float Ascent, float Descent) tuple = Gfx.Metrics(Gfx.Serif, 63f);
		float item = tuple.Ascent;
		float item2 = tuple.Descent;
		float num5 = h * 0.56f - (item + item2) / 2f;
		float num6 = Gfx.Measure(" ", Gfx.Serif, 63f);
		for (int i = 0; i < list.Count; i++)
		{
			float num7 = Gfx.Measure(list[i].Text, Gfx.Serif, 63f);
			double num8 = Gfx.Prog(list[i], position);
			Gfx.Text(canvas, list[i].Text, num4, num5, Gfx.Serif, 63f, new SKColor(196, 186, 168));
			if (num8 > 0.0)
			{
				canvas.Save();
				canvas.ClipRect(new SKRect(num4, 0f, num4 + num7 * (float)num8, h));
				Gfx.Text(canvas, list[i].Text, num4, num5, Gfx.Serif, 63f, color);
				canvas.Restore();
			}
			if (num8 > 0.0 && num8 < 1.0)
			{
				using SKPaint paint2 = new SKPaint
				{
					Color = player.Accent
				};
				canvas.DrawRect(new SKRect(num4, num5 + 14f, num4 + num7, num5 + 19f), paint2);
			}
			num4 += num7 + num6;
		}
		if (num3 + 1 < lines.Count)
		{
			Gfx.Text(canvas, lines[num3 + 1].Text, num, h * 0.7f, Gfx.Serif, 30f, color2);
		}
	}

	private static void Codestyle(SKCanvas canvas, Player player, float w, float h, bool icons, double time)
	{
		SKCanvas canvas2 = canvas;
		Player player2 = player;
		float margin = w * 0.07f;
		if (PaintBg)
		{
		canvas2.DrawRect(new SKRect(0f, 0f, w, h), new SKPaint
		{
			Color = new SKColor(13, 17, 23)
		});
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

	private static void Imessage(SKCanvas canvas, Player player, float w, float h)
	{
		SKCanvas canvas2 = canvas;
		if (PaintBg)
		{
			using (SKPaint paint = new SKPaint { Color = new SKColor(8, 8, 10) })
				canvas2.DrawRect(new SKRect(0f, 0f, w, h), paint);
			Materials.Atmosphere(canvas2, w, h, 110);
			Glass.Light(canvas2, w * 0.5f, h * 0.2f, Math.Max(w, h) * 0.55f, player.Accent.WithAlpha(28));
		}
		if (!PaintFg)
		{
			return;
		}
		// Real thread semantics: a line arrives once, in order, and
		// keeps its side forever (even = charcoal left, odd = blue
		// right). Future lines are never shown; the next sender
		// "types" during a short gap before their line lands.
		List<LyricLine> lines = player.Lines;
		double pos = player.Position;
		int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		SKColor blue = new SKColor(10, 132, 255);
		SKColor charcoal = new SKColor(44, 44, 46);
		float size = Math.Clamp(h * 0.026f, 20f, 28f);
		float colW = Math.Min(w * 0.66f, 980f);
		float colX = (w - colW) / 2f;
		float rightEdge = colX + colW - 6f;
		float leftEdge = colX + 6f;
		float maxBubbleW = Math.Min(colW * 0.68f, 600f);
		// iMessage-style horizontal padding: the bubble hugs the widest
		// line's ink, with exactly this much air on each side.
		const float padX = 14f;
		string trackKey = player.Snapshot?.TrackId ?? "";
		if (trackKey != _msgCacheTrack)
		{
			_msgCacheTrack = trackKey;
			_msgScroll = -1f;
		}
		bool Right(int li) => li % 2 == 1;
		float GapBefore(int li) => (li > 0 && Right(li) != Right(li - 1)) ? 15f : 6f;
		float[] tops = new float[idx + 1];
		float contentH = 0f;
		for (int li = 0; li <= idx; li++)
		{
			if (li > 0)
			{
				contentH += GapBefore(li);
			}
			tops[li] = contentH;
			contentH += Layout(lines[li].Text).bh;
		}
		int typingFor = -1;
		if (idx + 1 < lines.Count)
		{
			double gap = lines[idx + 1].Start - pos;
			if (gap > 0.05 && gap <= 1.8)
			{
				typingFor = idx + 1;
			}
		}
		float typingH = size * 1.25f + 16f;
		float fullH = contentH + ((typingFor >= 0) ? (GapBefore(typingFor) + typingH) : 0f);
		float viewTop = h * 0.055f;
		float viewH = h * 0.885f;
		float target = Math.Max(0f, fullH - viewH);
		double nowT = _msgClock.Elapsed.TotalSeconds;
		double dt = Math.Clamp(nowT - _msgLastT, 0.0, 0.05);
		_msgLastT = nowT;
		if (_msgScroll < 0f)
		{
			_msgScroll = target;
		}
		else
		{
			_msgScroll += (float)((target - _msgScroll) * (1.0 - Math.Exp(-dt * 5.5)));
			if (Math.Abs(target - _msgScroll) < 0.4f)
			{
				_msgScroll = target;
			}
		}
		for (int li = 0; li <= idx; li++)
		{
			double age = pos - lines[li].Start;
			double alpha = 1.0;
			float yOff = 0f;
			if (age < 0.42)
			{
				double e = Gfx.Standard(Math.Clamp(age / 0.42, 0.0, 1.0));
				alpha = e;
				yOff = (float)((1.0 - e) * 16.0);
			}
			float topY = viewTop + tops[li] - _msgScroll + yOff;
			float bh = Layout(lines[li].Text).bh;
			if (topY + bh < -24f || topY > h + 24f)
			{
				continue;
			}
			if (topY < viewTop + 40f)
			{
				alpha *= Math.Clamp((topY - viewTop + 66f) / 106.0, 0.0, 1.0);
			}
			bool tail = li == idx || Right(li + 1) != Right(li);
			Bubble(li, topY, alpha, tail);
		}
		if (typingFor >= 0)
		{
			bool right = Right(typingFor);
			float tw = size * 3.2f;
			float tx0 = right ? (rightEdge - tw) : leftEdge;
			float topY = viewTop + contentH + GapBefore(typingFor) - _msgScroll;
			if (topY < h + 24f && topY + typingH > -24f)
			{
				SKColor col = (right ? blue : charcoal).WithAlpha(235);
				using (SKPaint paint = new SKPaint { Color = col, IsAntialias = true })
				{
					Glass.DrawSquircle(canvas2, new SKRect(tx0, topY, tx0 + tw, topY + typingH), Math.Min(typingH * 0.5f, size * 1.12f), paint);
				}
				float cy = topY + typingH / 2f;
				float r = size * 0.11f;
				for (int d = 0; d < 3; d++)
				{
					double a = 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin(pos * 5.2 + d * 1.05));
					using SKPaint dot = new SKPaint
					{
						Color = SKColors.White.WithAlpha((byte)(235.0 * a)),
						IsAntialias = true
					};
					canvas2.DrawCircle(tx0 + tw / 2f + (d - 1) * r * 3.4f, cy, r, dot);
				}
			}
		}
		void Bubble(int li, float topY, double alphaMul, bool tail)
		{
			(List<string> wrapped, float bw, float bh, float inkShift) tuple = Layout(lines[li].Text);
			List<string> item = tuple.wrapped;
			float item2 = tuple.bw;
			float item3 = tuple.bh;
			float inkShift = tuple.inkShift;
			bool right = Right(li);
			float x0 = right ? (rightEdge - item2) : leftEdge;
			float x1 = right ? rightEdge : (leftEdge + item2);
			SKColor col = (right ? blue : charcoal).WithAlpha((byte)(255.0 * alphaMul));
			using (SKPaint paint2 = new SKPaint
			{
				Color = col,
				IsAntialias = true
			})
			{
				Glass.DrawSquircle(canvas2, new SKRect(x0, topY, x1, topY + item3), Math.Min(item3 * 0.5f, size * 1.12f), paint2);
				if (tail)
				{
					using SKPath sKPath = new SKPath();
					if (right)
					{
						sKPath.MoveTo(x1 - 24f, topY + item3 - 6f);
						sKPath.LineTo(x1 + 8f, topY + item3 + 5f);
						sKPath.LineTo(x1 - 3f, topY + item3 - 19f);
					}
					else
					{
						sKPath.MoveTo(x0 + 24f, topY + item3 - 6f);
						sKPath.LineTo(x0 - 8f, topY + item3 + 5f);
						sKPath.LineTo(x0 + 3f, topY + item3 - 19f);
					}
					sKPath.Close();
					canvas2.DrawPath(sKPath, paint2);
				}
			}
			(float Ascent, float Descent) tuple2 = Gfx.Metrics(Gfx.Regular, size);
			float item4 = tuple2.Ascent;
			float item5 = tuple2.Descent;
			SKColor tcol = SKColors.White.WithAlpha((byte)(255.0 * alphaMul));
			for (int k = 0; k < item.Count; k++)
			{
				float ly = topY + 8f + ((float)k + 0.5f) * size * 1.25f;
				Glass.Draw(canvas2, item[k], x0 + padX - inkShift, ly - (item4 + item5) / 2f, Glass.Text, size, tcol, 0f);
			}
		}
		(List<string> wrapped, float bw, float bh, float inkShift) Layout(string text)
		{
			var key = (text, (int)(size * 4), (int)(maxBubbleW * 2));
			if (_msgLay.TryGetValue(key, out var cached)) return cached;
			List<string> list3 = new List<string>();
			string text2 = "";
			// Bubble width hugs the widest line's INK (not its advance —
			// advances carry side bearings that showed up as dead space),
			// measured with the same face the bubble draws with.
			float maxInk = 0f;
			float shift = 0f;
			void Commit(string line)
			{
				list3.Add(line);
				(float iw, float il) = Glyphs.MeasureInk(line, Glass.Text, size);
				if (iw > maxInk)
				{
					maxInk = iw;
					shift = il;
				}
			}
			string[] array = text.Split(' ');
			foreach (string text3 in array)
			{
				string text4 = ((text2.Length == 0) ? text3 : (text2 + " " + text3));
				if (Glyphs.MeasureInk(text4, Glass.Text, size).Width > maxBubbleW - padX * 2f && text2.Length > 0)
				{
					Commit(text2);
					text2 = text3;
				}
				else
				{
					text2 = text4;
				}
			}
			if (text2.Length > 0)
			{
				Commit(text2);
			}
			var result = (wrapped: list3, bw: maxInk + padX * 2f, bh: (float)list3.Count * size * 1.25f + 16f, inkShift: shift);
			if (_msgLay.Count > 256) _msgLay.Clear();
			_msgLay[key] = result;
			return result;
		}
	}

	private static void Poster(SKCanvas canvas, Player player, float w, float h)
	{
		List<LyricLine> lines = player.Lines;
		int num = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		List<WordSpan> spans = Spans(player, num);
		PosterStyle.Draw(canvas, spans, player.Position, player.Accent, w, h, $"{player.Snapshot?.TrackId}:{num}", ((object)player.Snapshot == null) ? 0f : (NowPlayingCard.Height(h) + h * 0.05f + 24f));
		TrackSnapshot snapshot = player.Snapshot;
		if ((object)snapshot != null)
		{
			NowPlayingCard.Draw(canvas, player.Cover, snapshot.Title, snapshot.Artist, snapshot.DurationSec, w, h);
		}
	}

	private static void Stack(SKCanvas canvas, Player player, float w, float h)
	{
		List<LyricLine> lines = player.Lines;
		int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		List<WordSpan> list = Spans(player, idx);
		double position = player.Position;
		float num = 60.9f;
		float num2 = (float)list.Count * num;
		float num3 = h * 0.5f - num2 / 2f;
		for (int num4 = 0; num4 < list.Count; num4++)
		{
			double num5 = Gfx.Prog(list[num4], position);
			int num6;
			float num7;
			if (num5 > 0.0)
			{
				num6 = ((num5 < 1.0) ? 1 : 0);
				if (num6 != 0)
				{
					num7 = 51.24f;
					goto IL_0094;
				}
			}
			else
			{
				num6 = 0;
			}
			num7 = 42f;
			goto IL_0094;
			IL_0094:
			float size = num7;
			SKColor color = ((num6 != 0) ? player.Accent : ((num5 >= 1.0) ? SKColors.White : new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 64)));
			if (num6 != 0)
			{
				float num8 = Gfx.Measure(list[num4].Text, Gfx.Bold, size);
				var (num9, num10) = Gfx.Metrics(Gfx.Bold, size);
				using SKPaint paint = new SKPaint
				{
					Color = player.Accent.WithAlpha(150),
					MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, Soft.Cap(14f))
				};
				using SKFont font = new SKFont(Gfx.Bold, size);
				Glyphs.Draw(canvas, list[num4].Text, w / 2f - num8 / 2f, num3 + num / 2f - (num9 + num10) / 2f, Gfx.Bold, size, player.Accent.WithAlpha(150));
			}
			Gfx.CentreLine(canvas, list[num4].Text, w / 2f, num3 + num / 2f, Gfx.Bold, size, color);
			num3 += num;
		}
	}

	private static void Urdu(SKCanvas canvas, Player player, float w, float h, double time)
	{
		List<LyricLine> lines = player.Lines;
		int num = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		string text = lines[num].Text;
		if (!text.Any((char c) => c >= '\u0600' && c <= 'ۿ'))
		{
			Aurora(canvas, player, w, h, time, withLines: true);
			return;
		}
		if (PaintBg)
		{
			int saved = Pass;
			Pass = 1;
			Aurora(canvas, player, w, h, time, withLines: false);
			Pass = saved;
		}
		if (!PaintFg)
		{
			return;
		}
		SKTypeface sKTypeface = SKTypeface.FromFamilyName("Noto Nastaliq Urdu") ?? Glyphs.Arabic;
		float num2 = Glyphs.Measure(text, sKTypeface, 57f);
		float num3 = w / 2f - num2 / 2f;
		double position = player.Position;
		double start = lines[num].Start;
		double num4 = ((num + 1 < lines.Count) ? lines[num + 1].Start : Math.Max(start + 4.0, player.Snapshot?.DurationSec ?? (start + 4.0)));
		double num5 = Math.Clamp((position - start) / Math.Max(num4 - start, 0.1), 0.0, 1.0);
		Glyphs.Draw(canvas, text, num3, h * 0.52f, sKTypeface, 57f, SKColors.White);
		if (num5 > 0.0)
		{
			canvas.Save();
			canvas.ClipRect(new SKRect(num3 + num2 * (1f - (float)num5), 0f, num3 + num2, h));
			Glyphs.Draw(canvas, text, num3, h * 0.52f, sKTypeface, 57f, player.Accent2);
			canvas.Restore();
		}
	}

	private static void Ship(SKCanvas canvas, Player player, float w, float h)
	{
		Player player2 = player;
		SKCanvas canvas2 = canvas;
		canvas2.Save();
		canvas2.RotateDegrees(-4f, w / 2f, h / 2f);
		List<LyricLine> lines = player2.Lines;
		int idx = Math.Clamp(player2.CurrentLineIndex, 0, lines.Count - 1);
		double pos = player2.Position;
		Row(idx - 1, h * 0.3f, 40f, 60);
		Row(idx, h * 0.52f, 54f, 78);
		Row(idx + 1, h * 0.74f, 40f, 60);
		canvas2.Restore();
		void Row(int li, float cy, float size, byte ghostAlpha)
		{
			if (li >= 0 && li < lines.Count)
			{
				List<WordSpan> list = Spans(player2, li);
				float num = w * 0.09f;
				float num2 = Gfx.Measure(" ", Gfx.Bold, size);
				(float Ascent, float Descent) tuple = Gfx.Metrics(Gfx.Bold, size);
				float item = tuple.Ascent;
				float item2 = tuple.Descent;
				float num3 = cy - (item + item2) / 2f;
				for (int i = 0; i < list.Count; i++)
				{
					float num4 = Gfx.Measure(list[i].Text, Gfx.Bold, size);
					double num5 = ((li < idx) ? 1.0 : ((li > idx) ? 0.0 : Gfx.Prog(list[i], pos)));
					if (li == idx && num5 > 0.0 && num5 < 1.0)
					{
						using SKPaint paint = new SKPaint
						{
							Color = SKColors.White,
							IsAntialias = true
						};
						canvas2.DrawRoundRect(new SKRect(num - 10f, num3 + item - 8f, num + num4 + 10f, num3 + item2 + 8f), 12f, 12f, paint);
						Gfx.Text(canvas2, list[i].Text, num, num3, Gfx.Bold, size, SKColors.Black);
					}
					else
					{
						byte alpha = ((num5 >= 1.0) ? byte.MaxValue : ghostAlpha);
						Gfx.Text(canvas2, list[i].Text, num, num3, Gfx.Bold, size, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, alpha));
					}
					num += num4 + num2;
				}
			}
		}
	}

	private static void Branches(SKCanvas canvas, Player player, float w, float h)
	{
		List<LyricLine> lines = player.Lines;
		int num = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		List<WordSpan> list = Spans(player, num);
		double position = player.Position;
		int num2 = (int)(lines[num].Start * 10.0) % 40 - 20;
		float x0 = w * 0.5f;
		float y0 = h * 0.88f;
		float cxp = w * (0.5f + (float)num2 / 100f);
		float cyp = h * 0.55f;
		float x1 = w * (0.5f - (float)num2 / 130f);
		float y1 = h * 0.24f;
		using (SKPath sKPath = new SKPath())
		{
			sKPath.MoveTo(x0, y0);
			sKPath.QuadTo(cxp, cyp, x1, y1);
			using SKPaint paint = new SKPaint
			{
				Color = new SKColor(122, 86, 52),
				StrokeWidth = 5f,
				Style = SKPaintStyle.Stroke,
				IsAntialias = true
			};
			canvas.DrawPath(sKPath, paint);
		}
		(float Ascent, float Descent) tuple = Gfx.Metrics(Gfx.Bold, 33f);
		float item = tuple.Ascent;
		float item2 = tuple.Descent;
		for (int i = 0; i < list.Count; i++)
		{
			SKPoint c = PointAt((list.Count <= 1) ? 0.5 : (((double)i + 0.5) / (double)list.Count));
			double num3 = Gfx.Prog(list[i], position);
			using (SKPaint paint2 = new SKPaint
			{
				Color = ((num3 > 0.0) ? player.Accent : new SKColor(120, 118, 120)),
				IsAntialias = true
			})
			{
				canvas.DrawCircle(c, (num3 > 0.0 && num3 < 1.0) ? 8f : 5.5f, paint2);
			}
			float num4 = Gfx.Measure(list[i].Text, Gfx.Bold, 33f);
			bool flag = i % 2 == 0;
			float x2 = c.X + (flag ? 12f : (-12f - num4));
			float num5 = c.Y + (float)(flag ? (-18) : 30);
			Gfx.Text(canvas, list[i].Text, x2, num5 - (item + item2) / 2f, Gfx.Bold, 33f, (num3 >= 1.0) ? SKColors.White : new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 110));
		}
		SKPoint PointAt(double t)
		{
			return new SKPoint((float)((1.0 - t) * (1.0 - t) * (double)x0 + 2.0 * (1.0 - t) * t * (double)cxp + t * t * (double)x1), (float)((1.0 - t) * (1.0 - t) * (double)y0 + 2.0 * (1.0 - t) * t * (double)cyp + t * t * (double)y1));
		}
	}

	private static void Web(SKCanvas canvas, Player player, float w, float h)
	{
		float num = w / 2f;
		float num2 = h / 2f;
		float num3 = Math.Min(w, h) * 0.44f;
		using (SKPaint paint = new SKPaint
		{
			Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 52),
			StrokeWidth = 1.2f,
			Style = SKPaintStyle.Stroke,
			IsAntialias = true
		})
		{
			for (int i = 0; i < 8; i++)
			{
				double num4 = (double)i * Math.PI / 4.0;
				canvas.DrawLine(num, num2, num + (float)Math.Cos(num4) * num3, num2 + (float)Math.Sin(num4) * num3, paint);
			}
			float[] array = new float[3] { 0.36f, 0.68f, 1f };
			foreach (float num5 in array)
			{
				using SKPath sKPath = new SKPath();
				for (int k = 0; k <= 8; k++)
				{
					double num6 = (double)k * Math.PI / 4.0 + 0.39;
					float num7 = 1f - 0.16f * ((k % 2 == 0) ? 1f : 0.4f);
					float x = num + (float)Math.Cos(num6) * num3 * num5 * num7;
					float y = num2 + (float)Math.Sin(num6) * num3 * num5 * num7;
					if (k == 0)
					{
						sKPath.MoveTo(x, y);
					}
					else
					{
						sKPath.LineTo(x, y);
					}
				}
				canvas.DrawPath(sKPath, paint);
			}
		}
		List<LyricLine> lines = player.Lines;
		int idx = Math.Clamp(player.CurrentLineIndex, 0, lines.Count - 1);
		List<WordSpan> list = Spans(player, idx);
		double position = player.Position;
		for (int l = 0; l < list.Count; l++)
		{
			double num8 = (double)l * 0.92;
			float num9 = 44f + (float)l * (num3 - 60f) / (float)Math.Max(list.Count, 1);
			float num10 = num + (float)Math.Cos(num8) * num9;
			float num11 = num2 + (float)Math.Sin(num8) * num9;
			double num12 = Gfx.Prog(list[l], position);
			float num13 = Gfx.Measure(list[l].Text, Gfx.Bold, 31f);
			(float Ascent, float Descent) tuple = Gfx.Metrics(Gfx.Bold, 31f);
			float item = tuple.Ascent;
			float item2 = tuple.Descent;
			SKColor color = ((num12 >= 1.0) ? SKColors.White : ((num12 > 0.0) ? player.Accent : new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 96)));
			Gfx.Text(canvas, list[l].Text, num10 - num13 / 2f, num11 - (item + item2) / 2f, Gfx.Bold, 31f, color);
		}
	}
}
