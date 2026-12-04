# Dungeon floor and walkway textures

High-quality versions of the original Phantasy Star II dungeon floor blocks,
one 192 x 192 PNG per block and dungeon colour scheme (55 in all). Each tiles
seamlessly in both directions. Names are `<type>__<dungeon>.png`.

| Type | Original block | Dungeons |
|---|---|---|
| plank_floor | set 5 block 22 | all 10 Motavia dungeons |
| pipe_catwalk | set 5 block 41 (block 42 = same, rotated) | 8 Motavia dungeons |
| octagon_plate | set 5 block 48 | 8 Motavia dungeons |
| machine_grating | set 5 block 82 | 8 Motavia dungeons |
| pool_water | set 5 block 111 | Green Dam, Climatrol |
| orange_tile_floor | set 5 block 119 | Gaira |
| brick_floor | set 6 block 10 | all 6 Dezolis dungeons |
| cracked_stone_floor | set 6 block 5 | all 6 Dezolis dungeons |
| ice_floor | set 6 block 1 | 5 Dezolis dungeons |
| crevice_ice_floor | set 3 block 2 | Crevice |

"Set" is the map tileset (block sheets `blocks_<set>_<palette>.png` in
`unity/Assets/PhantasyStar2/Resources/Ps2Art`); blocks are 32 px, 16 per row.
Types were picked by how often each block appears in the game's own dungeon
layouts (`ps2_map_layout_data` in `Core/Data.cs`).

## How they were made

1. The original 32 px blocks were tiled 2 x 2 on one sheet; the owner rendered
   that sheet at 4x (2026-12-04).
2. One 192 px quarter was cut from each square (the quarter that tiled best).
3. Edge seams were removed by evening out brightness across each edge (a smooth
   ramp across the tile), which leaves patterns untouched.

## Depth maps

`<name>_height.png` (white = high) and `<name>_normal.png` (OpenGL / Unity,
green = +Y), made by `make_depth_maps.py`; they tile like the colour images.
`preview_lit.jpg` shows one of each type flat, lit and as height.

Use in 3D:
- Depth maps work best on octagon_plate, machine_grating, orange_tile_floor,
  brick_floor, cracked_stone_floor and plank_floor.
- pipe_catwalk is better as a real model (see `../dungeon_catwalk/`).
- pool_water is better as a sunken pool with a moving-water effect.
- ice_floor gains little; keep its normal map weak or leave it flat.
