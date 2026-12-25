# LyrAh

**Fullscreen lyrics for whatever is playing on your Windows PC.** LyrAh turns your screen, or your TV, into a lyrics display. Each word lights up as it's sung, a light around the edge of the screen moves with the music, and there are 55 styles to choose from. Free forever, by [AHMRAH](https://ahmrah.tech).

![Nine LyrAh styles: Lock Screen, Messages, Museum Wall, Flow, Star Words, Radio Dial, Record Player, Rain on Glass and Flip Words](docs/screenshots/styles.jpg)

## Get started

1. Download LyrAh from **[lyrah.ahmrah.tech](https://lyrah.ahmrah.tech)** and unzip it anywhere. There is nothing to install.
2. Run **LyrAh.exe**. The first time, it opens the style gallery so you can pick a look. Press `G` to come back to it.
3. Play a song in Spotify, Apple Music, your browser or any other app that shows up in Windows' media controls.

There is no account to connect. You need 64-bit Windows 10 (version 2004 or later) or Windows 11, and an internet connection to fetch lyrics.

## Styles

| | |
| --- | --- |
| **Everyday** (12) | Lock Screen, Notifications, Maps, Wallet Pass, Newspaper, Code, Messages, Radio Dial, Museum Wall, Terminal, Flip Words, Station Sign |
| **Typography** (22) | Star Words, Poster, Light Waves, Full Cover, Glow, Falling Letters, Fisheye, Urdu Film, Stacked Words, Sailing Lines, Tree Branch, Picture Words, Colour Block, Flow, Big Words, Focus, Frosted Glass, Dust, Reveal, Fly Through, Wall of Lyrics, Sound Wave |
| **Scenery** (21) | Record Player, Album Cover, Black Hole, Fish Pond, Cherry Blossom, Rain on Glass, Fireflies, Soft Waves, Ink in Water, Neon Alley, Night Avenue, Meadow, Orbit, Snow Night, Storm, Tide, Moonlit Sea, Eclipse, Desert Night, Northern Lights, Glowing Wall |

The gallery previews each one live. Pin your favourites to keep them at the top, and change the text size, font, colours and display from the same window.

## Keys

| Key | What it does |
| --- | --- |
| `G` or `Enter` | Open the style gallery |
| `S` / `Shift+S` | Next / previous style |
| `F` | Fullscreen on or off |
| `N` | Mini player on or off |
| `R` | Rim light on or off |
| `B` | Next background |
| `T` | Next font |
| `←` / `→` | Shift the lyrics by 0.25 seconds if they run early or late |
| `M` | Menu, also on right-click |
| `Esc` | Close LyrAh. With the mini player on, it shrinks to that instead |

## If something looks wrong

- **Nothing shows up:** check that the song appears in Windows' own media controls. LyrAh can only see what Windows sees.
- **No lyrics:** not every song has them online. LyrAh looks on LRCLIB and NetEase Cloud Music.
- **Words are slightly off:** some songs only come with a time for each line, so LyrAh estimates the words in between. Use `←` and `→` to shift them.
- **No internet:** LyrAh keeps trying and loads the lyrics once you're back online.

## Build from source

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). LyrAh is written in C# with Avalonia 11 and SkiaSharp.

Build the Windows app:

```bash
dotnet publish LyrAh.csproj -c Release -f net8.0-windows10.0.19041.0 -r win-x64 --self-contained
```

The app ends up in `bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/`.

Run the tests:

```bash
dotnet test LyrAh.Tests/LyrAh.Tests.csproj
```

To try it without playing music, start LyrAh with `--demo`. The project also builds for plain `net8.0`, which is handy for previewing on other systems, but following your music only works on Windows.

## License

MIT — see [LICENSE](LICENSE). Font files under `Assets/Fonts/` are licensed under the SIL Open Font License (see `Assets/Fonts/OFL.txt`).
