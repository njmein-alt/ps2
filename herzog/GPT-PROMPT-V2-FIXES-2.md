# Fixes, round 2 (paste into ChatGPT)

```
Four jobs in C:\Users\njmei\Documents\ps2-fresh\herzog\. Every file you need is listed with its
full path. Overwrite views in place (same file name). Do not touch anything not listed.

NO SHORTCUTS. These were caught in earlier rounds and the checks now catch them:
- enlarging the sprite and calling it a render (top.png must be a smooth HD render; check_width
  counts its colours),
- stretching, squashing or repainting an old view instead of rendering it new (check_width
  compares with the old views),
- filling a map piece with a neighbouring piece or a guess instead of redrawing its own original
  (check_map_pieces compares every piece with its original),
- skipping a check or reporting OK without running it. Paste the real check output when done.
Do the work one object / one piece at a time, properly. If something cannot be done, say so.

GENERAL RULES (all view fixes)
- Same bright, clean game-art style as the existing views_v2 renders.
- One view per image, pure white background, no shadow, soft even light, dark parts dark grey.
- Camera at half the object's height, looking straight at it, not from above. LEFT faces
  image-left, RIGHT faces image-right. Same image size, scale, height in pixels and ground line
  (bottom 8% from the bottom edge) in all four views of an object.
- Team colours, exactly: RED team main #FF0000, shading #B60000 / #6D0000, highlights orange
  #FF6D00. BLUE team main #0000FF (pure, deep blue: not sky blue, not violet), shading #0000B6 /
  #00006D, highlights light blue #006DFF. Yellow #FFFF00 stripes, greys #6D6D48 / #B6B691.
- RED: render every view as a NEW image from scratch (do not edit, stretch or paint over the old
  views - use them only as a style and detail guide). BLUE: a colour-only edit of the accepted
  red images (red -> blue as above; no shape, part or detail changes), including top.png.
- After each set run BOTH checks and redo anything they flag (check_width also compares top.png
  with the sprite when it is there):
    python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py <views folder>
    python -I C:\Users\njmei\Documents\ps2-fresh\herzog\tools\check_width.py <views folder> <sprite png>
  (check_width only for job 1.)

JOB 1. VEHICLES TOO NARROW - render all views NEW (red), then colour-edit to blue.
Measured: the views are much narrower than the sprites (and the 3D models copied that). Seen from
above, each must have the sprite's width/length. Keep each vehicle's length, height, parts and
details; make the body, wheels/tracks spacing and wings WIDER to match. Front and back must show the
same width; left and right the same length.

 object (views folder = views_v2\...\<id>_red, then _blue)        sprite (top view)          width/length now -> must be
 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\commander\02_commander_jet_red
     sprite C:\Users\njmei\Documents\ps2-fresh\herzog\refs\commander\02_commander_jet_red\frame48.png   0.47 -> 0.94
     Broad delta wing, tips reaching out to 0.94 x the length, swept back to the tail; two small
     canted tail fins near the wing roots; flatter: height about 0.25 x length (now 0.42), lower
     smaller fin. Keep the long nose and blue/cyan canopy, the two grey gun pods, the belly mount.
     Also see frame49-57 in the same folder (other angles).
 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\09_st57u_boat_red
     sprite C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\09_st57u_boat_red\heading0_hull.png  0.40 -> 0.76
     The two pontoon hulls further apart, the deck between them wider.
 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\10_supply_truck_red
     sprite C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\10_supply_truck_red\heading0.png     0.48 -> 0.78
 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\07_tax52_tank_red
     sprite C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\07_tax52_tank_red\heading0_hull.png  0.57 -> 0.90
     A wide, squat hull; tracks far apart; turret stays round in the middle.
 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\08_sam42_red
     sprite C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\08_sam42_red\heading0.png           0.65 -> 0.84
 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\06_amr51d_armored_car_red
     sprite C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\06_amr51d_armored_car_red\heading0.png 0.84 -> 1.00
     Almost square from above.
 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\11_gmr34a_cannon_red
     sprite C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\11_gmr34a_cannon_red\heading0.png    0.76 -> 0.86
 For each: attach the sprite's whole folder (all headingN / frameN images, menu_picture.png if
 there), and the current four views as the guide for style and details.
 FIVE VIEWS, in two steps. Do not start step 2 until step 1 passes.
 STEP 1 - TOP.png must MATCH THE SPRITE (size and features).
   Looking straight down, front of the vehicle at the TOP of the image, 3072 x 3072, the vehicle
   filling about 84% of the image height. It is an HD RENDER of the sprite in the same clean 3D
   game-art style as the other views (smooth and detailed, NOT the sprite enlarged into pixel
   blocks), and not a new design:
   - Same outline: scale the sprite up (nearest neighbour) to the same length, lay it over top.png -
     the outlines must line up all round (same width, same corners, same bumps and notches).
   - Same features in the same places: every part the sprite shows (turret, gun barrels, wheels or
     tracks, pontoons, cab, canopy, wings, fins, missile pods, lights, yellow and blue marks) at the
     same position, same size and same colour as in the sprite. Nothing added that changes the
     outline, nothing left out.
   - Save the overlay too, as top_overlay.png (sprite at 50% over top.png), so it can be checked.
 STEP 2 - FRONT, LEFT, RIGHT, BACK must be CONSISTENT WITH TOP.png and with each other.
   All four at exactly the same scale as each other:
   - Front and back width = top.png's width; left and right length = top.png's length (same ratio).
   - Every feature sits where top.png puts it: e.g. if the turret is 40% back from the nose in
     top.png it is 40% back in the side views; wheels, pods, fins, pontoons at the same spots along
     the length and across the width.
   - Front and back show the same parts left-right; left and right are mirror images in shape (only
     markings may differ); same height, same ground line in all four.
 top.png is for proportions only (Tripo uses the other four), but keep it and top_overlay.png in the
 folder. Also make top.png for the motorcycle and cannon (their proportions are already right) so
 every vehicle has one.
 (The motorcycle is already right: do not change it.)

JOB 2. SNOW TREE - redo LEFT and RIGHT only.
 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\scenery\15_snow_tree_eisfrei\left.png and right.png
 Guide (attach): front.png and back.png in the same folder, and the top view
 C:\Users\njmei\Documents\ps2-fresh\herzog\refs\scenery\15_snow_tree_eisfrei\snow_tree_eisfrei.png
 The bush is round, so it looks the same from every side: left and right as wide, as tall and as
 round as front.png (now they are narrow and tall). Same snow caps and dark brown branches.
 2560 x 3072.

JOB 3. HD MAPS - the other 7 maps. map0_abgrund is accepted
 (C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd\map0_abgrund.png - no seams, nothing moved).
 Do map1_vulkan, map2_loch, map3_strand, map4_stadt, map5_eisfrei, map6_waldung, map7_oase the same
 way as before (instructions: C:\Users\njmei\Documents\ps2-fresh\herzog\GPT-PROMPT-V2-SCENERY.md,
 part 2).
 Inputs:  C:\Users\njmei\Documents\ps2-fresh\herzog\maps\pieces\<map>\r0c0.png ... r3c3.png (576 x 576)
 Whole original for comparison: C:\Users\njmei\Documents\ps2-fresh\herzog\maps\<map>.png
 Style guide: the finished map0 pieces, C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd\pieces\map0_abgrund\
 Output:  C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd\pieces\<map>\r<r>c<c>.png (2304 x 2304)
 Three notes from checking map0:
 - Colours: map0 came out more orange and the water brighter cyan than the original. Keep the
   original colours: match the average colour of each area to the original piece.
 - Edges: smooth the pixel staircase on coastlines, riverbanks and tree edges into natural curves.
   Do not move the edges, just smooth them.
 - Same ground texture in every piece of a map (attach the previous finished piece as the guide).
 Stitch each map when its 16 pieces are done:
   python -I C:\Users\njmei\Documents\ps2-fresh\herzog\tools\hz_map_pieces.py stitch C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd\pieces C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd
 and look at maps_hd\<map>.png next to maps\<map>.png.

ORDER: job 1 (red, then blue, one vehicle at a time), job 2, then job 3.
```
