# Motavia overland tubes

The see-through tubes that cross the Motavia overworld, built in Blender (no Tripo).
Five pieces, each one map tile (1x1 units, Z up, origin at the tile centre). Arms run from the centre to the
middle of a tile edge, so pieces snap together on a grid.

| File | Arms |
|---|---|
| `tube_straight.glb` | +x, -x |
| `tube_elbow.glb` | +x, +y |
| `tube_tee.glb` | +x, -x, +y |
| `tube_cross.glb` | all four |
| `tube_end.glb` | +x, capped at the centre |

Rotate in 90° steps for other directions. `tile.png` is the game's tube blocks, `preview.png` a test layout.
Rebuild: `blender -b --python make_tubes.py -- <out folder>`.
