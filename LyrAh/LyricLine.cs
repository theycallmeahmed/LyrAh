using System.Collections.Generic;

namespace LyrAh;

public sealed class LyricLine
{
	public required double Start { get; init; }

	public required string Text { get; init; }

	public List<WordSpan>? Words { get; init; }
}
