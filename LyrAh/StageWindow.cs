using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;

namespace LyrAh;

public sealed class StageWindow : Window
{
	public static readonly (string Id, string Name)[] StyleList = BuildStyleList();

	private static (string Id, string Name)[] BuildStyleList()
	{
		var list = new System.Collections.Generic.List<(string, string)>
		{
			("lockscreen", "Lock Screen"),
			("notify", "Notifications"),
			("maps", "Maps"),
			("wallet", "Wallet Pass"),
			("constellation", "Constellation"),
			("poster", "Poster"),
			("aurora", "Aurora"),
			("canvas", "Living Canvas"),
			("glow", "Ambient Glow"),
			("inkfall", "Inkfall"),
			("fisheye", "Fisheye"),
			("editorial", "Editorial"),
			("codestyle", "Codestyle"),
			("imessage", "Native Design"),
			("urdu", "Urdu Cinema"),
			("stack", "Stack"),
			("ship", "Ship"),
			("branches", "Branches"),
			("web", "Web"),
			("visual", "Visual"),
			("fisheyevisual", "Fisheye Visual"),
			("codestylevisual", "Codestyle Visual")
		};
		foreach (var s in Cinema.Catalog) list.Add((s.Id, s.Title));
		foreach (var c in LyricLooks.Catalog) list.Add((c.Id, c.Name));
		return list.ToArray();
	}

	private readonly Config _cfg;

	private readonly Player _player;

	private readonly LyricsView _view;

	private bool _rimOn;

	private readonly RimState _rimState = new RimState();

	private string _toastText = "";

	private double _toastUntil;

	private readonly Stopwatch _toastClock = Stopwatch.StartNew();

	private MiniWindow? _mini;

	private string _style;

	private DateTime _lastMouseMove = DateTime.UtcNow;

	private bool _cursorHidden;

	private readonly BeatEngine _beat = new BeatEngine();

	private string _scene;

	private SettingsWindow? _settings;

	private GalleryWindow? _gallery;

	private bool _awakeHeld;

	public string? ActiveToast
	{
		get
		{
			if (!(_toastClock.Elapsed.TotalSeconds < _toastUntil))
			{
				return null;
			}
			return _toastText;
		}
	}

	public string CurrentStyle => _style;

	public string CurrentFont => _cfg.FontFamily ?? "Segoe UI";

	public string CurrentScene => _scene;

	public bool RimOnState => _rimOn;

	public bool MiniOnState => _mini?.IsVisible ?? false;

	public Player PlayerRef => _player;

	public int CurrentScreenIndex
	{
		get
		{
			Screen screen = base.Screens.ScreenFromWindow(this);
			IReadOnlyList<Screen> all = base.Screens.All;
			for (int i = 0; i < all.Count; i++)
			{
				PixelRect bounds = all[i].Bounds;
				PixelRect? obj = screen?.Bounds;
				if (bounds == obj)
				{
					return i;
				}
			}
			return 0;
		}
	}

	public void Toast(string text)
	{
		_toastText = text;
		_toastUntil = _toastClock.Elapsed.TotalSeconds + 2.2;
	}

	public StageWindow(Config cfg)
	{
		_cfg = cfg;
		_style = cfg.Style ?? "constellation";
		_scene = cfg.Scene;
		Gfx.SetFont(cfg.FontFamily);
		_player = new Player(cfg);
		AppIcon.Apply(this);
		Gfx.Theme.Load(_cfg);
		_view = new LyricsView(_player, () => _style, () => _scene, () => _rimOn, _cfg, _beat, _rimState, () => ActiveToast, watermark: true);
		base.Title = "LyrAh";
		base.SystemDecorations = SystemDecorations.None;
		base.WindowState = WindowState.FullScreen;
		base.TransparencyLevelHint = new WindowTransparencyLevel[1] { WindowTransparencyLevel.Transparent };
		base.Background = Brushes.Transparent;
		base.Topmost = true;
		base.Content = _view;
		_view.ContextMenu = BuildMenu();
		base.ContextMenu = BuildMenu();
		base.KeyDown += OnKeyDown;
		base.PointerMoved += delegate
		{
			_lastMouseMove = DateTime.UtcNow;
			if (_cursorHidden)
			{
				base.Cursor = Avalonia.Input.Cursor.Default;
				_cursorHidden = false;
			}
		};
		base.Opened += delegate
		{
			_rimOn = _cfg.RimOn;
			if (_rimOn)
			{
				_beat.Start();
			}
			if (_cfg.MiniOn)
			{
				ToggleMini(on: true);
			}
			RequestAnimationFrame(Frame);
			SetupTray();
			if (LaunchOptions.Windowed)
			{
				ToggleFullscreen();
				if (LaunchOptions.PixelWidth is int pw && LaunchOptions.PixelHeight is int ph)
				{
					Width = pw;
					Height = ph;
				}
			}
			if (LaunchOptions.Mini)
			{
				ToggleMini(on: true);
			}
			if (LaunchOptions.Gallery || (!Demo.Enabled && string.IsNullOrWhiteSpace(_cfg.Style) && LaunchOptions.Style == null))
			{
				OpenGallery();
			}
			if (LaunchOptions.Settings)
			{
				OpenSettings();
			}
		};
		base.Closed += delegate
		{
			_player.Dispose();
			_beat.Dispose();
		};
	}

	private void Frame(TimeSpan _)
	{
		if (base.IsVisible)
		{
			_player.Tick();
			UpdateKeepAwake();
			_view.InvalidateVisual();
			if (FrameMeter.Enabled)
			{
				FrameMeter.Style = CurrentStyle;
				FrameMeter.Size = $"{(int)Width}x{(int)Height}";
				FrameMeter.Tick();
				if (FrameMeter.Done) Close();
			}
			if (base.WindowState == WindowState.FullScreen && !_cursorHidden && (DateTime.UtcNow - _lastMouseMove).TotalSeconds > 5.0)
			{
				base.Cursor = new Cursor(StandardCursorType.None);
				_cursorHidden = true;
			}
			RequestAnimationFrame(Frame);
		}
	}

	private void OnKeyDown(object? sender, KeyEventArgs e)
	{
		switch (e.Key)
		{
		case Key.S:
		{
			int num3 = Array.FindIndex(StyleList, ((string Id, string Name) s) => s.Id == _style);
			int num4 = ((!e.KeyModifiers.HasFlag(KeyModifiers.Shift)) ? 1 : (-1));
			SetStyle(StyleList[(num3 + num4 + StyleList.Length) % StyleList.Length].Id);
			break;
		}
		case Key.R:
			ToggleRim(!_rimOn);
			break;
		case Key.M:
			_view.ContextMenu?.Open();
			break;
		case Key.Return:
			OpenGallery();
			break;
		case Key.G:
			OpenGallery();
			break;
		case Key.N:
			ToggleMini(!(_mini?.IsVisible ?? false));
			break;
		case Key.T:
		{
			int num2 = Array.IndexOf<string>(Gfx.FontFamilies, _cfg.FontFamily ?? "Segoe UI");
			SetFont(Gfx.FontFamilies[(num2 + 1) % Gfx.FontFamilies.Length]);
			break;
		}
		case Key.B:
		{
			int num = Array.FindIndex(Scenes.All, ((string Id, string Name) x) => x.Id == _scene);
			SetScene(Scenes.All[(num + 1) % Scenes.All.Length].Id);
			break;
		}
		case Key.Left:
			_player.Nudge(-0.25);
			break;
		case Key.Right:
			_player.Nudge(0.25);
			break;
		case Key.F:
			ToggleFullscreen();
			break;
		case Key.Escape:
			Close();
			break;
		}
	}

	private void SetFont(string family)
	{
		Gfx.SetFont(family);
		_cfg.FontFamily = family;
		_cfg.Save();
	}

	private void SetScene(string id)
	{
		_scene = id;
		_cfg.Scene = id;
		_cfg.Save();
	}

	public void ApplyStyle(string id)
	{
		string id2 = id;
		SetStyle(id2);
		Toast(StyleList.First(((string Id, string Name) s2) => s2.Id == id2).Name);
	}

	public void ApplyFont(string family)
	{
		SetFont(family);
	}

	public void ApplyScene(string id)
	{
		SetScene(id);
	}

	public void ApplyRim(bool on)
	{
		ToggleRim(on);
	}

	public void ApplyMini(bool on)
	{
		ToggleMini(on);
	}

	private void OpenSettings()
	{
		if (_settings != null)
		{
			_settings.Activate();
			return;
		}
		_settings = new SettingsWindow(this, _cfg);
		_settings.Closed += delegate
		{
			_settings = null;
		};
		_settings.Show();
	}

	public void ShowGallery()
	{
		OpenGallery();
	}

	private void OpenGallery()
	{
		if (_gallery != null)
		{
			_gallery.Activate();
			return;
		}
		_gallery = new GalleryWindow(this, _player, _cfg, _beat);
		_gallery.Closed += delegate
		{
			_gallery = null;
		};
		_gallery.Show();
	}

	[DllImport("kernel32.dll")]
	private static extern uint SetThreadExecutionState(uint flags);

	private void UpdateKeepAwake()
	{
		bool flag = _cfg.KeepAwake && (_player.Snapshot?.Playing ?? false);
		if (flag == _awakeHeld)
		{
			return;
		}
		_awakeHeld = flag;
		try
		{
			SetThreadExecutionState(flag ? 2147483651u : 2147483648u);
		}
		catch
		{
		}
	}

	public void MoveToScreen(int index)
	{
		IReadOnlyList<Screen> all = base.Screens.All;
		if (index >= 0 && index < all.Count)
		{
			bool num = base.WindowState == WindowState.FullScreen;
			base.WindowState = WindowState.Normal;
			base.Position = new PixelPoint(all[index].Bounds.X + 40, all[index].Bounds.Y + 40);
			if (num)
			{
				base.WindowState = WindowState.FullScreen;
			}
			Toast($"Display {index + 1}");
		}
	}

	private void SetStyle(string id)
	{
		_style = id;
		_cfg.Style = id;
		_cfg.Save();
	}

	private void ToggleFullscreen()
	{
		if (base.WindowState == WindowState.FullScreen)
		{
			base.SystemDecorations = SystemDecorations.Full;
			base.CanResize = true;
			base.Width = 1280.0;
			base.Height = 720.0;
			base.WindowState = WindowState.Normal;
			Toast("Windowed - drag the title bar to move");
		}
		else
		{
			base.SystemDecorations = SystemDecorations.None;
			base.WindowState = WindowState.FullScreen;
			Toast("Fullscreen");
		}
	}

	private void Minimise()
	{
		base.WindowState = WindowState.Minimized;
	}

	private void ToggleMini(bool on)
	{
		_cfg.MiniOn = on;
		_cfg.Save();
		if (on)
		{
			if (_mini == null)
			{
				_mini = new MiniWindow(_player);
				_mini.HiddenByUser += delegate
				{
					_cfg.MiniOn = false;
					_cfg.Save();
				};
			}
			_mini.Show();
		}
		else
		{
			_mini?.Hide();
		}
	}

	private ContextMenu BuildMenu()
	{
		ContextMenu contextMenu = new ContextMenu();
		MenuItem menuItem = new MenuItem
		{
			Header = "Style"
		};
		(string, string)[] styleList = StyleList;
		for (int i = 0; i < styleList.Length; i++)
		{
			(string, string) tuple = styleList[i];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			string captured6 = item;
			MenuItem menuItem2 = new MenuItem
			{
				Header = item2
			};
			menuItem2.Click += delegate
			{
				SetStyle(captured6);
			};
			menuItem.Items.Add(menuItem2);
		}
		contextMenu.Items.Add(menuItem);
		MenuItem menuItem3 = new MenuItem
		{
			Header = "Font"
		};
		string[] fontFamilies = Gfx.FontFamilies;
		foreach (string text in fontFamilies)
		{
			string captured5 = text;
			MenuItem menuItem4 = new MenuItem
			{
				Header = text
			};
			menuItem4.Click += delegate
			{
				SetFont(captured5);
			};
			menuItem3.Items.Add(menuItem4);
		}
		contextMenu.Items.Add(menuItem3);
		MenuItem menuItem5 = new MenuItem
		{
			Header = "Background"
		};
		styleList = Scenes.All;
		for (int i = 0; i < styleList.Length; i++)
		{
			(string, string) tuple2 = styleList[i];
			string item3 = tuple2.Item1;
			string item4 = tuple2.Item2;
			string captured4 = item3;
			MenuItem menuItem6 = new MenuItem
			{
				Header = item4
			};
			menuItem6.Click += delegate
			{
				SetScene(captured4);
			};
			menuItem5.Items.Add(menuItem6);
		}
		contextMenu.Items.Add(menuItem5);
		contextMenu.Items.Add(new Separator());
		MenuItem menuItem7 = new MenuItem
		{
			Header = "Rim thickness"
		};
		(string, double)[] array = new(string, double)[4]
		{
			("Thin", 0.6),
			("Default", 1.0),
			("Thick", 1.5),
			("Extra thick", 2.2)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, double) tuple3 = array[i];
			string item5 = tuple3.Item1;
			double item6 = tuple3.Item2;
			double captured3 = item6;
			MenuItem menuItem8 = new MenuItem
			{
				Header = item5
			};
			menuItem8.Click += delegate
			{
				_cfg.RimThickness = captured3;
				_cfg.Save();
			};
			menuItem7.Items.Add(menuItem8);
		}
		contextMenu.Items.Add(menuItem7);
		MenuItem menuItem9 = new MenuItem
		{
			Header = "Rim glow"
		};
		array = new(string, double)[4]
		{
			("Soft", 0.6),
			("Default", 1.0),
			("Strong", 1.5),
			("Max", 2.1)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, double) tuple4 = array[i];
			string item7 = tuple4.Item1;
			double item8 = tuple4.Item2;
			double captured2 = item8;
			MenuItem menuItem10 = new MenuItem
			{
				Header = item7
			};
			menuItem10.Click += delegate
			{
				_cfg.RimGlow = captured2;
				_cfg.Save();
			};
			menuItem9.Items.Add(menuItem10);
		}
		contextMenu.Items.Add(menuItem9);
		contextMenu.Items.Add(new Separator());
		MenuItem rimItem = new MenuItem
		{
			Header = "Ambient Rim",
			ToggleType = MenuItemToggleType.CheckBox
		};
		rimItem.Click += delegate
		{
			ToggleRim(rimItem.IsChecked);
		};
		contextMenu.Items.Add(rimItem);
		MenuItem miniItem = new MenuItem
		{
			Header = "Mini Mode",
			ToggleType = MenuItemToggleType.CheckBox
		};
		miniItem.Click += delegate
		{
			ToggleMini(miniItem.IsChecked);
		};
		contextMenu.Items.Add(miniItem);
		MenuItem fsItem = new MenuItem
		{
			Header = "Fullscreen",
			ToggleType = MenuItemToggleType.CheckBox
		};
		fsItem.Click += delegate
		{
			ToggleFullscreen();
		};
		contextMenu.Items.Add(fsItem);
		MenuItem menuItem11 = new MenuItem
		{
			Header = "Text size"
		};
		array = new(string, double)[4]
		{
			("Small", 0.85),
			("Default", 1.0),
			("Large", 1.18),
			("Extra large", 1.35)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, double) tuple5 = array[i];
			string item9 = tuple5.Item1;
			double item10 = tuple5.Item2;
			double captured = item10;
			MenuItem menuItem12 = new MenuItem
			{
				Header = item9
			};
			menuItem12.Click += delegate
			{
				_cfg.TextScale = captured;
				_cfg.Save();
			};
			menuItem11.Items.Add(menuItem12);
		}
		contextMenu.Items.Add(menuItem11);
		contextMenu.Items.Add(new Separator());
		MenuItem menuItem13 = new MenuItem
		{
			Header = "Style Gallery..."
		};
		menuItem13.Click += delegate
		{
			OpenGallery();
		};
		contextMenu.Items.Add(menuItem13);
		MenuItem menuItem14 = new MenuItem
		{
			Header = "Settings..."
		};
		menuItem14.Click += delegate
		{
			OpenSettings();
		};
		contextMenu.Items.Add(menuItem14);
		MenuItem menuItem15 = new MenuItem
		{
			Header = "Quit"
		};
		menuItem15.Click += delegate
		{
			Close();
		};
		contextMenu.Items.Add(menuItem15);
		contextMenu.Opened += delegate
		{
			rimItem.IsChecked = _rimOn;
			miniItem.IsChecked = _mini?.IsVisible ?? false;
			fsItem.IsChecked = base.WindowState == WindowState.FullScreen;
		};
		return contextMenu;
	}

	private TrayIcon? _tray;

	/// <summary>
	/// Notification-area (system tray) menu, the Windows counterpart of a menu-bar extra:
	/// quick style switching, rim, mini player, gallery, settings and quit, without opening the stage.
	/// </summary>
	private void SetupTray()
	{
		try
		{
			NativeMenu menu = new NativeMenu();
			NativeMenuItem show = new NativeMenuItem("Show LyrAh");
			show.Click += delegate
			{
				Show();
				Activate();
			};
			menu.Add(show);
			menu.Add(new NativeMenuItemSeparator());
			NativeMenuItem styles = new NativeMenuItem("Style");
			NativeMenu styleMenu = new NativeMenu();
			foreach ((string Id, string Name) s in StyleList)
			{
				string id = s.Id;
				NativeMenuItem item = new NativeMenuItem(s.Name);
				item.Click += delegate
				{
					ApplyStyle(id);
				};
				styleMenu.Add(item);
			}
			styles.Menu = styleMenu;
			menu.Add(styles);
			NativeMenuItem rim = new NativeMenuItem("Ambient Rim")
			{
				ToggleType = NativeMenuItemToggleType.CheckBox,
				IsChecked = _rimOn
			};
			rim.Click += delegate
			{
				ToggleRim(!_rimOn);
				rim.IsChecked = _rimOn;
			};
			menu.Add(rim);
			NativeMenuItem mini = new NativeMenuItem("Mini Player")
			{
				ToggleType = NativeMenuItemToggleType.CheckBox,
				IsChecked = MiniOnState
			};
			mini.Click += delegate
			{
				ToggleMini(!MiniOnState);
				mini.IsChecked = MiniOnState;
			};
			menu.Add(mini);
			menu.Add(new NativeMenuItemSeparator());
			NativeMenuItem gallery = new NativeMenuItem("Style Gallery…");
			gallery.Click += delegate
			{
				OpenGallery();
			};
			menu.Add(gallery);
			NativeMenuItem settings = new NativeMenuItem("Settings…");
			settings.Click += delegate
			{
				OpenSettings();
			};
			menu.Add(settings);
			menu.Add(new NativeMenuItemSeparator());
			NativeMenuItem quit = new NativeMenuItem("Quit LyrAh");
			quit.Click += delegate
			{
				Close();
			};
			menu.Add(quit);
			_tray = new TrayIcon
			{
				ToolTipText = "LyrAh",
				Menu = menu,
				Icon = base.Icon
			};
			_tray.Clicked += delegate
			{
				Show();
				Activate();
			};
			if (Application.Current != null)
			{
				TrayIcon.SetIcons(Application.Current, new TrayIcons { _tray });
			}
			base.Closed += delegate
			{
				_tray?.Dispose();
			};
		}
		catch
		{
		}
	}

	private void ToggleRim(bool on)
	{
		Toast(on ? "Ambient Rim ON" : "Ambient Rim OFF");
		_rimOn = on;
		_cfg.RimOn = on;
		_cfg.Save();
		if (on)
		{
			_beat.Start();
		}
	}
}
