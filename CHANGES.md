# LyrAh v1.5.0 — polish pass (25 Dec 2026)

One design across the stage, gallery, settings, welcome screen, menus and mini player, drawn on a single 1920x1080 stage that scales to any screen (fixes the Lock Screen clock sitting too low on TVs with high Windows scaling). 55 styles: Colour Block, Flow, Radio Dial and Museum Wall are new; 20 low-resolution, duplicate or gimmicky styles were removed. Proper screens for nothing playing, finding lyrics, no lyrics, no internet and media errors. Line changes glide, karaoke fill is a feathered wipe with RTL support, and per-frame allocations fell by roughly 65-97%. Fullscreen now stays on its own display: working on display 1 no longer shrinks LyrAh on display 2 or reveals its taskbar. Mini player position, duplicate tray icons and Esc-after-mini-player bugs fixed.

# LyrAh: restyle (v1.4.1)

## v1.4.1 — playhead and sped-up lyrics

The lyrics could sit on one line and crawl through the words, especially on a sped-up remix. Two things were going wrong.

Spotify and Chrome often leave SMTC `Position` unchanged and only occasionally publish a new timeline, or they refresh `LastUpdatedTime` to “now” on every poll with the same stale `Position`. LyrAh was interpolating that value, then on the 500 ms poll blending or re-anchoring back toward the stale position, so the playhead kept jumping back. The clock now keeps the last trustworthy raw sample, interpolates with `LastUpdatedTime` plus elapsed time times `PlaybackRate`, and only re-anchors when the raw position (or rate, or play state) actually changes. Pause freezes at the interpolated position, not the stale raw one. Line index and per-word highlight both read this same clock.

Lyric lookup also fetched the original song’s timings for “sped up”, “slowed”, “reverb”, “nightcore” and “remix” titles. Those suffixes are stripped for the search, and a result whose duration matches the playing track is preferred. If the LRC duration is clearly different, timestamps (and word spans) are scaled by `trackDuration / lrcDuration`. If the ratio is too extreme to be a simple speed change, LyrAh falls back to unsynced lines instead of showing the wrong speed.

# LyrAh: restyle (v1.4.0)

## Playback follows this PC (SMTC)

LyrAh no longer asks you to connect a Spotify account. It reads the track Windows is already playing — Spotify, Apple Music, Chrome, or another media app — through System Media Transport Controls. There is no playback-source setting. Setup has no sign-in or QR step. If nothing is playing, or SMTC is unavailable, the existing idle screen is shown. The previous Spotify API code stays in the tree but is not started and is not reachable from the UI.

The project targets both `net8.0` (Linux previews and tests) and `net8.0-windows10.0.19041.0` (the published Windows build). SMTC compiles only on the Windows target.


## v1.4.0 — cinema scenes, typography looks, clean branding

New visual styles sit alongside the existing 22. Cinema scenes use a record-player and landscape stills: a spinning vinyl with a tonearm, a sleeve layout, koi, rain on glass, fireflies, silk, ink bloom, neon streets, snow, tide, orbit, and the rest of the bundled scene set (31 cinema styles). Typography looks add big words, lens focus, terminal, type-glass, chrome, particles, hologram, tunnel, spiral, globe, slot, type wall, metro, waveform and collage (18 looks). Display faces Inter, Source Serif, JetBrains Mono and Barlow Condensed are bundled under `Assets/Fonts` with their SIL OFL licences.

The atmosphere plates in `Assets/Backdrop/` are simple cream and pink fields with a small dotted arrow — no product wordmark. The Style Gallery no longer shows third-party icons. The application name and icon remain LyrAh.

v1.3 frame-time caches, glyph fallback, responsive layout and the fade-free lyric pass are unchanged.

## v1.2.0 — no more black fade, Apple-grade polish

### The black fade on every line is gone
The stage used to wrap each line change in a full-frame fade (`SaveLayer` with falling opacity, plus a 22px jump and a slight zoom). For any style that paints its own background (Aurora, Glow, Messages, Editorial, Codestyle, Living Canvas, Urdu), that fade punched through to the black clear underneath, so the whole scene dimmed on every line. Poster and the four native styles were already exempt; **every style is now exempt.**

Backgrounds and the ambient rim are drawn first, at full opacity, and are never faded, scaled or translated when the line changes. Lyrics come in on their own layer with a short spring (12px) and a light blur-in that sharpens — no opacity dip of the frame. Messages, Inkfall, Ship, Poster and the native styles keep their own motion and are not given a second spring.

Frame strip (Aurora, three consecutive frames): `docs/screenshots/transition-before-after.png`.

### Apple-grade design pass
* **Typography:** default body/display faces are Segoe UI Variable (Inter / Noto Sans / DejaVu fallback). Large type is optically tightened (about −0.04 to −0.01 em, SF-style tracking). A user-picked font in Settings still wins.
* **8pt grid:** toast, Messages padding (16×8), Aurora prev/next spacing (64px) and control radii snap to 8/12/16/20/24.
* **Continuous corners:** glass panels, artwork tiles and the app badge use a squircle (superellipse, n = 5) instead of a circular rounded-rect. Pills stay capsules. A 1px top highlight and a two-layer shadow (tight umbra + 8pt drop) replace the older heavy haze.
* **Motion:** toasts and Messages use a spring, not a linear fade. Line changes use the same spring helper. No linear full-frame fades remain.
* **Colour is quieter:** the accent is a softer violet (`#7A6CF0`), the Setup button is a white pill with dark type (Apple-like primary), and Messages sits on near-black with system blue (`#0A84FF`) and gray (`#2C2C2E`) bubbles, not a purple wash.

`--demo-at=<seconds>` starts the demo track at a given position (used to photograph the transition).

## Read this first: where this source came from

The zip you sent was a **compiled Windows build** of LyrAh. It contained `LyrAh.exe`/`LyrAh.dll`, a self-contained .NET 8 runtime and the Avalonia 11.2.5, SkiaSharp, NAudio and QRCoder DLLs. **It had no source files.**
LyrAh is C#, and you shipped the `.pdb`, so the DLL decompiled back into readable C# (ILSpy 8.2) with your original
class, method and field names. I turned that into a clean SDK-style project (`LyrAh.csproj` + NuGet packages)
that builds with no errors. The first git commit in this folder (`Baseline`) is that untouched decompiled code, so
`git log` and `git diff dd8445b -- LyrAh` show every code change from the decompiled baseline.

* Local variable names inside methods came back as `num3`, `text2` and so on, because the compiler drops them. The logic is identical.
* If you still have your real source, use this folder as a reference and port the new files over (list below). Most of the work is in new files.

The app name, `LyrAh` assembly name, icon, Spotify client ID, relay URLs and config file names are unchanged.
new Skia/Avalonia code, written to reach a similar level of polish.

## What changed

### New design system: `LyrAh/Glass.cs`
* **Frosted album-art wallpaper**: the cover is blurred at quarter resolution, saturated, cached per cover and size, then drawn with a slow zoom and drift, with accent-coloured light and a vignette on top.
* **Glass panels**: soft drop shadow, the frosted cover re-drawn inside the panel so it reads as backdrop blur, a tint gradient, a specular sheen and a hairline edge that is bright at the top.
* **Typography**: picks Segoe UI Variable Display/Text on Windows 11 and falls back to Segoe UI. Includes clock, semibold, heavy and text weights.
* Helpers for artwork tiles with shadow, the app badge, karaoke lines, a spring animation, capsule progress bars, and vector play/pause/skip, music-note and turn-arrow glyphs.

### 4 new "native design" styles: `LyrAh/NativeStyles.cs`
| Style | What it looks like |
| --- | --- |
| **Lock Screen** | Date and a big album-tinted clock. The live karaoke line springs in, with the previous and next lines faded around it. A glass now-playing widget shows the artwork, title and artist, live bars, a scrubber with elapsed and remaining time, and transport glyphs. |
| **Notifications** | Each lyric line arrives as a glass notification at the top. Older ones slide down, fade and collapse into a stack. The newest one fills word by word. |
| **Maps** | A procedural night map (streets, parks and water, seeded per track) scrolls along a glowing route with a location puck. The banner shows the current line as the instruction, and the distance counts down to the next line. A "Then" chip shows the next line. The arrival card shows when the song ends, the time left, and title/artist. |
| **Wallet Pass** | A pass card in the album gradient, with guilloché lines, a holographic sweep that brightens on each new line, and a contactless mark. "Latest Lines" lists each sung line as an entry, with its time and word count. |

They are at the top of the style list, the Style Gallery, the right-click menu and the new tray menu (22 styles total).

### Upgraded existing UI
* **Ambient Rim** (`RimRenderer.cs`, rewritten). The old rim drew 14 stacked rectangles per edge, which showed visible banding. It is now one continuous band with rounded corners, coloured by a sweep gradient through the 4 edge colours of the album art (saturation lifted). It is drawn in three passes (wide bloom, soft glow, crisp core) plus a white-hot flash on beats. It uses the same beat engine and the same Thickness/Glow settings.
* **Mini mode** (`MiniView.cs`/`MiniWindow.cs`) is now a floating glass capsule: round artwork, title · artist, the live karaoke line sliding in on each change, a progress hairline, a play-state glyph, and a soft rim in album colours that breathes with each line.
* **Toasts** are glass capsules with an accent dot. They rise and fade instead of popping in.
* **Idle screen** (no track playing): lock-screen clock over the frosted wallpaper, plus a glass status capsule with a breathing green or red dot. Error text and "press Enter to reconnect" are kept.
* **No-lyrics / loading** screen: a glass card with the artwork, title and artist, and a pulsing "Finding synced lyrics…".
* **Poster style's now-playing card** is glass, with artwork on the left.
* **Line transitions** no longer fade the whole canvas. See v1.2.0 above.

### Windows and chrome
* **App theme** (`App.axaml`): dark Fluent palette with a violet accent, a purple→pink accent gradient, and shared styles for glass cards, separators, section headers and pill/accent buttons, with a small press animation.
* **Settings** was rebuilt as grouped glass lists (Appearance / Ambient Rim / Colours & Behaviour) with toggle switches, over a slow aurora that follows the album colours. Two options are new here: *Match the album cover* and *Keep screen awake*. Both already existed in config. There is also a gallery button and a shortcuts line. The window asks for Mica/Acrylic on Windows 11.
* **Setup / onboarding** went from the cream paper look to a dark glass look: app badge, larger semibold headline, three feature tiles, a white Connect pill, the QR code on a white glowing tile (dark-on-white still scans), and glass cards. **The Spotify connect, QR, paste and legacy logic is untouched.**
* **Style Gallery**: aurora backdrop, gradient style tiles with hairline borders, a glass options panel and a display font.
* **System-tray menu** (new, the Windows counterpart of a menu-bar extra): Show LyrAh, Style ▸ (all 22), Ambient Rim ✓, Mini Player ✓, Style Gallery…, Settings…, Quit. Clicking the tray icon brings the stage forward.

### Testing aids
* `--demo` (or `LYRAH_DEMO=1`) plays a built-in offline track with original placeholder lyrics and a painted cover, so you can preview everything without Spotify. **Demo mode never writes your config.**
* `--style=<id>`, `--scene=<id>`, `--windowed`, `--mini`, `--gallery`, `--settings`, `--setup` open straight into a given screen.
  Style ids: `lockscreen notify maps wallet constellation poster aurora canvas glow inkfall fisheye editorial codestyle imessage urdu stack ship branches web visual fisheyevisual codestylevisual`.

## Files
New: `Glass.cs`, `NativeStyles.cs`, `AuroraBackdrop.cs`, `Demo.cs`, `LaunchOptions.cs`, `App.axaml`, `App.axaml.cs` (replaces the decompiled XAML glue).
Rewritten: `RimRenderer.cs`, `MiniView.cs`, `SettingsWindow.cs`, `NowPlayingCard.cs`.
Edited: `LyricsView.cs` (toast, idle, no-lyrics, native-style hooks), `Styles.cs` (dispatch), `StageWindow.cs` (styles list, tray, launch options, `ShowGallery`), `GalleryWindow.cs`, `SetupWindow.cs`, `MiniWindow.cs`, `Player.cs` (demo hook), `Config.cs` (no save in demo), `Program.cs`.
Two decompiler artefacts were fixed: `base._002Ector()` in the Gallery and Settings constructors.

## Build & run (Windows)
Requires the .NET 8 SDK.
```
dotnet run -c Release -- --demo            # preview with no Spotify
dotnet run -c Release                      # normal
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```
Or open `LyrAh.csproj` in Visual Studio 2022 / Rider. The separate `LyrAh-win-x64.zip` next to this zip is that publish output, ready to run.

## What was verified (on Linux)
* The project builds with **0 errors** (`dotnet build`, .NET SDK 8.0.428), and `dotnet publish -r win-x64 --self-contained` succeeds.
* I ran the real app under a virtual X display (Avalonia is cross-platform) in `--demo` mode. **All 22 styles rendered with no exceptions** (contact sheet: `docs/screenshots/contact-sheet.png`), along with Settings, Gallery, Setup and the mini player. Before and after screenshots are in `docs/screenshots/`.

## Please test on your Windows PC (not possible here)
1. **Spotify login and playback** with your real account: connect, QR, paste. I didn't touch that logic, but it needs one real run.
2. **Beat-synced rim**: WASAPI loopback only exists on Windows. Check that the pulse feels right, and adjust Thickness/Glow if needed.
3. **Transparency**: the mini capsule's rounded corners and the Mica/Acrylic Settings window need Windows composition. On Linux without a compositor, the mini window shows black corners.
4. **Fonts**: the screenshots were taken with Linux fallback fonts. On Windows 11 it should pick Segoe UI Variable. Emoji in the *Visual* styles showed as boxes on Linux, but they use Segoe UI Emoji on Windows.
5. **Tray icon**: does it appear, and do its menu items work?
6. **Performance at 4K / 144 Hz**: the rim's blur passes and the glass panels are GPU-friendly but new. Watch CPU/GPU in Task Manager on the Lock Screen and Notifications styles.
7. Multi-monitor "Show on" and fullscreen toggling. These are unchanged, but worth a quick check.
