# LyrAh by AHMRAH

**Free, open-source synced lyrics for Spotify — the $0 version of the $12.99 apps.**

LyrAh turns your screen (or your TV) into a word-by-word animated lyrics display that follows whatever is playing on Spotify, in real time. Dark room, big screen, lyrics lighting up word by word — the setup you keep seeing in reels, without paying for a license.

![styles](https://img.shields.io/badge/styles-17-purple) ![price](https://img.shields.io/badge/price-free%20forever-brightgreen) ![platform](https://img.shields.io/badge/platform-Windows-blue)

## Screenshots

**Native Design** — lyrics as a chat thread: the line being sung lands as a whole blue bubble, the next lines wait below in grey:

![Native Design style](https://ahmrah.tech/lyrah/screenshot-imessage.png)

**Aurora** — the current word lights up over a breathing gradient:

![Aurora style](https://ahmrah.tech/lyrah/screenshot-aurora.jpg)

**Codestyle** — lyrics in a code editor, typed live:

![Codestyle](https://ahmrah.tech/lyrah/screenshot-codestyle.png)

## What it does

- **17 visual styles** — Constellation (words appear one by one, joined by light), Aurora, Living Canvas, Ambient Glow (the whole screen breathes with the song), Inkfall, Fisheye, Editorial, Code, Native Design (lyrics as a chat thread — the sung line in blue, the next lines waiting in grey), Urdu Cinema, Stack, Ship (lyrics on a drifting wall, the current word in a white tile), Branches (words growing along a branch), Web (words spiralling out through a spider web), Visual (one centred line with an icon above every word that has one), Fisheye Visual and Codestyle Visual (the Visual treatment inside the Fisheye stream and the code editor). Press `S` to cycle.
- **Real word-by-word timing** — where a song has true per-word timings, LyrAh uses them, so highlighting follows the singer syllable by syllable instead of guessing inside the line.
- **Ambient Rim** — an optional glowing ring around your screen edge in the cover's colours (right-click menu → Ambient Rim), with Music Sync pulsing on line changes. Off by default.
- **HD Covers** - the largest official artwork is resolved per track (iTunes 1200px, Deezer XL, Cover Art Archive) and enhanced when it is still small - a lightweight take on AI cover upscaling, without the 200 MB model. Toggle in the Extras menu.
- **Mini Mode** - a slim always-on-top lyric strip above the taskbar (press `N` or use the Extras menu). Drag it anywhere.
- **Cover Wallpaper** - turn the current song into a 1920x1080 desktop wallpaper, saved beside the app or set directly (Extras menu).
- **Word-by-word sync** — lyrics from [LRCLIB](https://lrclib.net), timed to your playback position from the Spotify Web API.
- **Album colours** — the palette follows the cover art. Press `C` to toggle.
- **Urdu script support** — Nastaliq rendering for Urdu songs, with automatic script detection.
- **Profanity censor** — masks explicit words with asterisks, on by default. Press `X` to toggle.
- **Multi-monitor fullscreen** — press `M` to move it to your TV, `F` for fullscreen.
- **Right-click menu** — style, keep-screen-awake, font, text size, display and colours, all in one menu. No keyboard needed.
- **Private by design** — Spotify login uses PKCE (no client secret). Your token is stored only on your own machine, in `lyrah_spotify.json` next to the script.

## Setup (5 minutes, one time)

You need Python 3.10+ and a free Spotify developer app (this is how LyrAh reads your playback — every user uses their own, so nothing is shared):

1. Go to [developer.spotify.com/dashboard](https://developer.spotify.com/dashboard) and create an app (any name).
2. In the app's settings, add this **Redirect URI**: `http://127.0.0.1:8765/callback`
3. Copy the app's **Client ID**.
4. Install the one dependency:
   ```
   pip install -r requirements.txt
   ```
5. Run it:
   ```
   python LyrAh.py
   ```
   Paste your Client ID when asked, log in to Spotify in the browser tab that opens, play a song. Done — the login is remembered.

## Keys

| Key | Action |
|---|---|
| `S` | Next visual style |
| `T` | Next font |
| `C` | Toggle album-cover colours |
| `M` | Move to next monitor |
| `F` | Fullscreen |
| `R` | Reload lyrics |
| `X` | Profanity censor on/off |
| `←` / `→` | Nudge lyric timing ±0.25s (remembered per song) |
| Right-click | Full options menu |
| `Esc` | Exit |

## Honest limits

- Word timing is estimated from line timings (LRCLIB is line-timed), weighted by syllables and vowel length. It looks great; it is not the same data the paid apps license.
- Some songs have no synced lyrics on LRCLIB, and some Urdu songs exist only in Roman script there. LyrAh shows the best version that exists.
- Windows only for now. Spotify must be playing on a device signed into your account.

## Why free?

The reels selling $12.99 lyric apps are full of comments asking for a free version. This is that free version — built by [AHMRAH](https://ahmrah.tech), open-sourced so anyone can check exactly what it does. If it makes your setup better, star the repo and share it.

## License

MIT — do what you want, just keep the credit line.
