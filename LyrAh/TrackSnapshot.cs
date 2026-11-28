using System;

namespace LyrAh;

public sealed record TrackSnapshot(
	string? TrackId,
	string Title,
	string Artist,
	double DurationSec,
	double ProgressSec,
	bool Playing,
	string? ArtUrl,
	string? Album = null,
	string? SourceApp = null,
	DateTimeOffset? TimelineStamp = null,
	double PlaybackRate = 1.0);
