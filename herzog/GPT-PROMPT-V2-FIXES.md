# Prompt for the v2 fixes (paste into ChatGPT)

```
Fix the views below in C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\. Read
GPT-HANDOFF-SPRITES.md in herzog\ first if you need the colours or the rules.

RULES FOR EVERY FIX
- Redo only the views named. Use the object's other, accepted views of the same object as the guide
  (attach them), and match them exactly: same model, parts, colours, style, image size, scale,
  height in pixels and ground line. Keep the same bright, clean game-art 3D style.
- One single view per image. No grids, no two pictures side by side, no extra small views.
- Side views are true side views: camera level, at half the object's height, looking straight at
  its side. Not from above. LEFT faces image-left, RIGHT faces image-right.
- Pure white background, no shadow, soft even light, dark parts dark grey not black.
- Red first. Then make the blue one as an exact repaint of the fixed red view (red #FF0000 -> blue
  #0000FF, dark red -> dark blue, orange #FF6D00 -> light blue #006DFF, small blue sensors -> red;
  yellow, cyan, greys, black, white unchanged).
- Overwrite the file in place (same name, same folder). Touch nothing else.

THE FIXES
1. commander\01_commander_mech_red, then _blue: redo LEFT and RIGHT.
   The gun hangs straight down along the robot's RIGHT leg, held in the right hand, barrel at the
   ground, exactly as in front.png and back.png. Nothing held forward.
   LEFT view: the gun is on the far side, mostly hidden behind the right leg; only the edge of the
   barrel and its blue band show. RIGHT view: the gun is on the near side, fully visible beside
   the leg. 2560 x 3072, top of the antenna 8% from the top, feet 8% from the bottom.

2. units\04_infantry_red, then _blue: redo LEFT and RIGHT.
   The soldier holds the rifle upright at their right side, muzzle up, not aiming, exactly as in
   front.png and back.png. LEFT view: the rifle is on the far side, mostly hidden; only the muzzle
   shows above the shoulder. RIGHT view: the rifle is on the near side, fully visible, upright.
   Arms as in the front view. 2560 x 3072, head 8% from the top, feet 8% from the bottom.

3. commander\02_commander_jet_red: redo RIGHT only.
   It is a top view now. Make the exact mirror of left.png, nose pointing image-right, wings seen
   edge-on as thin shapes. Same size and position as left.png. (Blue is fine; don't touch it.)

4. units\05_fwa_motorcycle_blue: redo FRONT only.
   It is a 2x2 grid of small views now. Make one front view: the blue repaint of
   05_fwa_motorcycle_red\front.png, same size and position. (Red is fine.)

5. units\08_sam42_red, then _blue: redo FRONT only.
   The side and back views show the missile tubes as TWO STACKED ROWS on each side (two tubes on
   top of two). The front must show the same: on each side of the cab, two round tube ends one above
   the other, so four tube ends in a 2 x 2 block on each side. Same height as the side views.

6. units\09_st57u_boat_red, then _blue: redo ALL FOUR views.
   It is a hovercraft now; it must be an armed CATAMARAN GUNBOAT (see the sprites in
   refs\units\09_st57u_boat_red\): two long, narrow grey/white hulls (pontoons) side by side,
   running the full length, pointed at the bow; a team-colour deck and a low cabin between them
   with yellow stripes; a curved light-grey rail across the bow joining the hulls; a round turret
   with one long grey barrel pointing forward and a blue sensor. No skirt, no air cushion, no
   rubber ring. Flat bottom, sits low (no water shown). Use the accepted tank views
   (units\07_tax52_tank_red\) as the style and framing guide. 3072 x 2560. Make LEFT first (about
   8% margin left and right, bottom 8% from the bottom edge), then front, right and back at exactly
   that scale, same height in pixels, same ground line.

7. bases\12_home_base_red, then _blue: redo RIGHT only.
   The building is square and the same on all four sides. The right view must look like front.png,
   left.png and back.png: two round armoured domes with slit windows, the core with the glowing gem
   between them, the ramp in the middle. Same width, height and ground line as left.png.

8. bases\13_minor_base_red, then _blue: redo LEFT only.
   It is two small pictures side by side now. Make ONE view of the bunker from its left side,
   matching front.png, right.png and back.png: the central glass dome on top, the machinery, a
   coloured light bar at each corner. Same width, height and ground line as right.png.

CHECK each fixed folder and redo any view it flags:
  python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py <folder>
Then look at all four views side by side: the checker cannot see a top view, a grid, or a gun or
part in a different place between views.
```
