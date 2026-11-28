using System.Collections.Generic;

namespace LyrAh;

public sealed record LyricsResult(List<LyricLine> Lines, bool RealTiming, double? SourceDuration = null);
