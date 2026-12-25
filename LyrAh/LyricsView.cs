using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using SkiaSharp;

namespace LyrAh;

/// <summary>Draws one frame: background, lyrics, rim, credit, toast. Used by the stage and the gallery.</summary>
public sealed class LyricsView : Control
{
	private readonly Player _player;
	private readonly Func<string> _style;
	private readonly Func<string> _scene;
	private readonly Func<bool> _rimOn;
	private readonly Config _cfg;
	private readonly BeatEngine _beat;
	private readonly RimState _rimState;
	private readonly Func<string?> _toast;
	private readonly bool _main;
	private readonly StageState _state;
	private readonly Stopwatch _clock = Stopwatch.StartNew();

	/// <summary>When set and the player has no lyrics, this one is drawn instead (gallery previews).</summary>
	internal Player? Sample { get; set; }

	public LyricsView(Player player, Func<string> style, Func<string> scene, Func<bool> rimOn, Config cfg, BeatEngine beat, RimState rimState, Func<string?>? toast = null, bool watermark = false)
	{
		_player = player;
		_style = style;
		_scene = scene;
		_rimOn = rimOn;
		_cfg = cfg;
		_beat = beat;
		_rimState = rimState;
		_toast = toast ?? (() => null);
		_main = watermark;
		_state = new StageState { Main = watermark };
	}

	public override void Render(DrawingContext context) => context.Custom(new SkiaOp(base.Bounds, DrawSkia));

	private void DrawSkia(SKCanvas canvas)
	{
		// The compositor draws on its own thread; a track change on the UI thread must not swap the
		// lyric list out from under a half-drawn frame.
		Player p = Sample != null && _player.Lines == null ? Sample : _player;
		if (p == Sample) p.Tick();
		lock (p.FrameGate) DrawFrame(canvas, p);
	}

	private string _mode = "";
	private double _modeAt = -10;

	private void DrawFrame(SKCanvas canvas, Player player)
	{
		float rw = (float)base.Bounds.Width, rh = (float)base.Bounds.Height;
		canvas.Clear(SKColors.Black);
		if (rw < 8 || rh < 8) return;
		float k = Layout.Scale(rw, rh);
		canvas.Save();
		canvas.Scale(k);
		float w = rw / k, h = rh / k;
		string style = _style();
		lock (Glyphs.DrawGate)
		{
			Stage.S = _state;
			NativeStyles.HitsSeen = false;
			Stage.TextScale = (float)Math.Clamp(_cfg.TextScale, 0.6, 1.6);
			_state.Begin(player, style);
			double t = Motion.Ambient(_clock.Elapsed.TotalSeconds);
			bool idle = player.Snapshot is null, lyrics = !idle && player.Lines is { Count: > 0 };
			string mode = idle ? "idle" : lyrics ? "lyrics:" + style : "none";
			if (mode != _mode) { _mode = mode; _modeAt = Motion.Now; }
			float into = Motion.Reduced ? 1f : Motion.OutCubic((Motion.Now - _modeAt) / 0.55);
			bool lightPage = lyrics && LyrAh.Styles.IsLight(style, player);

			if (lyrics)
			{
				LyrAh.Styles.Pass = NativeStyles.Pass = 1;
				if (LyrAh.Styles.OwnsBackground(style)) LyrAh.Styles.Draw(style, canvas, player, w, h, _state.Pulse, t);
				else Scenes.Backdrop(_scene(), canvas, player, w, h, t);
				if (into < 1f) canvas.DrawColor(Stage.Black((1f - into) * 0.6f), SKBlendMode.SrcOver);
				LyrAh.Styles.Pass = NativeStyles.Pass = 2;
				bool layer = into < 1f;
				if (layer)
				{
					using var fade = new SKPaint { Color = Stage.White(into) };
					canvas.SaveLayer(fade);
				}
				LyrAh.Styles.Draw(style, canvas, player, w, h, _state.Pulse, t);
				if (layer) canvas.Restore();
				LyrAh.Styles.Pass = NativeStyles.Pass = 0;
			}
			else
			{
				if (!idle && Cinema.Ids.Contains(style)) Cinema.Backdrop(style, canvas, player, w, h, t);
				else Glass.Wallpaper(canvas, player, w, h, t, idle ? 0.3f : 0.42f);
				if (idle) Attract.Idle(canvas, player, w, h, t, into);
				else Attract.NoLyrics(canvas, player, w, h, t, into);
			}
			if (_main) NativeStyles.HitsLive = NativeStyles.HitsSeen; // buttons exist only while they are drawn
			if (_rimOn()) RimRenderer.Draw(canvas, player, _cfg, _beat, _rimState, w, h, lightPage ? 0.4f : 1f);
			if (_main)
			{
				DrawWatermark(canvas, w, h, lightPage);
				DrawToast(canvas, player, w, h);
			}
		}
		canvas.Restore();
	}

	/// <summary>
	/// The credit, always bottom-centre. Every style keeps the last <see cref="Stage.Foot"/> units of the
	/// screen free, so it never meets a lyric or a widget.
	/// </summary>
	private static void DrawWatermark(SKCanvas canvas, float w, float h, bool lightPage)
	{
		SKColor ink = lightPage ? new SKColor(30, 24, 18, 120) : new SKColor(255, 255, 255, 112);
		Type.Label(canvas, "LyrAh by AHMRAH", w / 2f, h - 52f, Glass.Semibold, 19f, ink, tracking: 0.01f);
	}

	private string? _toastShown;

	/// <summary>Glass capsule in the top-right corner, the one spot no style uses for lyrics or controls.</summary>
	private void DrawToast(SKCanvas canvas, Player player, float w, float h)
	{
		string? text = _toast();
		if (text != null) _toastShown = text;
		float a = _toastShown == null ? 0 : _toastState.Spring("toast", text != null ? 1 : 0, 260, 26, 0);
		if (_toastShown == null) return;
		if (text == null && a < 0.01f) { _toastShown = null; return; }
		a = Math.Clamp(a, 0, 1);
		const float size = 26f, ph = 68f;
		float tw = Type.LabelWidth(_toastShown, Glass.Semibold, size, w * 0.7f), pw = tw + 72f;
		var r = SKRect.Create(w - pw - 48f, 48f - (1f - a) * 28f, pw, ph);
		Glass.Panel(canvas, r, ph / 2f, w, h, Glass.FrostedCover(player.Cover, w, h), Glass.Tone(player.Accent, 60, 70), a, true, 1.2f);
		Type.Label(canvas, _toastShown, r.MidX, r.MidY, Glass.Semibold, size, Stage.White(0.96f * a), maxW: w * 0.7f);
	}

	private readonly StageState _toastState = new();
}
