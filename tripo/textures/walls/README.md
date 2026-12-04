# Walls and remaining textures (410)

HD versions of the remaining Phantasy Star II map blocks: dungeon walls and
slabs, passage sand/rock/ice walls, snow and Skure metal, and the last grass
and blue tile blocks. Made from a faithful AI render of the original blocks
(`ps2_remaining_textures_and_walls_imagegen_faithful_6000x4500.png`), cut per
block and seam-fixed.

Files (all 128 x 128, line up pixel for pixel):
- `tiles/s<set>_b<block>__<area>.png`: colour (sRGB).
- `maps/s<set>_b<block>__<area>_height.png`: greyscale height, white = high.
- `maps/s<set>_b<block>__<area>_normal.png`: normal map, OpenGL/Unity (green = +Y).
- `tiles.csv`: file, group, set, block, palette, area, seam_fix.
- `preview_lit.jpg`: 12 samples, colour (left) and lit with the normal map (right).

Map a tile by set, block and palette: the block is the 32 px cell of
`Ps2Art/blocks_<set>_<palette>.png` (16 per row). The palette for each
file is in `tiles.csv`.

| Group | Set | Tiles |
|---|---|---|
| Motavia dungeon walls | 5 | 244 |
| Dezolis dungeon walls and slabs | 6 | 94 |
| Passage sand, rock and ice walls | 3 | 54 |
| Snow and Skure metal | 1 | 13 |
| Grass 2 / blue tiles | 2 | 4 |
| Grass 2 | 0 | 1 |

`seam_fix` says on which axes the tile was made to wrap: `xy` both, `x` left
to right only, `y` top to bottom only, `none` = the original block does not
wrap (an edge or corner piece). Edge and corner pieces are not self-tiling:
place them next to their neighbouring blocks as the map does.

Height and normal maps are used the same way as the other sets (see
`../README.md` and the handoff notes). For walls, put the texture on the
vertical faces of a raised block.

Rebuild: `cut_rem.py <render> <sheet key> <key csv> <block sheets dir> <out>`,
then `make_depth_maps.py tiles maps`.
