using System;
using System.Collections.Generic;
using SkiaSharp;

namespace LyrAh;

internal static class ShatterBackdrop
{
	private static readonly (float X, float Y)[] Seeds = MakeSeeds();

	private static (float X, float Y)[] MakeSeeds()
	{
		Random random = new Random(41);
		List<(float, float)> list = new List<(float, float)>();
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				float item = ((float)j + 0.5f) / 4f + (float)(random.NextDouble() - 0.5) * 0.16f;
				float item2 = ((float)i + 0.5f) / 3f + (float)(random.NextDouble() - 0.5) * 0.16f;
				list.Add((item, item2));
			}
		}
		return list.ToArray();
	}

	public static void Draw(SKCanvas canvas, SKBitmap? cover, SKBitmap? prevCover, double coverFade, SKColor accent, SKColor accent2, float w, float h, double time)
	{
		canvas.DrawRect(new SKRect(0f, 0f, w, h), new SKPaint
		{
			Color = new SKColor(5, 5, 10)
		});
		if (cover == null)
		{
			Blob(canvas, w * (0.3f + 0.04f * (float)Math.Sin(time * 0.05)), h * 0.35f, Math.Min(w, h) * 0.6f, accent.WithAlpha(48));
			Blob(canvas, w * 0.75f, h * (0.68f + 0.04f * (float)Math.Cos(time * 0.04)), Math.Min(w, h) * 0.55f, accent2.WithAlpha(40));
			return;
		}
		if (prevCover != null && prevCover != cover && coverFade < 1.0)
		{
			DrawCells(canvas, prevCover, w, h, time);
			using SKPaint paint = new SKPaint
			{
				Color = SKColors.White.WithAlpha((byte)(255.0 * Math.Clamp(coverFade, 0.0, 1.0)))
			};
			canvas.SaveLayer(paint);
			DrawCells(canvas, cover, w, h, time);
			canvas.Restore();
		}
		else
		{
			DrawCells(canvas, cover, w, h, time);
		}
		using (SKPaint paint2 = new SKPaint
		{
			Color = accent.WithAlpha(40),
			BlendMode = SKBlendMode.Color
		})
		{
			canvas.DrawRect(new SKRect(0f, 0f, w, h), paint2);
		}
		using SKPaint sKPaint = new SKPaint();
		sKPaint.Shader = SKShader.CreateRadialGradient(new SKPoint(w / 2f, h / 2f), Math.Max(w, h) * 0.72f, new SKColor[2]
		{
			new SKColor(0, 0, 0, 0),
			new SKColor(0, 0, 0, 96)
		}, SKShaderTileMode.Clamp);
		canvas.DrawRect(new SKRect(0f, 0f, w, h), sKPaint);
	}

	private static void DrawCells(SKCanvas canvas, SKBitmap cover, float w, float h, double time)
	{
		SKPoint[] array = new SKPoint[Seeds.Length];
		for (int i = 0; i < Seeds.Length; i++)
		{
			array[i] = new SKPoint(Seeds[i].X * w, Seeds[i].Y * h);
		}
		float num = Math.Max(w / (float)cover.Width, h / (float)cover.Height) * 1.12f;
		float num2 = (float)cover.Width * num;
		float num3 = (float)cover.Height * num;
		float num4 = (w - num2) / 2f;
		float num5 = (h - num3) / 2f;
		using SKPaint paint = new SKPaint
		{
			FilterQuality = SKFilterQuality.Medium
		};
		using SKPaint paint2 = new SKPaint
		{
			Color = new SKColor(0, 0, 0, 84),
			StrokeWidth = 2f,
			Style = SKPaintStyle.Stroke,
			IsAntialias = true
		};
		for (int j = 0; j < array.Length; j++)
		{
			List<SKPoint> list = VoronoiCell(array, j, w, h);
			if (list.Count < 3)
			{
				continue;
			}
			using SKPath sKPath = new SKPath();
			sKPath.MoveTo(list[0]);
			for (int k = 1; k < list.Count; k++)
			{
				sKPath.LineTo(list[k]);
			}
			sKPath.Close();
			double num6 = (double)j * 1.7;
			float num7 = (float)Math.Sin(time * 0.05 + num6) * w * 0.01f + (float)Math.Sin((double)j * 12.9898) * w * 0.03f;
			float num8 = (float)Math.Cos(time * 0.04 + num6 * 1.3) * h * 0.01f + (float)Math.Cos((double)j * 78.233) * h * 0.03f;
			canvas.Save();
			canvas.ClipPath(sKPath, SKClipOperation.Intersect, antialias: true);
			canvas.DrawImage(Covers.Of(cover), new SKRect(num4 + num7, num5 + num8, num4 + num7 + num2, num5 + num8 + num3), paint);
			canvas.Restore();
			canvas.DrawPath(sKPath, paint2);
		}
	}

	private static List<SKPoint> VoronoiCell(SKPoint[] pts, int i, float w, float h)
	{
		List<SKPoint> list = new List<SKPoint>
		{
			new SKPoint(0f, 0f),
			new SKPoint(w, 0f),
			new SKPoint(w, h),
			new SKPoint(0f, h)
		};
		SKPoint sKPoint = pts[i];
		for (int j = 0; j < pts.Length; j++)
		{
			if (list.Count <= 0)
			{
				break;
			}
			if (j == i)
			{
				continue;
			}
			SKPoint sKPoint2 = pts[j];
			float num = (sKPoint.X + sKPoint2.X) / 2f;
			float num2 = (sKPoint.Y + sKPoint2.Y) / 2f;
			float num3 = sKPoint2.X - sKPoint.X;
			float num4 = sKPoint2.Y - sKPoint.Y;
			List<SKPoint> list2 = new List<SKPoint>();
			for (int k = 0; k < list.Count; k++)
			{
				SKPoint item = list[k];
				SKPoint sKPoint3 = list[(k + 1) % list.Count];
				float num5 = (item.X - num) * num3 + (item.Y - num2) * num4;
				float num6 = (sKPoint3.X - num) * num3 + (sKPoint3.Y - num2) * num4;
				if (num5 <= 0f)
				{
					list2.Add(item);
				}
				if ((num5 < 0f && num6 > 0f) || (num5 > 0f && num6 < 0f))
				{
					float num7 = num5 / (num5 - num6);
					list2.Add(new SKPoint(item.X + (sKPoint3.X - item.X) * num7, item.Y + (sKPoint3.Y - item.Y) * num7));
				}
			}
			list = list2;
		}
		return list;
	}

	private static void Blob(SKCanvas canvas, float cx, float cy, float r, SKColor color)
	{
		using SKPaint paint = new SKPaint
		{
			Color = color,
			MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, r * 0.55f)
		};
		canvas.DrawCircle(cx, cy, r * 0.5f, paint);
	}
}
