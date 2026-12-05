# Renderfix models (29, Tripo HD v3.1)

New Tripo models for the 20 weakest 3D-mode models (29 objects), made 2026-12-05
from the new single high-quality pictures in `concepts.png` (the renderfix contact
sheet). Each replaces the current game model named in the table.

Settings: Tripo Studio image-to-model, HD v3.1 (v3.1-20260211), 1,000,000 face
limit, 8K PBR textures, lighting removed. All private. GLBs are the native Tripo
delivery, meshopt-compressed (~16-24 MB each). Decode with
`npx @gltf-transform/cli copy in.glb out.glb` before Blender import.

`views.jpg`: two 3/4 views of every model, in file-name order (4 per row).

| File | Replaces (current model) | Source picture |
|---|---|---|
| 01_pines.glb | o_pines (also snow firs, recoloured) | front |
| 02_engine.glb | o_engine | front |
| 03_rack.glb | o_rack | front |
| 04_console.glb | w_console (set 5 / 60, also 59, 61, 62) | front |
| 05_clinic.glb | b_clinic | front |
| 06_red_shop.glb | b_red_shop | front |
| 07_blue_shop.glb | b_blue_shop | front |
| 08_blue_house.glb | b_blue_house | front |
| 09_unit.glb | b_unit | front |
| 10_dome.glb | o_dome | front |
| 11_vent.glb | o_vent | front |
| 12_robot.glb | w_robot (set 5 / 65, wall panel) | front |
| 13_turret.glb | o_turret | front |
| 14_pod.glb | o_pod | front |
| 15_flower_pot.glb | b_flower_pot | front |
| 16_walkway.glb | b_walkway (and tripo/textures/walkway) | front |
| 17_statue_gold.glb | w_statue_gold (set 6 / 24) | front |
| 17_statue_red.glb | w_statue_red (set 6 / 27) | front |
| 18_plate_17 ... 18_plate_27.glb | w_plate_17/18/24/25/26/27 (Skure, set 1) | top |
| 19_pipe_down.glb | w_pipe73 (set 5 / 73) | front |
| 19_pipe_across.glb | w_pipe74 (set 5 / 74) | front |
| 19_catwalk.glb | d_catwalk (set 5 / 41, 42 rotated) | front |
| 20_tanks.glb | w_tanks (set 5 / 64, also 63) | front |
| 20_units.glb | w_units (set 5 / 66, also 67) | front |

Notes:
- Orientation: the front faces +X in Blender (glTF +Z). The longest side is
  scaled to 1 unit; scale each to one map block.
- The six `18_plate_*` models were made from top-down pictures, so Tripo built
  them standing up: rotate them 90 degrees so the picture faces up. Their backs
  are rough; only the top face is meant to be seen.
- Pipes and catwalk are single block sections; the Blender versions in
  `tripo/textures/wall_models/` and `dungeon_catwalk/` tile cleanly and stay the
  fallback if these show seams.
- Machinery colours are the Blue Dam teal / Climatrol purple of the source
  pictures; hue-shift the base colour for the other dungeons.
- Too big for the game as they are: shrink with `tools/gen_3d_models.cjs` /
  `gen_3d_textures.py` into `unity/Assets/PhantasyStar2/Resources/Ps23D`.

## Tripo model ids

| File | Model id |
|---|---|
| 01_pines | 01a24657-a610-7af3-bd01-db380f6ca660 |
| 02_engine | 01a24659-4c30-734e-b68d-142d2fbcf167 |
| 03_rack | 01a24657-c741-702a-9c64-643b55885906 |
| 04_console | 01a24656-cfdb-705b-b935-534ec4c90b89 |
| 05_clinic | 01a24659-3e4a-7129-94d3-139a675c542d |
| 06_red_shop | 01a24659-23f0-792c-a111-13245c31616e |
| 07_blue_shop | 01a24657-e4ec-7361-a345-bc09709bf887 |
| 08_blue_house | 01a24659-8557-776d-8dbc-03d7536e5231 |
| 09_unit | 01a24658-1906-7d87-8b9c-a9e75f3b9fdf |
| 10_dome | 01a24658-0a03-7053-ad0a-1a1520486f35 |
| 11_vent | 01a24658-2de2-7b90-9e55-e3e2af0fed12 |
| 12_robot | 01a24659-0659-78c2-88e6-71f983ffd2f1 |
| 13_turret | 01a24659-bab6-75b5-8c03-500ef3fafb29 |
| 14_pod | 01a2465a-573c-7b30-b061-2d4af24d1e4c |
| 15_flower_pot | 01a2465a-028a-7c19-a55a-e4fee1b36bf7 |
| 16_walkway | 01a24658-fae4-7215-a04e-28ef78d750b2 |
| 17_statue_gold | 01a24658-6fac-7873-9544-18e429e52286 |
| 17_statue_red | 01a24658-6287-7794-bc84-cfc226f8d286 |
| 18_plate_17 | 01a24659-ee79-7727-a232-ee262f1dc926 |
| 18_plate_18 | 01a24658-9124-722d-9ca6-9cef7f059cac |
| 18_plate_24 | 01a2465a-3eb8-741f-b364-a563b60b4a76 |
| 18_plate_25 | 01a24659-e499-7756-8061-5ab96900ab67 |
| 18_plate_26 | 01a24659-dcba-7596-8c96-0828792d277f |
| 18_plate_27 | 01a24659-cf28-7911-9bdd-8c923c9f02de |
| 19_catwalk | 01a24659-5c4a-7a71-847a-15f896d22530 |
| 19_pipe_across | 01a2465b-0f6d-7a65-86f1-f7fb3a9e4d1a |
| 19_pipe_down | 01a2465a-d491-7558-a4a4-af737993acaa |
| 20_tanks | 01a2465c-cdfc-75ae-ac5b-f571850c9888 |
| 20_units | 01a2465c-457a-70dd-9960-7f0dfa0485ef |
