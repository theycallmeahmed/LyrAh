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

	private readonly Player _player;

	/// <summary>Raised by a plain click on the capsule: bring the main window back.</summary>
	public event Action? RestoreRequested;

	/// <summary>Raised by the capsule's dismiss gestures (double-click, Esc).
	/// The stage decides what it means: mini off, or full exit when the
	/// capsule is the only window left.</summary>
	public event Action? DismissRequested;

	/// <summary>While true, this window's frame loop drives Player.Tick() —
	/// set by the stage when it hides, because the stage's own frame loop
	/// (the normal Tick driver) stops while it is hidden, and Tick is what
	/// advances the lyric line index the capsule displays.</summary>
	public bool DrivePlayer { get; set; }

	private PointerPressedEventArgs? _pressArgs;
	private Point _pressPoint;
	private bool _isPressed, _placed;
	private bool _dragStarted;

	public MiniWindow(Player player)
	{
		_player = player;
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
			// only the first time: after that the capsule stays where it was dragged
			if (primary is not null && !_placed)
			{
				_placed = true;
				PixelRect workingArea = primary.WorkingArea;
				base.Position = new PixelPoint((int)((double)workingArea.Center.X - 360.0 * primary.Scaling), (int)((double)workingArea.Bottom - 170.0 * primary.Scaling));
			}
			RequestAnimationFrame(Frame);
		};
		base.KeyDown += delegate(object? _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				DebugLog.Write("capsule: Esc -> dismiss");
				e.Handled = true;
				DismissRequested?.Invoke();
			}
		};
	}

	private void Frame(TimeSpan _)
	{
		if (base.IsVisible)
		{
			if (DrivePlayer)
				_player.Tick();
			_view.InvalidateVisual();
			RequestAnimationFrame(Frame);
		}
	}

	public void Invalidate()
	{
		_view.InvalidateVisual();
	}

	// Capsule gestures: a plain click restores the main window; moving beyond a
	// small threshold starts the usual drag; double-click and Esc dismiss.
	protected override void OnPointerPressed(PointerPressedEventArgs e)
	{
		base.OnPointerPressed(e);
		if (e.ClickCount == 2)
		{
			_isPressed = false;
			DebugLog.Write("capsule: double-click -> dismiss");
			DismissRequested?.Invoke();
			return;
		}
		if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
		{
			_isPressed = true;
			_dragStarted = false;
			_pressPoint = e.GetPosition(this);
			_pressArgs = e;
		}
	}

	protected override void OnPointerMoved(PointerEventArgs e)
	{
		base.OnPointerMoved(e);
		if (_isPressed && !_dragStarted && _pressArgs != null)
		{
			Point p = e.GetPosition(this);
			if (Math.Abs(p.X - _pressPoint.X) + Math.Abs(p.Y - _pressPoint.Y) > 10)
			{
				_dragStarted = true;
				try { BeginMoveDrag(_pressArgs); }
				catch { }
			}
		}
	}

	protected override void OnPointerReleased(PointerReleasedEventArgs e)
	{
		base.OnPointerReleased(e);
		if (_isPressed && !_dragStarted)
		{
			DebugLog.Write("capsule: click -> restore main window");
			RestoreRequested?.Invoke();
		}
		_isPressed = false;
		_dragStarted = false;
		_pressArgs = null;
	}
}
