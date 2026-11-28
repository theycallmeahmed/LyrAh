using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using SkiaSharp;

namespace LyrAh;

public sealed class LyricsView : Control
{
	private readonly Player _player;

	private readonly Func<string> _style;

	private readonly Func<string> _scene;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private int _lastLine = -2;

	private double _pulse;

	private int _transIdx = -9999;

	private double _transAt;

	private float _lyricY;

	private float _lyricV;

	private float _lyricSoft;

	private float[]? _springX;

	private float[]? _springV;

	private string _springKey = "";

	private SKPoint[]? _layoutNodes;

	private string _layoutKey = "";

	private float _layoutW;

	private float _layoutH;

	private static readonly HashSet<string> OwnBackground = new HashSet<string> { "aurora", "canvas", "glow", "editorial", "codestyle", "imessage", "urdu", "lockscreen", "notify", "maps", "wallet" };

	private static readonly SKTypeface Emoji = SKTypeface.FromFamilyName("Segoe UI Emoji") ?? SKTypeface.Default;

	private readonly Func<bool> _rimOn;

	private readonly Config _cfg;

	private readonly BeatEngine _beat;

	private readonly RimState _rimState;

	private readonly Func<string?> _toast;

	private readonly bool _watermark;

	private static float Measure(string text, SKTypeface face, float size)
	{
		using SKPaint sKPaint = new SKPaint
		{
			Typeface = face,
			TextSize = size
		};
		return sKPaint.MeasureText(text);
	}

	private static (float Ascent, float Descent) Metrics(SKTypeface face, float size)
	{
		using SKPaint sKPaint = new SKPaint
		{
			Typeface = face,
			TextSize = size
		};
		return (Ascent: sKPaint.FontMetrics.Ascent, Descent: sKPaint.FontMetrics.Descent);
	}

	public LyricsView(Player player, Func<string> style, Func<string> scene, Func<bool> rimOn, Config cfg, BeatEngine beat, RimState rimState, Func<string?>? toast = null, bool watermark = false)
	{
		_player = player;
		_style = style;
		_scene = scene;
		_rimOn = rimOn;
		_cfg = cfg;
		_beat = beat;
		_rimState = rimState;
		_toast = toast ?? ((Func<string>)(() => (string?)null));
		_watermark = watermark;
	}

	/// <summary>"LyrAh by AHMRAH" credit, bottom-centre of the fullscreen stage.
	/// Drawn once here so every style carries it identically. Medium size
	/// (22 design px), soft white, inside the rim glow. Its bottom edge sits
	/// 50 design px off the bottom edge: the Lock Screen style draws its home
	/// bar across the bottom 38 design px, and the credit must clear it.
	/// Stage only: the gallery preview constructs this view without the flag.</summary>
	private void DrawWatermark(SKCanvas canvas, float w, float h)
	{
		if (!_watermark)
		{
			return;
		}
		float fit = Layout.ContentScale(w, h);
		float size = 22f * fit;
		float cy = h - (50f + 11f) * fit;
		Glass.DrawCentered(canvas, "LyrAh by AHMRAH", w / 2f, cy, Glass.Semibold, size, new SKColor(255, 255, 255, 153));
	}

	private string? _toastShown;

	private double _toastIn;

	private double _toastAlpha;

	/// <summary>Glass capsule toast that springs up from the bottom and fades away.</summary>
	private void DrawToast(SKCanvas canvas, float w, float h)
	{
		string? text = _toast();
		double now = _clock.Elapsed.TotalSeconds;
		if (text != null && text != _toastShown)
		{
			_toastShown = text;
			_toastIn = now;
		}
		_toastAlpha += ((text != null ? 1.0 : 0.0) - _toastAlpha) * 0.18;
		if (_toastShown == null || _toastAlpha < 0.02)
		{
			if (text == null) _toastShown = null;
			return;
		}
		float rise = Glass.SpringT((float)Math.Clamp((now - _toastIn) / 0.40, 0.0, 1.0));
		float size = 17f;
		float tw = Glass.Width(_toastShown, Glass.Semibold, size);
		float ph = 48f, pw = tw + ph + 32f;
		float x = (w - pw) / 2f;
		float y = h - ph - 40f + (1f - rise) * 16f;
		var r = new SKRect(x, y, x + pw, y + ph);
		Glass.Panel(canvas, r, ph / 2f, w, h, Glass.FrostedCover(_player.Cover, w, h), Glass.Tone(_player.Accent, 60, 70), (float)_toastAlpha);
		using (var dot = new SKPaint { IsAntialias = true, Color = Glass.Tone(_player.Accent, 85, 65).WithAlpha((byte)(255 * _toastAlpha)) })
		{
			canvas.DrawCircle(x + ph / 2f + 2f, y + ph / 2f, 7f, dot);
		}
		var (a, d) = Gfx.Metrics(Glass.Semibold, size);
		Glass.Draw(canvas, _toastShown, x + ph / 2f + 18f, y + ph / 2f - (a + d) / 2f, Glass.Semibold, size, new SKColor(255, 255, 255, (byte)(245 * _toastAlpha)));
	}

	public override void Render(DrawingContext context)
	{
		context.Custom(new SkiaOp(base.Bounds, DrawSkia));
	}

	private void DrawSkia(SKCanvas canvas)
	{
		float num = (float)base.Bounds.Width;
		float num2 = (float)base.Bounds.Height;
		canvas.Clear(SKColors.Black);
		string text = _style();
		if (_player.CurrentLineIndex != _lastLine)
		{
			_lastLine = _player.CurrentLineIndex;
			_pulse = 1.0;
		}
		_pulse *= 0.94;
		if ((object)_player.Snapshot == null)
		{
			DrawAttract(canvas, num, num2);
			if (_rimOn())
			{
				RimRenderer.Draw(canvas, _player, _cfg, _beat, _rimState, num, num2);
			}
			DrawWatermark(canvas, num, num2);
			DrawToast(canvas, num, num2);
			return;
		}
		if (_player.Lines == null)
		{
			if (OwnBackground.Contains(text) || NativeStyles.Ids.Contains(text) || Cinema.Ids.Contains(text) || LyricLooks.Ids.Contains(text))
			{
				Glass.Wallpaper(canvas, _player, num, num2, _clock.Elapsed.TotalSeconds);
			}
			else
			{
				string scene = _scene();
				if (scene == "cover") DrawBackdrop(canvas, num, num2);
				else Scenes.Draw(scene, canvas, _player, num, num2, _clock.Elapsed.TotalSeconds);
			}
			DrawNoLyrics(canvas, num, num2);
			if (_rimOn())
			{
				RimRenderer.Draw(canvas, _player, _cfg, _beat, _rimState, num, num2);
			}
			DrawWatermark(canvas, num, num2);
			DrawToast(canvas, num, num2);
			return;
		}
		int currentLineIndex = _player.CurrentLineIndex;
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		if (currentLineIndex != _transIdx)
		{
			_transIdx = currentLineIndex;
			_lyricY = 12f;
			_lyricV = 0f;
			_lyricSoft = 1f;
		}
		Glass.Spring(ref _lyricY, ref _lyricV, 0f, 240f, 26f);
		_lyricSoft += (0f - _lyricSoft) * 0.22f;

		// 1. Background at full opacity — never faded, scaled or translated on a line change.
		//    A SaveLayer over the whole frame used to punch through to the black clear, which
		//    is the "black fade" on every line.
		LyrAh.Styles.Pass = 1;
		NativeStyles.Pass = 1;
		if (NativeStyles.Ids.Contains(text) || OwnBackground.Contains(text) || Cinema.Ids.Contains(text) || LyricLooks.Ids.Contains(text))
		{
			if (NativeStyles.Ids.Contains(text))
				NativeStyles.TryDraw(text, canvas, _player, num, num2, _pulse, totalSeconds);
			else
				LyrAh.Styles.Draw(text, canvas, _player, num, num2, _pulse, totalSeconds);
		}
		else
		{
			string scene = _scene();
			if (scene == "cover") DrawBackdrop(canvas, num, num2);
			else Scenes.Draw(scene, canvas, _player, num, num2, totalSeconds);
		}

		// 2. Lyrics only. Settings text scale stays; no per-line zoom or opacity fade.
		//    Styles that already animate their own incoming line keep that motion.
		//    ContentScale keeps every style inside 1366×768 through 4K and portrait.
		LyrAh.Styles.Pass = 2;
		NativeStyles.Pass = 2;
		float textScale = (float)_cfg.TextScale * Layout.ContentScale(num, num2);
		canvas.Save();
		if (Math.Abs(textScale - 1f) > 0.001f)
		{
			canvas.Translate(num / 2f, num2 / 2f);
			canvas.Scale(textScale, textScale);
			canvas.Translate((0f - num) / 2f, (0f - num2) / 2f);
		}
		bool ownMotion = text == "poster" || NativeStyles.Ids.Contains(text) || text == "imessage" || text == "inkfall" || text == "ship" || Cinema.Ids.Contains(text) || LyricLooks.Ids.Contains(text);
		if (!ownMotion && Math.Abs(_lyricY) > 0.2f)
		{
			canvas.Translate(0f, _lyricY);
		}
		// No full-layer ImageFilter blur-in — that was another per-frame allocation on the lyric pass.
		bool blurIn = false;
		if (!(text == "visual"))
		{
			if (text == "constellation")
			{
				DrawConstellation(canvas, num, num2);
			}
			else
			{
				LyrAh.Styles.Draw(text, canvas, _player, num, num2, _pulse, totalSeconds);
			}
		}
		else
		{
			DrawVisual(canvas, num, num2);
		}
		if (blurIn)
		{
			canvas.Restore();
		}
		canvas.Restore();
		LyrAh.Styles.Pass = 0;
		NativeStyles.Pass = 0;
		if (_rimOn())
		{
			RimRenderer.Draw(canvas, _player, _cfg, _beat, _rimState, num, num2);
		}
		DrawWatermark(canvas, num, num2);
		DrawToast(canvas, num, num2);
	}

	private void DrawAttract(SKCanvas canvas, float w, float h)
	{
		double t = _clock.Elapsed.TotalSeconds;
		Glass.Wallpaper(canvas, _player, w, h, t, 0.25f);
		DateTime now = DateTime.Now;
		float u = Math.Min(w / 16f, h / 9f);
		Glass.DrawCentered(canvas, now.ToString("dddd, d MMMM"), w / 2f, h * 0.22f, Glass.Semibold, u * 0.42f, new SKColor(255, 255, 255, 220));
		Glass.DrawCentered(canvas, now.ToString("h:mm"), w / 2f, h * 0.38f, Glass.ClockBold, u * 2.4f, new SKColor(255, 255, 255, 240));
		string lastError = SmtcPlayer.LastError;
		bool err = !string.IsNullOrEmpty(lastError);
		string line1 = "Play something on this PC";
		string line2 = err ? lastError : "LyrAh follows Spotify, Apple Music, or a browser";
		float cw = Math.Max(Glass.Width(line1, Glass.Semibold, u * 0.34f), Glass.Width(line2, Glass.Text, u * 0.26f)) + u * 2.2f;
		float ch = u * 1.25f;
		var r = new SKRect(w / 2f - cw / 2f, h * 0.68f, w / 2f + cw / 2f, h * 0.68f + ch);
		Glass.Panel(canvas, r, ch * 0.3f, w, h, null, null, 1f, true, 1.4f);
		Glass.AppBadge(canvas, SKRect.Create(r.Left + u * 0.3f, r.MidY - u * 0.32f, u * 0.64f, u * 0.64f), _player.Accent, _player.Accent2);
		Glass.Draw(canvas, line1, r.Left + u * 1.2f, r.Top + ch * 0.45f, Glass.Semibold, u * 0.34f, new SKColor(255, 255, 255, 240));
		Glass.Draw(canvas, line2, r.Left + u * 1.2f, r.Top + ch * 0.75f, Glass.Text, u * 0.26f, err ? new SKColor(255, 180, 170, 230) : new SKColor(255, 255, 255, 150));
		// breathing dot
		float b = (float)(0.5 + 0.5 * Math.Sin(t * 2.2));
		using var dot = new SKPaint { IsAntialias = true, Color = (err ? new SKColor(255, 105, 97) : new SKColor(48, 209, 88)).WithAlpha((byte)(150 + 100 * b)) };
		canvas.DrawCircle(r.Right - u * 0.4f, r.MidY, u * 0.08f + u * 0.03f * b, dot);
	}

	/// <summary>Track known but lyrics not (yet) available: glass card with the artwork.</summary>
	private void DrawNoLyrics(SKCanvas canvas, float w, float h)
	{
		TrackSnapshot snap = _player.Snapshot!;
		float u = Math.Min(w / 16f, h / 9f);
		float cw = Math.Min(w * 0.42f, u * 8.5f), ch = u * 2.0f;
		var r = new SKRect(w / 2f - cw / 2f, h / 2f - ch / 2f, w / 2f + cw / 2f, h / 2f + ch / 2f);
		Glass.Panel(canvas, r, u * 0.4f, w, h, Glass.FrostedCover(_player.Cover, w, h), Glass.Tone(_player.Accent, 60, 70));
		float art = ch - u * 0.6f;
		Glass.Artwork(canvas, _player.Cover, SKRect.Create(r.Left + u * 0.3f, r.Top + u * 0.3f, art, art), art * 0.14f, _player.Accent);
		float tx = r.Left + u * 0.6f + art, mw = r.Right - u * 0.3f - tx;
		Glass.Draw(canvas, Glass.Fit(snap.Title, Glass.Semibold, u * 0.4f, mw), tx, r.Top + ch * 0.38f, Glass.Semibold, u * 0.4f, SKColors.White);
		string artistLine = snap.Artist;
		if (!string.IsNullOrWhiteSpace(snap.SourceApp))
			artistLine = string.IsNullOrWhiteSpace(artistLine) ? snap.SourceApp : artistLine + "  ·  " + snap.SourceApp;
		Glass.Draw(canvas, Glass.Fit(artistLine, Glass.Text, u * 0.3f, mw), tx, r.Top + ch * 0.58f, Glass.Text, u * 0.3f, new SKColor(255, 255, 255, 170));
		string status = _player.LyricsLoading ? "Finding synced lyrics…" : "No synced lyrics for this song";
		float b = (float)(0.5 + 0.5 * Math.Sin(_clock.Elapsed.TotalSeconds * 3));
		Glass.Draw(canvas, status, tx, r.Top + ch * 0.8f, Glass.Text, u * 0.26f, new SKColor(255, 255, 255, (byte)(_player.LyricsLoading ? 110 + 90 * b : 130)));
	}

	private void DrawBackdrop(SKCanvas canvas, float w, float h)
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		SKBitmap cover = _player.Cover;
		SKBitmap prevCover = _player.PrevCover;
		if (prevCover != null && _player.CoverFade < 1.0 && prevCover != cover)
		{
			SKImage? prev = Glass.FrostedCover(prevCover, w, h);
			if (prev != null)
			{
				using SKPaint paint = new SKPaint { Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 108), FilterQuality = SKFilterQuality.Low };
				canvas.DrawImage(prev, new SKRect(0f, 0f, w, h), paint);
			}
		}
		SKImage? frosted = Glass.FrostedCover(cover, w, h);
		if (frosted != null)
		{
			double num4 = 1.05 + 0.045 * (0.5 + 0.5 * Math.Sin(totalSeconds * 0.11));
			float zoom = (float)num4;
			float num8 = (float)Math.Sin(totalSeconds * 0.07) * w * 0.012f;
			float num9 = (float)Math.Cos(totalSeconds * 0.09) * h * 0.012f;
			byte a = (byte)(220.0 * ((prevCover == null || prevCover == cover) ? 1.0 : _player.CoverFade));
			using SKPaint paint2 = new SKPaint { Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, a), FilterQuality = SKFilterQuality.Low };
			canvas.DrawImage(frosted, new SKRect(w / 2f - w * zoom / 2f + num8, h / 2f - h * zoom / 2f + num9, w / 2f + w * zoom / 2f + num8, h / 2f + h * zoom / 2f + num9), paint2);
		}
		Materials.Atmosphere(canvas, w, h, 18);
		float r1 = Math.Min(w, h) * 0.52f;
		Soft.Blob(canvas, SKRect.Create(w * (0.24f + 0.1f * (float)Math.Sin(totalSeconds * 0.13)) - r1 / 2f, h * (0.26f + 0.08f * (float)Math.Cos(totalSeconds * 0.1)) - r1 / 2f, r1, r1), _player.Accent.WithAlpha(64), 80);
		float r2 = Math.Min(w, h) * 0.46f;
		Soft.Blob(canvas, SKRect.Create(w * (0.78f + 0.09f * (float)Math.Cos(totalSeconds * 0.09 + 2.0)) - r2 / 2f, h * (0.72f + 0.09f * (float)Math.Sin(totalSeconds * 0.12 + 1.0)) - r2 / 2f, r2, r2), _player.Accent2.WithAlpha(54), 80);
		using (SKPaint paint3 = new SKPaint { Color = new SKColor(0, 0, 0, 148) })
			canvas.DrawRect(new SKRect(0f, 0f, w, h), paint3);
		using (SKPaint sKPaint = new SKPaint())
		{
			sKPaint.Shader = SKShader.CreateRadialGradient(new SKPoint(w / 2f, h / 2f), Math.Max(w, h) * 0.72f, new SKColor[2]
			{
				new SKColor(0, 0, 0, 0),
				new SKColor(0, 0, 0, 96)
			}, SKShaderTileMode.Clamp);
			canvas.DrawRect(new SKRect(0f, 0f, w, h), sKPaint);
		}
	}

	private void DrawConstellation(SKCanvas canvas, float w, float h)
	{
		SKCanvas canvas2 = canvas;
		List<LyricLine> lines = _player.Lines;
		int num = Math.Max(_player.CurrentLineIndex, 0);
		if (num >= lines.Count)
		{
			return;
		}
		List<WordSpan> list = _player.SpansFor(num);
		if (list.Count == 0)
		{
			return;
		}
		double position = _player.Position;
		float[] array = new float[list.Count];
		float[] array2 = new float[list.Count];
		float num2 = 0f;
		using (new SKPaint())
		{
			string text = $"{_player.Snapshot?.TrackId}:{num}";
			if (_springKey != text || _springX == null || _springX.Length != list.Count)
			{
				_springKey = text;
				_springX = new float[list.Count];
				_springV = new float[list.Count];
				for (int i = 0; i < list.Count; i++)
				{
					_springX[i] = 19.2f;
				}
			}
			for (int j = 0; j < list.Count; j++)
			{
				double num3 = Math.Abs((list[j].Start + list[j].End) / 2.0 - position);
				double num4 = Math.Exp((0.0 - num3 * num3) / 2.6449999999999996);
				float num5 = 64f * (float)(0.42 + 0.95 * num4);
				_springV[j] += (num5 - _springX[j]) * 0.16f;
				_springV[j] *= 0.72f;
				_springX[j] += _springV[j];
				array[j] = _springX[j];
				array2[j] = Measure(list[j].Text, Gfx.Bold, array[j]);
				num2 += array2[j] + 21.76f;
			}
			num2 -= 21.76f;
			float num6 = ((num2 > w * 0.94f) ? (w * 0.94f / num2) : 1f);
			uint seedBase = (uint)((text.GetHashCode() & 0x7FFFFFFF) * -1640531535);
			float[] array3 = new float[list.Count];
			float[] array4 = new float[list.Count];
			float num7 = 0f;
			(float Ascent, float Descent) tuple = Metrics(Gfx.Bold, 83.2f);
			float item = tuple.Ascent;
			float item2 = tuple.Descent;
			for (int k = 0; k < list.Count; k++)
			{
				array3[k] = Measure(list[k].Text, Gfx.Bold, 83.2f);
				array4[k] = item2 - item;
				num7 += array3[k];
			}
			if (num7 > w * 0.92f)
			{
				float num8 = w * 0.92f / num7;
				for (int l = 0; l < list.Count; l++)
				{
					array3[l] *= num8;
					array4[l] *= num8;
				}
			}
			SKPoint[] array5;
			if (_layoutNodes != null && _layoutKey == text && Math.Abs(_layoutW - w) < 1f && Math.Abs(_layoutH - h) < 1f)
			{
				array5 = _layoutNodes;
			}
			else
			{
				array5 = (_layoutNodes = ConstellationLayout.Place(array3, array4, w, h, seedBase));
				_layoutKey = text;
				_layoutW = w;
				_layoutH = h;
			}
			// Segments draw themselves node to node as each word
			// lands - a segment exists only once its word starts.
			for (int m = 1; m < array5.Length; m++)
			{
				double ap = Gfx.Standard(Math.Clamp((position - list[m].Start) / 0.32, 0.0, 1.0));
				if (ap <= 0.0)
				{
					continue;
				}
				SKPoint end = new SKPoint(array5[m - 1].X + (array5[m].X - array5[m - 1].X) * (float)ap, array5[m - 1].Y + (array5[m].Y - array5[m - 1].Y) * (float)ap);
				using SKPaint lp = new SKPaint
				{
					Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(54.0 * ap)),
					StrokeWidth = 1.3f,
					Style = SKPaintStyle.Stroke,
					IsAntialias = true
				};
				canvas2.DrawLine(array5[m - 1], end, lp);
			}
			for (int n = 0; n < list.Count; n++)
			{
				WordSpan wordSpan = list[n];
				// Words materialise as they are sung: nothing of a
				// word - text or sparkle - exists before its start,
				// then it grows in over ~320ms. The old blurred
				// accent glow pass is gone.
				double appear = Gfx.Standard(Math.Clamp((position - wordSpan.Start) / 0.32, 0.0, 1.0));
				if (appear <= 0.0)
				{
					continue;
				}
				float grow = (float)(0.8 + 0.2 * appear);
				float size = array[n] * num6 * grow;
				using SKFont font = new SKFont(Gfx.Bold, size);
				double num9 = ((position < wordSpan.Start) ? 0.0 : ((position > wordSpan.End) ? 1.0 : ((position - wordSpan.Start) / Math.Max(wordSpan.End - wordSpan.Start, 0.01))));
				bool flag = num9 >= 1.0;
				bool flag2 = num9 > 0.0 && num9 < 1.0;
				float num10 = array2[n] * num6 * grow;
				float num11 = array5[n].X - num10 / 2f;
				(float Ascent, float Descent) tuple2 = Metrics(Gfx.Bold, size);
				float item3 = tuple2.Ascent;
				float item4 = tuple2.Descent;
				float y = array5[n].Y - (item3 + item4) / 2f;
				SKColor sparkCol = flag2 ? _player.Accent : SKColors.White;
				int sparkBase = flag2 ? 230 : (flag ? 170 : 95);
				Sparkle(array5[n], (flag2 ? 15f : 9f) * grow, sparkCol.WithAlpha((byte)(sparkBase * appear)));
				using SKPaint paint3 = new SKPaint
				{
					Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)((flag ? 235.0 : 92.0) * appear)),
					IsAntialias = true
				};
				canvas2.DrawText(wordSpan.Text, num11, y, font, paint3);
				if (flag2)
				{
					canvas2.Save();
					canvas2.ClipRect(new SKRect(num11, 0f, num11 + num10 * (float)num9, h));
					using SKPaint paint4 = new SKPaint
					{
						Color = SKColors.White.WithAlpha((byte)(255.0 * appear)),
						IsAntialias = true
					};
					canvas2.DrawText(wordSpan.Text, num11, y, font, paint4);
					canvas2.Restore();
				}
			}
		}
		void Sparkle(SKPoint c, float r, SKColor color)
		{
			using SKPaint paint5 = new SKPaint
			{
				Color = color,
				Style = SKPaintStyle.Fill,
				IsAntialias = true
			};
			using SKPath sKPath2 = new SKPath();
			sKPath2.MoveTo(c.X, c.Y - r);
			sKPath2.LineTo(c.X + r * 0.22f, c.Y);
			sKPath2.LineTo(c.X, c.Y + r);
			sKPath2.LineTo(c.X - r * 0.22f, c.Y);
			sKPath2.Close();
			canvas2.DrawPath(sKPath2, paint5);
			using SKPath sKPath3 = new SKPath();
			sKPath3.MoveTo(c.X - r, c.Y);
			sKPath3.LineTo(c.X, c.Y - r * 0.22f);
			sKPath3.LineTo(c.X + r, c.Y);
			sKPath3.LineTo(c.X, c.Y + r * 0.22f);
			sKPath3.Close();
			canvas2.DrawPath(sKPath3, paint5);
		}
	}

	private void DrawVisual(SKCanvas canvas, float w, float h)
	{
		List<LyricLine> lines = _player.Lines;
		int currentLineIndex = _player.CurrentLineIndex;
		float num = h * 0.5f;
		if (currentLineIndex > 0)
		{
			CentreText(canvas, lines[currentLineIndex - 1].Text, w / 2f, num - 118f, 30f, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 96), Gfx.Regular);
		}
		if (currentLineIndex >= 0 && currentLineIndex < lines.Count)
		{
			List<WordSpan> list = _player.SpansFor(currentLineIndex);
			double position = _player.Position;
			float[] source = list.Select((WordSpan s) => Measure(s.Text, Gfx.Bold, 58f)).ToArray();
			float num2 = Measure(" ", Gfx.Bold, 58f);
			float num3 = source.Sum() + num2 * (float)Math.Max(list.Count - 1, 0);
			float fit = ((num3 > w * 0.94f) ? (w * 0.94f / num3) : 1f);
			using SKFont font2 = new SKFont(Gfx.Bold, 58f * fit);
			source = list.Select((WordSpan s) => Measure(s.Text, Gfx.Bold, 58f * fit)).ToArray();
			float num4 = Measure(" ", Gfx.Bold, 58f * fit);
			num3 = source.Sum() + num4 * (float)Math.Max(list.Count - 1, 0);
			float num5 = (w - num3) / 2f;
			(float Ascent, float Descent) tuple = Metrics(Gfx.Bold, 58f * fit);
			float item = tuple.Ascent;
			float item2 = tuple.Descent;
			float num6 = num - (item + item2) / 2f;
			for (int i = 0; i < list.Count; i++)
			{
				WordSpan wordSpan = list[i];
				double num7 = ((position < wordSpan.Start) ? 0.0 : ((position > wordSpan.End) ? 1.0 : ((position - wordSpan.Start) / Math.Max(wordSpan.End - wordSpan.Start, 0.01))));
				string text = IconMap.For(wordSpan.Text);
				if (text != null)
				{
					float size = 58f * fit * 0.52f;
					using SKFont font = new SKFont(Emoji, size);
					using SKPaint paint = new SKPaint
					{
						Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)((num7 > 0.0) ? 235u : 110u)),
						IsAntialias = true
					};
					float num8 = Measure(text, Emoji, size);
					var (num9, num10) = Metrics(Emoji, size);
					Glyphs.Draw(canvas, text, num5 + source[i] / 2f - num8 / 2f, num6 - 58f * fit * 0.92f - (num9 + num10) / 2f, Emoji, size, paint.Color);
				}
				using SKPaint paint2 = new SKPaint
				{
					Color = new SKColor(122, 119, 116),
					IsAntialias = true
				};
				Glyphs.Draw(canvas, wordSpan.Text, num5, num6, Gfx.Bold, 58f * fit, paint2.Color);
				if (num7 > 0.0)
				{
					canvas.Save();
					canvas.ClipRect(new SKRect(num5, 0f, num5 + source[i] * (float)num7, h));
					using SKPaint paint3 = new SKPaint
					{
						Color = SKColors.White,
						IsAntialias = true
					};
					Glyphs.Draw(canvas, wordSpan.Text, num5, num6, Gfx.Bold, 58f * fit, paint3.Color);
					canvas.Restore();
				}
				num5 += source[i] + num4;
			}
		}
		if (currentLineIndex + 1 < lines.Count)
		{
			CentreText(canvas, lines[currentLineIndex + 1].Text, w / 2f, num + 118f, 30f, new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 74), Gfx.Regular);
		}
	}

	private static void CentreText(SKCanvas canvas, string text, float cx, float cy, float size, SKColor colour, SKTypeface face)
	{
		using SKFont font = new SKFont(face, size);
		using SKPaint paint = new SKPaint
		{
			Color = colour,
			IsAntialias = true
		};
		float num = Measure(text, face, size);
		(float Ascent, float Descent) tuple = Metrics(face, size);
		float item = tuple.Ascent;
		float item2 = tuple.Descent;
		float y = cy - (item + item2) / 2f;
		Glyphs.Draw(canvas, text, cx - num / 2f, y, face, size, colour);
	}
}
