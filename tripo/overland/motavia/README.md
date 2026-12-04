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
| `04_machine_engine/` | generator machine | 01a23eee-64e7-7bd3-adb8-a1d83e7937de |
| `05_machine_rack/` | ribbed pillar rack | 01a23ef3-01f8-716a-9f13-f12f3db5115f |
| `06_machine_vent/` | vent tower | 01a23ef8-dcb5-747a-abc4-52f0324948eb |
| `07_machine_pod/` | sphere-cluster pod (one view in all four slots) | 01a23ee7-ef3b-7664-9242-5adff66d3e17 |
| `08_machine_turret/` | twin-barrel turret | 01a23efe-8419-7db8-b7b0-31800875f21c |
| `09_machine_console/` | control console with green screen | 01a23f02-3c4f-7962-b4ea-be84a4cb44c7 |
| `tubes/` | see-through tube pieces, built in Blender (see its README) | — |

Each Tripo folder holds `tile.png` (game tile), `render.png` (free render) and `model.glb`. The dome used four real
views (`front/left/back/right.jpg`, free Tripo multiview from the render) instead of one copied view.
The machines (except the pod) used the front and back of a free Tripo multiview of the render (`front.jpg`, `back.jpg`).
