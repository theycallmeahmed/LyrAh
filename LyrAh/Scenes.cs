using System;
using SkiaSharp;

namespace LyrAh;

internal static class Scenes
{
	public static readonly (string Id, string Name)[] All = new(string, string)[7]
	{
		("cover", "Live Cover"),
		("shards", "Cover Shards"),
		("aurora", "Aurora Field"),
		("starfield", "Starfield"),
		("particles", "Particles"),
		("waves", "Waves"),
		("nebula", "Nebula")
	};

	private static readonly (float X, float Y, float R, float Phase, float Speed)[] Stars = MakeStars(150, 7);

	private static readonly (float X, float Y, float R, float Phase, float Speed)[] Dust = MakeStars(70, 13);

	private static (float, float, float, float, float)[] MakeStars(int n, int seed)
	{
		Random random = new Random(seed);
		(float, float, float, float, float)[] array = new(float, float, float, float, float)[n];
		for (int i = 0; i < n; i++)
		{
			array[i] = ((float)random.NextDouble(), (float)random.NextDouble(), 0.8f + (float)random.NextDouble() * 1.9f, (float)(random.NextDouble() * Math.PI * 2.0), 0.5f + (float)random.NextDouble() * 1.6f);
		}
		return array;
	}

	/// <summary>The user's chosen background, for styles that do not bring their own.</summary>
	public static void Backdrop(string scene, SKCanvas canvas, Player player, float w, float h, double time)
	{
		if (scene == "cover" || Array.FindIndex(All, s => s.Id == scene) < 0) Glass.Wallpaper(canvas, player, w, h, time, 0.5f);
		else Draw(scene, canvas, player, w, h, time);
	}

	public static void Draw(string scene, SKCanvas canvas, Player player, float w, float h, double time)
	{
		switch (scene)
		{
		case "aurora":
			Styles.Aurora(canvas, player, w, h, time, withLines: false);
			break;
		case "shards":
			ShatterBackdrop.Draw(canvas, player.Cover, player.PrevCover, player.CoverFade, player.Accent, player.Accent2, w, h, time);
			break;
		case "starfield":
			Starfield(canvas, player, w, h, time);
			break;
		case "particles":
			Particles(canvas, player, w, h, time);
			break;
		case "waves":
			Waves(canvas, player, w, h, time);
			break;
		case "nebula":
			Nebula(canvas, player, w, h, time);
			break;
		}
		using SKPaint paint = new SKPaint
		{
			Color = new SKColor(0, 0, 0, 120)
		};
		canvas.DrawRect(new SKRect(0f, 0f, w, h), paint);
	}

	private static void Blob(SKCanvas canvas, float cx, float cy, float r, SKColor color)
	{
		// a gradient, not a 300 px live blur
		Glass.Light(canvas, cx, cy, r * 1.35f, color);
	}

	private static void Starfield(SKCanvas canvas, Player player, float w, float h, double time)
	{
		canvas.DrawColor(new SKColor(3, 4, 12));
		Blob(canvas, w * (0.26f + 0.05f * (float)Math.Sin(time * 0.05)), h * 0.3f, Math.Min(w, h) * 0.55f, player.Accent.WithAlpha(40));
		Blob(canvas, w * 0.8f, h * (0.66f + 0.05f * (float)Math.Cos(time * 0.04)), Math.Min(w, h) * 0.5f, player.Accent2.WithAlpha(34));
		(float, float, float, float, float)[] stars = Stars;
		for (int i = 0; i < stars.Length; i++)
		{
			(float, float, float, float, float) tuple = stars[i];
			float item = tuple.Item1;
			float item2 = tuple.Item2;
			float item3 = tuple.Item3;
			float item4 = tuple.Item4;
			float item5 = tuple.Item5;
			float num = (float)(time * 0.004 * (double)item5 % 1.0);
			float cy = (item2 + num) % 1f * h;
			double num2 = 0.45 + 0.55 * Math.Abs(Math.Sin(time * (double)item5 + (double)item4));
			using SKPaint paint = new SKPaint
			{
				Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(200.0 * num2)),
				IsAntialias = true
			};
			canvas.DrawCircle(item * w, cy, item3, paint);
		}
	}

	private static void Particles(SKCanvas canvas, Player player, float w, float h, double time)
	{
		canvas.DrawColor(new SKColor(5, 5, 9));
		Blob(canvas, w * 0.5f, h * 0.85f, Math.Min(w, h) * 0.7f, player.Accent.WithAlpha(36));
		for (int i = 0; i < Dust.Length; i++)
		{
			(float X, float Y, float R, float Phase, float Speed) tuple = Dust[i];
			float item = tuple.X;
			float item2 = tuple.Y;
			float item3 = tuple.R;
			float item4 = tuple.Phase;
			float item5 = tuple.Speed;
			float num = (float)(time * 0.014 * (double)item5 % 1.2);
			float cy = h * (1.05f - (item2 + num) % 1.1f);
			float cx = item * w + (float)Math.Sin(time * 0.5 + (double)item4) * 22f;
			SKColor sKColor = ((i % 3 == 0) ? player.Accent2 : SKColors.White);
			byte alpha = (byte)(90.0 + 90.0 * Math.Abs(Math.Sin(time * 0.7 + (double)item4)));
			using SKPaint paint = new SKPaint
			{
				Color = sKColor.WithAlpha((byte)(alpha * 0.7)),
				IsAntialias = true
			};
			canvas.DrawCircle(cx, cy, item3 * 1.7f, paint);
		}
	}

	private static void Waves(SKCanvas canvas, Player player, float w, float h, double time)
	{
		using (SKPaint sKPaint = new SKPaint())
		{
			sKPaint.Shader = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(0f, h), new SKColor[2]
			{
				new SKColor(6, 8, 18),
				new SKColor(3, 3, 7)
			}, SKShaderTileMode.Clamp);
			canvas.DrawRect(new SKRect(0f, 0f, w, h), sKPaint);
		}
		for (int i = 0; i < 4; i++)
		{
			double t = (double)i / 3.0;
			SKColor color = Lerp(player.Accent, player.Accent2, t).WithAlpha((byte)(36 + i * 26));
			float num = h * (0.52f + (float)i * 0.11f);
			using SKPath sKPath = new SKPath();
			sKPath.MoveTo(-20f, h + 20f);
			for (float num2 = -20f; num2 <= w + 20f; num2 += 46f)
			{
				float y = num + (float)Math.Sin((double)num2 * 0.005 + time * (0.35 + (double)i * 0.12) + (double)i * 1.7) * 30f;
				sKPath.LineTo(num2, y);
			}
			sKPath.LineTo(w + 20f, h + 20f);
			sKPath.Close();
			using SKPaint paint = new SKPaint
			{
				Color = color,
				IsAntialias = true
			};
			canvas.DrawPath(sKPath, paint);
		}
	}

	private static void Nebula(SKCanvas canvas, Player player, float w, float h, double time)
	{
		canvas.DrawColor(new SKColor(4, 3, 10));
		float num = Math.Min(w, h);
		Blob(canvas, w * (0.3f + 0.07f * (float)Math.Sin(time * 0.06)), h * (0.34f + 0.06f * (float)Math.Cos(time * 0.05)), num * 0.85f, player.Accent.WithAlpha(66));
		Blob(canvas, w * (0.72f + 0.06f * (float)Math.Cos(time * 0.045 + 3.0)), h * (0.6f + 0.07f * (float)Math.Sin(time * 0.055 + 1.0)), num * 0.75f, player.Accent2.WithAlpha(58));
		Blob(canvas, w * 0.55f, h * (0.2f + 0.04f * (float)Math.Sin(time * 0.07)), num * 0.5f, Lerp(player.Accent, SKColors.White, 0.25).WithAlpha(36));
		var subArray = Stars.AsSpan(0, 60);
		for (int i = 0; i < subArray.Length; i++)
		{
			(float, float, float, float, float) tuple = subArray[i];
			float item = tuple.Item1;
			float item2 = tuple.Item2;
			float item3 = tuple.Item3;
			float item4 = tuple.Item4;
			float item5 = tuple.Item5;
			double num2 = 0.4 + 0.6 * Math.Abs(Math.Sin(time * (double)item5 + (double)item4));
			using SKPaint paint = new SKPaint
			{
				Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(150.0 * num2)),
				IsAntialias = true
			};
			canvas.DrawCircle(item * w, item2 * h, item3 * 0.8f, paint);
		}
	}

	private static SKColor Lerp(SKColor a, SKColor b, double t)
	{
		return new SKColor((byte)((double)(int)a.Red + (double)(b.Red - a.Red) * t), (byte)((double)(int)a.Green + (double)(b.Green - a.Green) * t), (byte)((double)(int)a.Blue + (double)(b.Blue - a.Blue) * t), (byte)((double)(int)a.Alpha + (double)(b.Alpha - a.Alpha) * t));
	}
}
