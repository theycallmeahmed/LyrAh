# LyrAh

**Fullscreen lyrics for Spotify on Windows.** LyrAh turns your screen — or your TV — into a living lyrics display: word-by-word synced lyrics, a beat-reactive light rim around the screen edge, and a gallery of fullscreen styles. Free forever.

## Download & install

1. Download **LyrAh-win-x64.zip** from the [latest release](https://github.com/theycallmeahmed/LyrAh/releases/latest).
2. Unzip it anywhere (it's a portable folder build — no installer).
3. Run **LyrAh.exe**.
4. The style gallery opens first. Pick a style, then connect Spotify from the setup screen — a short sign-in opens in your browser, and after that LyrAh follows whatever is playing.

Requires Windows 10/11 (64-bit) and a Spotify account. Lyrics show for the track you're playing; the rim reacts to your PC's audio, and falls back to the lyric timing when audio isn't available.

## Styles

22 fullscreen styles, including:

- **Messages** — your lyrics as a chat thread, bubbles and typing indicator included
- **Lock Screen** — a giant clock over a soft, cover-tinted wash
- **Constellation** — every word placed in its own star field, joined in singing order
- **Cover Shards** — the album cover shattered into drifting glass
- **Poster** — a centred type stack, word size following how long each word is held
- **Wallpaper, Visual, Aurora, Fisheye, Ship, Branches, Web, Stack, Inkfall, Wallet, Notify, Canvas, Maps, Editorial, Glow, Urdu** and more

## Controls

| Key | Action |
| --- | --- |
| `S` / `Shift+S` | Next / previous style |
| `T` | Cycle font |
| `B` | Cycle background |
| `R` | Toggle the beat rim |
| `N` | Mini capsule (always-on-top mini player) |
| `F` | Toggle fullscreen |
| `G` | Open the style gallery |
| `M` | Menu |
| `Enter` | Reconnect / open setup |
| `←` / `→` | Nudge lyric sync by 0.25s |
| `Esc` | Quit |

## Build from source

.NET 8 + Avalonia 11. Open `LyrAh.csproj`, restore, and build — assets (backdrop plates and fonts) are in `Assets/` and are copied to the output automatically.

## License

MIT — see [LICENSE](LICENSE). Font files under `Assets/Fonts/` are licensed under the SIL Open Font License (see `Assets/Fonts/OFL.txt`).
