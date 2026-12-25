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
	public static readonly (string Id, string Name)[] StyleList = Catalogue.All.Select(e => (e.Id, e.Name)).ToArray();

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

	public string CurrentFont => _cfg.FontFamily ?? "Inter";

	public string CurrentScene => _scene;

	public bool RimOnState => _rimOn;

	public bool MiniOnState => _mini?.IsVisible ?? false;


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
		_style = Catalogue.Resolve(cfg.Style);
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
				// Give way completely to other apps on this screen. When it is LyrAh's own gallery
				// or settings that took focus, stay visible right behind it instead of dropping to
				// the desktop. When focus went to another display, stay fullscreen on top here —
				// working on display 1 must not shrink the stage or reveal the taskbar on display 2.
				Window? own = OwnDialog();
				if (own != null)
				{
					base.Topmost = false;
					NativeZOrder(top: false, behind: own);
				}
				else if (TryGetPlatformHandle()?.Handle is IntPtr hwnd && hwnd != IntPtr.Zero && !ForegroundSharesStageMonitor(hwnd))
				{
					DebugLog.Write("deactivated to another display, stage stays fullscreen on top");
				}
				else
				{
					base.Topmost = false;
					NativeZOrder(top: false);
				}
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
		base.PointerMoved += (_, e) =>
		{
			_lastMouseMove = DateTime.UtcNow;
			if (_cursorHidden)
			{
				base.Cursor = Avalonia.Input.Cursor.Default;
				_cursorHidden = false;
			}
			Hover(e);
		};
		base.Opened += delegate
		{
			// Opened is raised again every time the stage comes back from the capsule.
			// Restarting the frame loop is all that is needed then; a second tray icon is not.
			if (_openedOnce)
			{
				RequestAnimationFrame(Frame);
				return;
			}
			_openedOnce = true;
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
			// a hidden capsule still counts as an open window and would keep LyrAh running unseen
			try { _mini?.Close(); } catch { }
			_player.Dispose();
			_beat.Dispose();
		};
	}

	private void Frame(TimeSpan _)
	{
		Ui.Follow(_player);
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
				base.Cursor = NoCursor;
				_cursorHidden = true;
			}
			RequestAnimationFrame(Frame);
		}
	}

	private static readonly Cursor NoCursor = new(StandardCursorType.None), Hand = new(StandardCursorType.Hand);

	/// <summary>Lights the transport button under the pointer.</summary>
	private void Hover(PointerEventArgs e)
	{
		var pos = e.GetPosition(_view);
		var (dx, dy) = Layout.ViewToDesign((float)pos.X, (float)pos.Y, (float)_view.Bounds.Width, (float)_view.Bounds.Height);
		string? over = NativeStyles.HitTest(dx, dy);
		if (over == NativeStyles.Hover) return;
		NativeStyles.Hover = over;
		base.Cursor = over != null ? Hand : Avalonia.Input.Cursor.Default;
	}

	/// <summary>Lock-screen widget transport buttons: the only clickable stage controls.</summary>
	private async void OnStagePointerPressed(object? sender, PointerPressedEventArgs e)
	{
		if (_style != "lockscreen")
			return;
		if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
			return;
		var pos = e.GetPosition(_view);
		// Hit rects are recorded in design units; map the pointer into the same space.
		float vw = (float)_view.Bounds.Width, vh = (float)_view.Bounds.Height;
		var (dx, dy) = Layout.ViewToDesign((float)pos.X, (float)pos.Y, vw, vh);
		string? hit = NativeStyles.HitTest(dx, dy);
		DebugLog.Write($"pointer: raw=({pos.X:0},{pos.Y:0}) view={vw:0}x{vh:0} design=({dx:0},{dy:0}) hitsLive={NativeStyles.HitsLive} hit={hit ?? "none"}");
		if (hit == null)
			return;
		e.Handled = true;
		NativeStyles.Press(hit);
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

	[DllImport("user32.dll")]
	private static extern IntPtr GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

	private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

	/// <summary>
	/// True when whatever just took focus lives on the same monitor as the stage.
	/// On a multi-display setup, clicking around on display 1 must not make the
	/// fullscreen stage on display 2 drop behind the taskbar — it only has to
	/// give way to apps that actually want its own screen.
	/// </summary>
	private bool ForegroundSharesStageMonitor(IntPtr stageHwnd)
	{
		IntPtr fg = GetForegroundWindow();
		if (fg == IntPtr.Zero || fg == stageHwnd)
			return true;
		IntPtr stageMon = MonitorFromWindow(stageHwnd, MONITOR_DEFAULTTONEAREST);
		IntPtr fgMon = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
		return stageMon == IntPtr.Zero || fgMon == IntPtr.Zero || stageMon == fgMon;
	}

	private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
	private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
	private const uint SWP_NOSIZE = 0x0001;
	private const uint SWP_NOMOVE = 0x0002;
	private const uint SWP_NOACTIVATE = 0x0010;

	private Window? OwnDialog() => _gallery is { IsActive: true } ? _gallery : _settings is { IsActive: true } ? _settings : null;

	/// <summary>Once a LyrAh dialog loses focus to another app, the stage must leave the top as well.</summary>
	private void TrackDialog(Window dialog)
	{
		dialog.Activated += delegate
		{
			if (base.WindowState == WindowState.FullScreen && !base.IsActive) NativeZOrder(top: false, behind: dialog);
		};
		dialog.Deactivated += delegate
		{
			Avalonia.Threading.Dispatcher.UIThread.Post(() =>
			{
				if (base.WindowState == WindowState.FullScreen && !base.IsActive && OwnDialog() == null) NativeZOrder(top: false);
			}, Avalonia.Threading.DispatcherPriority.Background);
		};
	}

	private void NativeZOrder(bool top, Window? behind = null)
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
			if (!top && behind == null && !ForegroundSharesStageMonitor(hwnd))
			{
				DebugLog.Write("zorder: focus went to another display, stage stays fullscreen on top");
				return;
			}
			IntPtr after = top ? HWND_TOPMOST : behind?.TryGetPlatformHandle()?.Handle ?? HWND_BOTTOM;
			bool ok = SetWindowPos(hwnd, after, 0, 0, 0, 0,
				SWP_NOMOVE | SWP_NOSIZE | (top ? 0u : SWP_NOACTIVATE));
			DebugLog.Write($"zorder: -> {(top ? "TOPMOST" : behind != null ? "BEHIND DIALOG" : "BOTTOM")} ok={ok}");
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
			StepStyle(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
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
			int num2 = Array.IndexOf<string>(Gfx.FontFamilies, _cfg.FontFamily ?? "Inter");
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

	private void StepStyle(int by)
	{
		int at = Array.FindIndex(StyleList, s => s.Id == _style);
		ApplyStyle(StyleList[(at + by + StyleList.Length) % StyleList.Length].Id);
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
		if (!Catalogue.Has(id2)) return;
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
		TrackDialog(_settings);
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
		TrackDialog(_gallery);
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
			Toast("Windowed");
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

	private bool _forceExit, _openedOnce;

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

	/// <summary>The right-click menu. Current choices are ticked, and each item shows its key.</summary>
	private ContextMenu BuildMenu()
	{
		var menu = new ContextMenu();
		var refresh = new List<Action>();

		var style = Item("Style");
		foreach (string g in Catalogue.Groups)
		{
			var group = Item(g);
			foreach (var e in Catalogue.All.Where(x => x.Group == g)) group.Items.Add(Choice(e.Name, () => _style == e.Id, () => SetStyle(e.Id)));
			style.Items.Add(group);
		}
		var next = Item("Next style", "S", () => StepStyle(1));
		style.Items.Add(new Separator());
		style.Items.Add(next);
		menu.Items.Add(style);
		menu.Items.Add(Sub("Font", Gfx.FontFamilies.Select(f => Choice(f, () => CurrentFont == f, () => SetFont(f)))));
		menu.Items.Add(Sub("Background", Scenes.All.Select(s => Choice(s.Name, () => _scene == s.Id, () => SetScene(s.Id)))));
		menu.Items.Add(Sub("Text size", Presets(() => _cfg.TextScale, v => _cfg.TextScale = v, ("Small", 0.85), ("Default", 1.0), ("Large", 1.18), ("Extra large", 1.35))));
		menu.Items.Add(new Separator());
		menu.Items.Add(Check("Rim light", "R", () => _rimOn, () => ToggleRim(!_rimOn)));
		menu.Items.Add(Sub("Rim thickness", Presets(() => _cfg.RimThickness, v => _cfg.RimThickness = v, ("Thin", 0.6), ("Default", 1.0), ("Thick", 1.5), ("Extra thick", 2.2))));
		menu.Items.Add(Sub("Rim glow", Presets(() => _cfg.RimGlow, v => _cfg.RimGlow = v, ("Soft", 0.6), ("Default", 1.0), ("Strong", 1.5), ("Max", 2.1))));
		menu.Items.Add(new Separator());
		menu.Items.Add(Check("Mini player", "N", () => MiniOnState, () => ToggleMini(!MiniOnState)));
		menu.Items.Add(Check("Fullscreen", "F", () => base.WindowState == WindowState.FullScreen, ToggleFullscreen));
		menu.Items.Add(new Separator());
		menu.Items.Add(Item("Style gallery…", "G", OpenGallery));
		menu.Items.Add(Item("Settings…", null, OpenSettings));
		menu.Items.Add(Item("Quit", null, ExitApp));
		menu.Opened += delegate { foreach (var r in refresh) r(); };
		return menu;

		MenuItem Item(string text, string? key = null, Action? click = null)
		{
			var i = new MenuItem { Header = text };
			// shown only: the keys themselves are handled in OnKeyDown
			if (key != null) i.InputGesture = KeyGesture.Parse(key);
			if (click != null) i.Click += delegate { click(); };
			return i;
		}
		MenuItem Check(string text, string? key, Func<bool> on, Action click)
		{
			var i = Item(text, key, click);
			i.ToggleType = MenuItemToggleType.CheckBox;
			refresh.Add(() => i.IsChecked = on());
			return i;
		}
		MenuItem Choice(string text, Func<bool> on, Action click)
		{
			var i = Item(text, null, click);
			i.ToggleType = MenuItemToggleType.Radio;
			refresh.Add(() => i.IsChecked = on());
			return i;
		}
		MenuItem Sub(string text, IEnumerable<MenuItem> items)
		{
			var i = Item(text);
			foreach (var x in items) i.Items.Add(x);
			return i;
		}
		IEnumerable<MenuItem> Presets(Func<double> get, Action<double> set, params (string Name, double Value)[] all) =>
			all.Select(a => Choice(a.Name, () => Math.Abs(get() - a.Value) < 0.001, () => { set(a.Value); _cfg.Save(); }));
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
			foreach (string g in Catalogue.Groups)
			{
				NativeMenu group = new NativeMenu();
				foreach (var e in Catalogue.All.Where(x => x.Group == g))
				{
					NativeMenuItem item = new NativeMenuItem(e.Name);
					item.Click += delegate
					{
						ApplyStyle(e.Id);
					};
					group.Add(item);
				}
				styleMenu.Add(new NativeMenuItem(g) { Menu = group });
			}
			styles.Menu = styleMenu;
			menu.Add(styles);
			NativeMenuItem rim = new NativeMenuItem("Rim light")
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
			NativeMenuItem mini = new NativeMenuItem("Mini player")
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
			menu.Opening += delegate { rim.IsChecked = _rimOn; mini.IsChecked = MiniOnState; };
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
		Toast(on ? "Rim light on" : "Rim light off");
		_rimOn = on;
		_cfg.RimOn = on;
		_cfg.Save();
		if (on)
		{
			_beat.Start();
		}
	}
}
