using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;
#if WINDOWS
using Windows.Media.Control;
using Windows.Storage.Streams;
#endif

namespace LyrAh;

/// <summary>
/// Windows System Media Transport Controls source. All WinRT use is confined to this type
/// and is compiled only for the windows TFM. On any other OS, or if SMTC cannot start,
/// reads return null and the stage stays in its existing attract state.
/// </summary>
public sealed class SmtcPlayer : IDisposable
{
	public static string LastError { get; private set; } = "";

	private readonly object _gate = new object();
	private readonly SemaphoreSlim _wake = new SemaphoreSlim(0, 1);
	private readonly SemaphoreSlim _refresh = new SemaphoreSlim(1, 1);
	private TrackSnapshot? _current;
	private SKBitmap? _cover;
	private string _propsKey = "";
	private readonly SmtcClock _timeline = new SmtcClock();
	private bool _disposed;

#if WINDOWS
	private GlobalSystemMediaTransportControlsSessionManager? _mgr;
	private GlobalSystemMediaTransportControlsSession? _session;
#endif

	public TrackSnapshot? Current
	{
		get { lock (_gate) return _current; }
	}

	public SKBitmap? Cover
	{
		get { lock (_gate) return _cover; }
	}

	public void Pulse()
	{
		try
		{
			if (_wake.CurrentCount == 0)
				_wake.Release();
		}
		catch
		{
		}
	}

	/// <summary>
	/// Transport control for the bound session (lock-screen widget buttons).
	/// Awaited, with the WinRT result honoured: returns (Ok, Detail) and logs every
	/// attempt to lyrah-debug.log. The 1.4.2 version fired these calls unawaited and
	/// discarded the returned bool, so a refused command looked identical to success.
	/// </summary>
	public async Task<(bool Ok, string Detail)> PlayPauseAsync(bool playing)
	{
#if WINDOWS
		var s = _session;
		if (s == null)
		{
			DebugLog.Write("transport playpause: NO SESSION bound");
			return (false, "no media session");
		}
		try
		{
			bool ok = await (playing ? s.TryPauseAsync() : s.TryPlayAsync()).AsTask().ConfigureAwait(false);
			string detail = $"session={SafeAumid(s)} try{(playing ? "Pause" : "Play")} -> {ok}";
			DebugLog.Write("transport: " + detail);
			return (ok, detail);
		}
		catch (Exception ex)
		{
			DebugLog.Write($"transport playpause EXCEPTION: {ex.GetType().Name}: {ex.Message}");
			return (false, ex.Message);
		}
#else
		DebugLog.Write("transport playpause: not a Windows build");
		return (false, "not a Windows build");
#endif
	}

	public async Task<(bool Ok, string Detail)> SkipNextAsync()
	{
#if WINDOWS
		var s = _session;
		if (s == null)
		{
			DebugLog.Write("transport skipnext: NO SESSION bound");
			return (false, "no media session");
		}
		try
		{
			bool ok = await s.TrySkipNextAsync().AsTask().ConfigureAwait(false);
			string detail = $"session={SafeAumid(s)} trySkipNext -> {ok}";
			DebugLog.Write("transport: " + detail);
			return (ok, detail);
		}
		catch (Exception ex)
		{
			DebugLog.Write($"transport skipnext EXCEPTION: {ex.GetType().Name}: {ex.Message}");
			return (false, ex.Message);
		}
#else
		DebugLog.Write("transport skipnext: not a Windows build");
		return (false, "not a Windows build");
#endif
	}

	public async Task<(bool Ok, string Detail)> SkipPreviousAsync()
	{
#if WINDOWS
		var s = _session;
		if (s == null)
		{
			DebugLog.Write("transport skipprev: NO SESSION bound");
			return (false, "no media session");
		}
		try
		{
			bool ok = await s.TrySkipPreviousAsync().AsTask().ConfigureAwait(false);
			string detail = $"session={SafeAumid(s)} trySkipPrevious -> {ok}";
			DebugLog.Write("transport: " + detail);
			return (ok, detail);
		}
		catch (Exception ex)
		{
			DebugLog.Write($"transport skipprev EXCEPTION: {ex.GetType().Name}: {ex.Message}");
			return (false, ex.Message);
		}
#else
		DebugLog.Write("transport skipprev: not a Windows build");
		return (false, "not a Windows build");
#endif
	}

#if WINDOWS
	private static string SafeAumid(GlobalSystemMediaTransportControlsSession s)
	{
		try { return s.SourceAppUserModelId ?? "?"; }
		catch { return "?"; }
	}
#endif

	public Task WaitAsync(TimeSpan delay, CancellationToken ct)
	{
		return Task.WhenAny(_wake.WaitAsync(ct), Task.Delay(delay, ct));
	}

	public async Task StartAsync(CancellationToken ct)
	{
#if !WINDOWS
		LastError = "";
		await Task.CompletedTask;
#else
		if (!OperatingSystem.IsWindows())
			return;
		try
		{
			if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
				return;
		}
		catch
		{
		}
		try
		{
			_mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(ct).ConfigureAwait(false);
			_mgr.SessionsChanged += OnSessionsChanged;
			await RefreshAsync(full: true).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			// shown on the idle screen, where "play something" would be misleading
			if (ex is not OperationCanceledException) LastError = "Windows did not share media information. Restart LyrAh to try again.";
			DebugLog.Write($"smtc start failed: {ex.GetType().Name}: {ex.Message}");
			_mgr = null;
		}
#endif
	}

#if WINDOWS
	private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
	{
		_ = RefreshAsync(full: true);
	}

	private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
	{
		_ = RefreshAsync(full: true);
	}

	private void OnTimelineChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
	{
		_ = RefreshAsync(full: false);
	}

	private void OnPlaybackChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
	{
		_ = RefreshAsync(full: false);
	}

	private async Task RefreshAsync(bool full)
	{
		if (_disposed)
			return;
		if (!await _refresh.WaitAsync(0).ConfigureAwait(false))
			return;
		try
		{
			await RefreshCore(full).ConfigureAwait(false);
		}
		catch
		{
		}
		finally
		{
			try { _refresh.Release(); } catch { }
		}
	}

	private async Task RefreshCore(bool full)
	{
		var mgr = _mgr;
		if (mgr == null)
			return;

		IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions;
		GlobalSystemMediaTransportControlsSession? systemCurrent = null;
		try { sessions = mgr.GetSessions(); }
		catch { return; }
		try { systemCurrent = mgr.GetCurrentSession(); }
		catch { }

		var infos = new List<SmtcSessionInfo>(sessions.Count);
		string? currentId = null;
		try { currentId = systemCurrent?.SourceAppUserModelId; }
		catch { }
		bool currentTagged = false;
		foreach (var s in sessions)
		{
			SmtcPlaybackStatus status = SmtcPlaybackStatus.Stopped;
			string? aumid = null;
			try { aumid = s.SourceAppUserModelId; }
			catch { }
			try
			{
				var info = s.GetPlaybackInfo();
				status = MapStatus(info?.PlaybackStatus);
			}
			catch { }
			bool isCurrent = !currentTagged && currentId != null &&
			                 string.Equals(aumid, currentId, StringComparison.OrdinalIgnoreCase);
			if (isCurrent)
				currentTagged = true;
			infos.Add(new SmtcSessionInfo(aumid, status, isCurrent));
		}

		int idx = SmtcSessionPicker.PickIndex(infos);
		GlobalSystemMediaTransportControlsSession? best = idx >= 0 && idx < sessions.Count ? sessions[idx] : null;
		BindSession(best);

		if (best == null)
		{
			_timeline.Reset();
			lock (_gate) { _current = null; }
			Pulse();
			return;
		}

		string title;
		string artist;
		string album;
		SKBitmap? cover;
		string propsKey;
		lock (_gate)
		{
			title = _current?.Title ?? "";
			artist = _current?.Artist ?? "";
			album = _current?.Album ?? "";
			cover = _cover;
			propsKey = _propsKey;
		}

		if (full || string.IsNullOrEmpty(title))
		{
			GlobalSystemMediaTransportControlsSessionMediaProperties? props = null;
			try { props = await best.TryGetMediaPropertiesAsync().AsTask().ConfigureAwait(false); }
			catch { }
			if (props != null)
			{
				title = props.Title ?? "";
				artist = props.Artist ?? "";
				album = props.AlbumTitle ?? "";
				string key = title + "\u001f" + artist + "\u001f" + album;
				if (key != propsKey || cover == null)
				{
					SKBitmap? decoded = await DecodeThumbnailAsync(props.Thumbnail).ConfigureAwait(false);
					if (decoded != null)
						cover = decoded;
					propsKey = key;
				}
			}
		}

		if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
		{
			_timeline.Reset();
			lock (_gate) { _current = null; }
			Pulse();
			return;
		}

		GlobalSystemMediaTransportControlsSessionTimelineProperties? tl = null;
		GlobalSystemMediaTransportControlsSessionPlaybackInfo? playback = null;
		try { tl = best.GetTimelineProperties(); }
		catch { }
		try { playback = best.GetPlaybackInfo(); }
		catch { }

		bool playing = playback != null &&
		               playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
		TimeSpan start = tl?.StartTime ?? TimeSpan.Zero;
		TimeSpan end = tl?.EndTime ?? TimeSpan.Zero;
		TimeSpan position = tl?.Position ?? TimeSpan.Zero;
		DateTimeOffset lastUpdated = tl?.LastUpdatedTime ?? default;
		double rate = 1.0;
		try
		{
			double? reportedRate = playback?.PlaybackRate;
			if (reportedRate is double r && r > 0)
				rate = r;
		}
		catch { }
		DateTimeOffset now = DateTimeOffset.Now;
		SmtcTimelineSample held = _timeline.Hold(
			new SmtcTimelineSample(position, start, end, lastUpdated, playing, rate), now);
		double duration = SmtcTimeline.DurationSeconds(held.Start, held.End);
		// Pass the RAW held position to Player; Player interpolates from TimelineStamp.
		double progress = SmtcTimeline.ProgressSeconds(held.Position, held.Start, held.End);
		string? source = null;
		try { source = SmtcSource.FriendlyName(best.SourceAppUserModelId); }
		catch { }
		string id = SmtcTrack.MakeId(title, artist, duration);
		var snap = new TrackSnapshot(id, title, artist, duration, progress, held.Playing, null, album, source, held.LastUpdated, held.Rate);

		lock (_gate)
		{
			_current = snap;
			_cover = cover;
			_propsKey = propsKey;
		}
		Pulse();
	}

	private void BindSession(GlobalSystemMediaTransportControlsSession? next)
	{
		if (ReferenceEquals(_session, next))
			return;
		UnhookSession(_session);
		_session = next;
		_timeline.Reset();
		if (next == null)
			return;
		try
		{
			next.MediaPropertiesChanged += OnMediaPropertiesChanged;
			next.TimelinePropertiesChanged += OnTimelineChanged;
			next.PlaybackInfoChanged += OnPlaybackChanged;
		}
		catch
		{
			_session = null;
		}
	}

	private void UnhookSession(GlobalSystemMediaTransportControlsSession? session)
	{
		if (session == null)
			return;
		try { session.MediaPropertiesChanged -= OnMediaPropertiesChanged; } catch { }
		try { session.TimelinePropertiesChanged -= OnTimelineChanged; } catch { }
		try { session.PlaybackInfoChanged -= OnPlaybackChanged; } catch { }
	}

	private static SmtcPlaybackStatus MapStatus(GlobalSystemMediaTransportControlsSessionPlaybackStatus? status)
	{
		return status switch
		{
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed => SmtcPlaybackStatus.Closed,
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Opened => SmtcPlaybackStatus.Opened,
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing => SmtcPlaybackStatus.Changing,
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped => SmtcPlaybackStatus.Stopped,
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => SmtcPlaybackStatus.Playing,
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => SmtcPlaybackStatus.Paused,
			_ => SmtcPlaybackStatus.Stopped
		};
	}

	private static async Task<SKBitmap?> DecodeThumbnailAsync(IRandomAccessStreamReference? thumb)
	{
		if (thumb == null)
			return null;
		try
		{
			using IRandomAccessStreamWithContentType ras = await thumb.OpenReadAsync().AsTask().ConfigureAwait(false);
			ulong size64 = ras.Size;
			if (size64 == 0 || size64 > 20_000_000)
				return null;
			uint size = (uint)size64;
			var reader = new DataReader(ras.GetInputStreamAt(0));
			try
			{
				await reader.LoadAsync(size).AsTask().ConfigureAwait(false);
				byte[] bytes = new byte[size];
				reader.ReadBytes(bytes);
				return SKBitmap.Decode(bytes);
			}
			finally
			{
				reader.Dispose();
			}
		}
		catch
		{
			return null;
		}
	}
#endif

	public void Dispose()
	{
		_disposed = true;
#if WINDOWS
		UnhookSession(_session);
		_session = null;
		try
		{
			if (_mgr != null)
				_mgr.SessionsChanged -= OnSessionsChanged;
		}
		catch { }
		_mgr = null;
#endif
		try { _wake.Dispose(); } catch { }
		try { _refresh.Dispose(); } catch { }
	}
}
