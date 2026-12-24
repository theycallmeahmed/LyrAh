using System;
using System.IO;

namespace LyrAh;

/// <summary>
/// Lightweight diagnostic log written beside the exe (lyrah-debug.log).
/// Records media-transport attempts, pointer hit-testing and topmost/z-order
/// transitions so a failed button click or a trapped Alt+Tab leaves evidence
/// instead of failing silently. Every write is best-effort and never throws.
/// </summary>
internal static class DebugLog
{
	private static readonly object Gate = new object();
	private static string? _path;
	private static bool _trimmed;

	public static void Write(string message)
	{
		try
		{
			lock (Gate)
			{
				_path ??= Path.Combine(AppContext.BaseDirectory, "lyrah-debug.log");
				if (!_trimmed)
				{
					_trimmed = true;
					try
					{
						var fi = new FileInfo(_path);
						if (fi.Exists && fi.Length > 2_000_000)
							File.WriteAllText(_path, "");
					}
					catch
					{
					}
				}
				File.AppendAllText(_path,
					DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine);
			}
		}
		catch
		{
		}
	}
}
