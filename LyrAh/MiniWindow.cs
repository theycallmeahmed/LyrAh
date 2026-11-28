using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;

namespace LyrAh;

public sealed class MiniWindow : Window
{
	private readonly MiniView _view;

	public event Action? HiddenByUser;

	public MiniWindow(Player player)
	{
		_view = new MiniView(player);
		base.Title = "LyrAh Mini";
		base.SystemDecorations = SystemDecorations.None;
		base.TransparencyLevelHint = new WindowTransparencyLevel[1] { WindowTransparencyLevel.Transparent };
		base.Background = Brushes.Transparent;
		base.Topmost = true;
		base.ShowActivated = false;
		base.CanResize = false;
		base.Width = 720.0;
		base.Height = 72.0 + MiniView.CapsuleMargin * 2;
		base.Content = _view;
		base.Opened += delegate
		{
			Screen primary = base.Screens.Primary;
			if ((object)primary != null)
			{
				PixelRect workingArea = primary.WorkingArea;
				base.Position = new PixelPoint((int)((double)workingArea.Center.X - 360.0 * primary.Scaling), (int)((double)workingArea.Bottom - 170.0 * primary.Scaling));
			}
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

	protected override void OnPointerPressed(PointerPressedEventArgs e)
	{
		base.OnPointerPressed(e);
		if (e.ClickCount == 2)
		{
			Hide();
			this.HiddenByUser?.Invoke();
		}
		else if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
		{
			BeginMoveDrag(e);
		}
	}
}
