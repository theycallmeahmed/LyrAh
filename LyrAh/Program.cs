using System;
using System.Threading;
using Avalonia;
using Avalonia.Logging;

namespace LyrAh;

internal static class Program
{
	private static Mutex? _instanceMutex;

	[STAThread]
	public static void Main(string[] args)
	{
		LaunchOptions.Parse(args);
		Glyphs.EnsureLoaded();
		_instanceMutex = new Mutex(initiallyOwned: true, "LyrAh.SingleInstance", out var createdNew);
		if (createdNew || Demo.Enabled)
		{
			BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
		}
	}

	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace(LogEventLevel.Warning);
	}
}
