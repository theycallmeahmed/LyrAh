using System.IO;
using System.Reflection;
using Avalonia.Controls;

namespace LyrAh;

internal static class AppIcon
{
	public static void Apply(Window window)
	{
		try
		{
			Assembly assembly = typeof(AppIcon).Assembly;
			using Stream stream = assembly.GetManifestResourceStream("LyrAh.lyrah.ico") ?? assembly.GetManifestResourceStream("lyrah.ico");
			if (stream != null)
			{
				window.Icon = new WindowIcon(stream);
			}
		}
		catch
		{
		}
	}
}
