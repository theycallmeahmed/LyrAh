using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LyrAh;

public static class Lyrics
{
	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(10.0)
	};

	private static readonly Regex YrcLine = new Regex("^\\[(\\d+),(\\d+)\\](.*)$", RegexOptions.Compiled);

	private static readonly Regex YrcWord = new Regex("\\((\\d+),(\\d+),\\d+\\)([^(]*)", RegexOptions.Compiled);

	private static readonly Regex LrcTag = new Regex("\\[(\\d+):(\\d+(?:\\.\\d+)?)\\]", RegexOptions.Compiled);

	/// <summary>True when the last lookup never reached a lyrics server, as opposed to finding nothing.</summary>
	public static bool Unreachable { get; private set; }

	private static int _answered, _failed;

	public static async Task<LyricsResult?> FetchAsync(string artist, string title, double durationSec)
	{
		_answered = _failed = 0;
		try { return await FetchCoreAsync(artist, title, durationSec); }
		finally { Unreachable = _answered == 0 && _failed > 0; }
	}

	private static async Task<LyricsResult?> FetchCoreAsync(string artist, string title, double durationSec)
	{
		LyricsResult? found = null;
		foreach (string queryTitle in LyricText.TitleQueries(title))
		{
			found = LoadLocal(artist, queryTitle, durationSec);
			if ((object)found != null)
				break;
		}
		if ((object)found == null)
		{
			foreach (string queryTitle in LyricText.TitleQueries(title))
			{
				found = await FetchNetEaseAsync(artist, queryTitle, durationSec);
				if ((object)found != null)
					break;
			}
		}
		if ((object)found == null)
			found = await FetchLrcLibAsync(artist, title, durationSec);
		return LyricFit.Align(found, durationSec);
	}

	private static async Task<JsonObject?> NetEaseGet(string path, Dictionary<string, string> query)
	{
		_ = 1;
		try
		{
			string text = string.Join("&", query.Select<KeyValuePair<string, string>, string>((KeyValuePair<string, string> kv) => kv.Key + "=" + Uri.EscapeDataString(kv.Value)));
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "https://music.163.com" + path + "?" + text);
			req.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
			req.Headers.TryAddWithoutValidation("Referer", "https://music.163.com");
			using HttpResponseMessage resp = await Http.SendAsync(req);
			_answered++;
			if (!resp.IsSuccessStatusCode)
			{
				return null;
			}
			return JsonNode.Parse(await resp.Content.ReadAsStringAsync()) as JsonObject;
		}
		catch (Exception ex)
		{
			if (ex is HttpRequestException or TaskCanceledException) _failed++;
			return null;
		}
	}

	private static async Task<LyricsResult?> FetchNetEaseAsync(string artist, string title, double durationSec)
	{
		if (durationSec <= 0.0)
		{
			return null;
		}
		string firstArtist = artist.Split(',')[0].Trim();
		if (!(((await NetEaseGet("/api/search/get", new Dictionary<string, string>
		{
			["s"] = title + " " + firstArtist,
			["type"] = "1",
			["limit"] = "8"
		}))?["result"] as JsonObject)?["songs"] is JsonArray source))
		{
			return null;
		}
		JsonObject jsonObject = null;
		double num = -1.0;
		double num2 = 1000000000.0;
		double num3 = 0.0;
		foreach (JsonObject item in source.OfType<JsonObject>())
		{
			double num4 = Math.Abs((item["duration"]?.GetValue<double>() ?? 0.0) / 1000.0 - durationSec);
			double num5 = Similarity(item["name"]?.GetValue<string>(), title);
			double num6 = Similarity(string.Join(" ", (from a in (item["artists"] as JsonArray)?.OfType<JsonObject>()
				select a["name"]?.GetValue<string>() ?? "") ?? Array.Empty<string>()), firstArtist);
			double num7 = num5 * 0.55 + num6 * 0.25 + Math.Max(0.0, 1.0 - num4 / 10.0) * 0.2;
			if (num7 > num)
			{
				jsonObject = item;
				num = num7;
				num2 = num4;
				num3 = num5;
			}
		}
		double num8 = 0.0;
		if (jsonObject != null)
		{
			num8 = Similarity(string.Join(" ", (from a in (jsonObject["artists"] as JsonArray)?.OfType<JsonObject>()
				select a["name"]?.GetValue<string>() ?? "") ?? Array.Empty<string>()), firstArtist);
		}
		if (jsonObject == null || num3 < 0.5 || num8 < 0.35)
		{
			return null;
		}
		string text = ((await NetEaseGet("/api/song/lyric/v1", new Dictionary<string, string>
		{
			["id"] = jsonObject["id"]?.GetValue<double>().ToString(CultureInfo.InvariantCulture) ?? "",
			["tv"] = "1",
			["lv"] = "1",
			["kv"] = "1",
			["yv"] = "1"
		}))?["yrc"] as JsonObject)?["lyric"]?.GetValue<string>();
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		List<LyricLine> list = ParseYrc(text);
		if (list == null)
			return null;
		double sourceDur = (jsonObject["duration"]?.GetValue<double>() ?? 0.0) / 1000.0;
		return new LyricsResult(list, RealTiming: true, sourceDur > 0.5 ? sourceDur : null);
	}

	public static List<LyricLine>? ParseYrc(string yrcText)
	{
		List<LyricLine> list = new List<LyricLine>();
		string[] array = yrcText.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (!text.StartsWith('['))
			{
				continue;
			}
			Match match = YrcLine.Match(text);
			if (!match.Success)
			{
				continue;
			}
			double start = double.Parse(match.Groups[1].Value) / 1000.0;
			List<WordSpan> list2 = new List<WordSpan>();
			List<string> list3 = new List<string>();
			foreach (Match item in YrcWord.Matches(match.Groups[3].Value))
			{
				double num = double.Parse(item.Groups[1].Value) / 1000.0;
				double val = double.Parse(item.Groups[2].Value) / 1000.0;
				string value = item.Groups[3].Value;
				if (value.Length != 0)
				{
					list2.Add(new WordSpan(num, num + Math.Max(val, 0.05), value));
					list3.Add(value);
				}
			}
			string text2 = "";
			foreach (string item2 in list3)
			{
				if (text2.Length > 0)
				{
					string text3 = text2;
					if (!char.IsWhiteSpace(text3[text3.Length - 1]) && !char.IsWhiteSpace(item2[0]))
					{
						string text4 = text2;
						if (char.IsLetterOrDigit(text4[text4.Length - 1]) && char.IsLetterOrDigit(item2[0]))
						{
							text2 += " ";
						}
					}
				}
				text2 += item2;
			}
			string text5 = text2.Trim();
			if (text5.Length != 0 && list2.Count != 0)
			{
				list.Add(new LyricLine
				{
					Start = start,
					Text = text5,
					Words = list2
				});
			}
		}
		if (list.Count <= 0)
		{
			return null;
		}
		return list;
	}

	public static LyricsResult? LoadLocal(string artist, string title, double durationSec)
	{
		string[] array = new string[3]
		{
			AppContext.BaseDirectory,
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive", "Desktop"),
			Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
		};
		string[] array2 = new string[2]
		{
			title,
			artist + " - " + title
		};
		string[] array3 = array;
		foreach (string path in array3)
		{
			string[] array4 = array2;
			foreach (string name in array4)
			{
				string[] array5 = new string[2] { ".lrc", ".txt" };
				foreach (string text in array5)
				{
					try
					{
						string path2 = Path.Combine(path, Sanitize(name) + text);
						if (!File.Exists(path2))
						{
							continue;
						}
						string text2 = File.ReadAllText(path2);
						List<LyricLine> list = ParseLrc(text2);
						if (list.Count == 0 && durationSec > 0.0)
						{
							List<string> list2 = (from t in text2.Split('\n')
								select t.Trim() into t
								where t.Length > 0
								select t).ToList();
							if (list2.Count > 0)
							{
								double step = durationSec / (double)list2.Count;
								list = list2.Select((string t, int i) => new LyricLine
								{
									Start = (double)i * step,
									Text = t
								}).ToList();
							}
						}
						if (list.Count <= 0)
						{
							continue;
						}
						return new LyricsResult(list, RealTiming: false);
					}
					catch
					{
					}
				}
			}
		}
		return null;
	}

	private static string Sanitize(string name)
	{
		return string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
	}

	private static async Task<JsonObject?> LrcLibGet(string path, Dictionary<string, string> query)
	{
		_ = 1;
		try
		{
			string text = string.Join("&", query.Select<KeyValuePair<string, string>, string>((KeyValuePair<string, string> kv) => kv.Key + "=" + Uri.EscapeDataString(kv.Value)));
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "https://lrclib.net/api/" + path + "?" + text);
			req.Headers.TryAddWithoutValidation("User-Agent", "LyrAh/3.0");
			using HttpResponseMessage resp = await Http.SendAsync(req);
			_answered++;
			if (!resp.IsSuccessStatusCode)
			{
				return null;
			}
			return JsonNode.Parse(await resp.Content.ReadAsStringAsync()) as JsonObject;
		}
		catch
		{
			return null;
		}
	}

	private static async Task<LyricsResult?> FetchLrcLibAsync(string artist, string title, double durationSec)
	{
		string firstArtist = artist.Split(',')[0].Trim();
		var hits = new List<JsonObject>();

		foreach (string queryTitle in LyricText.TitleQueries(title))
		{
			if (durationSec > 0.5)
			{
				JsonObject exact = await LrcLibGet("get", new Dictionary<string, string>
				{
					["artist_name"] = firstArtist,
					["track_name"] = queryTitle,
					["duration"] = ((int)Math.Round(durationSec)).ToString(CultureInfo.InvariantCulture)
				});
				if (exact != null)
					hits.Add(exact);
			}
			await SearchLrcLibInto(hits, "track_name=" + Uri.EscapeDataString(queryTitle) + "&artist_name=" + Uri.EscapeDataString(firstArtist));
			await SearchLrcLibInto(hits, "q=" + Uri.EscapeDataString(queryTitle + " " + firstArtist));
		}

		LyricsResult? bestClose = null;
		LyricsResult? bestScalable = null;
		LyricsResult? bestPlain = null;
		double bestCloseDelta = double.MaxValue;
		double bestScaleDelta = double.MaxValue;

		foreach (JsonObject item in hits)
		{
			double sourceDur = 0.0;
			try { sourceDur = item["duration"]?.GetValue<double>() ?? 0.0; }
			catch { }
			string? synced = null;
			string? plain = null;
			try { synced = item["syncedLyrics"]?.GetValue<string>(); }
			catch { }
			try { plain = item["plainLyrics"]?.GetValue<string>(); }
			catch { }

			if (!string.IsNullOrEmpty(synced))
			{
				List<LyricLine> lines = ParseLrc(synced);
				if (lines != null && lines.Count > 0)
				{
					double dur = sourceDur > 0.5 ? sourceDur : LyricFit.InferDuration(lines);
					var cand = new LyricsResult(lines, RealTiming: false, dur > 0.5 ? dur : null);
					if (durationSec > 0.5 && dur > 0.5 && LyricFit.DurationsClose(dur, durationSec))
					{
						double delta = Math.Abs(dur - durationSec);
						if (delta < bestCloseDelta)
						{
							bestCloseDelta = delta;
							bestClose = cand;
						}
					}
					else
					{
						double delta = dur > 0.5 && durationSec > 0.5 ? Math.Abs(dur - durationSec) : 1e9;
						if (bestScalable == null || delta < bestScaleDelta)
						{
							bestScaleDelta = delta;
							bestScalable = cand;
						}
					}
					continue;
				}
			}
			if (!string.IsNullOrEmpty(plain) && bestPlain == null)
			{
				List<string> list2 = (from x in plain.Split('\n')
					select x.Trim() into x
					where x.Length > 0
					select x).ToList();
				if (list2.Count > 0)
				{
					double step = durationSec > 0.0 ? durationSec / (double)list2.Count : 4.0;
					var lines = list2.Select((x, i) => new LyricLine { Start = (double)i * step, Text = x }).ToList();
					bestPlain = new LyricsResult(lines, RealTiming: false, durationSec > 0.5 ? durationSec : null);
				}
			}
		}

		return bestClose ?? bestScalable ?? bestPlain;
	}

	private static async Task SearchLrcLibInto(List<JsonObject> hits, string query)
	{
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "https://lrclib.net/api/search?" + query);
			req.Headers.TryAddWithoutValidation("User-Agent", "LyrAh/3.0");
			using HttpResponseMessage resp = await Http.SendAsync(req);
			_answered++;
			if (!resp.IsSuccessStatusCode)
				return;
			foreach (JsonObject item in (JsonNode.Parse(await resp.Content.ReadAsStringAsync()) as JsonArray)?.OfType<JsonObject>() ?? Array.Empty<JsonObject>())
				hits.Add(item);
		}
		catch (Exception ex)
		{
			if (ex is HttpRequestException or TaskCanceledException) _failed++;
		}
	}

	public static List<LyricLine> ParseLrc(string lrcText)
	{
		List<LyricLine> list = new List<LyricLine>();
		string[] array = lrcText.Split('\n');
		foreach (string input in array)
		{
			MatchCollection matchCollection = LrcTag.Matches(input);
			if (matchCollection.Count == 0)
			{
				continue;
			}
			string text = LrcTag.Replace(input, "").Trim();
			foreach (Match item in matchCollection)
			{
				double start = (double)(int.Parse(item.Groups[1].Value) * 60) + double.Parse(item.Groups[2].Value, CultureInfo.InvariantCulture);
				list.Add(new LyricLine
				{
					Start = start,
					Text = text
				});
			}
		}
		list.Sort((LyricLine a, LyricLine b) => a.Start.CompareTo(b.Start));
		return list;
	}

	public static List<WordSpan> EstimateSpans(IReadOnlyList<LyricLine> lines, int idx, double durationSec)
	{
		LyricLine lyricLine = lines[idx];
		string[] words = lyricLine.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		double start = lyricLine.Start;
		double val = ((idx + 1 < lines.Count) ? lines[idx + 1].Start : durationSec);
		val = Math.Max(val, start + 0.4);
		List<double> list = words.Select((string w, int i) => WordWeight(w, i == words.Length - 1)).ToList();
		double num = Math.Max(list.Sum(), 1E-09);
		List<WordSpan> list2 = new List<WordSpan>();
		double num2 = start;
		for (int j = 0; j < words.Length; j++)
		{
			double num3 = (val - start) * list[j] / num;
			list2.Add(new WordSpan(num2, num2 + num3, words[j]));
			num2 += num3;
		}
		return list2;
	}

	private static double WordWeight(string word, bool isLast)
	{
		double num = (double)word.Length + 1.0;
		if (isLast)
		{
			num *= 1.6;
		}
		return num;
	}

	public static double Similarity(string? a, string? b)
	{
		string text = Normalise(a);
		string text2 = Normalise(b);
		if (text.Length == 0 || text2.Length == 0)
		{
			return 0.0;
		}
		if (text == text2)
		{
			return 1.0;
		}
		List<string> list = Bigrams(text);
		List<string> list2 = Bigrams(text2);
		if (list.Count == 0 || list2.Count == 0)
		{
			return 0.0;
		}
		HashSet<string> hashSet = new HashSet<string>(list2);
		int num = list.Count(hashSet.Contains);
		return 2.0 * (double)num / (double)(list.Count + list2.Count);
	}

	private static string Normalise(string? s)
	{
		return new string((from c in (s ?? "").ToLowerInvariant()
			select (!char.IsLetterOrDigit(c)) ? ' ' : c).ToArray()).Trim();
	}

	private static List<string> Bigrams(string s)
	{
		List<string> list = new List<string>();
		for (int i = 0; i + 1 < s.Length; i++)
		{
			list.Add(s.Substring(i, 2));
		}
		return list;
	}
}
