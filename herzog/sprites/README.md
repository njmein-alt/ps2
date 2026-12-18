# Herzog Zwei sprites (from the disassembly)

Made by `herzog/tools/hz_sprites.py` from the disassembly's `asm/data/SpriteTiles.bin` and
`asm/data/MechFrames.bin`, with the game's own team palettes (GamePalettes line 2 = red, line 3 = blue).
Shown 8x larger, no smoothing, transparent background.

- `units/<id>/heading0..4.png`: the unit seen from above, heading up (0) round to right (4); the game
  mirrors these for the other 11 directions. Tank and boat: hull + turret combined, also `_hull` and `_turret`.
- `units/<id>/menu_picture.png`: the order-menu picture (infantry, tank, boat, motorcycle only).
- `units/04_infantry_*`: all 16 headings plus `dying_sheet.png`.
- `commander/mech_frames_*`: the commander's 64 frames (robot facing 8 ways, firing, walking, the jet,
  transforming).
- `raw_*.png`: every tile, 16 a row, for checking.
- `units_overview.png`: everything on one page.

Not here: the bases (they are drawn into the map tiles, LZW-packed) and the title/winner tank photos (RLE).
To run again: `python -I herzog\tools\hz_sprites.py <disassembly>\asm <output folder>` (needs Pillow).
