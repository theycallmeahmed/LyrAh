using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace LyrAh;

internal static class Gfx
{
	public static class Theme
	{
		public static bool MatchCover = true;

		public static SKColor? Lyric;

		public static SKColor? Highlight;

		public static SKColor? Secondary;

		public static void Load(Config cfg)
		{
			MatchCover = cfg.MatchCover;
			Lyric = Parse(cfg.ColorLyric);
			Highlight = Parse(cfg.ColorHighlight);
			Secondary = Parse(cfg.ColorSecondary);
		}

		private static SKColor? Parse(string hex)
		{
			if (string.IsNullOrWhiteSpace(hex))
			{
				return null;
			}
			try
			{
				return SKColor.Parse(hex);
			}
			catch
			{
				return null;
			}
		}
	}

	public static readonly string[] FontFamilies = new string[9] { "Inter", "Segoe UI", "Arial", "Georgia", "Trebuchet MS", "Verdana", "Tahoma", "Times New Roman", "Consolas" };

	// FromFamilyName never returns null: a missing family silently becomes the system default,
	// so "Cascadia Code" could draw code in a proportional face. Both are bundled instead.
	public static SKTypeface Serif => Looks.Serif;

	public static SKTypeface Mono => Looks.Mono;

	public static readonly SKTypeface Emoji = SKTypeface.FromFamilyName("Segoe UI Emoji")
		?? SKTypeface.FromFamilyName("Noto Color Emoji")
		?? SKTypeface.Default;

	/// <summary>Lyric faces: the user's font when one is chosen, otherwise the bundled Inter.</summary>
	public static SKTypeface Bold { get; private set; } = Looks.Display;

	public static SKTypeface Regular { get; private set; } = Looks.Body;

	public static void SetFont(string? family)
	{
		Bold = Looks.Display;
		Regular = Looks.Body;
		if (string.IsNullOrWhiteSpace(family) || family == "Inter") return;
		SKTypeface? bold = SKTypeface.FromFamilyName(family, SKFontStyle.Bold);
		// an uninstalled family comes back as the system default: keep Inter instead
		if (bold == null || !string.Equals(bold.FamilyName, family, StringComparison.OrdinalIgnoreCase)) return;
		Bold = bold;
		Regular = SKTypeface.FromFamilyName(family, SKFontStyle.Normal) ?? Looks.Body;
	}

	public static float Measure(string text, SKTypeface face, float size) => Glyphs.Measure(text, face, size);

	public static (float Ascent, float Descent) Metrics(SKTypeface face, float size) => Glyphs.Metrics(face, size);

	public static void Text(SKCanvas canvas, string text, float x, float baseline, SKTypeface face, float size, SKColor color, SKPaint? extra = null)
	{
		Glyphs.Draw(canvas, text, x, baseline, face, size, color);
	}

	public static double Prog(WordSpan span, double pos)
	{
		if (!(pos < span.Start))
		{
			if (!(pos > span.End))
			{
				return (pos - span.Start) / Math.Max(span.End - span.Start, 0.01);
			}
			return 1.0;
		}
		return 0.0;
	}

	public static double Bezier(double x1, double y1, double x2, double y2, double t)
	{
		if (t <= 0.0)
		{
			return 0.0;
		}
		if (t >= 1.0)
		{
			return 1.0;
		}
		double num = t;
		for (int i = 0; i < 5; i++)
		{
			double num2 = Cx(num) - t;
			if (Math.Abs(num2) < 0.0001)
			{
				return Cy(num);
			}
			double num3 = Dx(num);
			if (Math.Abs(num3) < 0.0001)
			{
				break;
			}
			num -= num2 / num3;
		}
		double num4 = 0.0;
		double num5 = 1.0;
		num = t;
		while (num5 - num4 > 0.0001)
		{
			if (Cx(num) < t)
			{
				num4 = num;
			}
			else
			{
				num5 = num;
			}
			num = (num4 + num5) / 2.0;
		}
		return Cy(num);
		double Cx(double u)
		{
			return 3.0 * x1 * u * (1.0 - u) * (1.0 - u) + 3.0 * x2 * u * u * (1.0 - u) + u * u * u;
		}
		double Cy(double u)
		{
			return 3.0 * y1 * u * (1.0 - u) * (1.0 - u) + 3.0 * y2 * u * u * (1.0 - u) + u * u * u;
		}
		double Dx(double u)
		{
			return 3.0 * x1 * (1.0 - u) * (1.0 - 3.0 * u) + 3.0 * x2 * u * (2.0 - 3.0 * u) + 3.0 * u * u;
		}
	}

	public static double Standard(double t)
	{
		return Bezier(0.4, 0.0, 0.2, 1.0, t);
	}

	public static void KaraokeLine(SKCanvas canvas, IReadOnlyList<WordSpan> spans, double pos, float cx, float cy, SKTypeface face, float size, SKColor sung, SKColor unsung, bool icons = false, float maxW = 0f)
	{
		SKTypeface face2 = face;
		if (spans.Count == 0)
		{
			return;
		}
		if (!Theme.MatchCover)
		{
			SKColor? lyric = Theme.Lyric;
			if (lyric.HasValue)
			{
				SKColor valueOrDefault = lyric.GetValueOrDefault();
				unsung = valueOrDefault;
			}
			lyric = Theme.Highlight;
			if (lyric.HasValue)
			{
				SKColor valueOrDefault2 = lyric.GetValueOrDefault();
				sung = valueOrDefault2;
			}
		}
		float[] array = spans.Select((WordSpan s) => Measure(s.Text, face2, size)).ToArray();
		float num = Measure(" ", face2, size);
		float num2 = array.Sum() + num * (float)(spans.Count - 1);
		if (maxW > 0f && num2 > maxW)
		{
			float num3 = maxW / num2;
			size *= num3;
			array = spans.Select((WordSpan s) => Measure(s.Text, face2, size)).ToArray();
			num = Measure(" ", face2, size);
			num2 = array.Sum() + num * (float)(spans.Count - 1);
		}
		float num4 = cx - num2 / 2f;
		(float Ascent, float Descent) tuple = Metrics(face2, size);
		float item = tuple.Ascent;
		float item2 = tuple.Descent;
		float num5 = cy - (item + item2) / 2f;
		for (int i = 0; i < spans.Count; i++)
		{
			double num6 = Prog(spans[i], pos);
			Text(canvas, spans[i].Text, num4, num5, face2, size, unsung);
			if (num6 > 0.0)
			{
				canvas.Save();
				canvas.ClipRect(new SKRect(num4, 0f, num4 + array[i] * (float)num6, 100000f));
				Text(canvas, spans[i].Text, num4, num5, face2, size, sung);
				canvas.Restore();
			}
			if (icons)
			{
				string text = IconMap.For(spans[i].Text);
				if (text != null)
				{
					float size2 = size * 0.52f;
					float num7 = Measure(text, Emoji, size2);
					var (num8, num9) = Metrics(Emoji, size2);
					Text(canvas, text, num4 + array[i] / 2f - num7 / 2f, num5 - size * 0.95f - (num8 + num9) / 2f, Emoji, size2, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)((num6 > 0.0) ? 235u : 110u)));
				}
			}
			num4 += array[i] + num;
		}
	}

	public static void CentreLine(SKCanvas canvas, string text, float cx, float cy, SKTypeface face, float size, SKColor color)
	{
		float num = Measure(text, face, size);
		var (num2, num3) = Metrics(face, size);
		Text(canvas, text, cx - num / 2f, cy - (num2 + num3) / 2f, face, size, color);
	}
}
