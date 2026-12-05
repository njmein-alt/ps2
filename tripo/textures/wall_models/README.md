# Wall-block models (Blender)

3D versions of map blocks that show real objects, built in Blender from the HD
tiles in `../walls/tiles/` (`make_pipes_hatches.py`). Small enough for the game
as they are (35-250 KB).

- 1 x 1 unit = one 32 px map block; origin at the block's top-left corner,
  X right, -Y down the map, Z up. Every face is coloured by the tile pixel
  straight above it, so the model matches the flat tile from above.
- Two objects in each pipe file: `pipes` and `base` (a dark floor plate).

| File | Block | Use |
|---|---|---|
| `s5_b073__<dungeon>.glb` | set 5 / 73 | big pipes running down the map (Biosystems 51, Climatrol 15, Control Tower 52, Green Dam 12) |
| `s5_b074__<dungeon>.glb` | set 5 / 74 | big pipes running across the map (Biosystems 51, Climatrol 15, Control Tower 52, Red Dam 13) |
| `s1_b017__...Skure.glb` | set 1 / 17 | Skure diamond hatch plate (palette 4) |
| `s1_b024..027__...Skure.glb` | set 1 / 24-27 | hatch plate with red frame on different sides |
| `s1_b018__...Skure.glb` | set 1 / 18 | Skure grating plate |

Pipe positions and coupling rings are read from each tile, so they line up
with the neighbouring flat blocks. Hatches are a stepped height field (red
frame high, grey plate in five steps).

Rebuild: `blender -b -P make_pipes_hatches.py -- <tiles dir> <out dir>`
(tiles dir = the matching PNGs from `../walls/tiles/`).
