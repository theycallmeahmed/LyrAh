using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;

namespace LyrAh;

public sealed class Player : IDisposable
{
	private readonly SmtcPlayer _smtc = new SmtcPlayer();

	private readonly CancellationTokenSource _cts = new CancellationTokenSource();

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private double _anchorProgress;

	private double _anchorTime;

	private DateTimeOffset? _anchorStamp;

	private double _anchorRate = 1.0;

	private bool _playing;

	private string? _trackId;

	private SKColor _targetAccent = new SKColor(64, 156, byte.MaxValue);

	private SKColor _targetAccent2 = new SKColor(byte.MaxValue, 94, 168);

	private SKColor[] _targetEdges = new SKColor[4]
	{
		new SKColor(120, 80, 200),
		new SKColor(byte.MaxValue, 94, 168),
		new SKColor(60, 60, 120),
		new SKColor(byte.MaxValue, 170, 60)
	};

	private readonly Config _cfg;

	private Dictionary<string, double> _offsets;

	public TrackSnapshot? Snapshot { get; private set; }

	public List<LyricLine>? Lines { get; private set; }

	public bool RealTiming { get; private set; }

	public bool LyricsLoading { get; private set; }

	public SKBitmap? Cover { get; private set; }

	public SKColor Accent { get; private set; } = new SKColor(64, 156, byte.MaxValue);


	public SKBitmap? PrevCover { get; private set; }

	public double CoverFade { get; private set; } = 1.0;


	public SKColor Accent2 { get; private set; } = new SKColor(byte.MaxValue, 94, 168);


	public SKColor[] EdgeColors { get; private set; } = new SKColor[4]
	{
		new SKColor(120, 80, 200),
		new SKColor(byte.MaxValue, 94, 168),
		new SKColor(60, 60, 120),
		new SKColor(byte.MaxValue, 170, 60)
	};


	public int CurrentLineIndex { get; private set; } = -1;


	public double Position
	{
		get
		{
			if ((object)Snapshot == null)
			{
				return 0.0;
			}
			double rate = _anchorRate > 0.0 ? _anchorRate : 1.0;
			double num;
			if (_playing)
			{
				if (_anchorStamp is DateTimeOffset stamp)
					num = _anchorProgress + (DateTimeOffset.Now - stamp).TotalSeconds * rate;
				else
					num = _anchorProgress + (_clock.Elapsed.TotalSeconds - _anchorTime) * rate;
			}
			else
			{
				num = _anchorProgress;
			}
			if (_trackId != null && _offsets.TryGetValue(_trackId, out var value))
			{
				num += value;
			}
			return Math.Clamp(num, 0.0, Math.Max(Snapshot.DurationSec, 0.0));
		}
	}

	public event Action? TrackChanged;

	public Player(Config cfg)
	{
		_cfg = cfg;
		_offsets = cfg.LoadOffsets();
		_ = RunAsync(_cts.Token);
	}

	private static SKColor LerpColor(SKColor a, SKColor b, double t)
	{
		return new SKColor((byte)((double)(int)a.Red + (double)(b.Red - a.Red) * t), (byte)((double)(int)a.Green + (double)(b.Green - a.Green) * t), (byte)((double)(int)a.Blue + (double)(b.Blue - a.Blue) * t), (byte)((double)(int)a.Alpha + (double)(b.Alpha - a.Alpha) * t));
	}

	public void Nudge(double delta)
	{
		if (_trackId != null)
		{
			double value;
			double value2 = Math.Clamp((_offsets.TryGetValue(_trackId, out value) ? value : 0.0) + delta, -10.0, 10.0);
			_offsets[_trackId] = value2;
			_cfg.SaveOffset(_trackId, value2);
		}
	}

	/// <summary>Lock-screen widget transport: toggle play/pause on the current source.
	/// Awaited end to end so the caller can toast the real outcome.</summary>
	public Task<(bool Ok, string Detail)> TogglePlayPauseAsync()
	{
		var snap = Snapshot;
		if (snap == null)
		{
			DebugLog.Write("transport toggle: no snapshot (nothing playing)");
			return Task.FromResult((false, "nothing playing"));
		}
		return _smtc.PlayPauseAsync(snap.Playing);
	}

	public Task<(bool Ok, string Detail)> NextTrackAsync() => _smtc.SkipNextAsync();

	public Task<(bool Ok, string Detail)> PreviousTrackAsync() => _smtc.SkipPreviousAsync();

	private async Task RunAsync(CancellationToken ct)
	{
		if (!Demo.Enabled)
		{
			try
			{
				await _smtc.StartAsync(ct);
			}
			catch
			{
			}
		}
		while (!ct.IsCancellationRequested)
		{
			try
			{
				if (Demo.Enabled)
				{
					ApplySnapshot(Demo.Snapshot(), null);
				}
				else
				{
					TrackSnapshot? trackSnapshot = _smtc.Current;
					if ((object)trackSnapshot != null)
						ApplySnapshot(trackSnapshot, _smtc.Cover);
					else
						ClearPlayback();
				}
			}
			catch
			{
			}
			try
			{
				if (Demo.Enabled)
					await Task.Delay(250, ct);
				else
					await _smtc.WaitAsync(TimeSpan.FromMilliseconds(500.0), ct);
			}
			catch
			{
				break;
			}
		}
	}

	private void ClearPlayback()
	{
		if ((object)Snapshot == null)
			return;
		Snapshot = null;
		Lines = null;
		RealTiming = false;
		LyricsLoading = false;
		CurrentLineIndex = -1;
		_trackId = null;
		_playing = false;
		_anchorStamp = null;
		_anchorRate = 1.0;
	}

	private void ApplySnapshot(TrackSnapshot snap, SKBitmap? sourceCover)
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		bool num = IsTrackChange(snap);
		if (snap.TimelineStamp is DateTimeOffset)
		{
			// Raw SMTC sample. Re-anchor only when the held sample actually changes;
			// never blend toward a stale Position on the 500 ms poll.
			bool sampleChanged = (object)Snapshot == null
				|| num
				|| snap.Playing != _playing
				|| Snapshot.TimelineStamp != snap.TimelineStamp
				|| Math.Abs(Snapshot.ProgressSec - snap.ProgressSec) > SmtcClock.PositionEpsilonSec
				|| Math.Abs((Snapshot.PlaybackRate <= 0 ? 1.0 : Snapshot.PlaybackRate) - (snap.PlaybackRate <= 0 ? 1.0 : snap.PlaybackRate)) > 0.01;
			if (sampleChanged)
				CommitAnchor(snap, totalSeconds);
		}
		else
		{
			// Demo and other already-live clocks: interpolate locally, re-anchor on seeks only.
			// Do not blend toward the sample — that pulls a stale playhead backwards.
			if (num || (object)Snapshot == null || snap.Playing != _playing)
			{
				CommitAnchor(snap, totalSeconds);
			}
			else
			{
				double live = _playing ? (_anchorProgress + (totalSeconds - _anchorTime) * _anchorRate) : _anchorProgress;
				if (Math.Abs(snap.ProgressSec - live) > 0.5)
					CommitAnchor(snap, totalSeconds);
			}
		}
		_playing = snap.Playing;
		Snapshot = snap;
		if (sourceCover != null && (num || Cover == null))
			SetCover(sourceCover);
		if (num && snap.TrackId != null)
		{
			_trackId = snap.TrackId;
			Lines = null;
			RealTiming = false;
			CurrentLineIndex = -1;
			this.TrackChanged?.Invoke();
			_ = LoadTrackAssetsAsync(snap);
		}
	}

	private bool IsTrackChange(TrackSnapshot snap)
	{
		if (_trackId == null || (object)Snapshot == null)
			return snap.TrackId != null;
		return !SmtcTrack.IsSameTrack(Snapshot.Title, Snapshot.Artist, Snapshot.DurationSec, snap.Title, snap.Artist, snap.DurationSec);
	}

	private void CommitAnchor(TrackSnapshot snap, double clockSeconds)
	{
		_anchorProgress = snap.ProgressSec;
		_anchorTime = clockSeconds;
		_anchorStamp = snap.TimelineStamp;
		_anchorRate = snap.PlaybackRate > 0.0 ? snap.PlaybackRate : 1.0;
	}

	private async Task LoadTrackAssetsAsync(TrackSnapshot snap)
	{
		LyricsLoading = true;
		if (Demo.Enabled && snap.TrackId == Demo.TrackId)
		{
			Lines = Demo.Lines();
			RealTiming = true;
			SetCover(Demo.Cover());
			LyricsLoading = false;
			return;
		}
		try
		{
			Task<LyricsResult?> task = Lyrics.FetchAsync(snap.Artist, snap.Title, snap.DurationSec);
			Task coverTask = LoadCoverAsync(snap.ArtUrl, snap.Title, snap.Artist, snap.DurationSec);
			LyricsResult lyrics = await task;
			await coverTask;
			if (!(Snapshot?.TrackId != snap.TrackId) && (object)lyrics != null)
			{
				Lines = lyrics.Lines;
				RealTiming = lyrics.RealTiming;
			}
		}
		catch
		{
		}
		finally
		{
			if (Snapshot?.TrackId == snap.TrackId)
			{
				LyricsLoading = false;
			}
		}
	}

	private async Task LoadCoverAsync(string? artUrl, string title, string artist, double durationSec)
	{
		SKBitmap spotifyBmp = null;
		if (!string.IsNullOrEmpty(artUrl))
		{
			spotifyBmp = await DownloadBitmapAsync(artUrl);
			if (spotifyBmp != null)
			{
				SetCover(spotifyBmp);
			}
		}
		try
		{
			string text = await ResolveHdArtUrlAsync(title, artist);
			if (text == null || text == artUrl)
			{
				return;
			}
			SKBitmap sKBitmap = await DownloadBitmapAsync(text);
			if (sKBitmap == null || (spotifyBmp != null && sKBitmap.Width <= spotifyBmp.Width))
			{
				return;
			}
			if (sKBitmap.Width < 1000 && sKBitmap.Width > 0)
			{
				double num = Math.Min(2.0, 1200.0 / (double)sKBitmap.Width);
				SKBitmap sKBitmap2 = sKBitmap.Resize(new SKImageInfo((int)((double)sKBitmap.Width * num), (int)((double)sKBitmap.Height * num)), SKFilterQuality.High);
				if (sKBitmap2 != null)
				{
					sKBitmap = sKBitmap2;
				}
			}
			SetCover(sKBitmap);
		}
		catch
		{
		}
	}

	private void SetCover(SKBitmap bmp)
	{
		PrevCover = Cover;
		Cover = bmp;
		CoverFade = 0.0;
		ExtractPalette(bmp);
	}

	private static async Task<SKBitmap?> DownloadBitmapAsync(string url)
	{
		try
		{
			using HttpClient http = new HttpClient
			{
				Timeout = TimeSpan.FromSeconds(10.0)
			};
			http.DefaultRequestHeaders.UserAgent.ParseAdd("LyrAh/3.0 (https://github.com/theycallmeahmed/LyrAh)");
			return SKBitmap.Decode(await http.GetByteArrayAsync(url));
		}
		catch
		{
			return null;
		}
	}

	private static async Task<string?> ResolveHdArtUrlAsync(string title, string artist)
	{
		string firstArtist = artist.Split(',')[0].Trim();
		using HttpClient http = new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(8.0)
		};
		http.DefaultRequestHeaders.UserAgent.ParseAdd("LyrAh/3.0 (https://github.com/theycallmeahmed/LyrAh)");
		try
		{
			string text = Uri.EscapeDataString(title + " " + firstArtist);
			if (JsonNode.Parse(await http.GetStringAsync("https://itunes.apple.com/search?term=" + text + "&entity=song&limit=5"))?["results"] is JsonArray jsonArray)
			{
				foreach (JsonNode item in jsonArray)
				{
					string s = item?["trackName"]?.GetValue<string>() ?? "";
					string text2 = item?["artworkUrl100"]?.GetValue<string>();
					if (text2 != null && Norm(s) == Norm(title))
					{
						return text2.Replace("100x100bb.jpg", "1200x1200bb.jpg");
					}
				}
			}
		}
		catch
		{
		}
		try
		{
			string text3 = Uri.EscapeDataString($"track:\"{title}\" artist:\"{firstArtist}\"");
			string text4 = JsonNode.Parse(await http.GetStringAsync("https://api.deezer.com/search?q=" + text3))?["data"]?[0]?["album"]?["cover_xl"]?.GetValue<string>();
			if (text4 != null)
			{
				return text4;
			}
		}
		catch
		{
		}
		try
		{
			string text5 = Uri.EscapeDataString($"recording:\"{title}\" AND artistname:\"{firstArtist}\"");
			string text6 = JsonNode.Parse(await http.GetStringAsync("https://musicbrainz.org/ws/2/recording/?query=" + text5 + "&fmt=json&limit=3"))?["recordings"]?[0]?["releases"]?[0]?["id"]?.GetValue<string>();
			if (text6 != null)
			{
				return "https://coverartarchive.org/release/" + text6 + "/front-1200";
			}
		}
		catch
		{
		}
		return null;
	}

	private static SKColor StripColor(SKBitmap bmp, bool horizontal, bool fromStart)
	{
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		double num4 = 0.0;
		int num5 = Math.Max(2, (horizontal ? bmp.Height : bmp.Width) / 6);
		int num6 = (horizontal ? ((!fromStart) ? (bmp.Height - num5) : 0) : 0);
		int num7 = ((!horizontal) ? bmp.Height : (fromStart ? num5 : bmp.Height));
		int num8 = ((!horizontal) ? ((!fromStart) ? (bmp.Width - num5) : 0) : 0);
		int num9 = (horizontal ? bmp.Width : (fromStart ? num5 : bmp.Width));
		for (int i = num6; i < num7; i++)
		{
			for (int j = num8; j < num9; j++)
			{
				SKColor pixel = bmp.GetPixel(j, i);
				byte b = Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue));
				byte b2 = Math.Min(pixel.Red, Math.Min(pixel.Green, pixel.Blue));
				double num10 = ((b == 0) ? 0.0 : ((double)(b - b2) / (double)(int)b));
				double num11 = 0.25 + num10 * 1.6;
				num += (double)(int)pixel.Red * num11;
				num2 += (double)(int)pixel.Green * num11;
				num3 += (double)(int)pixel.Blue * num11;
				num4 += num11;
			}
		}
		if (num4 == 0.0)
		{
			return new SKColor(90, 90, 110);
		}
		return new SKColor((byte)(num / num4), (byte)(num2 / num4), (byte)(num3 / num4));
	}

	private static string Norm(string s)
	{
		return new string(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
	}

	private void ExtractPalette(SKBitmap bmp)
	{
		try
		{
			using SKBitmap sKBitmap = bmp.Resize(new SKImageInfo(48, 48), SKFilterQuality.Medium);
			if (sKBitmap == null)
			{
				return;
			}
			_targetEdges = new SKColor[4]
			{
				StripColor(sKBitmap, horizontal: true, fromStart: true),
				StripColor(sKBitmap, horizontal: false, fromStart: false),
				StripColor(sKBitmap, horizontal: true, fromStart: false),
				StripColor(sKBitmap, horizontal: false, fromStart: true)
			};
			double num = 0.0;
			double num2 = 0.0;
			double num3 = 0.0;
			double num4 = 0.0;
			for (int i = 0; i < sKBitmap.Height; i++)
			{
				for (int j = 0; j < sKBitmap.Width; j++)
				{
					SKColor pixel = sKBitmap.GetPixel(j, i);
					pixel.ToHsl(out var _, out var s, out var l);
					if (!(l < 0.08f) && !(l > 0.95f))
					{
						double num5 = Math.Pow((double)s / 100.0, 2.0) + 0.04;
						num += (double)(int)pixel.Red * num5;
						num2 += (double)(int)pixel.Green * num5;
						num3 += (double)(int)pixel.Blue * num5;
						num4 += num5;
					}
				}
			}
			if (!(num4 <= 0.0))
			{
				new SKColor((byte)(num / num4), (byte)(num2 / num4), (byte)(num3 / num4)).ToHsl(out var h2, out var s2, out var l2);
				_targetAccent = SKColor.FromHsl(h2, Math.Max(s2, 55f), Math.Clamp(l2, 45f, 65f));
				_targetAccent2 = SKColor.FromHsl((h2 + 45f) % 360f, Math.Max(s2, 55f), Math.Clamp(l2, 45f, 65f));
			}
		}
		catch
		{
		}
	}

	public void Tick()
	{
		Accent = LerpColor(Accent, _targetAccent, 0.07);
		Accent2 = LerpColor(Accent2, _targetAccent2, 0.07);
		for (int i = 0; i < 4; i++)
		{
			EdgeColors[i] = LerpColor(EdgeColors[i], _targetEdges[i], 0.07);
		}
		if (CoverFade < 1.0)
		{
			CoverFade = Math.Min(1.0, CoverFade + 0.035);
		}
		if (Lines == null || Lines.Count == 0)
		{
			CurrentLineIndex = -1;
			return;
		}
		double position = Position;
		int currentLineIndex = -1;
		for (int j = 0; j < Lines.Count && Lines[j].Start <= position; j++)
		{
			currentLineIndex = j;
		}
		CurrentLineIndex = currentLineIndex;
	}

	public List<WordSpan> SpansFor(int idx)
	{
		if (Lines == null || idx < 0 || idx >= Lines.Count)
		{
			return new List<WordSpan>();
		}
		return Lines[idx].Words ?? Lyrics.EstimateSpans(Lines, idx, Snapshot?.DurationSec ?? 0.0);
	}

	public void Dispose()
	{
		_cts.Cancel();
		_smtc.Dispose();
	}
}
