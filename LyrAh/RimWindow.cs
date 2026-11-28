using System;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Media;

namespace LyrAh;

public sealed class RimWindow : Window
{
	private readonly RimView _view;

	public RimWindow(Player player, Config cfg, BeatEngine beat)
	{
		_view = new RimView(player, cfg, beat);
		base.Title = "LyrAh Rim";
		base.SystemDecorations = SystemDecorations.None;
		base.WindowState = WindowState.FullScreen;
		base.TransparencyLevelHint = new WindowTransparencyLevel[1] { WindowTransparencyLevel.Transparent };
		base.Background = Brushes.Transparent;
		base.Topmost = true;
		base.ShowActivated = false;
		base.Focusable = false;
		base.Content = _view;
		base.Opened += delegate
		{
			MakeClickThrough();
			RequestAnimationFrame(Frame);
		};
	}

	private void Frame(TimeSpan _)
	{
		if (base.IsVisible)
		{
			_view.InvalidateVisual();
			RequestAnimationFrame(Frame);
		}
	}

	public void Invalidate()
	{
		_view.InvalidateVisual();
	}

	private void MakeClickThrough()
	{
		if (!OperatingSystem.IsWindows())
		{
			return;
		}
		try
		{
			nint num = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
			if (num != IntPtr.Zero)
			{
				long num2 = ((IntPtr)GetWindowLongPtr(num, -20)).ToInt64();
				SetWindowLongPtr(num, -20, new IntPtr(num2 | 0x20 | 0x80000 | 0x8000000 | 0x80));
			}
		}
		catch
		{
		}
	}

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
	private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
	private static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);
}
