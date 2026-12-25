# LyrAh logo

**Idea.** A handwritten ℓ drawn as one continuous stroke: the first letter of both *LyrAh* and *lyrics*, and a line being written and sung. Colour crosses it from left to right with the same soft-edged wipe the app uses to fill a lyric as it is sung. It sits on a dark tile, the screen.

It avoids notes, headphones, play buttons, equaliser bars and speech bubbles.

## Files

| File | Use |
|---|---|
| `logo.svg` | Master. Tile and mark, 48 px and up |
| `logo-small.svg` | Heavier, larger drawing for 32 px and below |
| `mark.svg` | Mark alone, on dark backgrounds |
| `mark-on-light.svg` | Mark alone, on light backgrounds |
| `lyrah-1024.png` | 1024 px master |
| `../app.ico`, `../lyrah.ico` | Same icon, 16 to 256 px: the exe, and the window and tray |

The website has its own copies in `website/assets/` (`logo.svg`, `mark.svg`, `icon/`). This folder is not compiled into the app.

## Geometry

- 512 × 512 grid, tile corner radius 116, 6-unit inner hairline (white, 12 %) so the tile holds its edge on dark.
- One path of five cubic curves, slanted 7°, stroke 50 with round ends, centred by its bounds.
- Wipe from x = 236 to x = 308. The small version uses stroke 66, a wider loop, radius 104 and no hairline.

## Colour

| | |
|---|---|
| Tile | `#1C1C1A` |
| Unsung to sung | bone `#F1EEE6` to green `#36B37E` |
| On light | ink `#161614` to green `#1F8A5C` |

Green is the resting accent. Where the interface follows the album cover, only the second gradient stop may change to the cover colour. The app and favicon stay green.

## Space and size

- Clear space: a quarter of the tile width on every side; for the mark alone, one stroke width.
- Minimum: tile 16 px, mark alone 20 px high.
- Next to the name, set "LyrAh" in Geist SemiBold, tracking −2.5 %.
- Do not outline it, add glow or shadow, straighten the slant, reverse the wipe, or put the bone version on a light background.
