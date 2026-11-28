using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace LyrAh.Tests;

public class SmtcSessionPickerTests
{
	private static SmtcSessionInfo S(string? aumid, SmtcPlaybackStatus status, bool current = false)
		=> new SmtcSessionInfo(aumid, status, current);

	[Fact]
	public void Empty_returns_minus_one()
	{
		Assert.Equal(-1, SmtcSessionPicker.PickIndex(Array.Empty<SmtcSessionInfo>()));
		Assert.Null(SmtcSessionPicker.PickBest(Array.Empty<SmtcSessionInfo>()));
	}

	[Fact]
	public void Single_playing_is_chosen()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("Chrome", SmtcPlaybackStatus.Playing)
		};
		Assert.Equal(0, SmtcSessionPicker.PickIndex(list));
	}

	[Fact]
	public void Prefers_playing_Spotify_over_other_playing()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("Chrome", SmtcPlaybackStatus.Playing, current: true),
			S("Spotify.exe", SmtcPlaybackStatus.Playing),
			S("iTunes", SmtcPlaybackStatus.Paused)
		};
		Assert.Equal(1, SmtcSessionPicker.PickIndex(list));
	}

	[Fact]
	public void Spotify_aumid_is_matched_case_insensitively()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("chrome", SmtcPlaybackStatus.Playing),
			S("spotifyab.spotifymusic_xyz", SmtcPlaybackStatus.Playing)
		};
		Assert.Equal(1, SmtcSessionPicker.PickIndex(list));
	}

	[Fact]
	public void Several_playing_Spotify_prefers_the_current_one()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("Spotify.exe", SmtcPlaybackStatus.Playing),
			S("Spotify.exe", SmtcPlaybackStatus.Playing, current: true)
		};
		Assert.Equal(1, SmtcSessionPicker.PickIndex(list));
	}

	[Fact]
	public void Several_playing_without_Spotify_prefers_current()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("Chrome", SmtcPlaybackStatus.Playing),
			S("AppleInc.AppleMusicWin_1", SmtcPlaybackStatus.Playing, current: true)
		};
		Assert.Equal(1, SmtcSessionPicker.PickIndex(list));
	}

	[Fact]
	public void Several_playing_without_Spotify_or_current_takes_first_playing()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("Edge", SmtcPlaybackStatus.Paused, current: true),
			S("Chrome", SmtcPlaybackStatus.Playing),
			S("VLC", SmtcPlaybackStatus.Playing)
		};
		Assert.Equal(1, SmtcSessionPicker.PickIndex(list));
	}

	[Fact]
	public void Nothing_playing_falls_back_to_current_session()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("Chrome", SmtcPlaybackStatus.Paused),
			S("Spotify.exe", SmtcPlaybackStatus.Paused, current: true)
		};
		Assert.Equal(1, SmtcSessionPicker.PickIndex(list));
	}

	[Fact]
	public void Nothing_playing_and_no_current_takes_first()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("Chrome", SmtcPlaybackStatus.Paused),
			S("Spotify.exe", SmtcPlaybackStatus.Stopped)
		};
		Assert.Equal(0, SmtcSessionPicker.PickIndex(list));
	}

	[Fact]
	public void Paused_Spotify_loses_to_a_playing_browser()
	{
		var list = new List<SmtcSessionInfo>
		{
			S("Spotify.exe", SmtcPlaybackStatus.Paused, current: true),
			S("Chrome", SmtcPlaybackStatus.Playing)
		};
		Assert.Equal(1, SmtcSessionPicker.PickIndex(list));
	}
}

public class SmtcTimelineTests
{
	[Fact]
	public void Playing_adds_elapsed_since_last_update()
	{
		var last = new DateTimeOffset(2026, 11, 28, 1, 0, 0, TimeSpan.Zero);
		var now = last.AddMilliseconds(1500);
		var live = SmtcTimeline.Interpolate(
			TimeSpan.FromSeconds(10), TimeSpan.Zero, TimeSpan.FromSeconds(200), last, now, playing: true);
		Assert.Equal(11.5, live.TotalSeconds, 3);
	}

	[Fact]
	public void Paused_does_not_advance()
	{
		var last = new DateTimeOffset(2026, 11, 28, 1, 0, 0, TimeSpan.Zero);
		var now = last.AddSeconds(8);
		var live = SmtcTimeline.Interpolate(
			TimeSpan.FromSeconds(10), TimeSpan.Zero, TimeSpan.FromSeconds(200), last, now, playing: false);
		Assert.Equal(10, live.TotalSeconds, 3);
	}

	[Fact]
	public void Clamps_to_start()
	{
		var last = new DateTimeOffset(2026, 11, 28, 1, 0, 0, TimeSpan.Zero);
		var live = SmtcTimeline.Interpolate(
			TimeSpan.FromSeconds(-4), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(20), last, last, playing: false);
		Assert.Equal(2, live.TotalSeconds, 3);
	}

	[Fact]
	public void Clamps_to_end_while_playing()
	{
		var last = new DateTimeOffset(2026, 11, 28, 1, 0, 0, TimeSpan.Zero);
		var now = last.AddSeconds(50);
		var live = SmtcTimeline.Interpolate(
			TimeSpan.FromSeconds(180), TimeSpan.Zero, TimeSpan.FromSeconds(200), last, now, playing: true);
		Assert.Equal(200, live.TotalSeconds, 3);
	}

	[Fact]
	public void Future_LastUpdated_does_not_rewind()
	{
		var last = new DateTimeOffset(2026, 11, 28, 1, 0, 0, TimeSpan.Zero);
		var now = last.AddSeconds(-5);
		var live = SmtcTimeline.Interpolate(
			TimeSpan.FromSeconds(12), TimeSpan.Zero, TimeSpan.FromSeconds(200), last, now, playing: true);
		Assert.Equal(12, live.TotalSeconds, 3);
	}

	[Fact]
	public void Unknown_end_is_not_clamped_to_zero()
	{
		var last = new DateTimeOffset(2026, 11, 28, 1, 0, 0, TimeSpan.Zero);
		var now = last.AddSeconds(3);
		var live = SmtcTimeline.Interpolate(
			TimeSpan.FromSeconds(12), TimeSpan.Zero, TimeSpan.Zero, last, now, playing: true);
		Assert.Equal(15, live.TotalSeconds, 3);
	}

	[Fact]
	public void Progress_and_duration_helpers()
	{
		Assert.Equal(180, SmtcTimeline.DurationSeconds(TimeSpan.Zero, TimeSpan.FromSeconds(180)));
		Assert.Equal(0, SmtcTimeline.DurationSeconds(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10)));
		Assert.Equal(7, SmtcTimeline.ProgressSeconds(TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(20)));
		Assert.Equal(0, SmtcTimeline.ProgressSeconds(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(20)));
		Assert.Equal(15, SmtcTimeline.ProgressSeconds(TimeSpan.FromSeconds(40), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(20)));
	}
}

public class SmtcTrackAndSourceTests
{
	[Fact]
	public void Same_title_artist_treats_unknown_duration_as_same_track()
	{
		Assert.True(SmtcTrack.IsSameTrack("Hello", "Adele", 0, "Hello", "Adele", 295));
		Assert.True(SmtcTrack.IsSameTrack("Hello", "Adele", 295, "Hello", "Adele", 294.4));
		Assert.False(SmtcTrack.IsSameTrack("Hello", "Adele", 295, "Hello", "Adele", 200));
		Assert.False(SmtcTrack.IsSameTrack("Hello", "Adele", 295, "Someone Like You", "Adele", 295));
	}

	[Fact]
	public void Friendly_source_names()
	{
		Assert.Equal("Spotify", SmtcSource.FriendlyName("Spotify.exe"));
		Assert.Equal("Spotify", SmtcSource.FriendlyName("SpotifyAB.SpotifyMusic_abcdefgh"));
		Assert.Equal("Apple Music", SmtcSource.FriendlyName("AppleInc.AppleMusicWin_8wekyb3d8bbwe"));
		Assert.Equal("Chrome", SmtcSource.FriendlyName("Chrome"));
		Assert.Equal("Chrome", SmtcSource.FriendlyName(@"C:\Program Files\Google\Chrome\Application\chrome.exe"));
		Assert.Null(SmtcSource.FriendlyName(null));
	}
}

public class SmtcClockTests
{
	private static DateTimeOffset T(int seconds) =>
		new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero).AddSeconds(seconds);

	private static SmtcTimelineSample Sample(double pos, DateTimeOffset stamp, bool playing = true, double rate = 1, double end = 200)
		=> new SmtcTimelineSample(TimeSpan.FromSeconds(pos), TimeSpan.Zero, TimeSpan.FromSeconds(end), stamp, playing, rate);

	[Fact]
	public void PlaybackRate_scales_elapsed()
	{
		var last = T(0);
		var now = T(2);
		var live = SmtcTimeline.Interpolate(
			TimeSpan.FromSeconds(10), TimeSpan.Zero, TimeSpan.FromSeconds(200), last, now, playing: true, playbackRate: 1.5);
		Assert.Equal(13, live.TotalSeconds, 3);
	}

	[Fact]
	public void Stale_position_with_LastUpdated_refreshed_to_now_does_not_reset_the_clock()
	{
		var clock = new SmtcClock();
		var t0 = T(0);
		clock.Hold(Sample(10, t0), t0);
		// 2 seconds later the app still reports Position=10 but LastUpdated=now (the SMTC trap).
		var t2 = T(2);
		var held = clock.Hold(Sample(10, t2), t2);
		Assert.Equal(10, held.Position.TotalSeconds, 3);
		Assert.Equal(t0, held.LastUpdated);
		Assert.Equal(12, clock.Live(t2).TotalSeconds, 3);
		// Another poll at t=5, still stale, LastUpdated again "now".
		var t5 = T(5);
		clock.Hold(Sample(10, t5), t5);
		Assert.Equal(15, clock.Live(t5).TotalSeconds, 3);
	}

	[Fact]
	public void Real_position_update_reanchors()
	{
		var clock = new SmtcClock();
		var t0 = T(0);
		clock.Hold(Sample(10, t0), t0);
		var t4 = T(4);
		clock.Hold(Sample(14.2, t4), t4);
		Assert.Equal(14.2, clock.Held!.Value.Position.TotalSeconds, 3);
		Assert.Equal(t4, clock.Held!.Value.LastUpdated);
		Assert.Equal(14.2, clock.Live(t4).TotalSeconds, 3);
	}

	[Fact]
	public void Seek_jumps_immediately()
	{
		var clock = new SmtcClock();
		clock.Hold(Sample(10, T(0)), T(0));
		clock.Hold(Sample(80, T(1)), T(1));
		Assert.Equal(80, clock.Live(T(1)).TotalSeconds, 3);
	}

	[Fact]
	public void Pause_freezes_at_interpolated_position_not_stale_raw()
	{
		var clock = new SmtcClock();
		clock.Hold(Sample(10, T(0)), T(0));
		var paused = clock.Hold(Sample(10, T(5), playing: false), T(5));
		Assert.False(paused.Playing);
		Assert.Equal(15, paused.Position.TotalSeconds, 3);
		Assert.Equal(15, clock.Live(T(8)).TotalSeconds, 3);
	}

	[Fact]
	public void Resume_with_stale_position_does_not_jump_back()
	{
		var clock = new SmtcClock();
		clock.Hold(Sample(10, T(0)), T(0));
		clock.Hold(Sample(10, T(5), playing: false), T(5)); // frozen at 15
		var resumed = clock.Hold(Sample(10, T(6), playing: true), T(6));
		Assert.True(resumed.Playing);
		Assert.Equal(15, resumed.Position.TotalSeconds, 3);
		Assert.Equal(17, clock.Live(T(8)).TotalSeconds, 3);
	}

	[Fact]
	public void Unusable_LastUpdated_is_treated_as_now()
	{
		var clock = new SmtcClock();
		var now = T(10);
		var held = clock.Hold(Sample(4, DateTimeOffset.MinValue), now);
		Assert.Equal(now, held.LastUpdated);
		Assert.Equal(4, clock.Live(now).TotalSeconds, 3);
		Assert.Equal(6, clock.Live(T(12)).TotalSeconds, 3);
	}

	[Fact]
	public void Held_sample_plus_Player_style_interpolation_share_one_clock()
	{
		var clock = new SmtcClock();
		var t0 = T(0);
		var held = clock.Hold(Sample(20, t0, rate: 1.25), t0);
		double progress = SmtcTimeline.ProgressSeconds(held.Position, held.Start, held.End);
		double rate = held.Rate;
		// Line index and word highlight both use: raw + (now - stamp) * rate
		double at = progress + (T(4) - held.LastUpdated).TotalSeconds * rate;
		Assert.Equal(clock.Live(T(4)).TotalSeconds, at, 3);
		Assert.Equal(25, at, 3);
	}
}

public class LyricFitTests
{
	private static List<LyricLine> Timed(params (double at, string text)[] rows) =>
		rows.Select(r => new LyricLine { Start = r.at, Text = r.text }).ToList();

	[Theory]
	[InlineData("Right Now (Na Na Na) (SPED UP REMIX)", "Right Now (Na Na Na)")]
	[InlineData("Right Now (Na Na Na) - SPED UP REMIX", "Right Now (Na Na Na)")]
	[InlineData("Somebody (Slowed + Reverb)", "Somebody")]
	[InlineData("Night Drive [nightcore remix]", "Night Drive")]
	[InlineData("Hello", "Hello")]
	[InlineData("Right Now (Na Na Na)", "Right Now (Na Na Na)")]
	public void CleanTitle_strips_speed_and_remix_suffixes(string raw, string expected)
	{
		Assert.Equal(expected, LyricText.CleanTitle(raw));
	}

	[Fact]
	public void TitleQueries_includes_original_and_cleaned()
	{
		var q = LyricText.TitleQueries("Hello (Sped Up Remix)").ToList();
		Assert.Contains("Hello (Sped Up Remix)", q);
		Assert.Contains("Hello", q);
	}

	[Fact]
	public void Prefers_unchanged_times_when_durations_match()
	{
		var lines = Timed((0, "a"), (10, "b"), (20, "c"));
		var result = new LyricsResult(lines, RealTiming: false, SourceDuration: 180);
		var aligned = LyricFit.Align(result, 181);
		Assert.NotNull(aligned);
		Assert.Equal(10, aligned!.Lines[1].Start);
	}

	[Fact]
	public void Scales_original_timings_onto_a_shorter_sped_up_track()
	{
		var lines = Timed((0, "a"), (60, "b"), (120, "c"));
		var result = new LyricsResult(lines, RealTiming: false, SourceDuration: 240);
		var aligned = LyricFit.Align(result, 180);
		Assert.NotNull(aligned);
		Assert.Equal(45, aligned!.Lines[1].Start, 3);
		Assert.Equal(90, aligned.Lines[2].Start, 3);
		Assert.Equal(180, aligned.SourceDuration);
	}

	[Fact]
	public void Scales_word_spans_with_the_line()
	{
		var line = new LyricLine
		{
			Start = 10,
			Text = "one two",
			Words = new List<WordSpan> { new WordSpan(10, 12, "one"), new WordSpan(12, 16, "two") }
		};
		var result = new LyricsResult(new List<LyricLine> { line }, true, 200);
		var aligned = LyricFit.Align(result, 100);
		Assert.Equal(5, aligned!.Lines[0].Start, 3);
		Assert.Equal(5, aligned.Lines[0].Words![0].Start, 3);
		Assert.Equal(8, aligned.Lines[0].Words![1].End, 3);
	}

	[Fact]
	public void Extreme_duration_mismatch_falls_back_to_unsynced()
	{
		var lines = Timed((0, "a"), (10, "b"), (20, "c"));
		var result = new LyricsResult(lines, RealTiming: false, SourceDuration: 300);
		var aligned = LyricFit.Align(result, 60); // factor 0.2, outside 0.5–2.0
		Assert.NotNull(aligned);
		Assert.False(aligned!.RealTiming);
		Assert.Equal(0, aligned.Lines[0].Start, 3);
		Assert.Equal(20, aligned.Lines[1].Start, 3);
		Assert.Equal(40, aligned.Lines[2].Start, 3);
	}

	[Fact]
	public void Infers_duration_from_last_timestamp_when_source_is_missing()
	{
		var lines = Timed((0, "a"), (80, "b"), (160, "c"));
		var result = new LyricsResult(lines, RealTiming: false, SourceDuration: null);
		// InferDuration ≈ 160 + (160-80) = 240, track 180, scale 180/240 = 0.75
		var aligned = LyricFit.Align(result, 180);
		Assert.Equal(60, aligned!.Lines[1].Start, 3);
	}
}
