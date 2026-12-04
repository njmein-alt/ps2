# Pipe catwalk models

3D version of the dungeon pipe catwalk block (`../dungeon/pipe_catwalk__*.png`,
original set 5 block 41; block 42 is the same piece turned 90 degrees).
One GLB per dungeon colour scheme, about 120 KB each, built for free in Blender
by `make_catwalk.py` (run: `blender -b -P make_catwalk.py -- <tile dir> <out dir>`).

- Size: 1 x 1 unit = one 32 px map block. X runs along the pipe, Y across,
  Z up; the origin is the block's corner (0,0,0), the block covers x 0..1, y 0..-1.
- Objects: `catwalk` (conduit housing, pipe, coupling rings, rail, two glowing
  lights) and `base` (a dark floor plate under it). Hide `base` where the map
  shows a void under the catwalk.
- Texture: the 192 px dungeon tile projected straight down, so from above the
  model matches the flat tile exactly. Lights use an emissive green material.
- Pieces line up end to end; `preview.jpg` shows three in a row for three colours.
