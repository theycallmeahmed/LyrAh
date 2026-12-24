using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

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
		Width = 480;
		Height = 560;
		CanResize = false;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ExtendClientAreaToDecorationsHint = true;
		ExtendClientAreaTitleBarHeightHint = 40;
		Background = new SolidColorBrush(Color.FromRgb(12, 11, 18));

		var open = new Button { Content = "Open LyrAh", Classes = { "primary" }, Height = 44, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Stretch, IsDefault = true };
		open.Click += delegate { EnterStage(); };

		var body = new StackPanel { Spacing = 28, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(44, 32) };
		if (Logo() is { } logo) body.Children.Add(logo);
		body.Children.Add(new StackPanel
		{
			Spacing = 8,
			Children =
			{
				Ui.Text("Lyrics for whatever is playing", "display"),
				new TextBlock { Text = "No account and nothing to connect.", FontSize = 15, Foreground = Ui.Brush("Ink2") }
			}
		});
		((TextBlock)((StackPanel)body.Children[^1]).Children[0]).TextWrapping = TextWrapping.Wrap;
		body.Children.Add(new StackPanel
		{
			Spacing = 18,
			Children =
			{
				Step("1", "Play a song", "Spotify, Apple Music, a browser or any other media app on this PC."),
				Step("2", "Pick a style", "Press G at any time to open the gallery."),
				Step("3", "Sit back", "The lyrics follow the song on their own.")
			}
		});
		body.Children.Add(open);
		Content = new Panel { Children = { new AuroraBackdrop(), body } };
	}

	private static Control? Logo()
	{
		try
		{
			using var s = typeof(SetupWindow).Assembly.GetManifestResourceStream("LyrAh.lyrah.ico");
			if (s == null) return null;
			var img = new Image { Source = new Bitmap(s), Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Left };
			RenderOptions.SetBitmapInterpolationMode(img, BitmapInterpolationMode.HighQuality);
			return img;
		}
		catch { return null; }
	}

	private static Control Step(string number, string title, string text)
	{
		var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
		grid.Children.Add(new Border
		{
			Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Ui.Brush("Fill2"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 14, 0),
			Child = new TextBlock { Text = number, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
		});
		var words = new StackPanel { Spacing = 2, Children = { new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold }, Ui.Text(text, "secondary") } };
		Grid.SetColumn(words, 1);
		grid.Children.Add(words);
		return grid;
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
