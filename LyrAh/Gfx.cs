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
}
