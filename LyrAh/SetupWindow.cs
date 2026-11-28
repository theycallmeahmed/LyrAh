using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace LyrAh;

/// <summary>
/// Optional welcome (launched with --setup). There is no sign-in step;
/// LyrAh follows whatever this PC is already playing.
/// </summary>
public sealed class SetupWindow : Window
{
	private static readonly Color PaperC = Color.FromRgb(14, 13, 20);
	private static readonly Color InkC = Color.FromRgb(245, 244, 250);
	private static readonly Color MutedC = Color.FromRgb(170, 168, 184);
	private static readonly FontFamily Serif = new FontFamily("Segoe UI Variable Display, Segoe UI, Inter, Noto Sans");
	private static readonly FontFamily Sans = new FontFamily("Segoe UI Variable Text, Segoe UI, Inter, Noto Sans");

	private readonly Config _cfg;

	public SetupWindow(Config cfg)
	{
		AppIcon.Apply(this);
		_cfg = cfg;
		base.Title = "LyrAh";
		base.Width = 520.0;
		base.Height = 560.0;
		base.MinWidth = 440.0;
		base.MinHeight = 440.0;
		base.CanResize = true;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		base.Background = new SolidColorBrush(PaperC);
		base.RequestedThemeVariant = ThemeVariant.Dark;
		base.Foreground = new SolidColorBrush(InkC);

		var continueBtn = new Button
		{
			Content = "Open LyrAh",
			FontFamily = Sans,
			FontSize = 15.5,
			FontWeight = FontWeight.DemiBold,
			Foreground = new SolidColorBrush(Color.FromRgb(16, 16, 20)),
			Background = Brushes.White,
			Classes = { "accent" },
			CornerRadius = new CornerRadius(24.0),
			Height = 48.0,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			BorderThickness = new Thickness(0.0)
		};
		continueBtn.Click += delegate { EnterStage(); };

		var card = new Border
		{
			Background = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(18.0),
			BoxShadow = BoxShadows.Parse("0 14 36 0 #55000000"),
			Padding = new Thickness(24.0),
			Child = new StackPanel
			{
				Spacing = 14.0,
				Children =
				{
					new TextBlock
					{
						Text = "Play anything on this PC",
						FontFamily = Serif,
						FontSize = 22.0,
						FontWeight = FontWeight.SemiBold,
						Foreground = new SolidColorBrush(InkC),
						TextWrapping = TextWrapping.Wrap
					},
					new TextBlock
					{
						Text = "LyrAh reads the track that is already playing — Spotify, Apple Music, a browser, or another media app — and shows its lyrics. There is nothing to connect and no sign-in.",
						TextWrapping = TextWrapping.Wrap,
						FontFamily = Sans,
						FontSize = 14.0,
						Foreground = new SolidColorBrush(MutedC),
						LineHeight = 22.0
					},
					new TextBlock
					{
						Text = "Pick a style in the gallery, then start a song. If nothing is playing, LyrAh waits on the idle screen.",
						TextWrapping = TextWrapping.Wrap,
						FontFamily = Sans,
						FontSize = 14.0,
						Foreground = new SolidColorBrush(MutedC),
						LineHeight = 22.0
					},
					continueBtn
				}
			}
		};

		base.Content = new ScrollViewer
		{
			Padding = new Thickness(28.0),
			Content = new StackPanel
			{
				Spacing = 20.0,
				Children =
				{
					new TextBlock
					{
						Text = "LyrAh",
						FontFamily = Serif,
						FontSize = 34.0,
						FontWeight = FontWeight.SemiBold,
						Foreground = new SolidColorBrush(InkC),
						Margin = new Thickness(0, 8, 0, 0)
					},
					card
				}
			}
		};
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
