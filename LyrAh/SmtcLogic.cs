using System;
using System.Collections.Generic;

namespace LyrAh;

/// <summary>Playback status values that match Windows SMTC, without a WinRT dependency.</summary>
public enum SmtcPlaybackStatus
{
	Closed,
	Opened,
	Changing,
	Stopped,
	Playing,
	Paused
}

/// <summary>Plain session facts used to pick which media session LyrAh should follow.</summary>
public sealed class SmtcSessionInfo
{
	public SmtcSessionInfo(string? sourceAppUserModelId, SmtcPlaybackStatus status, bool isCurrent)
	{
		SourceAppUserModelId = sourceAppUserModelId;
		Status = status;
		IsCurrent = isCurrent;
	}

	public string? SourceAppUserModelId { get; }
	public SmtcPlaybackStatus Status { get; }
	public bool IsCurrent { get; }
}

/// <summary>
/// Chooses the session LyrAh should follow: prefer a Playing session;
/// if several are playing, prefer one whose AUMID contains "Spotify";
/// otherwise the system's current session (or the first remaining session).
/// </summary>
public static class SmtcSessionPicker
{
	public static int PickIndex(IReadOnlyList<SmtcSessionInfo> sessions)
	{
		if (sessions == null || sessions.Count == 0)
			return -1;

		List<int> playing = new List<int>();
		for (int i = 0; i < sessions.Count; i++)
		{
			if (sessions[i].Status == SmtcPlaybackStatus.Playing)
				playing.Add(i);
		}

		if (playing.Count > 0)
		{
			List<int> spotify = new List<int>();
			for (int i = 0; i < playing.Count; i++)
			{
				if (SmtcSource.IsSpotify(sessions[playing[i]].SourceAppUserModelId))
					spotify.Add(playing[i]);
			}
			if (spotify.Count > 0)
			{
				for (int i = 0; i < spotify.Count; i++)
				{
					if (sessions[spotify[i]].IsCurrent)
						return spotify[i];
				}
				return spotify[0];
			}
			for (int i = 0; i < playing.Count; i++)
			{
				if (sessions[playing[i]].IsCurrent)
					return playing[i];
			}
			return playing[0];
		}

		for (int i = 0; i < sessions.Count; i++)
		{
			if (sessions[i].IsCurrent)
				return i;
		}
		return 0;
	}

	public static SmtcSessionInfo? PickBest(IReadOnlyList<SmtcSessionInfo> sessions)
	{
		int i = PickIndex(sessions);
		if (i < 0)
			return null;
		return sessions[i];
	}
}

/// <summary>
/// Live position = Position + (now - LastUpdatedTime) * PlaybackRate while playing,
/// clamped to [StartTime, EndTime].
/// </summary>
public static class SmtcTimeline
{
	public static TimeSpan Interpolate(
		TimeSpan position,
		TimeSpan start,
		TimeSpan end,
		DateTimeOffset lastUpdated,
		DateTimeOffset now,
		bool playing,
		double playbackRate = 1.0)
	{
		TimeSpan live = position;
		if (playing)
		{
			TimeSpan elapsed = now - lastUpdated;
			if (elapsed > TimeSpan.Zero)
			{
				double rate = playbackRate > 0.0 ? playbackRate : 1.0;
				live = position + TimeSpan.FromTicks((long)(elapsed.Ticks * rate));
			}
		}
		if (live < start)
			return start;
		if (end > start && live > end)
			return end;
		return live;
	}

	public static bool IsUsableStamp(DateTimeOffset stamp, DateTimeOffset now)
	{
		if (stamp.Year < 2000)
			return false;
		if (stamp > now + TimeSpan.FromSeconds(2))
			return false;
		if (now - stamp > TimeSpan.FromHours(2))
			return false;
		return true;
	}

	public static double ProgressSeconds(TimeSpan interpolated, TimeSpan start, TimeSpan end)
	{
		double progress = interpolated.TotalSeconds - start.TotalSeconds;
		double dur = end.TotalSeconds - start.TotalSeconds;
		if (progress < 0)
			return 0;
		if (dur > 0 && progress > dur)
			return dur;
		return progress;
	}

	public static double DurationSeconds(TimeSpan start, TimeSpan end)
	{
		double dur = end.TotalSeconds - start.TotalSeconds;
		return dur > 0 ? dur : 0;
	}
}

/// <summary>Stable track identity and change detection (title + artist + duration).</summary>
public static class SmtcTrack
{
	public static string MakeId(string title, string artist, double durationSec)
	{
		int d = durationSec > 0.5 ? (int)Math.Round(durationSec) : 0;
		return (title ?? "").Trim() + "\u001f" + (artist ?? "").Trim() + "\u001f" + d.ToString();
	}

	public static bool IsSameTrack(string? titleA, string? artistA, double durA, string? titleB, string? artistB, double durB)
	{
		if (!string.Equals(Norm(titleA), Norm(titleB), StringComparison.Ordinal))
			return false;
		if (!string.Equals(Norm(artistA), Norm(artistB), StringComparison.Ordinal))
			return false;
		// A still-unknown duration should not look like a new track.
		if (durA < 0.5 || durB < 0.5)
			return true;
		return Math.Abs(durA - durB) < 2.0;
	}

	private static string Norm(string? s)
	{
		if (string.IsNullOrWhiteSpace(s))
			return "";
		return s.Trim().ToLowerInvariant();
	}
}

/// <summary>Maps a Windows SourceAppUserModelId to a short, displayable app name.</summary>
public static class SmtcSource
{
	public static bool IsSpotify(string? aumid)
	{
		return !string.IsNullOrEmpty(aumid) &&
		       aumid.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	public static string? FriendlyName(string? aumid)
	{
		if (string.IsNullOrWhiteSpace(aumid))
			return null;
		string s = aumid;
		if (IsSpotify(s))
			return "Spotify";
		if (Contains(s, "AppleMusic") || Contains(s, "AppleInc.AppleMusic") || Contains(s, "iTunes"))
			return "Apple Music";
		if (Contains(s, "YouTubeMusic") || Contains(s, "YoutubeMusic"))
			return "YouTube Music";
		if (Contains(s, "Chrome") || Contains(s, "Google.Chrome"))
			return "Chrome";
		if (Contains(s, "MSEdge") || Contains(s, "MicrosoftEdge") || Contains(s, "msedge"))
			return "Edge";
		if (Contains(s, "Firefox") || Contains(s, "Mozilla"))
			return "Firefox";
		if (Contains(s, "AmazonMusic"))
			return "Amazon Music";
		if (Contains(s, "ZuneMusic") || Contains(s, "Microsoft.Zune") || Contains(s, "WindowsMedia") || Contains(s, "MediaPlayer"))
			return "Media Player";
		if (Contains(s, "vlc") || Contains(s, "VideoLAN"))
			return "VLC";
		return Fallback(s);
	}

	private static bool Contains(string hay, string token) =>
		hay.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

	private static string? Fallback(string aumid)
	{
		string s = aumid;
		int bang = s.IndexOf('!');
		if (bang > 0)
			s = s.Substring(0, bang);
		int lastSlash = s.LastIndexOfAny(new[] { '\\', '/' });
		if (lastSlash >= 0 && lastSlash < s.Length - 1)
			s = s.Substring(lastSlash + 1);
		if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			s = s.Substring(0, s.Length - 4);
		int us = s.IndexOf('_');
		if (us > 0)
			s = s.Substring(0, us);
		int dot = s.LastIndexOf('.');
		if (dot > 0 && dot < s.Length - 1)
			s = s.Substring(dot + 1);
		s = s.Trim();
		return s.Length == 0 ? null : s;
	}
}

/// <summary>A single raw SMTC timeline reading (not interpolated).</summary>
public readonly record struct SmtcTimelineSample(
	TimeSpan Position,
	TimeSpan Start,
	TimeSpan End,
	DateTimeOffset LastUpdated,
	bool Playing,
	double Rate)
{
	public SmtcTimelineSample WithUsableStamp(DateTimeOffset now)
	{
		if (SmtcTimeline.IsUsableStamp(LastUpdated, now))
			return this;
		return this with { LastUpdated = now };
	}
}

/// <summary>
/// Holds the last trustworthy raw timeline sample. Spotify and Chrome often
/// leave Position unchanged and refresh LastUpdatedTime to "now" on every poll;
/// those readings must not become a new anchor, or the playhead jumps back
/// and the lyrics stick.
/// </summary>
public sealed class SmtcClock
{
	public const double PositionEpsilonSec = 0.2;

	private SmtcTimelineSample? _held;

	public SmtcTimelineSample? Held => _held;

	public void Reset()
	{
		_held = null;
	}

	public SmtcTimelineSample Hold(SmtcTimelineSample incoming, DateTimeOffset now)
	{
		SmtcTimelineSample sample = incoming.WithUsableStamp(now);
		if (sample.Rate <= 0.0)
			sample = sample with { Rate = 1.0 };

		if (_held is not SmtcTimelineSample held)
		{
			_held = sample;
			return sample;
		}

		if (held.Playing && !sample.Playing)
		{
			TimeSpan live = SmtcTimeline.Interpolate(held.Position, held.Start, held.End, held.LastUpdated, now, playing: true, held.Rate);
			var frozen = sample with { Position = live, LastUpdated = now, Playing = false };
			_held = frozen;
			return frozen;
		}

		if (!held.Playing && sample.Playing)
		{
			double frozen = SmtcTimeline.ProgressSeconds(held.Position, held.Start, held.End);
			double incomingProgress = SmtcTimeline.ProgressSeconds(sample.Position, sample.Start, sample.End);
			if (incomingProgress < frozen - 0.5)
			{
				// Resume reported a stale position. Keep the frozen playhead and start interpolating from now.
				var continued = sample with { Position = held.Position, LastUpdated = now };
				_held = continued;
				return continued;
			}
			_held = sample;
			return sample;
		}

		bool positionChanged = Math.Abs((sample.Position - held.Position).TotalSeconds) > PositionEpsilonSec;
		bool rateChanged = Math.Abs(sample.Rate - held.Rate) > 0.01;
		if (positionChanged || rateChanged)
		{
			_held = sample;
			return sample;
		}

		// Same (stale) Position: keep the previous LastUpdatedTime so interpolation keeps running.
		var kept = held with { Start = sample.Start, End = sample.End };
		_held = kept;
		return kept;
	}

	public TimeSpan Live(DateTimeOffset now)
	{
		if (_held is not SmtcTimelineSample held)
			return TimeSpan.Zero;
		return SmtcTimeline.Interpolate(held.Position, held.Start, held.End, held.LastUpdated, now, held.Playing, held.Rate);
	}
}
