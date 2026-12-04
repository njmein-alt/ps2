# Motavia town buildings (Tripo models)

3D models of the original Mega Drive Motavia town buildings, cut from `assets/maps/towns/motavia_paseo.png`.
One folder per building type: `tile.png` (the game tile), `render.png` (the target 3D render), the four views the model was made from, and `model.glb`.

How each was made:

1. Tripo Studio *Generate Image* (Nano Banana 2, free) from the game tile, using the finished red or blue shop render as the style guide so the set matches (realistic, lightly weathered, chunky rounded box).
2. Tripo multiview images (free) from that render; tilted or invented side views were fixed by mirroring the good side or redrawing it.
3. Tripo upscale of each view, then a Tripo multiview model: HD v3.1, detailed geometry, ~1M triangles, 8K PBR textures, lighting removed.

`model.glb` is Tripo's raw output with meshopt compression (`EXT_meshopt_compression`); most engines read it directly, and `npx @gltf-transform/cli copy model.glb plain.glb` decompresses it for Blender. In Blender the front faces +X.

## Buildings

| Folder | Building | Tripo model | Notes |
|---|---|---|---|
| `01_red_shop` | Red shop (weapon / armour / item) | 01a22839-a904-7398-80e0-03090864dd56 | Has glass sliding doors; the game tile shows a dark open doorway. |
| `02_blue_shop` | Blue shop | 01a22f2d-5237-7227-b608-0df476810e07 | Side views redrawn level; right = left mirrored. |
| `03_blue_house` | Blue house | 01a22f7d-6120-72ec-bedd-241efdfb2136 | Right view = left mirrored. |
| `04_clinic` | Clinic | 01a22f7c-b399-776a-942a-5ad1983551ab | Right view = left mirrored; the cross sign sits a little back on the roof. |
| `05_twin_tower` | Twin tower | 01a231c4-6b14-7871-a625-3b296aa35934 | Made from front + back views only; Tripo filled in plain banded sides. Texture darkened in Blender to match the shops, so this `model.glb` is a Blender export (no meshopt). |
| `06_cone_tower` | Stepped cone tower | 01a23264-6185-7b22-bbab-5157744b0f66 | Made from front + back views only; door on the front only. Texture darkened and bands deepened in Blender, so this `model.glb` is a Blender export (no meshopt). |
| `07_ribbed_tower` | Tall ribbed tower | 01a232ee-c226-78ac-9ab8-3764d849120e | Made from front + back views only. Only a few spine ribs glow (the render has the whole spine lit). Texture darkened in Blender, so this `model.glb` is a Blender export (no meshopt). |
| `08_central_tower` | Central Tower (Paseo) | 01a23368-614b-7cdb-8995-e3652d7a7492 | Made from front + back views only; the two crossed rings came out whole. Texture darkened in Blender (a little darker and more navy than the other towers), so this `model.glb` is a Blender export (no meshopt). |
| `09_unit` | Small blue unit | 01a22f92-a679-7878-aedf-3e8eb1999135 | No door; the front view was used for all four sides, so every wall has the vent hatch. |
| `10_flower_pot` | Flower pot (round planter) | 01a23c86-5699-7c2f-9af4-00fb7daea88e | Round, so the front view was used for all four sides. The gravel pad from the render was cut off in Blender and the bottom closed; the pot's base sits at height 0. Blender export (no meshopt). |
| `11_gravestone` | Gravestone (Arima graveyard) | 01a23cc9-92d4-7491-8905-98820ddf0f69 | Made from the front and back views; the back view had its cross painted out, but a faint cross still shows on the back and a shallow one on the front. |

## Shop signs

`signs/sign_weapon.glb`, `sign_item.glb`, `sign_armor.glb`: separate sign boards made in Blender, so one shop model serves every shop type. Hang them beside the door as in the game.
