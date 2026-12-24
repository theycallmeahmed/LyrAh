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
