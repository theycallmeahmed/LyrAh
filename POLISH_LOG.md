# LyrAh polish pass: log

Branch `polish-pass`, from 1.4.3 (`eeeaa63`). Status: **fixed**, **removed**, **deferred** or **flagged**.
Frame times come from an off-screen CPU renderer on Linux. They compare one build with another; they are not TV frame rates.

## Phase 1: performance

| Defect | Status |
|---|---|
| Every string was re-split, re-measured and re-shaped several times per word per frame | fixed: runs, widths and glyph blobs are cached |
| `DrawBitmap(cover)` copied and re-uploaded the album cover to the GPU every frame | fixed: one cached image per cover (`Covers.cs`) |
| The wallpaper was re-rendered on the CPU at half resolution about 6 times a second (a regular hitch at 4K) | fixed: one baked blur, moved live |
| Rim bloom was blurred again whenever the beat moved it, and showed as a hard inner frame | fixed: one falloff mask per size, tinted live, drawn only at the edges |
| Word timings for line-synced songs were re-estimated several times per frame | fixed: cached per song |
| Large live blurs in the Starfield, Particles and Nebula backgrounds | fixed: gradients |
| The render thread could read the lyric list while a track change was clearing it | fixed: swaps are locked against the frame |
| `Dominant colour` compared 0–100 lightness with 0.08/0.95, so it rejected nearly every pixel and the accent stayed blue | fixed |

## Phase 2: motion and the drawing layer

| Defect | Status |
|---|---|
| Lock-screen clock sat too low on a scaled TV. The old code scaled only the foreground about the screen centre, so at 300 % the clock was pulled to the middle. | Fixed. Everything is laid out on one 1920×1080 virtual stage, so position no longer depends on resolution or Windows scaling. |
| Line changes cut or jumped in most styles | Fixed. Previous, current and next lines are one column that glides (`Type.Roll`). |
| Karaoke fill had a hard edge | Fixed. It is a feathered wipe, and right-to-left words fill from the right. |
| Long lines ran off screen or were cut | Fixed. Every style wraps, balances and shrinks to fit. |
| Bidirectional text and Urdu/CJK/emoji came out in the wrong order or as boxes | Fixed. |
| Text size setting moved layouts, clocks and widgets | Fixed. It changes lyric type only. |
| Messages: tails missing, thread jumped, bubbles resized | Fixed. Tails, spring glide, typing bubble before each message. |
| Maps: grid wrapped with a visible jump, turns did not match lines | Fixed. Each line is one leg of the route and the turn lands on the line change. |
| Notifications: cards crossed each other on a line change | Fixed. Each card has its own spring. |
| Photo scenes rotated and showed their corners | Fixed. Slow camera push only. |
| Koi pond pasted a sheet of five fish as one image | Fixed. Each fish swims on its own path with a shadow. |
| Low-resolution photos (Soft Waves, Tide, Glowing Wall, Northern Lights) were blurry at 4K | Replaced by scenes drawn live and tinted by the cover. |
| Storm flashed the whole screen | Fixed. A dim flicker inside the cloud, off with reduced motion. |
| Grey band where photo scrims begin | Fixed. |
| Credit could overlap lyrics | Fixed. The bottom 92 units are reserved for it in every style. |
| Toast covered lyrics and transport buttons | Fixed. It sits top right. |
| Lock-screen buttons stayed clickable when not drawn | Fixed. Hit areas exist only while the buttons are on screen. |
| Split-flap board cut joined scripts into separate letters | Fixed. Those lines show whole on the board. |

## Phase 3: interface

| Defect | Status |
|---|---|
| Windows used Segoe, Inter and stock Fluent greys side by side | Fixed. One system in `App.axaml`: Inter, a 4-unit grid, three radii, one accent, and the same hover, press and focus states on every control. |
| Gallery: 71 page dots, a cramped strip of flat coloured buttons, preview hidden behind a panel | Rebuilt. Real pictures of every style in groups, large live preview, options in popovers, arrow keys. |
| Gallery preview was blank until a song played | Fixed. It plays a sample song. |
| Pinning a style had no visible effect beyond a star | Fixed. Pinned styles are listed first. |
| Font list drew ticks and arrows with characters some PCs lack | Fixed. Icons are drawn. |
| Settings wrote the config file on every pixel of a slider drag | Fixed. It saves once the slider settles, and shows the value. |
| Style menu was one list of 71 items | Fixed. Grouped, current choices ticked, shortcut keys shown. Same in the tray. |
| A new tray icon was added every time the stage came back from the capsule | Fixed. |
| The capsule jumped back to its default place each time it was shown | Fixed. It stays where it was dragged. |
| Capsule cut off long lines | Fixed. It scrolls to keep the sung word in view. |
| Opening the gallery from fullscreen dropped the stage to the desktop | Changed. The stage stays right behind LyrAh's own windows and still gives way to other apps. Needs a check on Windows. |
| A new cursor was created each time the pointer hid | Fixed. |
| Lock-screen buttons had no hover or press state | Fixed. |
| Rim window (`RimWindow`, `RimView`) is not used anywhere | Left alone, flagged. |

## Phase 4: empty and error states

| Defect | Status |
|---|---|
| "No lyrics" and "no internet" looked the same | Fixed. Offline has its own message, and LyrAh retries every 15 seconds until it gets through. |
| If Windows refused media access, the idle screen kept saying to play something | Fixed. It says what went wrong. |
| Idle screen could burn in on a TV left on | Fixed. The clock drifts slowly. |
| Searching, not found, offline, idle and error states | Redesigned with the same glass and type as the stage. |
| "Login expired" state | Not reachable. The Spotify sign-in code (`Spotify.cs`) is not used by any screen in 1.4.3. The code is untouched. Flagged. |
