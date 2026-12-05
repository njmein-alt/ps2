# Wall-block models (Tripo)

Six Tripo HD v3.1 models (Ultra, 8K PBR, Remove Lighting, triangle, 1M faces,
Private) for map blocks that show real objects. Each was made from a free Tripo
Studio concept image generated from the HD tile. GLBs are meshopt-compressed
(~42 MB each): decode with `npx @gltf-transform/cli@4 copy in.glb out.glb` for
Blender, and shrink them for the game with `tools/gen_3d_models.cjs` /
`gen_3d_textures.py`, as for the walkway.

| File | Block | Notes |
|---|---|---|
| `statue_gold__Noah.glb` | set 6 / 24, Noah (palette 62) | blonde figure, red robe, grey wings, on a plinth |
| `statue_red__Noah.glb` | set 6 / 27, Noah (palette 62) | red-headed figure, navy robe, grey wings |
| `s5_b060_console_bank__Blue_Dam_Roron.glb` | set 5 / 60 (also fits 59, 61, 62) | cube of computer cabinets |
| `s5_b064_tanks__Blue_Dam_Roron.glb` | set 5 / 64 (also fits 63) | twin pressure tanks on a pipe frame |
| `s5_b065_robot__Blue_Dam_Roron.glb` | set 5 / 65 | robot in a machine alcove; a thin wall panel, put it against a wall face |
| `s5_b066_twin_units__Blue_Dam_Roron.glb` | set 5 / 66 (also fits 67) | two domed reactor units on a block |

- Exported 1 m across: scale to one map block. The statues are about 1 m
  tall and 0.3 m deep; place them standing on the block.
- The machinery is coloured Blue Dam teal. For the other Motavia dungeons
  (palettes 11-15, 51, 52), hue-shift the base colour texture towards the
  matching tile in `../../walls/tiles/`.
- `views.jpg`: each model from two sides. `concepts.png`: the concept images.
