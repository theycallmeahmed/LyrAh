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

/// <summary>The style gallery: every style as a picture on the left, the chosen one live on the right.</summary>
public sealed class GalleryWindow : Window
{
	private static readonly (string Name, string Hex)[] Swatches =
	{
		("white", "#FFFFFF"), ("yellow", "#FFD60A"), ("orange", "#FF9F0A"), ("red", "#FF453A"), ("pink", "#FF6482"), ("blue", "#64D2FF"), ("green", "#30D158"), ("purple", "#BF5AF2")
	};
	private static readonly Dictionary<string, Bitmap?> Thumbs = new();

	private readonly StageWindow _stage;
	private readonly Config _cfg;
	private readonly TextBlock _name = Ui.Text("", "display");
	private readonly TextBlock _about = new() { FontSize = 15, Foreground = Ui.Brush("Ink2"), TextTrimming = TextTrimming.CharacterEllipsis };
	private readonly Button _pin = new(), _select = new() { Classes = { "primary" }, MinWidth = 120 };
	private readonly StackPanel _list = new() { Margin = new Thickness(20, 0, 12, 24) };
	private readonly List<(string Id, Button Tile)> _tiles = new();
	private string _id;

	public GalleryWindow(StageWindow stage, Player player, Config cfg, BeatEngine beat)
	{
		AppIcon.Apply(this);
		_stage = stage;
		_cfg = cfg;
		_id = stage.CurrentStyle;
		Title = "LyrAh Style Gallery";
		Width = 1240;
		Height = 700;
		MinWidth = 900;
		MinHeight = 560;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ExtendClientAreaToDecorationsHint = true;
		ExtendClientAreaTitleBarHeightHint = 44;
		Background = Ui.Window;

		Player? sample = null;
		var preview = new LyricsView(player, () => _id, () => stage.CurrentScene, () => false, cfg, beat, new RimState());
		// until something is playing, styles are shown with a sample song
		if (player.Lines is not { Count: > 0 }) preview.Sample = sample = Player.Sample(cfg);
		var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
		timer.Tick += delegate { if (WindowState != WindowState.Minimized) preview.InvalidateVisual(); };
		timer.Start();
		Closed += delegate { timer.Stop(); preview.Sample = null; sample?.Dispose(); };

		// left: every style
		var heading = Ui.Text("Styles", "title");
		heading.Margin = new Thickness(24, 40, 0, 16);
		DockPanel.SetDock(heading, Dock.Top);
		var scroll = new ScrollViewer { Content = _list, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
		var side = new Border
		{
			Width = 372, Background = Ui.Side,
			Child = new DockPanel { Children = { heading, scroll } }
		};
		DockPanel.SetDock(side, Dock.Left);
		BuildList();

		// right: tools, live preview, name and actions
		var tools = new StackPanel
		{
			Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-12, 0, 0, 12),
			Children = { Tool("Size", SizePanel), Tool("Font", FontPanel), Tool("Colours", ColourPanel), Tool("Displays", DisplaysPanel) }
		};
		var frame = new Border
		{
			CornerRadius = new CornerRadius(16), ClipToBounds = true, Background = Brushes.Black, Child = preview
		};
		var shade = new Border { CornerRadius = new CornerRadius(16), BoxShadow = BoxShadows.Parse("0 20 56 0 #73000000"), Child = frame };
		var stagePane = new Aspect { Child = shade, VerticalAlignment = VerticalAlignment.Center };

		_select.Click += delegate { _stage.ApplyStyle(_id); Close(); };
		_pin.Click += delegate { TogglePin(); };
		var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 0, 0, 0), Children = { _pin, _select } };
		Grid.SetColumn(actions, 1);
		var foot = new Grid
		{
			ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 20, 0, 0),
			Children = { new StackPanel { Spacing = 4, Children = { _name, _about } }, actions }
		};
		DockPanel.SetDock(tools, Dock.Top);
		DockPanel.SetDock(foot, Dock.Bottom);
		var main = new DockPanel { Margin = new Thickness(32, 44, 32, 28), Children = { tools, foot, stagePane } };
		Content = new DockPanel { Children = { side, main } };

		AddHandler(KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
		Opened += delegate
		{
			_select.Focus();
			Dispatcher.UIThread.Post(() => Current()?.BringIntoView(), DispatcherPriority.Background);
		};
		Refresh();
	}

	/// <summary>Holds its child at 16:9 within whatever room there is.</summary>
	private sealed class Aspect : Decorator
	{
		private static Size Fit(Size s)
		{
			double w = double.IsInfinity(s.Width) ? 1280 : s.Width, h = double.IsInfinity(s.Height) ? w * 9 / 16 : s.Height;
			return w * 9 / 16 <= h ? new Size(w, w * 9 / 16) : new Size(h * 16 / 9, h);
		}
		protected override Size MeasureOverride(Size s) { var f = Fit(s); Child?.Measure(f); return f; }
		protected override Size ArrangeOverride(Size s)
		{
			var f = Fit(s);
			Child?.Arrange(new Rect(new Point((s.Width - f.Width) / 2, (s.Height - f.Height) / 2), f));
			return s;
		}
	}

	private void OnKey(object? sender, KeyEventArgs e)
	{
		int step = e.Key switch { Key.Left => -1, Key.Right => 1, Key.Up => -2, Key.Down => 2, _ => 0 };
		if (step != 0)
		{
			int at = _tiles.FindIndex(t => t.Id == _id && t.Tile.IsVisible), to = Math.Clamp(at + step, 0, _tiles.Count - 1);
			Show(_tiles[to].Id);
			_tiles[to].Tile.BringIntoView();
			e.Handled = true;
		}
		else if (e.Key == Key.Escape) { Close(); e.Handled = true; }
	}

	private Button? Current() => _tiles.FirstOrDefault(t => t.Id == _id).Tile;

	private void BuildList()
	{
		_list.Children.Clear();
		_tiles.Clear();
		var pinned = Pins().Where(Catalogue.Has).ToList();
		if (pinned.Count > 0) Section("Pinned", Catalogue.All.Where(e => pinned.Contains(e.Id)));
		foreach (string g in Catalogue.Groups) Section(g, Catalogue.All.Where(e => e.Group == g && !pinned.Contains(e.Id)));

		void Section(string title, IEnumerable<Catalogue.Entry> entries)
		{
			var head = Ui.Text(title, "section");
			head.Margin = new Thickness(4, _list.Children.Count == 0 ? 0 : 28, 0, 8);
			_list.Children.Add(head);
			var grid = new UniformGrid { Columns = 2 };
			foreach (var e in entries)
			{
				string id = e.Id;
				var tile = new Button
				{
					Classes = { "tile" }, Margin = new Thickness(4, 4, 4, 10),
					Content = new StackPanel
					{
						Spacing = 6,
						Children =
						{
							new Border { Classes = { "frame" }, Height = 88, ClipToBounds = true, Child = new Image { Source = Thumb(id), Stretch = Stretch.UniformToFill } },
							new TextBlock { Text = e.Name, Margin = new Thickness(3, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis }
						}
					}
				};
				tile.Click += delegate { Show(id); };
				tile.DoubleTapped += delegate { _stage.ApplyStyle(id); Close(); };
				_tiles.Add((id, tile));
				grid.Children.Add(tile);
			}
			_list.Children.Add(grid);
		}
	}

	/// <summary>Stills of each style, rendered ahead of time by the same drawing code.</summary>
	internal static Bitmap? Thumb(string id)
	{
		if (Thumbs.TryGetValue(id, out var hit)) return hit;
		Bitmap? img = null;
		try
		{
			var uri = new Uri($"avares://LyrAh/Assets/Thumbs/{id}.jpg");
			if (AssetLoader.Exists(uri))
				using (var s = AssetLoader.Open(uri)) img = new Bitmap(s);
		}
		catch { }
		return Thumbs[id] = img;
	}

	private void Show(string id)
	{
		_id = id;
		Refresh();
	}

	private void Refresh()
	{
		var e = Catalogue.All.First(x => x.Id == _id);
		_name.Text = e.Name;
		_about.Text = e.About;
		bool current = _id == _stage.CurrentStyle;
		_select.Content = current ? "In use" : "Use style";
		_select.Classes.Set("primary", !current);
		bool pinned = Pins().Contains(_id);
		_pin.Content = new StackPanel
		{
			Orientation = Orientation.Horizontal, Spacing = 8,
			Children = { Ui.Icon(Ui.Star, pinned ? Ui.Brush("Accent") : null, pinned), new TextBlock { Text = pinned ? "Pinned" : "Pin", VerticalAlignment = VerticalAlignment.Center } }
		};
		foreach (var (id, tile) in _tiles) tile.Classes.Set("on", id == _id);
	}

	private List<string> Pins() => _cfg.Pinned.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

	private void TogglePin()
	{
		var pins = Pins();
		if (!pins.Remove(_id)) pins.Add(_id);
		_cfg.Pinned = string.Join(",", pins);
		_cfg.Save();
		BuildList();
		Refresh();
	}

	// ---- popovers
	private static Button Tool(string text, Func<Action, Control> build)
	{
		var b = new Button { Content = text, Classes = { "quiet" } };
		var fly = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, FlyoutPresenterClasses = { "panel" } };
		void Fill() => fly.Content = build(Fill);
		fly.Opening += delegate { Fill(); b.Classes.Add("open"); };
		fly.Closed += delegate { b.Classes.Remove("open"); };
		b.Flyout = fly;
		return b;
	}

	private Control SizePanel(Action again)
	{
		var p = new StackPanel { Spacing = 2 };
		foreach (var (name, scale) in new[] { ("Small", 0.85), ("Default", 1.0), ("Large", 1.18), ("Extra large", 1.35) })
			p.Children.Add(Ui.Option(name, Math.Abs(_cfg.TextScale - scale) < 0.001, () => { _cfg.TextScale = scale; _cfg.Save(); again(); }));
		return p;
	}

	private Control FontPanel(Action again)
	{
		var p = new StackPanel { Spacing = 2 };
		foreach (string f in Gfx.FontFamilies)
			p.Children.Add(Ui.Option(f, f == _stage.CurrentFont, () => { _stage.ApplyFont(f); again(); }, f == "Inter" ? null : new FontFamily(f)));
		return p;
	}

	private Control DisplaysPanel(Action again)
	{
		var p = new StackPanel { Spacing = 2, Width = 340 };
		var all = _stage.Screens.All;
		for (int i = 0; i < all.Count; i++)
		{
			int n = i;
			p.Children.Add(Ui.Option($"Display {i + 1}   {all[i].Bounds.Width} × {all[i].Bounds.Height}", i == _stage.CurrentScreenIndex, () => { _stage.MoveToScreen(n); again(); }));
		}
		p.Children.Add(new Border { Classes = { "separator" }, Margin = new Thickness(10, 6) });
		p.Children.Add(Ui.Row("Rim light", Ui.Switch(_stage.RimOnState, _stage.ApplyRim, "Rim light"), null, 10));
		p.Children.Add(Ui.Row("Keep the screen awake", Ui.Switch(_cfg.KeepAwake, v => { _cfg.KeepAwake = v; _cfg.Save(); }, "Keep the screen awake"), "Only while music is playing", 10));
		return p;
	}

	private Control ColourPanel(Action again)
	{
		var p = new StackPanel { Spacing = 4, Width = 320 };
		p.Children.Add(Ui.Row("Match the album cover", Ui.Switch(_cfg.MatchCover, v => { _cfg.MatchCover = v; Apply(); }, "Match the album cover"), "Turn off to choose your own", 10));
		p.Children.Add(Colour("Highlight", () => _cfg.ColorHighlight, v => _cfg.ColorHighlight = v));
		p.Children.Add(Colour("Lyric text", () => _cfg.ColorLyric, v => _cfg.ColorLyric = v));
		p.Children.Add(Colour("Secondary text", () => _cfg.ColorSecondary, v => _cfg.ColorSecondary = v));
		var reset = new Button { Content = "Reset colours", HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(10, 12, 10, 8) };
		reset.Click += delegate
		{
			_cfg.ColorLyric = _cfg.ColorHighlight = _cfg.ColorSecondary = "";
			_cfg.MatchCover = true;
			Apply();
		};
		p.Children.Add(reset);
		return p;

		void Apply() { _cfg.Save(); Gfx.Theme.Load(_cfg); again(); }

		Control Colour(string label, Func<string> get, Action<string> set)
		{
			var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
			foreach (var (colour, hex) in Swatches)
			{
				bool on = !_cfg.MatchCover && get() == hex;
				var dot = new Button { Classes = { "swatch" }, Background = new SolidColorBrush(Color.Parse(hex)), Content = on ? Ui.Icon(Ui.Check, new SolidColorBrush(Color.FromRgb(22, 22, 20)), false, 13) : null };
				// keep the swatch its own colour under the pointer
				dot.Resources["Fill3"] = dot.Background;
				dot.Click += delegate { set(hex); _cfg.MatchCover = false; Apply(); };
				Avalonia.Automation.AutomationProperties.SetName(dot, label + ", " + colour);
				row.Children.Add(dot);
			}
			return new StackPanel { Spacing = 8, Margin = new Thickness(10, 8), Children = { Ui.Text(label, "secondary"), row } };
		}
	}
}
