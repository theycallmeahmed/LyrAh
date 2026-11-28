using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;

namespace LyrAh;

public sealed class Config
{
	private readonly JsonObject _root;

	private readonly string _path;

	public string? ClientId
	{
		get
		{
			return Get("client_id");
		}
		set
		{
			Set("client_id", value);
		}
	}

	public string? RefreshToken
	{
		get
		{
			return Get("refresh_token");
		}
		set
		{
			Set("refresh_token", value);
		}
	}

	public string? Style
	{
		get
		{
			return Get("style_cs");
		}
		set
		{
			Set("style_cs", value);
		}
	}

	public bool MatchCover
	{
		get
		{
			return _root["match_cover"]?.GetValue<bool>() ?? true;
		}
		set
		{
			_root["match_cover"] = value;
		}
	}

	public string ColorLyric
	{
		get
		{
			return _root["color_lyric"]?.GetValue<string>() ?? "";
		}
		set
		{
			_root["color_lyric"] = value;
		}
	}

	public string ColorHighlight
	{
		get
		{
			return _root["color_highlight"]?.GetValue<string>() ?? "";
		}
		set
		{
			_root["color_highlight"] = value;
		}
	}

	public string ColorSecondary
	{
		get
		{
			return _root["color_secondary"]?.GetValue<string>() ?? "";
		}
		set
		{
			_root["color_secondary"] = value;
		}
	}

	public bool KeepAwake
	{
		get
		{
			return _root["keep_awake"]?.GetValue<bool>() ?? true;
		}
		set
		{
			_root["keep_awake"] = value;
		}
	}

	public string Pinned
	{
		get
		{
			return _root["pinned_styles"]?.GetValue<string>() ?? "";
		}
		set
		{
			_root["pinned_styles"] = value;
		}
	}

	public double TextScale
	{
		get
		{
			return _root["text_scale"]?.GetValue<double>() ?? 1.0;
		}
		set
		{
			_root["text_scale"] = value;
		}
	}

	public string? FontFamily
	{
		get
		{
			return _root["font_cs"]?.GetValue<string>();
		}
		set
		{
			_root["font_cs"] = value;
		}
	}

	public string Scene
	{
		get
		{
			return _root["scene_cs"]?.GetValue<string>() ?? "cover";
		}
		set
		{
			_root["scene_cs"] = value;
		}
	}

	public double RimThickness
	{
		get
		{
			return _root["rim_thickness"]?.GetValue<double>() ?? 1.0;
		}
		set
		{
			_root["rim_thickness"] = value;
		}
	}

	public double RimGlow
	{
		get
		{
			return _root["rim_glow"]?.GetValue<double>() ?? 1.0;
		}
		set
		{
			_root["rim_glow"] = value;
		}
	}

	public bool MiniOn
	{
		get
		{
			return _root["mini_cs"]?.GetValue<bool>() ?? false;
		}
		set
		{
			_root["mini_cs"] = value;
		}
	}

	public bool RimOn
	{
		get
		{
			return _root["rim_cs"]?.GetValue<bool>() ?? true;
		}
		set
		{
			_root["rim_cs"] = value;
		}
	}

	private Config(JsonObject root, string path)
	{
		_root = root;
		_path = path;
	}

	public Dictionary<string, double> LoadOffsets()
	{
		Dictionary<string, double> dictionary = new Dictionary<string, double>();
		if (_root["offsets"] is JsonObject jsonObject)
		{
			foreach (KeyValuePair<string, JsonNode> item in jsonObject)
			{
				JsonNode value = item.Value;
				if (value != null)
				{
					dictionary[item.Key] = value.GetValue<double>();
				}
			}
		}
		return dictionary;
	}

	public void SaveOffset(string trackId, double value)
	{
		JsonObject jsonObject = _root["offsets"] as JsonObject;
		if (jsonObject == null)
		{
			jsonObject = new JsonObject();
			_root["offsets"] = jsonObject;
		}
		jsonObject[trackId] = value;
		Save();
	}

	private string? Get(string key)
	{
		return _root[key]?.GetValue<string>();
	}

	private void Set(string key, string? value)
	{
		if (value == null)
		{
			_root.Remove(key);
		}
		else
		{
			_root[key] = value;
		}
	}

	public static Config Load()
	{
		foreach (string item in CandidatePaths())
		{
			try
			{
				if (File.Exists(item) && JsonNode.Parse(File.ReadAllText(item)) is JsonObject root)
				{
					return new Config(root, item);
				}
			}
			catch
			{
			}
		}
		return new Config(new JsonObject(), CandidatePaths()[0]);
	}

	public void Save()
	{
		if (Demo.Enabled)
		{
			return;
		}
		try
		{
			File.WriteAllText(_path, _root.ToJsonString());
		}
		catch
		{
		}
	}

	private static List<string> CandidatePaths()
	{
		List<string> obj = new List<string> { Path.Combine(AppContext.BaseDirectory, "lyrah_spotify.json") };
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		obj.Add(Path.Combine(folderPath, "OneDrive", "Desktop", "lyrah_spotify.json"));
		obj.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "lyrah_spotify.json"));
		obj.Add(Path.Combine(folderPath, "OneDrive", "Desktop", "lyricsapp_spotify.json"));
		return obj;
	}
}
