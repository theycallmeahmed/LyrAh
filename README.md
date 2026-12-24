# LyrAh

**Fullscreen lyrics for Spotify on Windows.** LyrAh turns your screen — or your TV — into a living lyrics display: word-by-word synced lyrics, a beat-reactive light rim around the screen edge, and a gallery of fullscreen styles. Free forever, by [AHMRAH](https://ahmrah.tech).

![LyrAh styles](docs/screenshots/contact-sheet.png)

## Download & install

Get the latest build (currently **v1.4.3**) from **[lyrah.ahmrah.tech](https://lyrah.ahmrah.tech)**.

1. Download the win-x64 folder build and unzip it anywhere — it's portable, no installer.
2. Run **LyrAh.exe**.
3. The style gallery opens first. Pick a style, then connect Spotify from the setup screen — a short sign-in opens in your browser, and after that LyrAh follows whatever is playing. No copy-pasting codes.

Requires Windows 10/11 (64-bit) and a Spotify account. Lyrics show for the track you're playing; the rim reacts to your PC's audio, and falls back to the lyric timing when audio isn't available.

## Styles

**71 fullscreen styles** in three families:

- **Core styles (22)** — including **Messages** (lyrics as a chat thread, bubbles and typing indicator included), **Lock Screen** (a giant clock over a soft, cover-tinted wash), **Constellation** (every word in its own star field, joined in singing order), **Cover Shards** (the album cover shattered into drifting glass), **Poster** (a centred type stack, word size following how long each word is held), plus Wallpaper, Visual, Aurora, Fisheye, Ship, Branches, Web, Stack, Inkfall, Wallet, Notify, Canvas, Maps, Editorial, Glow, Urdu and more.
- **Cinema scenes (31)** — a spinning vinyl with tonearm, a sleeve layout, koi, rain on glass, fireflies, silk, ink bloom, neon streets, snow, tide, orbit and the rest of the bundled scene set.
- **Typography looks (18)** — big words, lens focus, terminal, type-glass, chrome, particles, hologram, tunnel, spiral, globe, slot, type wall, metro, waveform, collage and more.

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
