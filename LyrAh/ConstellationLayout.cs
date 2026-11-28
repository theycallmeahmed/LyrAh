using System;
using SkiaSharp;

namespace LyrAh;

internal static class ConstellationLayout
{
	public static SKPoint[] Place(float[] widths, float[] heights, float w, float h, uint seedBase)
	{
		float[] widths2 = widths;
		float[] heights2 = heights;
		int num = widths2.Length;
		SKPoint[] pts = new SKPoint[num];
		float num2 = h * 0.52f;
		float num3 = Math.Max(12f, w * 0.016f);
		float num4 = Math.Max(10f, h * 0.02f);
		for (int j = 0; j < num; j++)
		{
			uint state2 = seedBase + (uint)(j * 7919);
			float num5 = ((num == 1) ? 0.5f : ((float)j / (float)(num - 1)));
			float num6 = (float)(NextRand(ref state2) % 1000) / 1000f - 0.5f;
			float num7 = (float)(NextRand(ref state2) % 1000) / 1000f - 0.5f;
			pts[j] = new SKPoint(w * (0.13f + 0.74f * num5) + num6 * w * 0.045f, num2 + num7 * h * 0.36f);
		}
		for (int k = 0; k < 80; k++)
		{
			for (int l = 0; l < num; l++)
			{
				Clamp(l);
			}
			bool flag = false;
			for (int m = 0; m < num; m++)
			{
				for (int n = m + 1; n < num; n++)
				{
					float num8 = pts[n].X - pts[m].X;
					float num9 = pts[n].Y - pts[m].Y;
					float num10 = (widths2[m] + widths2[n]) / 2f + num3 - Math.Abs(num8);
					float num11 = (heights2[m] + heights2[n]) / 2f + num4 - Math.Abs(num9);
					if (!(num10 <= 0f) && !(num11 <= 0f))
					{
						flag = true;
						if (num10 < num11)
						{
							float num12 = num10 / 2f * (float)((num8 >= 0f) ? 1 : (-1));
							pts[m] = new SKPoint(pts[m].X - num12, pts[m].Y);
							pts[n] = new SKPoint(pts[n].X + num12, pts[n].Y);
						}
						else
						{
							float num13 = num11 / 2f * (float)((num9 >= 0f) ? 1 : (-1));
							pts[m] = new SKPoint(pts[m].X, pts[m].Y - num13);
							pts[n] = new SKPoint(pts[n].X, pts[n].Y + num13);
						}
					}
				}
			}
			if (!flag)
			{
				break;
			}
		}
		for (int num14 = 0; num14 < num; num14++)
		{
			Clamp(num14);
		}
		return pts;
		void Clamp(int i)
		{
			float num15 = widths2[i] / 2f;
			float num16 = heights2[i] / 2f;
			float num17 = w * 0.035f + num15;
			float num18 = w * 0.965f - num15;
			float num19 = h * 0.07f + num16;
			float num20 = h * 0.95f - num16;
			float x = ((num17 > num18) ? (w / 2f) : Math.Clamp(pts[i].X, num17, num18));
			float y = ((num19 > num20) ? (h / 2f) : Math.Clamp(pts[i].Y, num19, num20));
			pts[i] = new SKPoint(x, y);
		}
		static uint NextRand(ref uint state)
		{
			state = state * 1664525 + 1013904223;
			return state >> 8;
		}
	}
}
