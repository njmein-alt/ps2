# Corrections still needed to the view pictures

Updated 2026-12-19 in the evening, after checking the new pictures (saved up to 19:14) against the original
overhead sprites. Pictures are in `C:\Users\njmei\Documents\ps2-fresh\mecha\sprites`; none were changed by Claude.

## 1. Still to correct

| Object | Correction |
|---|---|
| 02_commander_jet red and blue | Better shape, canopy colours right. But there are see-through gaps between the body and the wings (white strips in top, left and right), and the tail wings are plain flat rectangles. Close the gaps and shape the tail wings like the sprite's: swept, with light edges. |
| 11_gmr34a_cannon red and blue | The front view is broken: the upper barrels are bent sideways and the lower two look melted. left and right show straight barrels. Owner 2026-12-19: the turret has TWO guns, side by side, not four. Front should show two round, straight muzzles; left and right should show one barrel, not two stacked. Same fault in `pitch12`. The top view shows two very thick barrels; the sprite's are thin and far apart. On the blue one the bands are part red, part blue: make them all red. |
| 01_commander_mech red and blue | The cannon beside the head is gone: good. The arm gun still reaches the foot in the right view but ends at the knee in front and rear: use one length. |
| 10_supply_truck red and blue | The new top view is good, but the side views are still the old design without the coloured patches' real size (the sprite's are much larger). `pitch12` is a different, much simpler truck: do not mix it with the others. |
| pipe_hall_stadt | The new top view is good, but the four main side views are level, so the roof will come out plain again. `pitch12` is a different, simpler building that does not match the top view. Draw the main design from the raised angle. |
| coil_building_stadt `pitch12` | Shows two upright drums, which the sprite does not have. The model was made from the main pictures (section 4). |
| 13_minor_base blue | Does not match red: smaller centre dome, see-through glass in the top view, blue lights partly hidden. Simplest fix: recolour the red pictures. |
| 09_st57u_boat red and blue | Not changed yet. The sprite has a rounded bow with a pale rim, a long grey gun down the middle and two yellow stripes; the pictures show two pointed floats and a tank turret. |

## 2. Ready to make

| Object | Notes |
|---|---|
| bridge_abgrund | Both ends open now. Still drawn in perspective, so the side walls may bow inward again. |
| 07_tax52_tank red and blue | Barrel bands now have the sprite's colours. |

## 3. Small flaws

| Object | Correction |
|---|---|
| 13_minor_base red | The centre dome sits on top like a cap, with an overhanging edge. The red corner lights are plain cubes; the sprite has striped lights. |

## 4. Models made from the new pictures

- snow_tree_eisfrei (new simple tree): made 2026-12-19, clean from all sides and from above. No correction needed.
- 13_minor_base red (`13_minor_base_red_r2.glb`): made 2026-12-19. Dome and red corner lights now show from above.
  The flaws in section 3 are in the model too, and its colours are paler than the sprite's dark brown.
- Remade 2026-12-19 from the corrected pictures, checked from all sides and from above
  (files end in `_r2.glb`, the old models are kept):
  - 12_home_base red and blue: same square shape in both colours, stray dome gone. The roofs differ in detail:
    red has red and green strips along the cross, blue has plain brown with three small knobs.
    The corner domes are dark hoods, not shiny balls.
  - 08_sam42 red and blue: two missiles on top, cab at the front. Very plain, like the pictures.
  - crater_vulkan: round, with the lava pool inside.
  - coil_building_stadt: a stepped roof at each end; mostly grey from above, with blue edges.
  - 06_amr51d_armored_car red and blue: wider, close to the sprite's square shape.
- 08_sam42 red and blue, third version (`08_sam42_red_r3.glb`, `08_sam42_blue_r3.glb`), made 2026-12-19: not from Tripo.
  Built in Blender by Claude with far more detail (armoured corners, clamps, fins, cab, grille, fans, tracks);
  98,860 triangles, plain colours without texture pictures. The matching view pictures are in
  `C:\Users\njmei\Documents\ps2-fresh\mecha\new_views`. The `_r2` Tripo models are kept.
- 08_sam42 red and blue, fourth version (`08_sam42_red_r4.glb`, `08_sam42_blue_r4.glb`), made 2026-12-19: the `_r3`
  Blender truck with crease shadows and worn edges baked into one 4096 colour texture per truck (9 MB each).
  Use these; `_r3` (plain colours) and `_r2` (Tripo) are kept.
- 08_sam42 red and blue, sixth version (`08_sam42_red_r6.glb`, `08_sam42_blue_r6.glb`), 2026-12-19: use these. Blender truck,
  narrower (owner: too wide; width 0.716 of length, was 0.841; missiles kept round), sharp scratches and chipped paint baked
  into a 4096 texture (owner: scratches, not a glow). `_r5` = same scratches at the old width; `_r4` = soft glow; `_r3` plain.
  The pictures in `new_views` still show the old width.
- 11_gmr34a_cannon red and blue, two guns (`11_gmr34a_cannon_red_2gun.glb`, `11_gmr34a_cannon_blue_r2_2gun.glb`, matte copies
  in `matte\`), 2026-12-19: the Tripo models with the lower pair of barrels cut off and the cut closed (`make_cannon_2gun.py`).
  Not remade in Tripo. The view pictures in `sprites` still show two barrels stacked in left/right.
- 13_minor_base red and blue, roof details (`13_minor_base_red_r2_domes.glb`, `13_minor_base_blue_domes.glb`, matte copies in
  `matte\`), 2026-12-19: owner: the top was missing the sprite's four small round domes and the two black voids beside the big
  dome. Added in Blender to the Tripo models (`make_minor_base_domes.py`): four small domes, two cut-out pits with a black
  inside. Not remade in Tripo; the `top.png` pictures in `sprites` still lack both. The blue base still has no big dome.
- 10_supply_truck red and blue, roof (`10_supply_truck_red_roof.glb`, `10_supply_truck_blue_roof.glb`, matte copies in `matte\`),
  2026-12-19: owner: the top did not match the sprite. Added in Blender on the Tripo models (`make_supply_truck_roof.py`):
  olive rear deck, tan centre panel with two black slots, two big squares in the other team's colour, team-colour side strips,
  two yellow bars. Flat plain-colour plates, not remade in Tripo. The `top.png` pictures in `sprites` still show the all-white roof.
  Second pass the same day (same file names): bolts, seams, frames and two hatches on the new plates, yellow bars moved clear
  of the lamps, dark team-colour rear edge and the two posts sticking out behind. Full-size files checked from six sides.
- 2026-12-19, third pass (same file names, older versions of these files replaced): painted wear (shading, mottling, chipped
  edges, scratches) baked onto the Blender-added parts (`wear.py`) for 10_supply_truck `_roof` and 13_minor_base `_domes`.
  13_minor_base: voids cut with straight edges and given a frame; blue base got a big central dome like the red one.
  11_gmr34a_cannon_blue_r2_2gun: the patch closing the cut under the guns is now grey instead of blue.
