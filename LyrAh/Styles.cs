using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace LyrAh;

/// <summary>The typographic lyric styles. Coordinates are design units (at least 1920×1080).</summary>
internal static partial class Styles
{
	/// <summary>0 = everything, 1 = background only, 2 = lyrics only.</summary>
	public static int Pass;

	private static bool PaintBg => Pass != 2;

	private static bool PaintFg => Pass != 1;

	private static readonly HashSet<string> Own = new() { "aurora", "canvas", "glow", "editorial", "codestyle", "imessage", "urdu", "museum", "tuner", "flow", "bento", "swiss" };

	/// <summary>True when the style paints its own background instead of the user's chosen one.</summary>
	public static bool OwnsBackground(string style) =>
		Own.Contains(style) || NativeStyles.Ids.Contains(style) || Cinema.Ids.Contains(style) || LyricLooks.Ids.Contains(style);

	/// <summary>True for paper-coloured styles, where the credit has to be dark.</summary>
	public static bool IsLight(string style, Player player) => style switch
	{
		"editorial" => true,
		"swiss" => SwissStyle.IsLight(player),
		"museum" => true,
		_ => false
	};

	public static void Draw(string style, SKCanvas canvas, Player player, float w, float h, double pulse, double time)
	{
		if (player.Lines is not { Count: > 0 } || style == null) return;
		if (NativeStyles.TryDraw(style, canvas, player, w, h, pulse, time)) return;
		if (Cinema.TryDraw(style, canvas, player, w, h, pulse, time)) return;
		if (LyricLooks.TryDraw(style, canvas, player, w, h, pulse, time)) return;
		switch (style)
		{
		case "constellation": if (PaintFg) Constellation(canvas, player, w, h, time); break;
		case "poster": if (PaintFg) PosterStyle.Draw(canvas, player, w, h); break;
		case "aurora": Aurora(canvas, player, w, h, time, withLines: true); break;
		case "canvas": LivingCanvas(canvas, player, w, h, time); break;
		case "glow": Glow(canvas, player, w, h, pulse, time); break;
		case "inkfall": if (PaintFg) Inkfall(canvas, player, w, h); break;
		case "fisheye": if (PaintFg) Fisheye(canvas, player, w, h); break;
		case "editorial": Editorial(canvas, player, w, h); break;
		case "codestyle": Codestyle(canvas, player, w, h, time); break;
		case "imessage": Messages(canvas, player, w, h, time); break;
		case "urdu": Urdu(canvas, player, w, h, time); break;
		case "stack": if (PaintFg) Stack(canvas, player, w, h); break;
		case "ship": if (PaintFg) Ship(canvas, player, w, h); break;
		case "branches": if (PaintFg) Branches(canvas, player, w, h, time); break;
		case "swiss": SwissStyle.Draw(canvas, player, w, h); break;
		case "bento": BentoStyle.Draw(canvas, player, w, h); break;
		case "flow": FlowStyle.Draw(canvas, player, w, h, time); break;
		case "tuner": TunerStyle.Draw(canvas, player, w, h); break;
		case "museum": MuseumStyle.Draw(canvas, player, w, h); break;
		case "visual": if (PaintFg) Pictures(canvas, player, w, h); break;
		}
	}

	private static List<WordSpan> Spans(Player p, int idx) => p.SpansFor(idx);

	/// <summary>Index of the word being sung, or the last one sung. -1 before the first.</summary>
	public static int Active(Block b, double pos)
	{
		int hit = -1;
		for (int i = 0; i < b.Words.Length; i++)
			if (pos >= b.Words[i].Start) hit = i;
		return hit;
	}

	// ------------------------------------------------------------------ light waves
	public static void Aurora(SKCanvas canvas, Player player, float w, float h, double time, bool withLines)
	{
		if (PaintBg)
		{
			canvas.DrawColor(new SKColor(6, 7, 16));
			SKColor a = Glass.Tone(player.Accent, 85, 55), b = Glass.Tone(player.Accent2, 85, 55);
			Soft.Field("aurora", canvas, w, h, 26f, c =>
			{
				using var p = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Plus };
				using var path = new SKPath();
				for (int i = 0; i < 5; i++)
				{
					float mid = h * (0.24f + i * 0.125f), amp = 80f + i * 14f, thick = 74f + 26f * (float)Math.Sin(time * 0.21 + i * 1.7);
					double v = time * (0.16 + i * 0.045);
					path.Rewind();
					for (int k = 0; k <= 48; k++)
					{
						float x = w * k / 48f;
						float y = mid + Wave(x, v, i) * amp;
						if (k == 0) path.MoveTo(x, y - thick); else path.LineTo(x, y - thick);
					}
					for (int k = 48; k >= 0; k--)
					{
						float x = w * k / 48f;
						path.LineTo(x, mid + Wave(x, v + 0.35, i) * amp + thick * (0.6f + 0.4f * (float)Math.Sin(x * 0.003 + v)));
					}
					path.Close();
					p.Color = Glass.Mix(a, b, i / 4f).WithAlpha((byte)(70 - i * 5));
					c.DrawPath(path, p);
				}
			});
			Glass.Vignette(canvas, w, h, 0.12f, 0.6f);
		}
		if (!PaintFg || !withLines) return;
		Type.Roll(canvas, player, w / 2f, (h - Stage.Foot) * 0.5f + 20f, new Type.RollStyle { Face = Gfx.Bold, Size = 104f, MaxW = w * 0.8f, Rows = 3, Context = 0.42f, Gap = 58f, MaxH = 380f });

		static float Wave(float x, double v, int i) => (float)(Math.Sin(x * 0.0026 + v + i * 1.3) * 0.65 + Math.Sin(x * 0.0051 - v * 1.4 + i) * 0.35);
	}

	// ------------------------------------------------------------------ full cover
	private static void LivingCanvas(SKCanvas canvas, Player player, float w, float h, double time)
	{
		if (PaintBg)
		{
			canvas.DrawColor(Glass.Tone(player.Accent, 40, 8));
			using var paint = new SKPaint { FilterQuality = SKFilterQuality.Medium };
			float z = 1.04f + 0.025f * (float)Math.Sin(time * 0.08), fade = (float)player.CoverFade;
			canvas.Save();
			canvas.Translate(w / 2f, h / 2f + (float)Math.Cos(time * 0.06) * 14f);
			canvas.Scale(z);
			canvas.Translate(-w / 2f, -h / 2f);
			var full = new SKRect(0, 0, w, h);
			if (fade < 1f && player.PrevCover != null) Covers.Fill(canvas, player.PrevCover, full, paint);
			paint.Color = Stage.White(fade);
			if (player.Cover != null) Covers.Fill(canvas, player.Cover, full, paint);
			canvas.Restore();
			Scrim(canvas, w, h, 0.62f, 0.86f);
		}
		if (!PaintFg) return;
		var snap = player.Snapshot;
		float y = h - Stage.Foot - 150f;
		Type.Roll(canvas, player, w / 2f, y, new Type.RollStyle { Face = Gfx.Bold, Size = 88f, MaxW = w * 0.84f, Rows = 2, Before = 0, After = 0, Gap = 90f, Context = 0.86f, MaxH = 200f, Unsung = Stage.White(0.46f) });
		if (snap != null)
			Type.Label(canvas, snap.Title + "  ·  " + snap.Artist, w / 2f, y - 158f, Gfx.Regular, 29f, Stage.Secondary(Stage.White(0.74f)), maxW: w * 0.7f);
	}

	/// <summary>Darkens the foot of a picture so type stays readable, without greying the whole image.</summary>
	public static void Scrim(SKCanvas canvas, float w, float h, float height, float strength)
	{
		using var p = new SKPaint { IsDither = true };
		float top = h * (1f - height);
		p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, top), new SKPoint(0, h),
			new[] { Stage.Black(0), Stage.Black(strength * 0.05f), Stage.Black(strength * 0.22f), Stage.Black(strength * 0.50f), Stage.Black(strength * 0.78f), Stage.Black(strength) }, new[] { 0f, 0.14f, 0.32f, 0.52f, 0.74f, 1f }, SKShaderTileMode.Clamp);
		canvas.DrawRect(new SKRect(0, top, w, h), p);
	}

	// ------------------------------------------------------------------ glow
	private static void Glow(SKCanvas canvas, Player player, float w, float h, double pulse, double time)
	{
		if (PaintBg)
		{
			canvas.DrawColor(new SKColor(7, 7, 11));
			float b = 0.78f + 0.12f * (float)Math.Sin(time * 0.8) + 0.10f * (float)pulse;
			float r = Math.Max(w, h) * 0.5f;
			Glass.Light(canvas, w * 0.42f, h * 0.47f, r * b, Glass.Tone(player.Accent, 85, 52).WithAlpha((byte)(180 * b)));
			Glass.Light(canvas, w * 0.62f, h * 0.55f, r * 0.86f * b, Glass.Tone(player.Accent2, 85, 50).WithAlpha((byte)(130 * b)));
		}
		if (!PaintFg) return;
		Type.Roll(canvas, player, w / 2f, (h - Stage.Foot) * 0.5f + 20f, new Type.RollStyle { Face = Gfx.Bold, Size = 128f, MaxW = w * 0.8f, Rows = 4, Before = 0, After = 0, Gap = 120f, Context = 0.9f, MaxH = 620f, Unsung = Stage.White(0.34f) });
	}

	// ------------------------------------------------------------------ star words
	private static readonly Dictionary<string, SKPoint[]> StarCache = new();
	private static readonly (float X, float Y, float R, float P)[] Sky = MakeSky();

	private static (float, float, float, float)[] MakeSky()
	{
		var rnd = new Random(21);
		var s = new (float, float, float, float)[130];
		for (int i = 0; i < s.Length; i++) s[i] = ((float)rnd.NextDouble(), (float)rnd.NextDouble(), 0.8f + 1.5f * (float)Math.Pow(rnd.NextDouble(), 3), (float)rnd.NextDouble() * 6.28f);
		return s;
	}

	private static void Constellation(SKCanvas c, Player player, float w, float h, double time)
	{
		var (lines, idx) = Stage.Current(player);
		using (var star = new SKPaint { IsAntialias = true })
			foreach (var (x, y, r, ph) in Sky)
			{
				star.Color = Stage.White(0.14f + 0.22f * (0.5f + 0.5f * (float)Math.Sin(time * 0.7 + ph)));
				c.DrawCircle(x * w, y * h, r, star);
			}
		float into = Stage.S.Ease(0.7);
		int prev = Stage.S.Previous;
		if (into < 0.99f && prev >= 0 && prev < lines.Count) Figure(prev, 1f - Math.Min(1f, into * 1.5f), 1f + into * 0.05f, true);
		Figure(idx, 1f, 1f, false);

		void Figure(int li, float alpha, float zoom, bool old)
		{
			if (alpha <= 0.01f) return;
			var spans = Spans(player, li);
			if (spans.Count == 0) { Type.Break(c, w / 2f, h * 0.48f, 10f, player, li, Stage.White(alpha)); return; }
			double pos = old ? double.MaxValue : player.Position;
			float size = Math.Clamp(116f - spans.Count * 4.2f, 46f, 104f) * Stage.TextScale;
			var nodes = Nodes(li, spans, size);
			c.Save();
			c.Translate(w / 2f, h / 2f); c.Scale(zoom); c.Translate(-w / 2f, -h / 2f);
			using var line = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2f, StrokeCap = SKStrokeCap.Round };
			for (int m = 1; m < nodes.Length; m++)
			{
				float ap = Motion.InOut((pos - spans[m].Start + 0.12) / 0.45);
				if (ap <= 0) continue;
				SKPoint a = nodes[m - 1], b = nodes[m];
				// stop the thread short of the words it joins
				float wa = Glyphs.Measure(spans[m - 1].Text, Gfx.Bold, size) / 2f + 18f, wb = Glyphs.Measure(spans[m].Text, Gfx.Bold, size) / 2f + 18f;
				float ta = Edge(a, b, wa, size * 0.62f), tb = 1f - Edge(b, a, wb, size * 0.62f);
				if (tb <= ta) continue;
				float te = ta + (tb - ta) * ap;
				line.Color = Glass.Mix(Glass.Tone(player.Accent, 70, 78), SKColors.White, 0.4f).WithAlpha((byte)(120 * alpha));
				c.DrawLine(a.X + (b.X - a.X) * ta, a.Y + (b.Y - a.Y) * ta, a.X + (b.X - a.X) * te, a.Y + (b.Y - a.Y) * te, line);
			}
			for (int n = 0; n < nodes.Length; n++)
			{
				double since = pos - spans[n].Start;
				float seen = Motion.OutCubic(since / 0.5);
				float pr = (float)Gfx.Prog(spans[n], pos);
				bool on = pr > 0 && pr < 1;
				float lift = old ? 0 : Stage.S.Spring($"star{li}:{n}", on ? 1f : 0f, 150, 19, 0f);
				if (seen < 1f)
				{
					// before its word is sung a star is only a point of light
					float tw = 0.5f + 0.3f * (float)Math.Sin(time * 2.1 + n * 1.7);
					Spark(nodes[n], 13f, Stage.White(tw * alpha * (1f - seen)));
				}
				if (seen <= 0) continue;
				float s = size * (0.84f + 0.16f * seen + 0.14f * lift);
				float ww = Glass.Width(spans[n].Text, Gfx.Bold, s);
				var (asc, desc) = Glyphs.Metrics(Gfx.Bold, s);
				if (lift > 0.02f) Glass.Light(c, nodes[n].X, nodes[n].Y, ww * 0.5f + 130f, Glass.Tone(player.Accent, 85, 62).WithAlpha((byte)(Math.Clamp(lift, 0, 1) * 110 * alpha)));
				SKColor ink = Glass.Mix(Stage.Unsung(Stage.White(0.82f)), Stage.Sung(SKColors.White), Math.Clamp(lift, 0, 1)).Fade(seen * alpha);
				Glass.Draw(c, spans[n].Text, nodes[n].X - ww / 2f, nodes[n].Y - (asc + desc) / 2f, Gfx.Bold, s, ink);
			}
			c.Restore();
		}

		static float Edge(SKPoint from, SKPoint to, float halfW, float halfH)
		{
			float dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y);
			return Math.Min(dx < 0.1f ? 9f : halfW / dx, dy < 0.1f ? 9f : halfH / dy);
		}

		SKPoint[] Nodes(int li, List<WordSpan> spans, float size)
		{
			string key = $"{player.Snapshot?.TrackId}:{li}:{(int)w}x{(int)h}:{(int)size}:{Gfx.Bold.Handle}";
			if (StarCache.TryGetValue(key, out var hit) && hit.Length == spans.Count) return hit;
			if (StarCache.Count > 60) StarCache.Clear();
			var ws = new float[spans.Count];
			var hs = new float[spans.Count];
			for (int i = 0; i < ws.Length; i++) { ws[i] = Glyphs.Measure(spans[i].Text, Gfx.Bold, size * 1.14f); hs[i] = size * 1.25f; }
			uint seed = 2166136261;
			foreach (char ch in lines[li].Text) seed = (seed ^ ch) * 16777619;
			var pts = ConstellationLayout.Place(ws, hs, w, h - Stage.Foot, seed);
			return StarCache[key] = pts;
		}

		void Spark(SKPoint p, float r, SKColor color)
		{
			if (color.Alpha == 0) return;
			using var paint = new SKPaint { IsAntialias = true, Color = color };
			using var path = new SKPath();
			for (int i = 0; i < 4; i++)
			{
				double a = i * Math.PI / 2, m = a + Math.PI / 4;
				var tip = new SKPoint(p.X + r * (float)Math.Cos(a), p.Y + r * (float)Math.Sin(a));
				if (i == 0) path.MoveTo(tip);
				double next = a + Math.PI / 2;
				path.QuadTo(p.X + r * 0.12f * (float)Math.Cos(m), p.Y + r * 0.12f * (float)Math.Sin(m), p.X + r * (float)Math.Cos(next), p.Y + r * (float)Math.Sin(next));
			}
			c.DrawPath(path, paint);
		}
	}

	// ------------------------------------------------------------------ falling letters
	private static void Inkfall(SKCanvas c, Player player, float w, float h)
	{
		var (lines, idx) = Stage.Current(player);
		float cy = (h - Stage.Foot) * 0.5f + 20f;
		int prev = Stage.S.Previous;
		double age = Stage.S.Age;
		if (prev >= 0 && prev < lines.Count && age < 0.7 && !Motion.Reduced)
		{
			// the old line lets go and drops out of frame
			var o = Line(prev);
			for (int i = 0; i < o.Words.Length; i++)
			{
				ref readonly var word = ref o.Words[i];
				double q = Math.Clamp((age - i * 0.018) / 0.5, 0, 1);
				Glyphs.Draw(c, word.Text, w / 2f - o.Width / 2f + word.X, cy - o.Height / 2f + word.Base + (float)(q * q * 260), o.Face, o.Size, Stage.White((float)(1 - q) * 0.9f), o.Tracking);
			}
		}
		var b = Line(idx);
		if (b.Words.Length == 0) { Type.Break(c, w / 2f, cy, 11f, player, idx, SKColors.White); return; }
		double pos = player.Position;
		SKColor wet = Glass.Tone(player.Accent, 85, 72);
		foreach (var word in b.Words)
		{
			double since = pos - word.Start;
			if (since <= 0) continue;
			float x = w / 2f - b.Width / 2f + word.X, y = cy - b.Height / 2f + word.Base;
			SKColor ink = Glass.Mix(wet, Stage.Sung(SKColors.White), Motion.InOut((since - 0.25) / 0.6));
			bool whole = Glyphs.Runs(word.Text, b.Face).Exists(r => r.Shape) || since > 1.4 || Motion.Reduced;
			if (whole) { Drop(word.Text, x, y, since); continue; }
			float at = 0;
			int n = 0;
			foreach (var rune in word.Text.EnumerateRunes())
			{
				string ch = rune.ToString();
				Drop(ch, x + at, y, since - n * 0.035);
				at += Glyphs.Measure(ch, b.Face, b.Size) + b.Tracking * b.Size;
				n++;
			}
			void Drop(string s, float gx, float gy, double t)
			{
				if (t <= 0) return;
				float fall = Motion.Reduced ? 1f : Glass.SpringT((float)(t / 0.75));
				Glyphs.Draw(c, s, gx, gy - (1f - fall) * b.Size * 0.9f, b.Face, b.Size, ink.Fade(Motion.OutCubic(t / 0.22)), b.Tracking);
			}
		}
		Block Line(int i) => Type.Set(Spans(player, i), Gfx.Bold, 124f, w * 0.82f, 4);
	}

	// ------------------------------------------------------------------ fisheye
	private static void Fisheye(SKCanvas c, Player player, float w, float h)
	{
		var (lines, idx) = Stage.Current(player);
		float cy = (h - Stage.Foot) * 0.5f + 16f;
		float into = Stage.S.Ease(0.55);
		int prev = Stage.S.Previous;
		if (into < 0.98f && prev >= 0 && prev < lines.Count) Lens(prev, double.MaxValue, (1f - into), -70f * into, "fp");
		Lens(idx, player.Position, into, 70f * (1f - into), "f" + idx);

		void Lens(int li, double pos, float alpha, float dy, string key)
		{
			var spans = Spans(player, li);
			if (spans.Count == 0) { Type.Break(c, w / 2f, cy + dy, 11f, player, li, Stage.White(alpha)); return; }
			int cur = 0;
			for (int i = 0; i < spans.Count; i++) if (pos >= spans[i].Start) cur = i;
			float focus = key == "fp" ? spans.Count - 1 : Stage.S.Spring(key, cur, 120, 20, 0);
			float big = 178f * Stage.TextScale, small = 58f * Stage.TextScale;
			int n = spans.Count;
			bool rtl = Glyphs.IsRtl(lines[li].Text);
			Span<float> size = stackalloc float[n], ww = stackalloc float[n], x = stackalloc float[n];
			for (int i = 0; i < n; i++)
			{
				float d = i - focus;
				size[i] = small + (big - small) * (float)Math.Exp(-d * d * 0.95f);
				ww[i] = Glass.Width(spans[i].Text, Gfx.Bold, size[i]);
				if (ww[i] > w * 0.8f) { size[i] *= w * 0.8f / ww[i]; ww[i] = w * 0.8f; }
			}
			float at = 0;
			for (int i = 0; i < n; i++)
			{
				if (i > 0) at += ww[i - 1] / 2f + ww[i] / 2f + (size[i - 1] + size[i]) * 0.14f;
				x[i] = at;
			}
			int f0 = Math.Clamp((int)focus, 0, n - 1), f1 = Math.Min(f0 + 1, n - 1);
			float centre = x[f0] + (x[f1] - x[f0]) * Math.Clamp(focus - f0, 0, 1);
			for (int i = 0; i < n; i++)
			{
				float off = (x[i] - centre) * (rtl ? -1 : 1), u = off / (w * 0.5f);
				float edge = 1f - Math.Clamp((Math.Abs(u) + ww[i] / w - 0.72f) / 0.26f, 0f, 1f);
				if (edge <= 0) continue;
				double p = Gfx.Prog(spans[i], pos);
				var (asc, desc) = Glyphs.Metrics(Gfx.Bold, size[i]);
				float gx = w / 2f + off - ww[i] / 2f, gy = cy + dy + u * u * 90f - (asc + desc) / 2f;
				var one = new Block { Face = Gfx.Bold, Size = size[i], Tracking = Glass.TrackingFor(size[i]) };
				var word = new Word(spans[i].Text, 0, 1, 0, 0, ww[i], 0, i, rtl);
				Type.Word(c, one, word, gx, gy, p, Stage.Sung(SKColors.White).Fade(edge * alpha * (i < cur ? 0.72f : 1f)), Stage.Unsung(Stage.White(0.38f)).Fade(edge * alpha));
			}
		}
	}

	// ------------------------------------------------------------------ newspaper
	private static void Editorial(SKCanvas c, Player player, float w, float h)
	{
		var ink = new SKColor(24, 20, 16);
		var soft = new SKColor(112, 101, 87);
		const float m = 120f;
		float colW = 470f, colX = w - m - colW, headW = colX - m - 70f, rule = 186f;
		var snap = player.Snapshot;
		if (PaintBg)
		{
			c.DrawColor(new SKColor(244, 239, 229));
			using var p = new SKPaint { Color = ink, IsAntialias = true };
			Type.Label(c, "Now Playing", w / 2f, 104f, Looks.Serif, 84f, ink, tracking: -0.02f);
			Type.Label(c, DateTime.Now.ToString("dddd, d MMMM yyyy"), m, 146f, Glass.Text, 23f, soft, 0f);
			if (snap != null) Type.Label(c, snap.SourceApp ?? "", w - m, 146f, Glass.Text, 23f, soft, 1f, 420f);
			c.DrawRect(new SKRect(m, rule - 7f, w - m, rule - 2f), p);
			c.DrawRect(new SKRect(m, rule + 2f, w - m, rule + 3.5f), p);
			p.Color = new SKColor(24, 20, 16, 60);
			c.DrawRect(new SKRect(colX - 36f, rule + 40f, colX - 34.5f, h - Stage.Foot - 30f), p);
			var pic = SKRect.Create(colX, rule + 42f, colW, colW);
			if (player.Cover != null)
			{
				using var photo = new SKPaint { FilterQuality = SKFilterQuality.Medium, ColorFilter = Newsprint };
				c.Save(); c.ClipRect(pic);
				Covers.Fill(c, player.Cover, pic, photo);
				c.Restore();
			}
			else { p.Color = new SKColor(210, 200, 184); c.DrawRect(pic, p); Glass.Note(c, pic.MidX, pic.MidY, 150f, new SKColor(244, 239, 229)); }
			if (snap != null)
			{
				var title = Type.Set(Type.Plain(snap.Title), Looks.Serif, 38f, colW, 2, 0f, 1.18f, scale: false);
				Type.Flat(c, title, colX, pic.Bottom + 24f, ink);
				Type.Label(c, snap.Artist, colX, pic.Bottom + 24f + title.Height + 26f, Glass.Text, 25f, soft, 0f, colW);
			}
		}
		if (!PaintFg) return;
		SKColor stamp = Glass.Tone(player.Accent, 70, 38);
		Type.Roll(c, player, m, rule + (h - Stage.Foot - rule) * 0.5f, new Type.RollStyle
		{
			Face = Looks.Serif, Size = 128f, MaxW = headW, Align = 0f, Rows = 4, Context = 0.34f, Gap = 54f, MaxH = 470f, Leading = 1.06f, Lift = 0f,
			Sung = ink, Unsung = new SKColor(24, 20, 16, 72), Past = new SKColor(24, 20, 16, 130), Next = new SKColor(24, 20, 16, 150),
			Row = (li, cy, focus, vis, b, z) =>
			{
				if (focus < 0.02f) return;
				using var p = new SKPaint { Color = stamp.Fade(focus * vis) };
				c.DrawRect(SKRect.Create(m, cy - b.Height * z / 2f - 24f, 84f * focus, 7f), p);
			}
		});
	}

	private static readonly SKColorFilter Newsprint = SKColorFilter.CreateColorMatrix(new float[]
	{
		0.36f, 0.50f, 0.10f, 0, 0.05f,
		0.35f, 0.48f, 0.10f, 0, 0.04f,
		0.32f, 0.44f, 0.09f, 0, 0.02f,
		0, 0, 0, 1, 0
	});

	// ------------------------------------------------------------------ code
	private static void Codestyle(SKCanvas c, Player player, float w, float h, double time)
	{
		var win = new SKRect(110f, 84f, w - 110f, h - Stage.Foot - 20f);
		const float bar = 74f;
		SKColor bg = new(15, 18, 25), dim = new(126, 136, 152), fresh = new(168, 226, 160), text = new(226, 230, 238), num = new(78, 86, 102);
		if (PaintBg)
		{
			Glass.Wallpaper(c, player, w, h, time, 0.3f);
			Soft.Shadow(c, win, 30f, 190, 12, 30);
			using var p = new SKPaint { IsAntialias = true, Color = bg.WithAlpha(246) };
			Glass.DrawSquircle(c, win, 30f, p);
			p.Color = Stage.White(0.05f);
			c.DrawRect(SKRect.Create(win.Left, win.Top + bar, win.Width, 1.5f), p);
			SKColor[] lights = { new(255, 95, 87), new(254, 188, 46), new(40, 200, 64) };
			for (int i = 0; i < 3; i++) { p.Color = lights[i]; c.DrawCircle(win.Left + 44f + i * 34f, win.Top + bar / 2f, 9.5f, p); }
			Type.Label(c, "now_playing.txt", win.MidX, win.Top + bar / 2f, Looks.Mono, 24f, dim);
			p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 1.5f; p.Color = Stage.White(0.10f);
			Glass.DrawSquircle(c, SKRect.Inflate(win, -0.75f, -0.75f), 30f, p);
		}
		if (!PaintFg) return;
		float gutter = win.Left + 118f, x = gutter + 52f, top = win.Top + bar + 8f;
		c.Save();
		c.ClipRect(new SKRect(win.Left, top, win.Right, win.Bottom - 8f));
		double pos = player.Position;
		Type.Roll(c, player, x, top + (win.Bottom - top) * 0.46f, new Type.RollStyle
		{
			Face = Looks.Mono, Size = 58f, MaxW = win.Right - x - 60f, Align = 0f, Rows = 2, Context = 0.72f, Before = 4, After = 5, Gap = 34f, Lift = 0f, Leading = 1.3f,
			Sung = fresh, Unsung = text, Past = new SKColor(126, 136, 152, 200), Next = new SKColor(126, 136, 152, 130),
			Row = (li, cy, focus, vis, b, z) =>
			{
				float hh = Math.Max(b.Height, 74f) * z + 22f;
				using var p = new SKPaint { Color = Stage.White(0.055f * focus * vis) };
				if (focus > 0.01f) c.DrawRect(new SKRect(win.Left + 1.5f, cy - hh / 2f, win.Right - 1.5f, cy + hh / 2f), p);
				float edge = Math.Clamp(Math.Min(cy - top, win.Bottom - cy) / 40f, 0f, 1f);
				Type.Label(c, (li + 1).ToString(), gutter, cy - (b.Rows > 1 ? b.RowH * z * (b.Rows - 1) / 2f : 0), Looks.Mono, 30f, Glass.Mix(num, dim, focus).Fade(vis * edge), 1f);
				int cur = li == player.CurrentLineIndex ? Active(b, pos) : -1;
				if (cur < 0 || focus < 0.5f) return;
				ref readonly var word = ref b.Words[cur];
				float wx = Stage.S.Spring("cx" + li, x + (b.Rtl ? win.Right - x - 60f - b.Width : 0) + word.X + (word.Rtl ? word.W * (1f - (float)word.Prog(pos)) - 8f : word.W * (float)word.Prog(pos)), 900, 60);
				float wy = cy - b.Height / 2f + word.Row * b.RowH;
				p.Color = new SKColor(110, 168, 255).Fade(focus * (word.Prog(pos) < 1 || (long)(time * 1.8) % 2 == 0 ? 0.95f : 0.15f));
				c.DrawRoundRect(SKRect.Create(wx + 3f, wy + b.RowH * 0.12f, 4f, b.RowH * 0.76f), 2f, 2f, p);
			}
		});
		c.Restore();
	}

	// ------------------------------------------------------------------ messages
	private static void Messages(SKCanvas c, Player player, float w, float h, double time)
	{
		const float header = 168f;
		var snap = player.Snapshot;
		if (PaintBg)
		{
			c.DrawColor(new SKColor(11, 11, 14));
			Glass.Light(c, w * 0.5f, -h * 0.1f, Math.Max(w, h) * 0.6f, Glass.Tone(player.Accent, 60, 45).WithAlpha(56));
		}
		if (!PaintFg) return;

		// A line arrives once, keeps its side for good, and the next sender "types" in the gap before it.
		var lines = player.Lines!;
		int idx = player.CurrentLineIndex;
		double pos = player.Position;
		const float size = 42f, padX = 30f, padY = 17f;
		float colW = Math.Min(w - 240f, 1320f), left = (w - colW) / 2f, right = left + colW, maxText = colW * 0.66f - padX * 2;
		SKColor grey = new(41, 41, 46);

		int typing = -1;
		if (idx + 1 < lines.Count && lines[idx + 1].Text.Trim().Length > 0)
		{
			double gap = lines[idx + 1].Start - pos;
			if (gap > 0 && gap <= 1.7) typing = idx + 1;
		}
		float bottom = h - Stage.Foot - 24f;
		float typeRoom = Stage.S.Spring("type", typing >= 0 ? 1 : 0, 210, 27, 0);
		if (typing >= 0) _typer = typing;
		float typeH = 82f, stackY = bottom - Math.Max(0, typeRoom) * (typeH + 18f);
		// the thread glides up by exactly the height of what was added
		float shift = 0;
		if (idx >= 0)
		{
			float added = lines[idx].Text.Trim().Length == 0 ? 0 : Height(idx) + Gap(idx);
			shift = (1f - Stage.S.Ease(0.55)) * added * (Stage.S.Previous == idx - 1 ? 1 : 0);
			// the typing bubble's slot is handed over to the message that replaces it
			if (Stage.S.Previous == idx - 1) shift -= Math.Max(0, typeRoom) * 0f;
		}

		c.Save();
		c.ClipRect(new SKRect(0, 0, w, bottom + 30f));
		float y = stackY + shift;
		for (int li = idx; li >= 0; li--)
		{
			if (lines[li].Text.Trim().Length == 0) continue;
			float bh = Height(li);
			y -= bh;
			if (y + bh < header - 40f) break;
			float fade = Math.Clamp((y - header + 70f) / 90f, 0f, 1f);
			Bubble(li, y, fade);
			y -= Gap(li);
		}
		if (typeRoom > 0.02f && _typer < lines.Count)
		{
			float a = Math.Clamp(typeRoom, 0, 1);
			bool mine = Right(_typer);
			float tw = 128f, tx = mine ? right - tw : left;
			var r = SKRect.Create(tx, bottom - typeH, tw, typeH);
			c.Save();
			c.Translate(mine ? r.Right : r.Left, r.Bottom);
			c.Scale(0.5f + 0.5f * a);
			c.Translate(-(mine ? r.Right : r.Left), -r.Bottom);
			Shape(r, mine, true, a);
			Attract.Dots(c, r.MidX, r.MidY + 3f, 7f, time, Stage.White(0.85f * a));
			c.Restore();
		}
		c.Restore();

		if (snap != null)
		{
			using (var veil = new SKPaint { IsDither = true })
			{
				veil.Shader = SKShader.CreateLinearGradient(new SKPoint(0, header - 26f), new SKPoint(0, header + 44f), new[] { new SKColor(15, 14, 19, 255), new SKColor(15, 14, 19, 0) }, SKShaderTileMode.Clamp);
				c.DrawRect(new SKRect(0, 0, w, header + 44f), veil);
			}
			Glass.Artwork(c, player.Cover, SKRect.Create(w / 2f - 38f, 26f, 76f, 76f), 38f, Glass.Tone(player.Accent, 60, 45));
			Type.Label(c, snap.Title + "  ·  " + snap.Artist, w / 2f, 130f, Glass.Semibold, 26f, Stage.White(0.94f), maxW: w * 0.6f);
		}

		static bool Right(int li) => li % 2 == 1;
		float Gap(int li)
		{
			int p = li - 1;
			while (p >= 0 && lines[p].Text.Trim().Length == 0) p--;
			return p >= 0 && Right(p) == Right(li) ? 7f : 20f;
		}
		Block Lay(int li) => Type.Set(Spans(player, li), Glass.Text, size, maxText, 5, 0f, 1.24f);
		float Height(int li) => Lay(li).Height + padY * 2;

		void Bubble(int li, float topY, float fade)
		{
			var b = Lay(li);
			bool mine = Right(li);
			float bw = Math.Max(b.Width + padX * 2, 96f);
			var r = SKRect.Create(mine ? right - bw : left, topY, bw, b.Height + padY * 2);
			double age = pos - lines[li].Start;
			float grow = Motion.Reduced ? 1f : Glass.SpringT((float)Math.Clamp(age / 0.5, 0, 1)), a = fade * Motion.OutCubic(age / 0.18);
			c.Save();
			float ox = mine ? r.Right : r.Left;
			c.Translate(ox, r.Bottom); c.Scale(0.62f + 0.38f * grow); c.Translate(-ox, -r.Bottom);
			int next = li + 1;
			while (next <= idx && lines[next].Text.Trim().Length == 0) next++;
			Shape(r, mine, next > idx || Right(next) != mine, a);
			float tx = r.Left + (bw - b.Width) / 2f;
			Type.Flat(c, b, tx, r.Top + padY, Stage.White(a));
			c.Restore();
		}

		void Shape(SKRect r, bool mine, bool tail, float a)
		{
			using var p = new SKPaint { IsAntialias = true };
			if (mine)
			{
				p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, header), new SKPoint(0, bottom), new[] { new SKColor(72, 164, 255), new SKColor(10, 122, 255) }, SKShaderTileMode.Clamp);
				p.Color = Stage.White(a);
			}
			else p.Color = grey.Fade(a);
			float rad = Math.Min(r.Height / 2f, 40f);
			using var path = new SKPath();
			path.AddRoundRect(r, rad, rad);
			if (tail)
			{
				// the curl at the foot of the last bubble in a group, joined in one path so it never seams
				float s = mine ? 1 : -1, ex = mine ? r.Right : r.Left, by = r.Bottom;
				using var t = new SKPath();
				t.MoveTo(ex - s * 4f, by - 40f);
				t.CubicTo(ex - s * 1f, by - 18f, ex + s * 5f, by - 6f, ex + s * 16f, by - 0.5f);
				t.CubicTo(ex + s * 2f, by + 2.5f, ex - s * 14f, by - 1f, ex - s * 26f, by - 11f);
				t.Close();
				using var joined = path.Op(t, SKPathOp.Union);
				if (joined != null) { c.DrawPath(joined, p); return; }
			}
			c.DrawPath(path, p);
		}
	}

	private static int _typer;

	// ------------------------------------------------------------------ urdu film
	private static void Urdu(SKCanvas c, Player player, float w, float h, double time)
	{
		SKColor cream = new(246, 230, 196), gold = new(206, 164, 88);
		var frame = new SKRect(76f, 62f, w - 76f, h - Stage.Foot - 6f);
		if (PaintBg)
		{
			c.DrawColor(new SKColor(34, 8, 14));
			Glass.Light(c, w * 0.5f, h * 0.44f, Math.Max(w, h) * 0.56f, new SKColor(150, 34, 44, 190));
			Glass.Light(c, w * 0.5f, h * 0.2f, Math.Max(w, h) * 0.36f, Glass.Mix(new SKColor(214, 120, 60), player.Accent, 0.25f).WithAlpha(70));
			Glass.Vignette(c, w, h, 0.05f, 0.62f);
			using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.5f, Color = gold.WithAlpha(190) };
			Notched(frame, 46f, p);
			p.StrokeWidth = 1.2f; p.Color = gold.WithAlpha(110);
			Notched(SKRect.Inflate(frame, -14f, -14f), 46f, p);
			p.Style = SKPaintStyle.Fill; p.Color = gold.WithAlpha(210);
			foreach (var pt in new[] { new SKPoint(frame.Left + 22f, frame.Top + 22f), new SKPoint(frame.Right - 22f, frame.Top + 22f), new SKPoint(frame.Left + 22f, frame.Bottom - 22f), new SKPoint(frame.Right - 22f, frame.Bottom - 22f) })
				Star(pt, 15f, p);
		}
		if (!PaintFg) return;
		var (lines, idx) = Stage.Current(player);
		bool script = Glyphs.IsRtl(lines[idx].Text);
		float cy = frame.MidY - 26f;
		Type.Roll(c, player, w / 2f, cy, new Type.RollStyle
		{
			Face = script ? Glyphs.Nastaliq : Looks.Serif, Size = script ? 128f : 112f, MaxW = frame.Width - 260f, Rows = 3, Before = 0, After = 0, Gap = 80f, Context = 0.92f, MaxH = 560f, Lift = 0f,
			Sung = cream, Unsung = cream.WithAlpha(92)
		});
		var snap = player.Snapshot;
		if (snap != null)
		{
			string credit = snap.Title + "  ·  " + snap.Artist;
			float y = frame.Bottom - 78f, half = Type.LabelWidth(credit, Looks.Serif, 30f, w * 0.5f) / 2f + 34f;
			Type.Label(c, credit, w / 2f, y, Looks.Serif, 30f, gold, maxW: w * 0.5f);
			using var p = new SKPaint { IsAntialias = true, StrokeWidth = 1.5f, Color = gold.WithAlpha(150) };
			c.DrawLine(w / 2f - half - 130f, y, w / 2f - half, y, p);
			c.DrawLine(w / 2f + half, y, w / 2f + half + 130f, y, p);
		}

		void Notched(SKRect r, float n, SKPaint p)
		{
			using var path = new SKPath();
			path.MoveTo(r.Left + n, r.Top); path.LineTo(r.Right - n, r.Top); path.ArcTo(SKRect.Create(r.Right - n, r.Top - n, n * 2, n * 2), 180, -90, false);
			path.LineTo(r.Right, r.Bottom - n); path.ArcTo(SKRect.Create(r.Right - n, r.Bottom - n, n * 2, n * 2), 270, -90, false);
			path.LineTo(r.Left + n, r.Bottom); path.ArcTo(SKRect.Create(r.Left - n, r.Bottom - n, n * 2, n * 2), 0, -90, false);
			path.LineTo(r.Left, r.Top + n); path.ArcTo(SKRect.Create(r.Left - n, r.Top - n, n * 2, n * 2), 90, -90, false);
			path.Close();
			c.DrawPath(path, p);
		}

		void Star(SKPoint o, float r, SKPaint p)
		{
			using var path = new SKPath();
			for (int i = 0; i < 16; i++)
			{
				double a = i * Math.PI / 8;
				float q = i % 2 == 0 ? r : r * 0.62f;
				var pt = new SKPoint(o.X + q * (float)Math.Cos(a), o.Y + q * (float)Math.Sin(a));
				if (i == 0) path.MoveTo(pt); else path.LineTo(pt);
			}
			path.Close();
			c.DrawPath(path, p);
		}
	}

	// ------------------------------------------------------------------ stacked words
	private static void Stack(SKCanvas c, Player player, float w, float h)
	{
		var (lines, idx) = Stage.Current(player);
		var spans = Spans(player, idx);
		float cy = (h - Stage.Foot) * 0.5f + 16f, into = Stage.S.Ease(0.5);
		if (spans.Count == 0) { Type.Break(c, w / 2f, cy, 11f, player, idx, SKColors.White); return; }
		double pos = player.Position;
		int cur = 0;
		for (int i = 0; i < spans.Count; i++) if (pos >= spans[i].Start) cur = i;
		// the column turns like a drum: the word being sung is always at the centre
		float focus = Stage.S.Spring("stack" + idx, cur, 170, 22, -0.6f);
		float big = 190f * Stage.TextScale, small = 96f * Stage.TextScale;
		float Y(float d) => Math.Sign(d) * (float)(big * 0.86 * Math.Min(1, Math.Abs(d)) + small * 1.12 * Math.Max(0, Math.Abs(d) - 1));
		SKColor hot = Glass.Tone(player.Accent, 90, 74);
		for (int i = 0; i < spans.Count; i++)
		{
			float d = i - focus, near = (float)Math.Exp(-d * d * 1.3f);
			float y = cy + Y(d), fade = 1f - Math.Clamp((Math.Abs(y - cy) - (h - Stage.Foot) * 0.33f) / 110f, 0f, 1f);
			if (fade <= 0) continue;
			float size = small + (big - small) * near, ww = Glass.Width(spans[i].Text, Gfx.Bold, size);
			if (ww > w * 0.86f) { size *= w * 0.86f / ww; ww = w * 0.86f; }
			SKColor rest = i < focus ? Stage.White(0.56f) : Stage.Unsung(Stage.White(0.24f));
			SKColor ink = Glass.Mix(rest, i == cur && pos >= spans[i].Start ? Stage.Sung(Glass.Mix(SKColors.White, hot, 1f - Motion.InOut((pos - spans[i].Start) / 0.5))) : rest, near);
			var (asc, desc) = Glyphs.Metrics(Gfx.Bold, size);
			Glass.Draw(c, spans[i].Text, w / 2f - ww / 2f, y - (asc + desc) / 2f, Gfx.Bold, size, ink.Fade(fade * into));
		}
	}

	// ------------------------------------------------------------------ sailing lines
	private static void Ship(SKCanvas c, Player player, float w, float h)
	{
		var (lines, idx) = Stage.Current(player);
		double pos = player.Position;
		float cy = (h - Stage.Foot) * 0.5f + 16f, glide = Stage.S.Scroll;
		c.Save();
		c.RotateDegrees(-4f, w / 2f, cy);
		const float left = 190f;
		float maxW = w - left * 2;
		// rows keep clear of each other however tall the text is
		float tall = Type.Set(Spans(player, idx), Gfx.Bold, 112f, maxW, 2, 0f, 1.18f).Height, side = 0f;
		for (int li = Math.Max(0, idx - 1); li <= Math.Min(lines.Count - 1, idx + 1); li++)
			if (li != idx) side = Math.Max(side, Type.Set(Spans(player, li), Gfx.Bold, 112f, maxW, 2, 0f, 1.18f).Height);
		float sep = Stage.S.Spring("sep", Math.Max(250f, (tall + side * 0.56f) / 2f + 48f), 90, 19);
		// each line sails across: in from the right, a moment at the centre, out to the left
		for (int li = Math.Max(0, idx - 2); li <= Math.Min(lines.Count - 1, idx + 2); li++)
		{
			float d = li - Math.Max(0, glide), near = Math.Clamp(1f - Math.Abs(d), 0f, 1f), vis = 1f - Math.Clamp(Math.Abs(d) - 1f, 0f, 1f);
			if (vis <= 0) continue;
			var b = Type.Set(Spans(player, li), Gfx.Bold, 112f, maxW, 2, 0f, 1.18f);
			float z = 0.56f + 0.44f * near, x = left + d * 150f, y = cy + Math.Sign(d) * Math.Min(1f, Math.Abs(d)) * sep + (Math.Abs(d) > 1 ? (d - Math.Sign(d)) * 170f : 0);
			c.Save();
			c.Translate(x, y);
			c.Scale(z);
			if (b.Words.Length == 0) { Type.Break(c, 60f, 0, 11f, player, li, Stage.White(near)); c.Restore(); continue; }
			float ty = -b.Height / 2f;
			int cur = li == player.CurrentLineIndex ? Active(b, pos) : -1;
			SKRect pill = default;
			if (cur >= 0)
			{
				ref readonly var a = ref b.Words[cur];
				string k = "sail" + li + "r" + a.Row; // each row has its own pill, so it never cuts across the line
				float py = ty + a.Row * b.RowH + b.RowH / 2f;
				float px = Stage.S.Spring(k + "x", a.X, 300, 30), pw = Stage.S.Spring(k + "w", a.W, 300, 30, a.W * 0.3f), pc = py;
				pill = SKRect.Create(px - 22f, pc - b.Size * 0.62f, pw + 44f, b.Size * 1.24f);
				using var p = new SKPaint { IsAntialias = true, Color = Stage.White(near) };
				c.DrawRoundRect(pill, 26f, 26f, p);
			}
			SKColor past = Stage.White(0.36f), done = Stage.Sung(SKColors.White), todo = Stage.Unsung(Stage.White(0.36f));
			SKColor Tint(in Word word) => Glass.Mix(past, li < player.CurrentLineIndex || (li == player.CurrentLineIndex && pos >= word.Start) ? done : todo, near).Fade(vis);
			foreach (var word in b.Words) Glyphs.Draw(c, word.Text, word.X, ty + word.Base, b.Face, b.Size, Tint(word), b.Tracking);
			if (cur >= 0)
			{
				// inside the pill the type is dark; the boundary moves with it
				c.Save();
				using var clip = new SKPath();
				clip.AddRoundRect(pill, 26f, 26f);
				c.ClipPath(clip, SKClipOperation.Intersect, true);
				foreach (var word in b.Words) Glyphs.Draw(c, word.Text, word.X, ty + word.Base, b.Face, b.Size, new SKColor(14, 14, 20).Fade(near), b.Tracking);
				c.Restore();
			}
			c.Restore();
		}
		c.Restore();
	}

	// ------------------------------------------------------------------ tree branch
	private static void Branches(SKCanvas c, Player player, float w, float h, double time)
	{
		var (lines, idx) = Stage.Current(player);
		float cy = (h - Stage.Foot) * 0.5f + 16f, into = Stage.S.Ease(0.6);
		int prev = Stage.S.Previous;
		if (into < 0.98f && prev >= 0 && prev < lines.Count) Bough(prev, 1f - into, true);
		Bough(idx, 1f, false);

		void Bough(int li, float alpha, bool old)
		{
			var spans = Spans(player, li);
			double pos = old ? double.MaxValue : player.Position;
			if (spans.Count == 0) { Type.Break(c, w / 2f, cy, 11f, player, li, Stage.White(alpha)); return; }
			int n = spans.Count;
			float size = 84f * Stage.TextScale, len = w - 260f;
			// neighbours sit on opposite sides, so each word may use the space of about two
			float need = 0;
			for (int i = 0; i + 2 < n; i++) need = Math.Max(need, (Glyphs.Measure(spans[i].Text, Gfx.Bold, size) + Glyphs.Measure(spans[i + 2].Text, Gfx.Bold, size)) / 2f + 44f);
			float slot = len / n;
			if (need > slot * 2) size *= slot * 2 / need;
			bool rtl = Glyphs.IsRtl(lines[li].Text);
			float sway = Motion.Reduced ? 0 : (float)Math.Sin(time * 0.6) * 5f, flip = li % 2 == 0 ? 1f : -1f;
			SKPoint At(float u)
			{
				float x = 130f + len * u;
				if (rtl) x = w - x;
				return new SKPoint(x, cy + flip * (70f - 140f * u) + (float)Math.Sin(u * 5.2 + li) * 26f + sway * u);
			}
			double end = spans[n - 1].End, start = lines[li].Start;
			float grown = 0;
			for (int i = 0; i < n; i++) if (pos >= spans[i].Start) grown = (i + (float)Gfx.Prog(spans[i], pos)) / n;
			SKColor bark = Glass.Mix(Glass.Tone(player.Accent, 40, 66), new SKColor(196, 158, 116), 0.55f), leafA = Glass.Tone(player.Accent, 66, 62), leafB = Glass.Tone(player.Accent2, 60, 60);
			using var p = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round, Style = SKPaintStyle.Stroke };
			void Limb(float to, SKColor color)
			{
				const int seg = 60;
				for (int s = 0; s < seg * to; s++)
				{
					float u0 = s / (float)seg, u1 = Math.Min(to, (s + 1) / (float)seg);
					p.StrokeWidth = 11f - 7.5f * u0;
					p.Color = color;
					c.DrawLine(At(u0), At(u1), p);
				}
			}
			if (!old) Limb(1f, Glass.Mix(new SKColor(22, 18, 30), bark, 0.34f));
			if (!old) Limb(Math.Min(1f, grown), bark); else Limb(1f, bark.Fade(alpha));
			for (int i = 0; i < n; i++)
			{
				float u = (i + 0.5f) / n, side = i % 2 == 0 ? -1 : 1;
				var node = At(u);
				float bloom = old ? 1f : Glass.SpringT((float)Math.Clamp((pos - spans[i].Start) / 0.6, 0, 1));
				var tip = new SKPoint(node.X + 14f, node.Y + side * (46f + size * 0.1f));
				p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 3.5f; p.Color = bark.Fade(alpha * (0.35f + 0.65f * Math.Min(1, bloom)));
				using (var stem = new SKPath()) { stem.MoveTo(node); stem.QuadTo(node.X + 2f, node.Y + side * 24f, tip.X, tip.Y); c.DrawPath(stem, p); }
				p.Style = SKPaintStyle.Fill;
				for (int l = 0; l < 3 && bloom > 0.02f; l++)
				{
					p.Color = Glass.Mix(leafA, leafB, (i + l) % 3 / 2f).Fade(alpha * Math.Min(1, bloom));
					Leaf(tip, side * (l - 1) * 52f + (side < 0 ? -90 : 90) + (l == 1 ? 24f : 0), (l == 1 ? 34f : 27f) * bloom);
				}
				float ww = Glass.Width(spans[i].Text, Gfx.Bold, size);
				var (asc, desc) = Glyphs.Metrics(Gfx.Bold, size);
				float ty = tip.Y + side * (46f + size * 0.42f) - (asc + desc) / 2f, tx = Math.Clamp(node.X + 14f - ww / 2f, 60f, w - 60f - ww);
				SKColor ink = Glass.Mix(Stage.Unsung(Stage.White(0.30f)), Stage.Sung(SKColors.White), Math.Min(1f, Motion.OutCubic((pos - spans[i].Start) / 0.35)));
				Glass.Draw(c, spans[i].Text, tx, ty, Gfx.Bold, size, ink.Fade(old ? alpha : Math.Max(into, 0.01f)));
			}

			void Leaf(SKPoint o, float deg, float r)
			{
				using var leaf = new SKPath();
				leaf.MoveTo(0, 0); leaf.QuadTo(r * 0.5f, -r * 0.42f, r, 0); leaf.QuadTo(r * 0.5f, r * 0.42f, 0, 0); leaf.Close();
				c.Save(); c.Translate(o.X, o.Y); c.RotateDegrees(deg); c.DrawPath(leaf, p); c.Restore();
			}
		}
	}

	// ------------------------------------------------------------------ picture words
	private static void Pictures(SKCanvas c, Player player, float w, float h)
	{
		double pos = player.Position;
		Type.Roll(c, player, w / 2f, (h - Stage.Foot) * 0.5f + 40f, new Type.RollStyle
		{
			Face = Gfx.Bold, Size = 104f, MaxW = w * 0.84f, Rows = 3, Before = 0, After = 0, Gap = 130f, Context = 0.9f, Leading = 2.1f, MaxH = 720f,
			Row = (li, cy, focus, vis, b, z) =>
			{
				if (focus <= 0.02f) return;
				c.Save();
				c.Translate(w / 2f, cy); c.Scale(z); c.Translate(-b.Width / 2f, -b.Height / 2f);
				foreach (var word in b.Words)
				{
					string? pic = IconMap.For(word.Text);
					if (pic == null) continue;
					float pop = li < player.CurrentLineIndex || Motion.Reduced ? (pos >= word.Start ? 1f : 0f) : Glass.SpringT((float)Math.Clamp((pos - word.Start) / 0.55, 0, 1));
					if (pop <= 0.01f) continue;
					float s = b.Size * 0.92f * (0.4f + 0.6f * pop), pw = Glyphs.Measure(pic, Gfx.Emoji, s);
					var (asc, desc) = Glyphs.Metrics(Gfx.Emoji, s);
					Glyphs.Draw(c, pic, word.X + word.W / 2f - pw / 2f, word.Base - b.Size * 1.24f - (asc + desc) / 2f, Gfx.Emoji, s, Stage.White(Math.Min(1f, pop) * focus * vis));
				}
				c.Restore();
			}
		});
	}
}
