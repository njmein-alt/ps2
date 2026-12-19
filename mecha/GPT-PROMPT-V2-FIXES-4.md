# Fixes, round 4 (paste into ChatGPT): smooth vehicles and maps, not pixel art

```
Two jobs in C:\Users\njmei\Documents\ps2-fresh\mecha\. Every file you need is listed with its full
path. Overwrite views in place (same file name). Do not touch anything not listed.

USE YOUR IMAGE GENERATOR FOR EVERY PICTURE (most important rule, both jobs)
- Every view, every top.png and every map piece must come out of your built-in image generation tool
  (imagegen), one generation per picture, with the listed reference images attached to that call.
- REFERENCES: at most 5 files per call. Attach exactly the 2 to 4 files listed for that picture below,
  no others. Never stop because of the number of references; nothing else is required.
- NEVER make a picture with code: no Python / PIL / OpenCV / numpy drawing, no SVG, canvas or HTML, no
  3D script, no upscaler, resize, filter, blur, sharpen or vectorise of the sprite, the old views or
  the original map, no stretching, warping or flipping one view into another, no pasting parts together.
- Code is allowed ONLY for: moving / evenly scaling a finished generated picture onto the required
  canvas and cleaning its white background, top_overlay.png, the check scripts, and the map stitch.
- EXCEPTION, recolouring: each vehicle needs to be generated in ONE team colour only. The other team's
  version may be a recolour of those finished pictures (red to blue or blue to red), with the image
  generator's edit or with code. Change only the team colour; greys, yellow, glass, white and the
  shapes stay as they are.
- If a result is wrong, generate it again with a better prompt. Do not repair it with code.
- If the image generator is unavailable, limited or refuses, STOP and say so, and say which pictures
  are left. Do not switch to another method. An unfinished job is fine; a faked one is not.
- For every picture, log in progress.md: file name, "imagegen" or "recolour of <file>", and the references you attached.

JOB 1. VEHICLES

WHAT IS WRONG
The vehicle views have the right sizes now, but they copy the sprite's PIXELS as if they were the
shape: stepped staircase corners, square blocks the size of one sprite pixel, flat rectangles of
colour. The motorcycle top.png is simply the sprite enlarged. That is pixel art drawn big. It is
NOT wanted.

WHAT IS WANTED
A smooth, high-resolution 3D render of the REAL MACHINE the sprite is a tiny picture of: like a
photo of a detailed die-cast model or a modern 3D game unit. Read the sprite the way an artist reads
a low-resolution picture:
- KEEP from the sprite: the proportions (width : length, checked), the overall outline, where every
  part is and how big it is (turret, barrels, wheels or tracks, pontoons, cab, canopy, wings, fins,
  missile pods, lights, yellow and blue marks), and the colours.
- DO NOT KEEP the pixels: every staircase in the sprite is really a straight slanted edge or a
  curve, so draw it as one. Rounded and bevelled armour, real panel lines, bolts, hinges, rubber
  tyres, track links, glass, metal with smooth shading and highlights. Corners are bevelled, not
  stepped. No block is the size of a sprite pixel. No flat squares of colour.
- Nothing new that changes the outline, nothing left out.
QUALITY GUIDE: the OLD views you made in the first round, all four on one sheet:
  C:\Users\njmei\Documents\ps2-fresh\mecha\refs_sheets\<vehicle>_red\style.png
Match THAT rendering quality and finish (smooth HD render, clean shading, sharp detail). Only their proportions were wrong (too narrow): keep their
look, use the new widths. Stripes are smooth painted bands that follow the body, not blocks.

NO SHORTCUTS (caught before, and the checks catch them): enlarging the sprite, stretching or
repainting the old views, reporting OK without running the check. The old views are a guide for
where parts go, but every view is rendered NEW. One vehicle at a time. Paste the real check output.

THE 8 VEHICLES (views folder, then the sprite file to give to check_width; do not attach that one)
 1 C:\Users\njmei\Documents\ps2-fresh\mecha\views_v2\commander\02_commander_jet_red
   C:\Users\njmei\Documents\ps2-fresh\mecha\refs\commander\02_commander_jet_red\frame48.png
 2 C:\Users\njmei\Documents\ps2-fresh\mecha\views_v2\units\05_fwa_motorcycle_red
   C:\Users\njmei\Documents\ps2-fresh\mecha\refs\units\05_fwa_motorcycle_red\heading0.png
   (its four side views are fine; redo top.png only)
 3 C:\Users\njmei\Documents\ps2-fresh\mecha\views_v2\units\06_amr51d_armored_car_red
   C:\Users\njmei\Documents\ps2-fresh\mecha\refs\units\06_amr51d_armored_car_red\heading0.png
 4 C:\Users\njmei\Documents\ps2-fresh\mecha\views_v2\units\07_tax52_tank_red
   C:\Users\njmei\Documents\ps2-fresh\mecha\refs\units\07_tax52_tank_red\heading0_hull.png
 5 C:\Users\njmei\Documents\ps2-fresh\mecha\views_v2\units\08_sam42_red
   C:\Users\njmei\Documents\ps2-fresh\mecha\refs\units\08_sam42_red\heading0.png
 6 C:\Users\njmei\Documents\ps2-fresh\mecha\views_v2\units\09_st57u_boat_red
   C:\Users\njmei\Documents\ps2-fresh\mecha\refs\units\09_st57u_boat_red\heading0_hull.png
 7 C:\Users\njmei\Documents\ps2-fresh\mecha\views_v2\units\10_supply_truck_red
   C:\Users\njmei\Documents\ps2-fresh\mecha\refs\units\10_supply_truck_red\heading0.png
 8 C:\Users\njmei\Documents\ps2-fresh\mecha\views_v2\units\11_gmr34a_cannon_red
   C:\Users\njmei\Documents\ps2-fresh\mecha\refs\units\11_gmr34a_cannon_red\heading0.png

FOR EACH VEHICLE (red first; or blue first, then recolour to red)
 ATTACH (sheets folder: C:\Users\njmei\Documents\ps2-fresh\mecha\refs_sheets\<vehicle>_red\)
   for top.png:            sprite_top.png (shape, parts, colours) + style.png (finish)   = 2 files
   for front.png:          the finished top.png + style.png                              = 2 files
   for left, right, back:  the finished top.png + the finished front.png + style.png     = 3 files
   sprite_top.png is a tiny sprite blown up, so it is blurry: use it for shape, never for finish.
 STEP 1  top.png, 3072 x 3072, looking straight down, front at the TOP, vehicle about 84% of the
   image height. Smooth render as above. Save top_overlay.png (sprite at 50% over it).
 STEP 2  front.png, left.png, right.png, back.png rendered new, consistent with top.png: same width
   and length, every part at the same place along the length and across the width, left and right
   mirror images, same height and ground line (bottom 8% from the bottom edge), camera at half the
   vehicle's height looking straight at it, pure white background, no shadow, soft even light,
   same image size as now.
 STEP 3  run, and fix until it ends with OK:
   python -I C:\Users\njmei\Documents\ps2-fresh\mecha\tools\check_width.py <views folder> <sprite png>
   python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py <views folder>
   check_width now also measures "pixel-grid fit": under 0.95 means the picture is made of giant
   sprite pixels.
 STEP 4  BLUE: a COLOUR-ONLY recolour (edit or code) of the accepted red images (all five, including top.png) into the
   matching _blue folder (same names with _red -> _blue). Change only colours, nothing else; shapes
   stay the same. Run both checks on the blue folder too (same sprite png).

TEAM COLOURS, exactly: RED main #FF0000, shading #B60000 / #6D0000, highlights orange #FF6D00.
BLUE main #0000FF (pure deep blue: not sky blue, not violet), shading #0000B6 / #00006D,
highlights light blue #006DFF. Yellow #FFFF00 stripes, greys #6D6D48 / #B6B691. Dark parts dark
grey, never black (the blue jet back.png was 41% near-black last time).

JOB 2. MAPS 1 TO 7: REPAINT THEM (after job 1)
 map1_vulkan, map2_loch, map3_strand, map4_stadt, map5_eisfrei, map6_waldung, map7_oase.
 WRONG NOW: nearly all pieces are the old pixels enlarged and filtered. Up close they are noisy
 speckle, not terrain. map0_abgrund was really repainted: leave it alone and use it as the guide.
 WANTED: smooth, high-definition painted terrain, as if the place were painted or photographed from
 straight above and the original were a tiny, low-resolution picture of it.
 - The speckle in the original only stands for a material. Do not copy or sharpen the dots. Paint
   the material: lava = glowing molten flow with dark crust; volcanic rock = ridges and cracks;
   water = soft ripples and shallows; sand = fine grain and gentle ripples; snow and ice = smooth
   drifts and facets; grass and forest = clumps, leaves and tree crowns; dirt = earth and stones;
   city = clean metal panels, pipes, roads and lights with crisp straight edges.
 - Coastlines, cliffs, riverbanks and tree edges: smooth natural curves, no pixel steps.
 - KEEP every shape where it is: coasts, rivers, cliffs, roads, rocks, trees, buildings, bases.
   Same size, same place, same average colours. Nothing added, nothing left out.
 - Straight down, flat even light, no perspective, no border, no text.
 - No filters, upscalers or sharpening: every piece is a NEW image made from its own original.
 Paths, for each piece r0c0 ... r3c3:
   Original (576 x 576):   C:\Users\njmei\Documents\ps2-fresh\mecha\maps\pieces\<map>\r<r>c<c>.png
   Output (2304 x 2304):   C:\Users\njmei\Documents\ps2-fresh\mecha\maps_hd\pieces\<map>\r<r>c<c>.png
   Quality guide:          C:\Users\njmei\Documents\ps2-fresh\mecha\maps_hd\pieces\map0_abgrund\r1c1.png
 ATTACH: the original, the quality guide, and the finished left and upper neighbour pieces = 2 to 4
 files. Pieces overlap their
 neighbours by 32 px in the original (128 px in the output): the overlap must match.
 FIRST make only map1_vulkan r0c0 and show it. Wait for the user's OK before making the rest.
 After each map, run and fix until ALL OK, then stitch:
   python -I C:\Users\njmei\Documents\ps2-fresh\mecha\tools\check_map_pieces.py <map>
   python -I C:\Users\njmei\Documents\ps2-fresh\mecha\tools\hz_map_pieces.py stitch C:\Users\njmei\Documents\ps2-fresh\mecha\maps_hd\pieces C:\Users\njmei\Documents\ps2-fresh\mecha\maps_hd
 The check now also measures "enlargement": above 0.90 means the old pixels were only enlarged. If
 a properly repainted piece still fails, say so; do not move shapes or add noise to pass.
 Then look at maps_hd\<map>.png next to maps\<map>.png: no seams, nothing moved.

When done, add a line per vehicle and per map to C:\Users\njmei\Documents\ps2-fresh\mecha\progress.md with the
pasted check results.
```
