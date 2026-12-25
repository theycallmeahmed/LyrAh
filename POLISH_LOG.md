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
| Windows used Segoe, Inter and stock Fluent greys side by side | Fixed. One system in `App.axaml`: Inter, a 4-unit grid, one set of radii, one accent, and the same hover, press and focus states on every control. |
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

### Second pass, against two design skills

Reviewed with Impeccable (critique, polish, clarify and the craft floor) and Anthropic's frontend-design. Impeccable's detector only reads web code, so its checklists were applied by hand to screenshots of the app.

| Finding | Change |
|---|---|
| Violet accent and drifting glow behind every window: a stock look unrelated to LyrAh | Ink, bone and green from the logo. The accent now comes from the playing cover, and marks only selection and "on". |
| The keyboard focus ring was clipped away by the control it surrounded | Fixed. A bone ring shows around the focused control. |
| Settings was a stack of identical rounded cards | Plain rows under headings, parted by hairlines. |
| Settings offered every style in one long drop-down | A picture of the current style and a "Change style" button. |
| "In use" looked like the main action | It is a plain button. The bone button appears only when there is something to apply. |
| Welcome screen was a logo and a numbered list, and "Sit back" is not a step | Opens with moving lyrics, then one paragraph and one button. |
| One feature had two names, "Ambient rim" and "Rim light" | "Rim light" everywhere. |
| Screen readers heard colour codes and unnamed sliders | Swatches, sliders and drop-downs have real names. |

## Phase 4: empty and error states

| Defect | Status |
|---|---|
| "No lyrics" and "no internet" looked the same | Fixed. Offline has its own message, and LyrAh retries every 15 seconds until it gets through. |
| If Windows refused media access, the idle screen kept saying to play something | Fixed. It says what went wrong. |
| Idle screen could burn in on a TV left on | Fixed. The clock drifts slowly. |
| Searching, not found, offline, idle and error states | Redesigned with the same glass and type as the stage. |
| "Login expired" state | Not reachable. The Spotify sign-in code (`Spotify.cs`) is not used by any screen in 1.4.3. The code is untouched. Flagged. |

## Phase 5: styles

71 in 1.4.3, 20 removed, 4 added: **55 now**. Each one is its own commit. A saved or pinned style that was removed opens its closest relative.

### Removed

| Style | Reason | Commit |
|---|---|---|
| Skulls | Shock imagery behind lyrics, from a 13 KB picture that falls apart on a TV. | 262fa64 |
| Daydream | Stock dreamscape at 576 px wide, soft and garish at full screen. | 65df263 |
| Astronaut | Stock astronaut picture at 576 px wide. A cliché, and blurry on a TV. | 85a428f |
| Light Speed | Hyperspace streaks: a flashy effect with nothing to do with the song. | ef233bf |
| Sailboat | Low-resolution picture, and Moonlit Sea does the same mood properly. | 3ad857b |
| Kaleidoscope | Garish pattern that fights the words, at low resolution. | f565e2a |
| Crystal Ball | A hand holding a crystal ball: stock-photo tacky. | 702ed52 |
| Night City | Near duplicate of Night Avenue, at a tenth of the detail. | f0f11fd |
| Glowing Ball | A glow behind text, which Glow already does better. The picture is 12 KB. | c497120 |
| School of Fish | A 22 KB picture smeared across the screen. Fish Pond is the underwater scene worth keeping. | f428b38 |
| Spider Web | Words stuck in a drawn spider web: a gimmick that was hard to read. | ce6699d |
| Fisheye Pictures | Fisheye with emoji added. Fisheye and Picture Words both stay. | 54d99cb |
| Code Visual | Code with emoji added. Code and Picture Words both stay. | b17dc16 |
| Chrome | Fake metal lettering made of three stacked copies of the text. | 864af21 |
| Breathing | A plain centred line that changed size slightly. Glow covers it. | 14f893b |
| Hologram | Shaking red and blue double text: the standard glitch effect. | 3b47e64 |
| Tunnel | Rectangles zooming behind a plain line. Fly Through does depth properly. | 1f1c475 |
| Spiral | Small words rotating around the centre, unreadable in motion. | d220b6e |
| Globe | A dark circle behind a plain line, not a globe. | a941c2b |
| Collage | Ransom-note scraps at random angles that overlapped each other. | 1aca8e9 |

### Added

| Style | What it is |
|---|---|
| Colour Block | One flat colour from the cover, one shape that moves on each line, very large type. |
| Flow | The whole song scrolling past, large, going out of focus with distance. |
| Radio Dial | Words slide along a tuning scale under a fixed needle. Urdu and Arabic songs run right to left. |
| Museum Wall | The cover framed and lit in a gallery, the lyric on the wall beside it. |

A fifth, Tiles, was built and then dropped before release: the second design pass found it to be a stock dashboard grid.

## Phase 6: final sweep

Every style was rendered and looked at in 1280×720, 1024×768 with very long lines, and 2560×1080 at the largest text size. Eight were also checked at 4K.

| Defect | Status |
|---|---|
| After using the mini player, Esc closed the stage but left LyrAh running unseen (also in 1.4.3) | Fixed. |
| Moving Lines overlapped its neighbours at the largest text size | Fixed. |
| Moving Lines: the highlight cut across the line when changing rows | Fixed. |
| The cover backdrop took four full-screen blends a frame | Fixed. It takes one. |
| Every scene photo stayed in memory once seen, about 8 MB each | Fixed. The last six are kept. |

Time to draw one frame, software rendering on a 4-core test machine, median ms. A PC with a graphics card is far faster; only the comparison means anything.

| Style | 1.4.3 | Now | 1.4.3 memory per frame | Now |
|---|---|---|---|---|
| Lock Screen, 1080p | 64 | 67 | 181 KB | 26 KB |
| Star Words, 1080p | 83 | 52 | 54 KB | 20 KB |
| Poster, 1080p | 86 | 53 | 97 KB | 16 KB |
| Messages, 1080p | 61 | 42 | 40 KB | 10 KB |
| Record Player, 1080p | 58 | 53 | 122 KB | 6 KB |
| Wall of Lyrics, 1080p | 64 | 46 | 184 KB | 5 KB |
| Rain on Glass, 1080p | 38 | 48 | 66 KB | 4 KB |
| Lock Screen, 4K | 344 | 299 | 186 KB | 27 KB |
| Star Words, 4K | 344 | 215 | 69 KB | 21 KB |

### Left for the owner

- The website still says 71 styles. There are 55 now. `README.md` was rewritten to match the app.
- The Spotify sign-in (`Spotify.cs`) is not used by any screen in 1.4.3. Its code and callback address are untouched.
- `RimWindow` and `RimView` are not used anywhere.
- No Windows screen was available for this work, so nothing here has been seen running on Windows.
