# Mecha: final 3D models

The 31 models shown on the latest map pictures (`pictures/`), one file per object. Made 2026-12-19.

- Format: GLB, mesh compressed with meshopt (`EXT_meshopt_compression`). Blender cannot open these directly;
  decode first with `npx @gltf-transform/cli copy in.glb out.glb`.
- Orientation: front = +X, left = +Y, standing on the ground, about 0.98 units long.
- Most are Tripo models (4 views, 1M faces, 8K texture) in their matte version. Some were changed afterwards
  in Blender; the scripts are in `scripts/`. `08_sam42` is built entirely in Blender.
- What was wrong with each object and what was changed: `../VIEW_CORRECTIONS.md`.

| File | Working name (local models_v3, not in git) |
|---|---|
| `01_commander_mech_blue.glb` | `matte/01_commander_mech_blue_matte.glb` |
| `01_commander_mech_red.glb` | `matte/01_commander_mech_red_matte.glb` |
| `02_commander_jet_blue.glb` | `matte/02_commander_jet_blue_matte.glb` |
| `02_commander_jet_red.glb` | `matte/02_commander_jet_red_matte.glb` |
| `04_infantry_blue.glb` | `matte/04_infantry_blue_matte.glb` |
| `04_infantry_red.glb` | `04_infantry_red.glb` |
| `05_fwa_motorcycle_blue.glb` | `matte/05_fwa_motorcycle_blue_matte.glb` |
| `05_fwa_motorcycle_red.glb` | `matte/05_fwa_motorcycle_red_matte.glb` |
| `06_amr51d_armored_car_blue.glb` | `matte/06_amr51d_armored_car_blue_r2_matte.glb` |
| `06_amr51d_armored_car_red.glb` | `matte/06_amr51d_armored_car_red_r2_matte.glb` |
| `07_tax52_tank_blue.glb` | `matte/07_tax52_tank_blue_matte.glb` |
| `07_tax52_tank_red.glb` | `matte/07_tax52_tank_red_r2_matte.glb` |
| `08_sam42_blue.glb` | `08_sam42_blue_r6.glb` |
| `08_sam42_red.glb` | `08_sam42_red_r6.glb` |
| `09_st57u_boat_blue.glb` | `matte/09_st57u_boat_blue_matte.glb` |
| `09_st57u_boat_red.glb` | `matte/09_st57u_boat_red_matte.glb` |
| `10_supply_truck_blue.glb` | `matte/10_supply_truck_blue_roof_matte.glb` |
| `10_supply_truck_red.glb` | `matte/10_supply_truck_red_roof_matte.glb` |
| `11_gmr34a_cannon_blue.glb` | `matte/11_gmr34a_cannon_blue_r2_2gun_matte.glb` |
| `11_gmr34a_cannon_red.glb` | `matte/11_gmr34a_cannon_red_2gun_matte.glb` |
| `12_home_base_blue.glb` | `matte/12_home_base_blue_r2_matte.glb` |
| `12_home_base_red.glb` | `matte/12_home_base_red_r2_matte.glb` |
| `13_minor_base_blue.glb` | `matte/13_minor_base_blue_domes_matte.glb` |
| `13_minor_base_red.glb` | `matte/13_minor_base_red_r2_domes_matte.glb` |
| `boulders_waldung.glb` | `matte/boulders_waldung_matte.glb` |
| `bridge_abgrund.glb` | `bridge_abgrund.glb` |
| `coil_building_stadt.glb` | `matte/coil_building_stadt_r2_matte.glb` |
| `crater_vulkan.glb` | `crater_vulkan_r2.glb` |
| `pipe_hall_stadt.glb` | `matte/pipe_hall_stadt_matte.glb` |
| `snow_tree_eisfrei.glb` | `snow_tree_eisfrei.glb` |
| `tree_oase.glb` | `tree_oase.glb` |

Blender changes: `10_supply_truck` roof markings, `11_gmr34a_cannon` cut from four guns to two,
`13_minor_base` small domes, black voids and (blue) the big dome, `08_sam42` whole model.
