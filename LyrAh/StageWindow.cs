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
			("constellation", "Star Words"),
			("poster", "Poster"),
			("aurora", "Light Waves"),
			("canvas", "Full Cover"),
			("glow", "Glow"),
			("inkfall", "Falling Letters"),
			("fisheye", "Fisheye"),
			("editorial", "Newspaper"),
			("codestyle", "Code"),
			("imessage", "Messages"),
			("urdu", "Urdu Film"),
			("stack", "Stacked Words"),
			("ship", "Sailing Lines"),
			("branches", "Tree Branch"),
			("web", "Spider Web"),
			("visual", "Picture Words"),
			("fisheyevisual", "Fisheye Pictures"),
			("codestylevisual", "Code Visual")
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
		DebugLog.Write($"=== LyrAh stage start (OS {Environment.OSVersion}, base {AppContext.BaseDirectory})");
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
		base.PointerPressed += OnStagePointerPressed;
		// Mini-mode independence: while the capsule is alive, closing or minimising
		// the stage collapses it INTO the capsule (hide) instead of exiting — see
		// OnStageClosing / OnStageWindowStateChanged. Explicit quits (tray, menu)
		// go through ExitApp(), which sets _forceExit so the close really closes.
		base.Closing += OnStageClosing;
		base.PropertyChanged += delegate(object? _, Avalonia.AvaloniaPropertyChangedEventArgs e)
		{
			if (e.Property == WindowStateProperty)
				OnStageWindowStateChanged();
			else if (e.Property == IsVisibleProperty && _mini != null)
				_mini.DrivePlayer = !base.IsVisible && MiniActive;
		};
		// Fullscreen must not trap the user: while another app holds focus, the stage
		// must physically leave the top of the z-order. The 1.4.2 fix only flipped
		// Avalonia's Topmost property from Deactivated/Activated, which did not free
		// Alt+Tab on Windows — so now the native window is driven directly as well:
		// on Deactivated it is sent to the BOTTOM of the z-order (below even normal
		// windows, so the incoming app is visible even if Windows denies it a
		// foreground raise), and on Activated it is put back on top. Every
		// transition is logged to lyrah-debug.log.
		base.Deactivated += delegate
		{
			DebugLog.Write($"window Deactivated (state={base.WindowState}, topmost={base.Topmost})");
			if (base.WindowState == WindowState.FullScreen)
			{
				base.Topmost = false;
				NativeZOrder(top: false);
			}
		};
		base.Activated += delegate
		{
			DebugLog.Write($"window Activated (state={base.WindowState}, topmost={base.Topmost})");
			if (base.WindowState == WindowState.FullScreen)
			{
				base.Topmost = true;
				NativeZOrder(top: true);
			}
		};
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

	/// <summary>Lock-screen widget transport buttons: the only clickable stage controls.</summary>
	private async void OnStagePointerPressed(object? sender, PointerPressedEventArgs e)
	{
		if (_style != "lockscreen")
			return;
		if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
			return;
		var pos = e.GetPosition(_view);
		// The foreground pass that draws the widget is scaled about the view centre by
		// TextScale x ContentScale (LyricsView.DrawSkia), but the hit rects are recorded
		// in unscaled design coordinates. At any DIP size other than exactly 1920x1080
		// (or TextScale != 1) the raw pointer point therefore misses the drawn buttons —
		// the 1.4.2 bug. Map the point back into design coordinates before hit-testing.
		float vw = (float)_view.Bounds.Width, vh = (float)_view.Bounds.Height;
		float scale = Layout.StageTextScale(_cfg.TextScale, vw, vh);
		var (dx, dy) = Layout.ViewToDesign((float)pos.X, (float)pos.Y, vw, vh, scale);
		string? hit = NativeStyles.HitTest(dx, dy);
		DebugLog.Write($"pointer: raw=({pos.X:0},{pos.Y:0}) view={vw:0}x{vh:0} scale={scale:0.000} design=({dx:0},{dy:0}) hitsLive={NativeStyles.HitsLive} hit={hit ?? "none"}");
		if (hit == null)
			return;
		e.Handled = true;
		if (hit == "play")
		{
			bool playing = _player.Snapshot?.Playing ?? false;
			var r = await _player.TogglePlayPauseAsync();
			Toast(r.Ok ? (playing ? "Paused" : "Playing") : (playing ? "Couldn't pause" : "Couldn't play"));
		}
		else if (hit == "next")
		{
			var r = await _player.NextTrackAsync();
			Toast(r.Ok ? "Next track" : "Couldn't skip");
		}
		else if (hit == "prev")
		{
			var r = await _player.PreviousTrackAsync();
			Toast(r.Ok ? "Previous track" : "Couldn't skip");
		}
	}

	// --- Native z-order control (Windows) -------------------------------------
	// Avalonia's Topmost property alone did not release Alt+Tab for this borderless
	// fullscreen window, so the HWND is driven directly: HWND_BOTTOM on deactivate
	// guarantees the stage is out of the way; HWND_TOPMOST on activate restores it.
	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

	private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
	private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
	private const uint SWP_NOSIZE = 0x0001;
	private const uint SWP_NOMOVE = 0x0002;
	private const uint SWP_NOACTIVATE = 0x0010;

	private void NativeZOrder(bool top)
	{
		try
		{
			if (!OperatingSystem.IsWindows())
				return;
			IntPtr hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
			if (hwnd == IntPtr.Zero)
			{
				DebugLog.Write("zorder: no platform handle");
				return;
			}
			bool ok = SetWindowPos(hwnd, top ? HWND_TOPMOST : HWND_BOTTOM, 0, 0, 0, 0,
				SWP_NOMOVE | SWP_NOSIZE | (top ? 0u : SWP_NOACTIVATE));
			DebugLog.Write($"zorder: -> {(top ? "TOPMOST" : "BOTTOM")} ok={ok}");
		}
		catch (Exception ex)
		{
			DebugLog.Write($"zorder EXCEPTION: {ex.GetType().Name}: {ex.Message}");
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
		DebugLog.Write($"style -> {id}");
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
				_mini.RestoreRequested += RestoreFromCapsule;
				_mini.DismissRequested += OnCapsuleDismiss;
			}
			_mini.Show();
		}
		else
		{
			_mini?.Hide();
			// Never strand the app with no window at all: if the stage was
			// collapsed into the capsule, turning mini off brings it back.
			if (!base.IsVisible)
				RestoreFromCapsule();
		}
	}

	// --- Mini-mode independence ------------------------------------------------
	// The app lifetime is the default OnMainWindowClose with the stage as
	// MainWindow, and the stage's Closed handler disposes the Player — so the
	// stage must never actually close while the capsule is meant to live.
	// Instead its close is cancelled and it hides; the Player (and its SMTC
	// polling loop, which is window-independent) keeps running, and the
	// capsule's frame loop drives Player.Tick() while the stage is hidden.

	private bool _forceExit;

	private WindowState _stateBeforeMinimise = WindowState.FullScreen;

	/// <summary>Mini mode on AND the capsule actually on screen.</summary>
	private bool MiniActive => _cfg.MiniOn && (_mini?.IsVisible ?? false);

	private void OnStageClosing(object? sender, WindowClosingEventArgs e)
	{
		if (_forceExit || !MiniActive)
			return;
		e.Cancel = true;
		DebugLog.Write("main window close intercepted -> collapse into capsule");
		CollapseToCapsule();
	}

	private void OnStageWindowStateChanged()
	{
		if (base.WindowState != WindowState.Minimized)
		{
			_stateBeforeMinimise = base.WindowState;
			return;
		}
		if (_forceExit || !MiniActive)
			return;
		DebugLog.Write("main window minimised with mini on -> collapse into capsule");
		CollapseToCapsule();
		// Undo the minimised state while hidden, so restore comes back as it was.
		base.WindowState = _stateBeforeMinimise;
	}

	private void CollapseToCapsule()
	{
		Hide();
		DebugLog.Write("main window hidden (capsule standalone)");
	}

	/// <summary>Bring the main window back from the capsule (capsule click, tray Show).</summary>
	public void RestoreFromCapsule()
	{
		if (base.WindowState == WindowState.Minimized)
			base.WindowState = _stateBeforeMinimise;
		if (!base.IsVisible)
			Show();
		Activate();
		DebugLog.Write("main window restored from capsule");
	}

	private void OnCapsuleDismiss()
	{
		if (!base.IsVisible)
		{
			// Capsule-only mode: dismissing the capsule is the way out.
			DebugLog.Write("capsule dismissed while stage hidden -> exit app");
			ExitApp();
			return;
		}
		DebugLog.Write("capsule dismissed while stage visible -> mini off");
		_mini?.Hide();
		_cfg.MiniOn = false;
		_cfg.Save();
	}

	/// <summary>The real quit: tray Quit, menu Quit, capsule dismiss in capsule-only mode.</summary>
	public void ExitApp()
	{
		if (_forceExit)
			return;
		_forceExit = true;
		DebugLog.Write("app exit (force)");
		try { _mini?.Close(); }
		catch { }
		Close();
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
			ExitApp();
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
				RestoreFromCapsule();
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
				ExitApp();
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
				RestoreFromCapsule();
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
