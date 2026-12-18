# Fixes, round 4 (paste into ChatGPT): smooth vehicles, not pixel art

```
One job in C:\Users\njmei\Documents\ps2-fresh\herzog\. Every file you need is listed with its full
path. Overwrite views in place (same file name). Do not touch anything not listed.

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
QUALITY GUIDE: the OLD views you made in the first round, saved here:
  C:\Users\njmei\Documents\ps2-fresh\herzog\refs_style\<vehicle>_red\front.png, left.png, right.png, back.png
Match THAT rendering quality and finish (smooth HD render, clean shading, sharp detail). Attach the
vehicle's refs_style folder every time. Only their proportions were wrong (too narrow): keep their
look, use the new widths. Stripes are smooth painted bands that follow the body, not blocks.

NO SHORTCUTS (caught before, and the checks catch them): enlarging the sprite, stretching or
repainting the old views, reporting OK without running the check. The old views are a guide for
where parts go, but every view is rendered NEW. One vehicle at a time. Paste the real check output.

THE 8 VEHICLES (views folder, then sprite; attach the sprite's whole folder, all headingN / frameN
images and menu_picture.png if there)
 1 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\commander\02_commander_jet_red
   C:\Users\njmei\Documents\ps2-fresh\herzog\refs\commander\02_commander_jet_red\frame48.png
 2 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\05_fwa_motorcycle_red
   C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\05_fwa_motorcycle_red\heading0.png
   (its four side views are fine; redo top.png only)
 3 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\06_amr51d_armored_car_red
   C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\06_amr51d_armored_car_red\heading0.png
 4 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\07_tax52_tank_red
   C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\07_tax52_tank_red\heading0_hull.png
 5 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\08_sam42_red
   C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\08_sam42_red\heading0.png
 6 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\09_st57u_boat_red
   C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\09_st57u_boat_red\heading0_hull.png
 7 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\10_supply_truck_red
   C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\10_supply_truck_red\heading0.png
 8 C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\units\11_gmr34a_cannon_red
   C:\Users\njmei\Documents\ps2-fresh\herzog\refs\units\11_gmr34a_cannon_red\heading0.png

FOR EACH VEHICLE (red first)
 STEP 1  top.png, 3072 x 3072, looking straight down, front at the TOP, vehicle about 84% of the
   image height. Smooth render as above. Save top_overlay.png (sprite at 50% over it).
 STEP 2  front.png, left.png, right.png, back.png rendered new, consistent with top.png: same width
   and length, every part at the same place along the length and across the width, left and right
   mirror images, same height and ground line (bottom 8% from the bottom edge), camera at half the
   vehicle's height looking straight at it, pure white background, no shadow, soft even light,
   same image size as now.
 STEP 3  run, and fix until it ends with OK:
   python -I C:\Users\njmei\Documents\ps2-fresh\herzog\tools\check_width.py <views folder> <sprite png>
   python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py <views folder>
   check_width now also measures "pixel-grid fit": under 0.95 means the picture is made of giant
   sprite pixels.
 STEP 4  BLUE: a COLOUR-ONLY edit of the accepted red images (all five, including top.png) into the
   matching _blue folder (same names with _red -> _blue). Change only colours, nothing else; shapes
   stay pixel-identical. Run both checks on the blue folder too (same sprite png).

TEAM COLOURS, exactly: RED main #FF0000, shading #B60000 / #6D0000, highlights orange #FF6D00.
BLUE main #0000FF (pure deep blue: not sky blue, not violet), shading #0000B6 / #00006D,
highlights light blue #006DFF. Yellow #FFFF00 stripes, greys #6D6D48 / #B6B691. Dark parts dark
grey, never black (the blue jet back.png was 41% near-black last time).

When done, add a line per vehicle to C:\Users\njmei\Documents\ps2-fresh\herzog\progress.md with the
pasted check results.
```
