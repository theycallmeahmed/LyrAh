using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using SkiaSharp;

namespace LyrAh;

public sealed class RimView : Control
{
	private readonly Player _player;

	private readonly Config _cfg;

	private readonly BeatEngine _beat;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private int _lastLine = -2;

	private int _lastWord = -2;

	private double _pulse;

	private double _level = 0.5;

	public RimView(Player player, Config cfg, BeatEngine beat)
	{
		_player = player;
		_cfg = cfg;
		_beat = beat;
	}

	public override void Render(DrawingContext context)
	{
		context.Custom(new SkiaOp(base.Bounds, DrawSkia));
	}

	private void DrawSkia(SKCanvas canvas)
	{
		SKCanvas canvas2 = canvas;
		float num = (float)base.Bounds.Width;
		float num2 = (float)base.Bounds.Height;
		if (num < 10f || num2 < 10f)
		{
			return;
		}
		canvas2.Clear(SKColors.Transparent);
		bool num3 = _player.Snapshot?.Playing ?? false;
		if (_player.CurrentLineIndex != _lastLine)
		{
			_lastLine = _player.CurrentLineIndex;
			_lastWord = -2;
			_pulse = 1.0;
		}
		int num4 = CurrentWordIndex();
		if (num4 != _lastWord)
		{
			_lastWord = num4;
			if (num4 >= 0)
			{
				_pulse = Math.Max(_pulse, 0.55);
			}
		}
		_pulse *= 0.93;
		double pulse = _beat.Pulse;
		double bassLevel = _beat.BassLevel;
		double num5 = (num3 ? Math.Clamp(0.34 + 0.26 * _pulse + 0.52 * pulse + 0.3 * bassLevel, 0.0, 1.12) : 0.16);
		_level += (num5 - _level) * 0.09;
		if (_level <= 0.02)
		{
			return;
		}
		byte alpha = (byte)(255.0 * Math.Clamp(_level, 0.0, 1.0));
		SKColor[] edgeColors = _player.EdgeColors;
		float num6 = Math.Min(num, num2);
		float num7 = Math.Max(10f, (float)((double)(num6 * 0.016f) * _cfg.RimThickness * (1.0 + pulse * 0.3)));
		float num8 = Math.Max(28f, (float)((double)(num6 * 0.075f) * _cfg.RimGlow));
		using (SKPaint paint = new SKPaint
		{
			ImageFilter = SKImageFilter.CreateBlur(num8, num8)
		})
		{
			canvas2.SaveLayer(paint);
			Edge(new SKRect(0f, 0f, num, num7 * 2.6f), edgeColors[0]);
			Edge(new SKRect(num - num7 * 2.6f, 0f, num, num2), edgeColors[1]);
			Edge(new SKRect(0f, num2 - num7 * 2.6f, num, num2), edgeColors[2]);
			Edge(new SKRect(0f, 0f, num7 * 2.6f, num2), edgeColors[3]);
			float num9 = num7 * 7f;
			EdgeSoft(new SKRect(0f, 0f, num, num9), edgeColors[0]);
			EdgeSoft(new SKRect(num - num9, 0f, num, num2), edgeColors[1]);
			EdgeSoft(new SKRect(0f, num2 - num9, num, num2), edgeColors[2]);
			EdgeSoft(new SKRect(0f, 0f, num9, num2), edgeColors[3]);
			canvas2.Restore();
		}
		SKPaint line = new SKPaint
		{
			Style = SKPaintStyle.Stroke,
			StrokeWidth = 2.2f,
			Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(120.0 * Math.Clamp(_level, 0.0, 1.0))),
			IsAntialias = true
		};
		try
		{
			Line(new SKPoint(0f, 1f), new SKPoint(num, 1f), edgeColors[0]);
			Line(new SKPoint(num - 1f, 0f), new SKPoint(num - 1f, num2), edgeColors[1]);
			Line(new SKPoint(0f, num2 - 1f), new SKPoint(num, num2 - 1f), edgeColors[2]);
			Line(new SKPoint(1f, 0f), new SKPoint(1f, num2), edgeColors[3]);
		}
		finally
		{
			if (line != null)
			{
				((IDisposable)line).Dispose();
			}
		}
		_ = _clock;
		void Edge(SKRect rect, SKColor color)
		{
			using SKPaint paint3 = new SKPaint
			{
				Color = color.WithAlpha(alpha),
				IsAntialias = true
			};
			canvas2.DrawRect(rect, paint3);
		}
		void EdgeSoft(SKRect rect, SKColor color)
		{
			using SKPaint paint2 = new SKPaint
			{
				Color = color.WithAlpha((byte)((double)(int)alpha * 0.4)),
				IsAntialias = true
			};
			canvas2.DrawRect(rect, paint2);
		}
		void Line(SKPoint a, SKPoint b, SKColor color)
		{
			line.Color = color.WithAlpha((byte)(170.0 * Math.Clamp(_level, 0.0, 1.0)));
			canvas2.DrawLine(a, b, line);
		}
	}

	private int CurrentWordIndex()
	{
		List<LyricLine> lines = _player.Lines;
		int currentLineIndex = _player.CurrentLineIndex;
		if (lines == null || currentLineIndex < 0 || currentLineIndex >= lines.Count)
		{
			return -1;
		}
		List<WordSpan> list = _player.SpansFor(currentLineIndex);
		double position = _player.Position;
		for (int i = 0; i < list.Count; i++)
		{
			if (position >= list[i].Start && position <= list[i].End)
			{
				return i;
			}
		}
		return -1;
	}
}
