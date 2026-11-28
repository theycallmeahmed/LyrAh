using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LyrAh;

/// <summary>Strips sped-up / slowed / remix suffixes from a title for lyric lookup.</summary>
public static class LyricText
{
	private const string Markers =
		@"sped\s*-?\s*up|speed\s*-?\s*up|speedup|slowed(?:\s*down)?|reverb|nightcore|remix|bootleg";

	private static readonly Regex BracketSuffix = new Regex(
		@"\s*[\(\[\{][^)\]\}]*\b(" + Markers + @")\b[^)\]\}]*[\)\]\}]",
		RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex DashSuffix = new Regex(
		@"\s*[-–—]\s*.*\b(" + Markers + @")\b.*$",
		RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex TrailingSuffix = new Regex(
		@"\s+[(\[]?((" + Markers + @")(\s+|/|&|\+|,)?\s*)+[)\]]?\s*$",
		RegexOptions.IgnoreCase | RegexOptions.Compiled);

	public static string CleanTitle(string? title)
	{
		string original = (title ?? "").Trim();
		if (original.Length == 0)
			return "";
		string s = original;
		string prev;
		do
		{
			prev = s;
			s = BracketSuffix.Replace(s, "");
			s = DashSuffix.Replace(s, "");
			s = TrailingSuffix.Replace(s, "");
			s = Regex.Replace(s, @"\s{2,}", " ").Trim().Trim('-', '–', '—', ' ').Trim();
		} while (s != prev);
		return s.Length > 0 ? s : original;
	}

	public static IEnumerable<string> TitleQueries(string? title)
	{
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string? t in new[] { title?.Trim(), CleanTitle(title) })
		{
			if (!string.IsNullOrWhiteSpace(t) && seen.Add(t))
				yield return t;
		}
	}
}

/// <summary>
/// Fits lyric timestamps to the playing track's duration: prefer a duration match,
/// otherwise scale, otherwise fall back to evenly spaced unsynced lines.
/// </summary>
public static class LyricFit
{
	public const double CloseSeconds = 3.0;
	public const double CloseFraction = 0.04;
	public const double MinScale = 0.5;
	public const double MaxScale = 2.0;

	public static bool DurationsClose(double source, double track)
	{
		if (source <= 0.5 || track <= 0.5)
			return false;
		double delta = Math.Abs(source - track);
		return delta <= CloseSeconds || delta / Math.Max(source, track) <= CloseFraction;
	}

	public static double InferDuration(IReadOnlyList<LyricLine> lines)
	{
		if (lines == null || lines.Count == 0)
			return 0.0;
		double last = lines[lines.Count - 1].Start;
		List<WordSpan>? words = lines[lines.Count - 1].Words;
		if (words != null && words.Count > 0)
			last = Math.Max(last, words[words.Count - 1].End);
		if (lines.Count >= 2)
		{
			double gap = lines[lines.Count - 1].Start - lines[lines.Count - 2].Start;
			last = Math.Max(last, lines[lines.Count - 1].Start + Math.Max(0.5, gap));
		}
		else
			last += 3.0;
		return last;
	}

	public static bool HasRealTimes(IReadOnlyList<LyricLine> lines)
	{
		if (lines == null || lines.Count < 2)
			return lines != null && lines.Count == 1 && lines[0].Start > 0.25;
		return lines[lines.Count - 1].Start > lines[0].Start + 0.25;
	}

	public static List<LyricLine> Scale(IReadOnlyList<LyricLine> lines, double factor)
	{
		var list = new List<LyricLine>(lines.Count);
		foreach (LyricLine line in lines)
		{
			List<WordSpan>? words = null;
			if (line.Words != null)
			{
				words = new List<WordSpan>(line.Words.Count);
				foreach (WordSpan w in line.Words)
					words.Add(new WordSpan(w.Start * factor, w.End * factor, w.Text));
			}
			list.Add(new LyricLine
			{
				Start = line.Start * factor,
				Text = line.Text,
				Words = words
			});
		}
		return list;
	}

	public static LyricsResult? Unsynced(IReadOnlyList<LyricLine> lines, double trackDuration)
	{
		List<string> texts = lines.Select(l => l.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
		if (texts.Count == 0)
			return null;
		double step = trackDuration > 0.0 ? trackDuration / texts.Count : 4.0;
		var even = texts.Select((t, i) => new LyricLine { Start = i * step, Text = t }).ToList();
		return new LyricsResult(even, RealTiming: false, trackDuration > 0.0 ? trackDuration : null);
	}

	/// <summary>
	/// Map lyric timestamps onto <paramref name="trackDuration"/>.
	/// Scale factor is trackDuration / lrcDuration (a shorter remix compresses the original times).
	/// </summary>
	public static LyricsResult? Align(LyricsResult? result, double trackDuration)
	{
		if (result == null || result.Lines == null || result.Lines.Count == 0)
			return null;
		if (!HasRealTimes(result.Lines))
			return Unsynced(result.Lines, trackDuration) ?? result;

		double source = result.SourceDuration ?? InferDuration(result.Lines);
		if (trackDuration <= 0.5 || source <= 0.5)
			return result;
		if (DurationsClose(source, trackDuration))
			return result;

		double factor = trackDuration / source;
		if (factor >= MinScale && factor <= MaxScale)
			return new LyricsResult(Scale(result.Lines, factor), result.RealTiming, trackDuration);

		return Unsynced(result.Lines, trackDuration) ?? result;
	}
}
