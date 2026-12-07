# Enemy models (Tripo shape models + free recolours)

35 enemies from 12 Tripo models. Enemies that share a shape and differ only in
colour got one Tripo model; the others were recoloured locally (no credits).

Source views: njmein-alt/homebrew-art `tripo/views/enemies/<id>/{front,left,right,back}.png`.

## Tripo settings
`tripo_multiview_to_model`, HD v3.1-20260211, face_limit 1,000,000, texture extreme (8K
base colour), PBR, delight. Idempotency key `ps2-enemy-shape-<id>-v1`. GLBs are meshopt
compressed: run `npx @gltf-transform/cli copy in.glb out.glb` before Blender import.
Tripo GLBs face +X in Blender; longest side = 1.

## Shape groups
| Base (Tripo) | Tripo task | Tripo model | Recoloured twins |
|---|---|---|---|
| a  | 01a2498e-d241-7109-ab08-3f241c33d3df | 01a24991-aafb-7bc6-bb0b-bc6fd11d31a2 | f |
| a2 | 01a24be3-ae94-766e-a92a-78ea8eafe27b (image_to_model, front view only) | 01a24be6-8e28-7916-8228-b867b14d29cc | j, s7 |
| b  | 01a2498f-89d7-74e8-b6ce-89d74f17fcf8 | 01a24992-04f3-7371-a16e-eba3108d3dbe | b2, i |
| c  | 01a2498f-9004-744f-8e08-674641608f32 | 01a24992-2892-7571-bc08-4e43edd6a342 | h, s5 |
| c2 | 01a24990-355b-7625-b29c-e2611e93c584 | 01a24993-f353-7f0e-9388-d8823c90ecc4 | (h2, m2 use c2.glb as is) |
| f2 | 01a24990-3b4b-7ea7-b5e6-f54cecc4b60f | 01a24993-d8c5-7ad7-8dcb-3dd3ad7645c2 | s6, t |
| f3 | 01a24990-de34-7d2a-ae01-3be4337872a6 | 01a24993-5f02-7573-b118-0ce1994a07d3 | l, l2 |
| i2 | 01a24990-e475-7946-a292-73e008e392c9 | 01a24993-b87c-7b77-ac19-b189c6e2c41a | t2, w3 |
| m  | 01a24992-69c5-7c3a-bddd-b79ce0fd93bd | 01a24996-3dd0-7090-b981-412ac6e7f626 | s, w |
| s2 | 01a24992-712e-766a-8046-8f01c13df4e4 | 01a24996-df75-7e96-b82b-60ea38a470b1 | v, w2 |
| p2 | 01a24993-0bda-7c6a-9a81-aa34529eaf8b | 01a24996-3b97-7426-b034-543e3fbc1b77 | s3, s4 |
| p3 | 01a24993-12c8-779f-a282-a92194ea28a0 | 01a24994-c113-7a12-b9cc-4c2ec9447af2 | p4 |

h2 and m2 have the exact same sprite and HD views as c2, so no separate file.

## How the recolours were made (`tools/recolour_enemy.py` + `tools/viewmap.py`)
The HD views do not use the sprite colours (e.g. a is green as a sprite but purple
in its views), so colours are mapped view-to-view: the base's and the twin's four
HD views line up (mask IoU 0.93-1.00), base view pixels are clustered into 8 colours
(Lab k-means), and each cluster is mapped to the median twin colour at the same pixels.
Each texel of the 8K base-colour texture is then moved by a soft (Lab-distance)
blend of per-cluster transforms: lightness shift + hue rotation + chroma scale
(plain a/b shift for greys). Shading detail is kept. Normal/ORM maps are unchanged.
Usage: `python recolour_enemy.py base_decoded.glb twin.glb <views>/<base> <views>/<twin>`,
then `gltf-transform meshopt`.

## Known issues
- a2 was remade 2026-12-06 from its front view alone (single-image model): the four a2 views
  all show the same profile, so the first multiview model was a two-eyed blob. j and s7 were
  recoloured again from the new a2. The old a2 model (01a24992-b41e-...) is no longer used.
- Models look more vivid than their HD views. This comes from Tripo's textures (bases too);
  the recolour adds no brightness (measured: +0.4 L on average over 18 twins).

`groups.jpg`: one row per group; for each enemy the model (3/4 render) then its HD front view.

## Original-colour set (`models-original/`, `groups_orig.jpg`)
Same 33 models (all but h2/m2, which equal c2), coloured like the Mega Drive sprites
instead of the HD views. `models/` = HD-view colours (gen2-like), `models-original/` = sprite colours.
Made with `recolour_enemy.py base.glb out.glb <base>/front.png <sprite>.png`: the base HD
front view is fitted onto the sprite (flip + scale + shift search, mask IoU 0.70-0.93;
the HD views of c, i2, m, s2, p2, p3, a2 are mirrored vs the sprites), 8 colour clusters
are mapped to the sprite colours at the same pixels, then the 8K texture is recoloured
as above. Greys in the sprite stay grey (chroma is scaled down, not just hue-shifted).
Sheet: model, then sprite, per enemy.

## Enemy p
p (same sprite outline and HD views as a, only recoloured) has no Tripo model of its own:
`models/p.glb` = recolour of a (HD colours), `models-original/p.glb` = sprite colours.

## Gen 2 colour set (`models-gen2/`, `groups_gen2.jpg`)
35 files (h2 and m2 included: in Gen 2 they have their own colours). Coloured like the flat Gen 2
battle art the game shows (the standing pose in `unity/.../Resources/Ps2Gen2/enemy_<N>.png.bytes`,
N = the enemy number from `tripo/objects.csv`, e.g. f = 1 fire ant, a = 2 armour ant, p = 3 pinch
ant). Made with `tools/gen2_poses.py` (cuts the poses) then `recolour_enemy.py base.glb out.glb
<views>/<base>/front.png <pose>.png`, same fitting as the original set (mask IoU 0.50-0.91).

Use `models-gen2/` for Gen 2 graphics and `models-original/` for original graphics.
`models/` keeps the colours of the HD views, which do NOT match Gen 2 (e.g. the views have the
fire ant green, Gen 2 has it gold-brown).

Shape differences in Gen 2 (colours match, shape does not):
- i2, t2, w3: a walking gun mech in Gen 2; our models are the original's pods.
- c2, m2, h2: Gen 2 has three figures (c2 body only, m2 mushroom only, h2 both); ours is one model (both).
