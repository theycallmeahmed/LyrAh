using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace LyrAh;

public sealed class GalleryWindow : Window
{
	private static readonly Dictionary<string, string> Taglines = new Dictionary<string, string>
	{
		["lockscreen"] = "A glass lock screen: clock, live lyric and a now-playing widget.",
		["notify"] = "Every line arrives as a notification.",
		["maps"] = "Turn-by-turn directions through the song.",
		["wallet"] = "The song as a pass, each line a new entry.",
		["constellation"] = "Every word a star, the line a constellation.",
		["aurora"] = "Lyrics drifting on northern lights.",
		["canvas"] = "Words land where the music throws them.",
		["glow"] = "One line, breathing light.",
		["inkfall"] = "Letters rain down the screen.",
		["fisheye"] = "The current word, magnified.",
		["editorial"] = "The song as a broadsheet front page.",
		["codestyle"] = "The song as commented code.",
		["imessage"] = "The song as a Messages thread, a bubble for every line.",
		["urdu"] = "Nastaliq, like an old film title card.",
		["stack"] = "Every word on its own line.",
		["ship"] = "The line sails in, word by word.",
		["branches"] = "Words grow along branches.",
		["web"] = "Caught in a web of words.",
		["visual"] = "Words become pictures as they are sung.",
		["fisheyevisual"] = "Picture words, through a fisheye lens.",
		["codestylevisual"] = "Code editor, but the words light up."
	};

	private static readonly Dictionary<string, Color> CardColors = new Dictionary<string, Color>
	{
		["lockscreen"] = Color.FromRgb(70, 52, 140),
		["notify"] = Color.FromRgb(48, 60, 92),
		["maps"] = Color.FromRgb(24, 96, 72),
		["wallet"] = Color.FromRgb(140, 52, 96),
		["constellation"] = Color.FromRgb(38, 32, 84),
		["aurora"] = Color.FromRgb(16, 84, 62),
		["canvas"] = Color.FromRgb(94, 44, 92),
		["glow"] = Color.FromRgb(120, 72, 20),
		["inkfall"] = Color.FromRgb(24, 24, 30),
		["fisheye"] = Color.FromRgb(20, 62, 110),
		["editorial"] = Color.FromRgb(120, 106, 84),
		["codestyle"] = Color.FromRgb(18, 52, 34),
		["imessage"] = Color.FromRgb(10, 92, 190),
		["urdu"] = Color.FromRgb(110, 30, 44),
		["stack"] = Color.FromRgb(52, 52, 60),
		["ship"] = Color.FromRgb(14, 66, 84),
		["branches"] = Color.FromRgb(52, 74, 30),
		["web"] = Color.FromRgb(64, 30, 96),
		["visual"] = Color.FromRgb(146, 64, 24),
		["fisheyevisual"] = Color.FromRgb(24, 84, 120),
		["codestylevisual"] = Color.FromRgb(30, 40, 84)
	};

	private static readonly string[] Swatches = new string[8] { "#FFFFFF", "#FFD60A", "#FF9F0A", "#FF453A", "#FF6482", "#64D2FF", "#30D158", "#BF5AF2" };

	private readonly StageWindow _stage;

	private readonly Config _cfg;

	private readonly LyricsView _preview;

	private readonly TextBlock _nameText;

	private readonly TextBlock _taglineText;

	private readonly StackPanel _dots;

	private readonly Border _panelHost;

	private readonly Button _pinButton;

	private int _index;

	private string? _openPanel;

	private static IBrush CardBrush(Color c)
	{
		Color light = Color.FromRgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40));
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
			GradientStops = { new GradientStop(light, 0), new GradientStop(c, 1) }
		};
	}

	private string CandidateId => StageWindow.StyleList[_index].Id;

	public GalleryWindow(StageWindow stage, Player player, Config cfg, BeatEngine beat)
	{
		StageWindow stage2 = stage;
		GalleryWindow galleryWindow = this;
		AppIcon.Apply(this);
		_stage = stage2;
		_cfg = cfg;
		base.Title = "LyrAh — Style Gallery";
		base.Width = 1180.0;
		base.Height = 780.0;
		base.Background = new SolidColorBrush(Color.FromRgb(11, 10, 18));
		base.Foreground = Brushes.White;
		_index = Math.Max(0, Array.FindIndex(StageWindow.StyleList, ((string Id, string Name) s) => s.Id == stage2.CurrentStyle));
		_preview = new LyricsView(player, () => galleryWindow.CandidateId, () => stage2.CurrentScene, () => false, cfg, beat, new RimState());
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(33.0)
		};
		timer.Tick += delegate
		{
			galleryWindow._preview.InvalidateVisual();
		};
		timer.Start();
		base.Closed += delegate
		{
			timer.Stop();
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Spacing = 4.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			Children = 
			{
				(Control)Pill("Size", "size"),
				(Control)Pill("Font", "font"),
				(Control)Pill("Displays", "displays"),
				(Control)Pill("Aesthetics", "aesthetics")
			}
		};
		_panelHost = new Border
		{
			Width = 308.0,
			CornerRadius = new CornerRadius(20.0),
			Background = new SolidColorBrush(Color.FromArgb(225, 26, 24, 38)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
			BorderThickness = new Thickness(1.0),
			BoxShadow = BoxShadows.Parse("0 18 40 0 #70000000"),
			Padding = new Thickness(18.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 52.0, 18.0, 0.0),
			IsVisible = false
		};
		Grid grid = new Grid
		{
			Children = { (Control)_preview }
		};
		Button button = new Button
		{
			Content = "‹",
			FontSize = 44.0,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = new SolidColorBrush(Color.FromArgb(200, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0)
		};
		button.Click += delegate
		{
			galleryWindow.Step(-1);
		};
		Button button2 = new Button
		{
			Content = "›",
			FontSize = 44.0,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = new SolidColorBrush(Color.FromArgb(200, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
		};
		button2.Click += delegate
		{
			galleryWindow.Step(1);
		};
		grid.Children.Add(button);
		grid.Children.Add(button2);
		grid.Children.Add(_panelHost);
		_nameText = new TextBlock
		{
			FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI, Inter, Noto Sans"),
			FontSize = 40.0,
			FontWeight = FontWeight.SemiBold
		};
		_taglineText = new TextBlock
		{
			FontSize = 14.5,
			Foreground = new SolidColorBrush(Color.FromRgb(178, 175, 190))
		};
		Button button3 = new Button
		{
			Content = "Select",
			Padding = new Thickness(22.0, 8.0),
			CornerRadius = new CornerRadius(18.0),
			Background = Brushes.White,
			Foreground = Brushes.Black,
			FontWeight = FontWeight.DemiBold,
			BorderThickness = new Thickness(0.0)
		};
		button3.Click += delegate
		{
			galleryWindow._stage.ApplyStyle(galleryWindow.CandidateId);
			galleryWindow.Close();
		};
		_pinButton = new Button
		{
			Padding = new Thickness(14.0, 8.0),
			CornerRadius = new CornerRadius(18.0),
			Background = new SolidColorBrush(Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			Foreground = Brushes.White,
			BorderThickness = new Thickness(0.0)
		};
		_pinButton.Click += delegate
		{
			galleryWindow.TogglePin();
		};
		_dots = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Spacing = 7.0,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		Grid grid2 = new Grid
		{
			ColumnDefinitions = new ColumnDefinitions("*,Auto"),
			Margin = new Thickness(26.0, 10.0, 26.0, 4.0)
		};
		StackPanel item = new StackPanel
		{
			Spacing = 3.0,
			Children = 
			{
				(Control)new TextBlock
				{
					Text = "LyrAh styles",
					FontSize = 12.5,
					Foreground = new SolidColorBrush(Color.FromRgb(150, 147, 165))
				},
				(Control)_nameText,
				(Control)_taglineText,
				(Control)new StackPanel
				{
					Orientation = Orientation.Horizontal,
					Spacing = 10.0,
					Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
					Children = 
					{
						(Control)button3,
						(Control)_pinButton
					}
				}
			}
		};
		grid2.Children.Add(item);
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Children = { (Control)_dots }
		};
		Grid.SetColumn(stackPanel2, 1);
		grid2.Children.Add(stackPanel2);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(22.0, 4.0)
		};
		for (int i = 0; i < StageWindow.StyleList.Length; i++)
		{
			int captured = i;
			(string Id, string Name) tuple = StageWindow.StyleList[i];
			string item2 = tuple.Id;
			string item3 = tuple.Name;
			Button button4 = new Button
			{
				Width = 196.0,
				Height = 56.0,
				Margin = new Thickness(5.0),
				CornerRadius = new CornerRadius(14.0),
				Background = CardBrush(CardColors.GetValueOrDefault(item2, Color.FromRgb(40, 40, 52))),
				BorderBrush = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)),
				BorderThickness = new Thickness(1.0),
				Content = new TextBlock
				{
					Text = item3,
					Foreground = Brushes.White,
					FontSize = 14.5,
					FontWeight = FontWeight.DemiBold,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			};
			button4.Click += delegate
			{
				galleryWindow.SetIndex(captured);
			};
			wrapPanel.Children.Add(button4);
		}
		ScrollViewer scrollViewer = new ScrollViewer
		{
			Content = wrapPanel,
			Height = 148.0,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
		};
		Grid grid3 = new Grid
		{
			RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto,Auto")
		};
		stackPanel.Margin = new Thickness(0.0, 12.0, 0.0, 8.0);
		grid3.Children.Add(stackPanel);
		Grid.SetRow(grid, 1);
		grid3.Children.Add(grid);
		Grid.SetRow(grid2, 2);
		grid3.Children.Add(grid2);
		TextBlock textBlock = new TextBlock
		{
			Text = "All styles",
			FontSize = 16.0,
			FontWeight = FontWeight.DemiBold,
			Margin = new Thickness(26.0, 8.0, 0.0, 2.0)
		};
		Grid.SetRow(textBlock, 3);
		grid3.Children.Add(textBlock);
		Grid.SetRow(scrollViewer, 4);
		grid3.Children.Add(scrollViewer);
		base.Content = new Grid
		{
			Children =
			{
				new AuroraBackdrop(player),
				grid3
			}
		};
		base.KeyDown += delegate(object? _, KeyEventArgs e)
		{
			if (e.Key == Key.Left)
			{
				galleryWindow.Step(-1);
			}
			else if (e.Key == Key.Right)
			{
				galleryWindow.Step(1);
			}
			else if (e.Key == Key.Escape)
			{
				galleryWindow.Close();
			}
		};
		RefreshInfo();
		Button Pill(string text, string panel)
		{
			string panel2 = panel;
			Button button5 = new Button();
			button5.Content = text;
			button5.Padding = new Thickness(16.0, 6.0);
			button5.CornerRadius = new CornerRadius(16.0);
			button5.Background = new SolidColorBrush(Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue));
			button5.Foreground = Brushes.White;
			button5.BorderThickness = new Thickness(0.0);
			button5.Click += delegate
			{
				galleryWindow.TogglePanel(panel2);
			};
			return button5;
		}
	}

	private void Step(int delta)
	{
		int num = StageWindow.StyleList.Length;
		SetIndex((_index + delta + num) % num);
	}

	private void SetIndex(int i)
	{
		_index = i;
		RefreshInfo();
	}

	private void RefreshInfo()
	{
		var (text, text2) = StageWindow.StyleList[_index];
		_nameText.Text = text2;
		_taglineText.Text = Taglines.GetValueOrDefault(text, "");
		_pinButton.Content = (IsPinned(text) ? "★ Pinned" : "☆ Pin");
		_dots.Children.Clear();
		for (int i = 0; i < StageWindow.StyleList.Length; i++)
		{
			_dots.Children.Add(new Border
			{
				Width = 7.0,
				Height = 7.0,
				CornerRadius = new CornerRadius(3.5),
				Background = new SolidColorBrush((i == _index) ? Colors.White : Color.FromArgb(90, byte.MaxValue, byte.MaxValue, byte.MaxValue))
			});
		}
	}

	private bool IsPinned(string id)
	{
		return _cfg.Pinned.Split(',', StringSplitOptions.RemoveEmptyEntries).Contains(id);
	}

	private void TogglePin()
	{
		List<string> list = _cfg.Pinned.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
		if (list.Contains(CandidateId))
		{
			list.Remove(CandidateId);
		}
		else
		{
			list.Add(CandidateId);
		}
		_cfg.Pinned = string.Join(",", list);
		_cfg.Save();
		RefreshInfo();
	}

	private void TogglePanel(string panel)
	{
		if (_openPanel == panel)
		{
			_openPanel = null;
			_panelHost.IsVisible = false;
			return;
		}
		_openPanel = panel;
		Border panelHost = _panelHost;
		panelHost.Child = panel switch
		{
			"size" => SizePanel(), 
			"font" => FontPanel(), 
			"displays" => DisplaysPanel(), 
			_ => AestheticsPanel(), 
		};
		_panelHost.IsVisible = true;
	}

	private static TextBlock PanelLabel(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = 13.0,
			Foreground = new SolidColorBrush(Color.FromRgb(165, 163, 178)),
			Margin = new Thickness(0.0, 4.0, 0.0, 2.0)
		};
	}

	private Control SizePanel()
	{
		StackPanel stackPanel = new StackPanel
		{
			Spacing = 8.0
		};
		stackPanel.Children.Add(PanelLabel("Text size"));
		(string, double)[] array = new(string, double)[4]
		{
			("Small", 0.85),
			("Default", 1.0),
			("Large", 1.18),
			("Extra large", 1.35)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, double) tuple = array[i];
			string item = tuple.Item1;
			double item2 = tuple.Item2;
			double captured = item2;
			Button button = new Button
			{
				Content = item + ((_cfg.TextScale == captured) ? "  ✓" : ""),
				HorizontalAlignment = HorizontalAlignment.Stretch
			};
			button.Click += delegate
			{
				_cfg.TextScale = captured;
				_cfg.Save();
				TogglePanel("size");
				TogglePanel("size");
			};
			stackPanel.Children.Add(button);
		}
		return stackPanel;
	}

	private Control FontPanel()
	{
		StackPanel stackPanel = new StackPanel
		{
			Spacing = 4.0
		};
		stackPanel.Children.Add(PanelLabel("Font"));
		string[] fontFamilies = Gfx.FontFamilies;
		foreach (string text in fontFamilies)
		{
			string captured = text;
			Button button = new Button
			{
				HorizontalAlignment = HorizontalAlignment.Stretch,
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0.0),
				Content = new TextBlock
				{
					Text = text + ((text == _stage.CurrentFont) ? "  ✓" : ""),
					FontFamily = new FontFamily(text),
					FontSize = 17.0,
					Foreground = Brushes.White
				}
			};
			button.Click += delegate
			{
				_stage.ApplyFont(captured);
				TogglePanel("font");
				TogglePanel("font");
			};
			stackPanel.Children.Add(button);
		}
		return stackPanel;
	}

	private Control DisplaysPanel()
	{
		StackPanel stackPanel = new StackPanel
		{
			Spacing = 8.0
		};
		stackPanel.Children.Add(PanelLabel("Show on"));
		IReadOnlyList<Screen> all = _stage.Screens.All;
		for (int i = 0; i < all.Count; i++)
		{
			int captured = i;
			Button button = new Button
			{
				Content = $"Display {i + 1} — {all[i].Bounds.Width}×{all[i].Bounds.Height}" + ((i == _stage.CurrentScreenIndex) ? "  ✓" : ""),
				HorizontalAlignment = HorizontalAlignment.Stretch
			};
			button.Click += delegate
			{
				_stage.MoveToScreen(captured);
			};
			stackPanel.Children.Add(button);
		}
		ToggleSwitch rim = new ToggleSwitch
		{
			Content = "Ambient Rim",
			IsChecked = _stage.RimOnState
		};
		rim.IsCheckedChanged += delegate
		{
			_stage.ApplyRim(rim.IsChecked.GetValueOrDefault());
		};
		stackPanel.Children.Add(rim);
		ToggleSwitch awake = new ToggleSwitch
		{
			Content = "Keep the screen awake while playing",
			IsChecked = _cfg.KeepAwake
		};
		awake.IsCheckedChanged += delegate
		{
			_cfg.KeepAwake = awake.IsChecked.GetValueOrDefault(true);
			_cfg.Save();
		};
		stackPanel.Children.Add(awake);
		return stackPanel;
	}

	private Control AestheticsPanel()
	{
		StackPanel obj = new StackPanel
		{
			Spacing = 8.0
		};
		ToggleSwitch match = new ToggleSwitch
		{
			Content = "Match the album cover",
			IsChecked = _cfg.MatchCover
		};
		match.IsCheckedChanged += delegate
		{
			_cfg.MatchCover = match.IsChecked.GetValueOrDefault(true);
			_cfg.Save();
			Gfx.Theme.Load(_cfg);
		};
		obj.Children.Add(match);
		obj.Children.Add(new TextBlock
		{
			Text = "Colors follow whatever is playing.",
			FontSize = 12.0,
			Foreground = new SolidColorBrush(Color.FromRgb(150, 147, 165))
		});
		obj.Children.Add(SwatchRow("Lyric text", () => _cfg.ColorLyric, delegate(string v)
		{
			_cfg.ColorLyric = v;
		}));
		obj.Children.Add(SwatchRow("Highlight", () => _cfg.ColorHighlight, delegate(string v)
		{
			_cfg.ColorHighlight = v;
		}));
		obj.Children.Add(SwatchRow("Secondary text", () => _cfg.ColorSecondary, delegate(string v)
		{
			_cfg.ColorSecondary = v;
		}));
		Button button = new Button
		{
			Content = "Reset colors"
		};
		button.Click += delegate
		{
			_cfg.ColorLyric = "";
			_cfg.ColorHighlight = "";
			_cfg.ColorSecondary = "";
			_cfg.MatchCover = true;
			_cfg.Save();
			Gfx.Theme.Load(_cfg);
			TogglePanel("aesthetics");
			TogglePanel("aesthetics");
		};
		obj.Children.Add(button);
		return obj;
	}

	private Control SwatchRow(string label, Func<string> get, Action<string> set)
	{
		Action<string> set2 = set;
		StackPanel stackPanel = new StackPanel
		{
			Spacing = 5.0
		};
		stackPanel.Children.Add(PanelLabel(label));
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Spacing = 6.0
		};
		string[] swatches = Swatches;
		foreach (string text in swatches)
		{
			string captured = text;
			Color color = Color.Parse(text);
			Button button = new Button
			{
				Width = 27.0,
				Height = 27.0,
				CornerRadius = new CornerRadius(13.5),
				Background = new SolidColorBrush(color),
				BorderThickness = new Thickness((get() == text) ? 2.5 : 0.0),
				BorderBrush = Brushes.White,
				Padding = new Thickness(0.0)
			};
			button.Click += delegate
			{
				set2(captured);
				_cfg.MatchCover = false;
				_cfg.Save();
				Gfx.Theme.Load(_cfg);
				TogglePanel("aesthetics");
				TogglePanel("aesthetics");
			};
			stackPanel2.Children.Add(button);
		}
		stackPanel.Children.Add(stackPanel2);
		return stackPanel;
	}
}
