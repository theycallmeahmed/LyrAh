using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace LyrAh;

public sealed class Spotify
{
	public const string EmbeddedClientId = "3337c80155ca47b3a387946ce5e97ef5";

	private const string RedirectUri = "http://127.0.0.1:8765/callback";

	private const string RelayRedirectUri = "https://lyrah.ahmrah.tech/auth/cb";

	private const string RelayPollUrl = "https://lyrah.ahmrah.tech/auth/poll.php";

	private const string Scopes = "user-read-currently-playing user-read-playback-state";

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(12.0)
	};

	private readonly Config _cfg;

	private string? _accessToken;

	private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

	private string? _pendingVerifier;

	private string? _pendingState;

	private string _pendingRedirect = "http://127.0.0.1:8765/callback";

	public static string LastError { get; private set; } = "";


	public static string EffectiveClientId(Config cfg)
	{
		if (string.IsNullOrWhiteSpace(cfg.ClientId))
		{
			return "3337c80155ca47b3a387946ce5e97ef5";
		}
		return cfg.ClientId;
	}

	public Spotify(Config cfg)
	{
		_cfg = cfg;
	}

	public string? BeginAuthorizeUrl()
	{
		string text = EffectiveClientId(_cfg);
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		_pendingRedirect = "http://127.0.0.1:8765/callback";
		_pendingVerifier = Base64Url(RandomNumberGenerator.GetBytes(48));
		string text2 = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(_pendingVerifier)));
		return "https://accounts.spotify.com/authorize?response_type=code&client_id=" + Uri.EscapeDataString(text) + "&scope=" + Uri.EscapeDataString("user-read-currently-playing user-read-playback-state") + "&redirect_uri=" + Uri.EscapeDataString("http://127.0.0.1:8765/callback") + "&code_challenge_method=S256&code_challenge=" + text2;
	}

	public string? BeginRelayAuthorizeUrl()
	{
		string text = EffectiveClientId(_cfg);
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		_pendingRedirect = "https://lyrah.ahmrah.tech/auth/cb";
		_pendingVerifier = Base64Url(RandomNumberGenerator.GetBytes(48));
		_pendingState = Base64Url(RandomNumberGenerator.GetBytes(24));
		string text2 = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(_pendingVerifier)));
		return "https://accounts.spotify.com/authorize?response_type=code&client_id=" + Uri.EscapeDataString(text) + "&scope=" + Uri.EscapeDataString("user-read-currently-playing user-read-playback-state") + "&redirect_uri=" + Uri.EscapeDataString("https://lyrah.ahmrah.tech/auth/cb") + "&code_challenge_method=S256&code_challenge=" + text2 + "&state=" + Uri.EscapeDataString(_pendingState);
	}

	public async Task<bool> PollRelayAsync(CancellationToken ct = default(CancellationToken))
	{
		if (_pendingState == null || _pendingVerifier == null)
		{
			return false;
		}
		DateTimeOffset deadline = DateTimeOffset.Now.AddMinutes(15.0);
		while (DateTimeOffset.Now < deadline && !ct.IsCancellationRequested)
		{
			string code = null;
			string error = null;
			try
			{
				using HttpResponseMessage resp = await Http.GetAsync("https://lyrah.ahmrah.tech/auth/poll.php?state=" + Uri.EscapeDataString(_pendingState), ct);
				if (resp.StatusCode == HttpStatusCode.OK)
				{
					JsonObject jsonObject = JsonNode.Parse(await resp.Content.ReadAsStringAsync(ct)) as JsonObject;
					code = jsonObject?["code"]?.GetValue<string>();
					error = jsonObject?["error"]?.GetValue<string>();
				}
			}
			catch (OperationCanceledException)
			{
				return false;
			}
			catch
			{
			}
			if (error != null)
			{
				LastError = "Spotify did not approve the login (" + error + ")";
				return false;
			}
			if (code != null)
			{
				JsonObject jsonObject2 = await TokenRequest(new Dictionary<string, string>
				{
					["grant_type"] = "authorization_code",
					["code"] = code,
					["redirect_uri"] = "https://lyrah.ahmrah.tech/auth/cb",
					["client_id"] = EffectiveClientId(_cfg),
					["code_verifier"] = _pendingVerifier
				});
				return jsonObject2 != null && ApplyTokens(jsonObject2);
			}
			try
			{
				await Task.Delay(2000, ct);
			}
			catch (OperationCanceledException)
			{
				return false;
			}
		}
		LastError = "The approval never arrived (15 minutes)";
		return false;
	}

	public async Task<bool> ExchangePendingCodeAsync(string code)
	{
		if (_pendingVerifier == null)
		{
			return false;
		}
		JsonObject jsonObject = await TokenRequest(new Dictionary<string, string>
		{
			["grant_type"] = "authorization_code",
			["code"] = code,
			["redirect_uri"] = _pendingRedirect,
			["client_id"] = EffectiveClientId(_cfg),
			["code_verifier"] = _pendingVerifier
		});
		return jsonObject != null && ApplyTokens(jsonObject);
	}

	public async Task<bool> AuthorizeAsync(CancellationToken ct = default(CancellationToken))
	{
		string clientId = EffectiveClientId(_cfg);
		if (string.IsNullOrWhiteSpace(clientId))
		{
			return false;
		}
		string verifier = Base64Url(RandomNumberGenerator.GetBytes(48));
		string text = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
		using HttpListener listener = new HttpListener();
		listener.Prefixes.Add("http://127.0.0.1:8765/");
		listener.Start();
		OpenBrowser("https://accounts.spotify.com/authorize?response_type=code&client_id=" + Uri.EscapeDataString(clientId) + "&scope=" + Uri.EscapeDataString("user-read-currently-playing user-read-playback-state") + "&redirect_uri=" + Uri.EscapeDataString("http://127.0.0.1:8765/callback") + "&code_challenge_method=S256&code_challenge=" + text);
		string code = null;
		DateTimeOffset deadline = DateTimeOffset.Now.AddMinutes(15.0);
		while (DateTimeOffset.Now < deadline && !ct.IsCancellationRequested)
		{
			Task<HttpListenerContext> getCtx = listener.GetContextAsync();
			if (await Task.WhenAny(getCtx, Task.Delay(1000, ct)) == getCtx)
			{
				HttpListenerContext ctx = await getCtx;
				byte[] bytes = Encoding.UTF8.GetBytes("<html><body style='font-family:sans-serif;background:#111;color:#eee'><h2>LyrAh is connected to Spotify.</h2><p>You can close this tab.</p></body></html>");
				ctx.Response.ContentType = "text/html";
				await ctx.Response.OutputStream.WriteAsync(bytes, ct);
				ctx.Response.Close();
				code = ctx.Request.QueryString["code"];
				if (code != null)
				{
					break;
				}
			}
		}
		listener.Stop();
		if (code == null)
		{
			return false;
		}
		JsonObject jsonObject = await TokenRequest(new Dictionary<string, string>
		{
			["grant_type"] = "authorization_code",
			["code"] = code,
			["redirect_uri"] = "http://127.0.0.1:8765/callback",
			["client_id"] = clientId,
			["code_verifier"] = verifier
		});
		return jsonObject != null && ApplyTokens(jsonObject);
	}

	private bool ApplyTokens(JsonObject payload)
	{
		string text = payload["access_token"]?.GetValue<string>();
		if (text == null)
		{
			return false;
		}
		_accessToken = text;
		int num = payload["expires_in"]?.GetValue<int>() ?? 3600;
		_expiresAt = DateTimeOffset.Now.AddSeconds(num - 30);
		string text2 = payload["refresh_token"]?.GetValue<string>();
		if (text2 != null)
		{
			_cfg.RefreshToken = text2;
			_cfg.Save();
		}
		return true;
	}

	private static async Task<JsonObject?> TokenRequest(Dictionary<string, string> form)
	{
		_ = 1;
		try
		{
			using FormUrlEncodedContent content = new FormUrlEncodedContent(form);
			using HttpResponseMessage resp = await Http.PostAsync("https://accounts.spotify.com/api/token", content);
			string json = await resp.Content.ReadAsStringAsync();
			if (!resp.IsSuccessStatusCode)
			{
				string value = "";
				try
				{
					JsonObject obj = JsonNode.Parse(json) as JsonObject;
					string text = obj?["error"]?.GetValue<string>();
					string text2 = obj?["error_description"]?.GetValue<string>();
					if (text != null)
					{
						value = ": " + text + ((text2 != null) ? (" - " + text2) : "");
					}
				}
				catch
				{
				}
				LastError = $"Spotify refused ({resp.StatusCode}){value}";
				return null;
			}
			return JsonNode.Parse(json) as JsonObject;
		}
		catch (Exception ex)
		{
			LastError = "No connection to Spotify (" + ex.GetType().Name + ")";
			return null;
		}
	}

	public async Task<bool> EnsureTokenAsync()
	{
		if (_accessToken != null && DateTimeOffset.Now < _expiresAt)
		{
			return true;
		}
		if (string.IsNullOrWhiteSpace(_cfg.RefreshToken) || string.IsNullOrWhiteSpace(EffectiveClientId(_cfg)))
		{
			LastError = "Not connected to Spotify";
			return false;
		}
		JsonObject jsonObject = await TokenRequest(new Dictionary<string, string>
		{
			["grant_type"] = "refresh_token",
			["refresh_token"] = _cfg.RefreshToken,
			["client_id"] = EffectiveClientId(_cfg)
		});
		return jsonObject != null && ApplyTokens(jsonObject);
	}

	public async Task<TrackSnapshot?> PollAsync()
	{
		if (!(await EnsureTokenAsync()))
		{
			return null;
		}
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "https://api.spotify.com/v1/me/player/currently-playing");
			req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
			using HttpResponseMessage resp = await Http.SendAsync(req);
			if (resp.StatusCode == HttpStatusCode.NoContent)
			{
				LastError = "";
				return null;
			}
			if (!resp.IsSuccessStatusCode)
			{
				LastError = $"Spotify playback check failed ({resp.StatusCode})";
				return null;
			}
			LastError = "";
			JsonObject jsonObject = JsonNode.Parse(await resp.Content.ReadAsStringAsync()) as JsonObject;
			if (!(jsonObject?["item"] is JsonObject jsonObject2))
			{
				return null;
			}
			string artist = ((!(jsonObject2["artists"] is JsonArray source)) ? "" : string.Join(", ", from a in source.OfType<JsonObject>()
				select a["name"]?.GetValue<string>() ?? ""));
			string artUrl = ((!((jsonObject2["album"] as JsonObject)?["images"] is JsonArray { Count: >0 } jsonArray)) ? null : (jsonArray[0] as JsonObject)?["url"]?.GetValue<string>());
			return new TrackSnapshot(jsonObject2["id"]?.GetValue<string>(), jsonObject2["name"]?.GetValue<string>() ?? "", artist, (jsonObject2["duration_ms"]?.GetValue<double>() ?? 0.0) / 1000.0, (jsonObject["progress_ms"]?.GetValue<double>() ?? 0.0) / 1000.0, jsonObject["is_playing"]?.GetValue<bool>() ?? false, artUrl);
		}
		catch
		{
			return null;
		}
	}

	private static string Base64Url(byte[] bytes)
	{
		return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-')
			.Replace('/', '_');
	}

	private static void OpenBrowser(string url)
	{
		string[] obj = new string[2] { "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe", "C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe" };
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LyrAh", "BrowserProfile");
		string[] array = obj;
		foreach (string text2 in array)
		{
			try
			{
				if (!File.Exists(text2))
				{
					continue;
				}
				Directory.CreateDirectory(text);
				ProcessStartInfo processStartInfo = new ProcessStartInfo();
				processStartInfo.FileName = text2;
				processStartInfo.Arguments = "--user-data-dir=\"" + text + "\" --no-first-run \"" + url + "\"";
				processStartInfo.UseShellExecute = false;
				Process.Start(processStartInfo);
				return;
			}
			catch
			{
			}
		}
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = url,
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}
}
