using System;
using System.Collections.Generic;
using System.Diagnostics;
using SkiaSharp;

namespace LyrAh;

internal static class PosterStyle
{
	private sealed record Layout(float[] Cx, float[] Ws, float[] Ss, float Y0, float RowH);

	private static readonly Stopwatch Sw = Stopwatch.StartNew();

	private static SKRect _bar;

	private static bool _barInit;

	private static string _barLineKey = "";

	private static string _curKey = "";

	private static string _prevKey = "";

	private static IReadOnlyList<WordSpan>? _lastSpans;

	private static IReadOnlyList<WordSpan>? _prevSpans;

	private static double _switchAt = -10.0;

	public static void Draw(SKCanvas canvas, IReadOnlyList<WordSpan> spans, double pos, SKColor accent, float w, float h, string lineKey, float topInset = 0f)
	{
		if (spans.Count == 0)
		{
			return;
		}
		double totalSeconds = Sw.Elapsed.TotalSeconds;
		if (lineKey != _curKey)
		{
			if (_lastSpans != null && _curKey.Length > 0)
			{
				_prevSpans = _lastSpans;
				_prevKey = _curKey;
			}
			_switchAt = totalSeconds;
			_curKey = lineKey;
		}
		_lastSpans = spans;
		double num = Math.Clamp((totalSeconds - _switchAt) / 0.45, 0.0, 1.0);
		if (_prevSpans != null && num < 1.0)
		{
			double num2 = num * num;
			DrawStack(canvas, _prevSpans, pos, accent, w, h, _prevKey, topInset, 1.0 - num2, (float)((double)((0f - h) * 0.012f) * num2), drawBar: false);
			double num3 = Gfx.Standard(num);
			DrawStack(canvas, spans, pos, accent, w, h, lineKey, topInset, num3, (float)((1.0 - num3) * (double)h * 0.01899999938905239), drawBar: true);
		}
		else
		{
			_prevSpans = null;
			DrawStack(canvas, spans, pos, accent, w, h, lineKey, topInset, 1.0, 0f, drawBar: true);
		}
	}

	private static Layout ComputeLayout(IReadOnlyList<WordSpan> spans, float w, float h, string seedKey, float topInset)
	{
		float num = Math.Clamp(h * 0.092f, 38f, 128f);
		float num2 = num * 1.38f;
		float num3 = topInset + h * 0.04f;
		float num4 = h * 0.97f - num3;
		if (num2 * (float)spans.Count > num4)
		{
			float num5 = num4 / (num2 * (float)spans.Count);
			num *= num5;
			num2 *= num5;
		}
		float y = num3 + (num4 - num2 * (float)spans.Count) / 2f;
		double num6 = 0.0;
		for (int i = 0; i < spans.Count; i++)
		{
			num6 += Math.Max(spans[i].End - spans[i].Start, 0.05);
		}
		num6 /= (double)spans.Count;
		float[] array = new float[spans.Count];
		float[] array2 = new float[spans.Count];
		float[] array3 = new float[spans.Count];
		uint num7 = (uint)((seedKey.GetHashCode() & 0x7FFFFFFF) * -1640531535);
		for (int j = 0; j < spans.Count; j++)
		{
			double num8 = Math.Max(spans[j].End - spans[j].Start, 0.05);
			double num9 = Math.Clamp(0.62 + 0.38 * (num8 / num6), 0.6, 1.15);
			float num10 = (float)((double)num * num9);
			float num11 = w * 0.78f;
			float num12 = Gfx.Measure(spans[j].Text, Gfx.Bold, num10);
			if (num12 > num11)
			{
				num10 *= num11 / num12;
				num12 = num11;
			}
			float num13 = (float)((uint)(((int)num7 + j * 7919) * 1664525 + 1013904223 >>> 8) % 1000u) / 1000f - 0.5f;
			array[j] = w / 2f + num13 * w * 0.016f;
			array2[j] = num12;
			array3[j] = num10;
		}
		return new Layout(array, array2, array3, y, num2);
	}

	private static void DrawStack(SKCanvas canvas, IReadOnlyList<WordSpan> spans, double pos, SKColor accent, float w, float h, string lineKey, float topInset, double alphaMul, float yOff, bool drawBar)
	{
		Layout layout = ComputeLayout(spans, w, h, lineKey, topInset);
		float[] cx = layout.Cx;
		float[] ws = layout.Ws;
		float[] ss = layout.Ss;
		float y = layout.Y0;
		float rowH = layout.RowH;
		float num = y;
		float[] array = ss;
		float[] array2 = ws;
		float[] array3 = cx;
		int num2 = -1;
		for (int i = 0; i < spans.Count; i++)
		{
			if (pos >= spans[i].Start && pos < spans[i].End)
			{
				num2 = i;
				break;
			}
		}
		if (num2 < 0)
		{
			for (int num3 = spans.Count - 1; num3 >= 0; num3--)
			{
				if (pos >= spans[num3].End)
				{
					num2 = num3;
					break;
				}
			}
		}
		if (num2 >= 0 && drawBar)
		{
			double t = Math.Clamp((pos - spans[num2].Start) / 0.35, 0.0, 1.0);
			float num4 = (float)(0.97 + 0.03 * Gfx.Standard(t));
			if (num4 != 1f)
			{
				float num5 = array[num2] * num4;
				float num6 = Gfx.Measure(spans[num2].Text, Gfx.Bold, num5);
				float num7 = w * 0.82f;
				if (num6 > num7)
				{
					num5 *= num7 / num6;
					num6 = num7;
				}
				array[num2] = num5;
				array2[num2] = num6;
			}
		}
		if (num2 >= 0 && drawBar)
		{
			float num8 = array[num2] * 0.22f;
			float num9 = num + rowH * ((float)num2 + 0.5f) + yOff;
			SKRect bar = new SKRect(array3[num2] - array2[num2] / 2f - num8, num9 - array[num2] * 0.62f, array3[num2] + array2[num2] / 2f + num8, num9 + array[num2] * 0.62f);
			if (!_barInit || _barLineKey != lineKey)
			{
				_bar = bar;
				_barInit = true;
				_barLineKey = lineKey;
			}
			else
			{
				_bar = new SKRect(_bar.Left + (bar.Left - _bar.Left) * 0.38f, _bar.Top + (bar.Top - _bar.Top) * 0.38f, _bar.Right + (bar.Right - _bar.Right) * 0.38f, _bar.Bottom + (bar.Bottom - _bar.Bottom) * 0.38f);
			}
			using SKPaint paint = new SKPaint
			{
				Color = accent.WithAlpha((byte)(255.0 * alphaMul)),
				IsAntialias = true
			};
			canvas.DrawRoundRect(_bar, 6f, 6f, paint);
		}
		for (int j = 0; j < spans.Count; j++)
		{
			double num10 = Gfx.Prog(spans[j], pos);
			float num11 = num + rowH * ((float)j + 0.5f) + yOff;
			(float Ascent, float Descent) tuple = Gfx.Metrics(Gfx.Bold, array[j]);
			float item = tuple.Ascent;
			float item2 = tuple.Descent;
			float baseline = num11 - (item + item2) / 2f;
			SKColor sKColor = ((j == num2 && drawBar) ? SKColors.White : ((num10 >= 1.0) ? new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 228) : new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 118)));
			sKColor = sKColor.WithAlpha((byte)((double)(int)sKColor.Alpha * alphaMul));
			Gfx.Text(canvas, spans[j].Text, array3[j] - array2[j] / 2f, baseline, Gfx.Bold, array[j], sKColor);
			string text = IconMap.For(spans[j].Text);
			if (text != null && num10 > 0.0)
			{
				float size = array[j] * 0.52f;
				var (num12, num13) = Gfx.Metrics(Gfx.Emoji, size);
				Gfx.Text(canvas, text, array3[j] + array2[j] / 2f + array[j] * 0.3f, num11 - (num12 + num13) / 2f, Gfx.Emoji, size, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(235.0 * alphaMul)));
			}
		}
	}
}
