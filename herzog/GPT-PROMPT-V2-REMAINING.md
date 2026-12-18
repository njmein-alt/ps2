# Prompt for the remaining v2 views (paste into ChatGPT)

```
Continue the four-view job in C:\Users\njmei\Documents\ps2-fresh\herzog\. Read GPT-HANDOFF-SPRITES.md
in that folder first (it was updated: no transport model, bases and scenery added).

STYLE: match the accepted v2 views exactly. Use these as the style reference and look at them
before each object:
  views_v2\units\06_amr51d_armored_car_red\   (vehicle style and framing)
  views_v2\commander\02_commander_jet_blue\    (blue repaint style)
  views_v2\units\05_fwa_motorcycle_red\
Bright, clean, saturated game-art 3D render: crisp painted armour panels, bevelled edges, bolts,
small yellow stripes, light grey metal parts, no dirt, no rust, no camouflage, no photo realism.
Do NOT use the older views in views\ as a style guide.

MAKE THESE, in this order. Red first; then blue as a repaint of the accepted red views (same
sculpt, same framing, pixel-matched shape; only team colours change: red #FF0000 -> blue #0000FF,
dark red -> dark blue, orange -> light blue #006DFF, sensor blue -> red; yellow, cyan, greys,
black, white unchanged).

 1. 06_amr51d_armored_car_blue   repaint of the accepted red one only.
 2. 07_tax52_tank                tracked hull with grey tracks, a round turret in the middle with one
                                 long barrel pointing forward. Use heading*_hull and heading*_turret
                                 for the two parts and menu_picture.png for the side profile.
 3. 08_sam42                     tracked launcher, two pairs of big grey/white missile tubes lying
                                 along its length (NOT raised), team-colour hull, small cab at front.
 4. 09_st57u_boat                armed catamaran gunboat, NOT a hovercraft: two long narrow grey/
                                 white hulls (pontoons) side by side, a team-colour deck and cabin
                                 between them, a curved grey rail at the bow, a turret with one long
                                 barrel. Sits low in the water; no skirt, no air cushion.
 5. 10_supply_truck              white and light-grey cargo body, team-colour cab at the front with
                                 lights, big wheels. Futuristic and clean, not a real army truck.
 6. 11_gmr34a_cannon             round team-colour base on a low mount, two long light-grey barrels
                                 side by side pointing forward.
 7. 12_home_base (refs\bases\)   square fortress, low and wide (height about a third of the width):
                                 four round armoured domes with slit windows at the corners, a
                                 central core with a glowing gem, pipe machinery between them, a ramp
                                 in the middle of each side. Grey-brown metal. Red: red/orange lights
                                 and a yellow core. Blue: cyan lights and a green core. The refs are
                                 straight top-down map art; model the building only, not the ground.
 8. 13_minor_base (refs\bases\)  smaller square bunker: central dome with a glass window, two dark
                                 slots either side, machinery round it, a coloured light bar at each
                                 corner (red: red/orange; blue: cyan-blue). Low, grey-brown metal.

Sprites are in refs\units\<id>_red|blue\ (refs\bases\ for 12 and 13). The game is seen from above,
so the sprites are top-down: heading0 points up (front at the top), heading4 points right.

FOR EACH VIEW use this prompt:
  The attached images are the original sprites for [NAME]: [DESCRIPTION from the list above]. They
  are top-down views from a video game, enlarged. [menu_picture.png, if attached, is a 3/4 side
  view.] [If a render is attached first: it is the accepted front view of the same model; match it
  exactly.]
  Create a studio product render of a high-quality, detailed 3D model of this object, seen from the
  [FRONT / LEFT SIDE / RIGHT SIDE / BACK], in the style of the attached reference views.
  Match the sprites: the same shape seen from above, the same parts in the same places, the same
  proportions and the same colours. Nothing added or removed.
  Soft, bright, even light from all around; dark parts show as dark grey with detail, never black.
  Pure white background, no floor, no shadow. Camera exactly [in front of / left of / right of /
  behind] the object at half its height, looking straight at it, long lens, not looking down onto
  the top. The LEFT SIDE view faces image-left, the RIGHT SIDE view faces image-right.
  3072 x 2560 landscape. Bottom of the object 8% from the bottom edge. White space on every side,
  nothing touching an edge. Sharp everywhere. One single view per image, no grids, no extra views.

KEEP THE FOUR VIEWS MATCHING:
- Make the SIDE view first for long vehicles (about 8% margin left and right), then front and back
  at exactly that scale (narrower, more white round them). Same height in pixels and same ground
  line in all four.
- Same parts, same turret and gun direction (forward), same colours in all four.
- Everything that is held or mounted stays in the same place in every view.

SAVE each accepted view at once to
  views_v2\units\<id>_red|blue\front.png, left.png, right.png, back.png
  (views_v2\bases\<id>_red|blue\ for 12 and 13). Do not touch views\ or views_v2\commander\.

CHECK each folder, and redo any view it flags:
  python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py <folder>
Then check by eye, because the checker cannot see these: a top view instead of a side view, a grid
of small views, a gun or barrel in a different place between views, the left view not facing left.
```
