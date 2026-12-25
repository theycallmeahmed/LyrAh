using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace LyrAh;

/// <summary>
/// Optional welcome (launched with --setup). There is no sign-in step;
/// LyrAh follows whatever this PC is already playing.
/// </summary>
public sealed class SetupWindow : Window
{
	private readonly Config _cfg;

	public SetupWindow(Config cfg)
	{
		AppIcon.Apply(this);
		_cfg = cfg;
		Title = "LyrAh";
		Width = 640;
		Height = 580;
		CanResize = false;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ExtendClientAreaToDecorationsHint = true;
		ExtendClientAreaTitleBarHeightHint = 40;
		Background = Ui.Window;

		// open with the thing itself: a song being sung
		var sample = Player.Sample(cfg);
		var view = new LyricsView(sample, () => "glow", () => cfg.Scene, () => false, cfg, new BeatEngine(), new RimState()) { Sample = sample, Height = 360 };
		var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
		timer.Tick += delegate { view.InvalidateVisual(); };
		timer.Start();
		Closed += delegate { timer.Stop(); view.Sample = null; sample.Dispose(); };

		var open = new Button { Content = "Open LyrAh", Classes = { "primary" }, Height = 44, Padding = new Thickness(28, 0), FontSize = 15, HorizontalAlignment = HorizontalAlignment.Left, IsDefault = true };
		open.Click += delegate { EnterStage(); };
		var words = new StackPanel
		{
			Margin = new Thickness(40, 32, 40, 0), Spacing = 8,
			Children =
			{
				Ui.Text("Play a song on this PC", "display"),
				new TextBlock
				{
					Text = "LyrAh follows Spotify, Apple Music, your browser or any other media app. There is no account to connect. Press G at any time to change the style.",
					FontSize = 15, LineHeight = 23, Foreground = Ui.Brush("Ink2"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16)
				},
				open
			}
		};
		Content = new StackPanel { Children = { view, words } };
		Opened += delegate { open.Focus(); };
	}

	private void EnterStage()
	{
		StageWindow stageWindow = new StageWindow(_cfg);
		if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
			lifetime.MainWindow = stageWindow;
		stageWindow.Show();
		Close();
	}
}
