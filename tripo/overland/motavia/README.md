# Motavia overland models

3D models of objects on the Motavia overworld map, made from the original Mega Drive tiles.
Each Tripo model started as a free Tripo web render of the game tile, then one upscaled view placed in all
four multiview slots (the objects look the same from every side). Settings: hd v3.1, 1M faces, extreme PBR
textures, delight. Models are meshopt-compressed GLB; `npx @gltf-transform/cli copy` makes a plain copy.

| Folder | Object | Tripo model id |
|---|---|---|
| `01_mountain/` | sandstone peak (overworld mountain tile) | 01a23d40-c07d-717f-b4da-3dac19f54d21 |
| `02_pines/` | clump of pine trees | 01a23d4b-ec5c-7511-aa39-b3b83980f424 |
| `03_dome/` | biodome (glass dome full of trees) | 01a23d7c-f70f-77cb-b9b2-9fd0d765d4ea |
| `tubes/` | see-through tube pieces, built in Blender (see its README) | — |

Each Tripo folder holds `tile.png` (game tile), `render.png` (free render) and `model.glb`. The dome used four real
views (`front/left/back/right.jpg`, free Tripo multiview from the render) instead of one copied view.
