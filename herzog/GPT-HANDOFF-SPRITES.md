# Four views for Tripo from the original sprites (handoff for ChatGPT)

## Goal
For each object below, make four studio renders (front, left side, right side, back) of a
**high-quality 3D model of that object**. The model must match the original game sprite's **shape and
colours**: the same design and colour scheme, with real detail added (armour panels, bolts, vents,
hatches, tracks, tyres, glass, wear). The four views go into Tripo's multiview image-to-3D, so they must
agree with each other exactly.

## Folders
Everything is in `C:\Users\njmei\Documents\ps2-fresh\herzog\`.
- Sprites for each object (the references): `C:\Users\njmei\Documents\ps2-fresh\herzog\refs\<group>\<id>\`
  (groups `commander`, `units`, `bases`, `scenery`). These are the game's own sprites (8x enlarged,
  transparent background) and pieces cut from its map art (4x enlarged).
- Whole maps, for context: `C:\Users\njmei\Documents\ps2-fresh\herzog\maps\`.
- Object names and descriptions: `C:\Users\njmei\Documents\ps2-fresh\herzog\objects.csv`.
- Save the new views to `C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\<group>\<id>\` as
  `front.png`, `left.png`, `right.png`, `back.png` (make the folder if it is missing).
  Do not overwrite `herzog\views\` (the older set).

## Reading the sprites
The game is seen from above, so every sprite is a **top-down view** (a little tilted, so some of the sides
show). Use them for the outline seen from above, the layout of parts and the colours. Design the sides,
front and back so they agree with that top view.
- `heading0.png`: the object pointing **up** the image (its front is at the top). `heading4.png`: pointing
  right (its front is at the right). `heading1-3`: the angles between. `sheet.png`: all of them.
- `menu_picture.png` (infantry, motorcycle, tank, boat only): the build-menu picture, a 3/4 view from
  the side. Best guide to the side profile.
- Tank and boat: `_hull` and `_turret` files show the two parts separately; the turret turns on the hull.
- Commander mech (`frame00-47`): the robot seen from above at an angle, facing 8 ways, firing and walking.
  `frame00` faces up (back towards the camera), `frame04` faces right, `frame08` faces down (towards the
  camera). `all_frames.png` is every frame. The black blob under the feet is a shadow: leave it out.
- Commander jet (`frame48-62`): the same commander as a jet. 48 points up, 52 right.
  No separate transport model: in the game the jet picks up any unit and carries it beneath, so the
  game will hang the unit's own model under the jet model. Give the jet a small clamp or hook under
  its belly for this.
- Bases and scenery (`refs\bases`, `refs\scenery`): cut from the map art, seen **straight down** from
  above, with some ground round them. Model only the object, not the ground. The same base appears in
  three maps' colour schemes: use them together for the shape; for colour, use the grey-brown metal of
  the `map0_abgrund` picture, with the team lights described below.

## Colours (exact, from the game's palettes)
Each object comes in a red team and a blue team version. Same sculpt, only the team colours change.
Make the **red** version first; then make the blue one as a repaint of the accepted red views.

| Use | Red team | Blue team |
|---|---|---|
| Main armour | red `#FF0000` | blue `#0000FF` |
| Darker armour | dark red `#B60000`, `#6D0000` | mid blue `#0000B6`, dark blue `#00006D` |
| Highlights | orange `#FF6D00` | light blue `#006DFF` |
| Stripes and lights | yellow `#FFFF00` | yellow `#FFFF00` |
| Glass, sensors | cyan `#00FFFF`, blue `#0000FF` | cyan `#00FFFF`, red `#FF0000` |
| Metal, tracks, barrels | olive grey `#6D6D48`, light grey `#B6B691`, white `#FFFFFF` | the same |
| Darkest parts | `#242424`-`#000000` | the same |

Keep these hues (bright, saturated, as in the game). Real materials are fine: painted metal, rubber,
glass, but the colours must read as these.

## How to run it
For each object, one view per request, in this order: front, left, right, back.
1. **Front:** attach all the PNG files in the object's `refs` folder (for the mech, `all_frames.png` and
   frames 00, 04, 08). Paste the prompt below with the name and description from `objects.csv`.
2. **Left, right, back:** attach the accepted front view first, then the sprites again.
3. Save each accepted image at once to its path in `views_v2`.
4. Blue version: attach the four accepted red views and the blue sprites; ask for the same model,
   repainted with the blue team colours only.

## Prompt (one per view)

```
The attached images are the original sprites for [NAME]: [DESCRIPTION]. The sprites are
top-down views from a video game, enlarged. heading0 points up
(front at the top), heading4 points right. [If a menu_picture is attached: it is a 3/4 side view.]
(If a render is attached first: it is the accepted front view of the same model; match it exactly.)

Create a studio product render of a high-quality, detailed 3D model of this [vehicle / robot / soldier],
seen from the [FRONT / LEFT SIDE / RIGHT SIDE / BACK].

Match the sprites:
- the same shape seen from above, the same parts in the same places (wheels or tracks, turret, barrels,
  missile tubes, cab, cargo, cockpit, antenna), the same proportions
- the same colours: [RED TEAM: red #FF0000 armour, dark red #B60000 shading, orange #FF6D00 highlights,
  yellow #FFFF00 stripes, grey #6D6D48 / #B6B691 metal]; nothing recoloured, nothing added or removed
- add real detail: armour panels and seams, bolts, vents, hatches, tread links, tyre tread, glass,
  light wear; a solid, believable military machine in the game's bright colour scheme

Photography (this is for 3D reconstruction):
- soft, bright, even light from all around; every part readable, dark metal shows as dark grey with
  visible detail, never black; no strong shadows, no glow, no special effects
- plain pure white background; no floor, no ground shadow, no vignette
- camera exactly [in front of / to the left of / to the right of / behind] the model at half its
  height, looking straight at it (orthographic-style, long lens, not looking down onto the top)
- the LEFT SIDE view faces image-left; the RIGHT SIDE view faces image-right
- the whole model in frame, centred, white space on every side, nothing touching an edge

Output: 3072 x 2560 landscape (vehicles, jet) or 2560 x 3072 portrait (mech, soldier). Sharp everywhere.
```

## Keep the four views matching (most important)
Tripo combines the four views, so:
- **Same scale in all four.** For a long vehicle, frame the SIDE view first (about 8% margin left and
  right), then make the front and back at exactly that scale: they will be narrower, with more white
  round them. The model's height in pixels and its ground line must be the same in all four images.
- Same image size for all four views of one object.
- Same parts, same turret and gun direction (pointing forward), same colours in all four.

## Checking a result
By eye: same shape and colours as the sprites; left view faces left; red and blue match.
Then run the checker on the folder (Python with Pillow and numpy):
```
python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\<group>\<id>
```
`feet` (bottom of the model) must be the same in all four views, and `top` too (within about 0.02).
Nothing may touch an edge (top 0.000 or feet 0.999). Redo any view it flags.

## Objects
Commander (`refs\commander\`): 01_commander_mech, 02_commander_jet. (03_commander_transport: skip, see above.)
Units (`refs\units\`): 04_infantry, 05_fwa_motorcycle, 06_amr51d_armored_car, 07_tax52_tank, 08_sam42,
09_st57u_boat, 10_supply_truck, 11_gmr34a_cannon. Each `_red` and `_blue`.
What the sprites show (check against them):
- **01 mech:** stocky humanoid robot, big shoulders, team-colour armour with yellow stripes, rifle, antenna.
- **02 jet:** delta-wing jet with tail fins, team colours with orange/yellow stripes, blue/cyan canopy and nose.
- **04 infantry:** armoured soldier with a long rifle, cyan visor (see `menu_picture.png`).
- **05 motorcycle:** armoured rider on a heavy motorcycle (see `menu_picture.png`).
- **06 armoured car:** boxy, almost square from above, four big wheels at the corners, small gun on top.
- **07 tank:** tracked hull, grey tracks, round turret in the middle with one long barrel.
- **08 SAM-42:** tracked launcher with two pairs of big grey/white missile tubes along its length.
- **09 boat:** armed catamaran gunboat (NOT a hovercraft): two long narrow grey/white hulls
  (pontoons) side by side, a team-colour deck and cabin between them, a curved grey rail at the bow,
  a turret with one long barrel. Sits low in the water; no skirt, no air cushion.
- **10 supply truck:** white and grey cargo body, team-colour cab at the front and lights.
- **11 GMR-34A cannon:** round team-colour base with two long grey barrels pointing forward.
Bases (`refs\bases\`): 12_home_base, 13_minor_base, each `_red` and `_blue`.
- **12 home base (HQ):** a big square fortress, 5 x 5 map blocks: four round armoured domes with
  slit windows at the corners, a central core with a glowing gem, pipe-covered machinery between them,
  ramps on all four sides. Low and wide (about a third as tall as it is wide). Grey-brown metal; red
  team: red/orange lights and a yellow core; blue team: cyan/blue lights and a green core.
- **13 minor base (outpost):** a smaller square bunker, 3 x 3 blocks: a central dome with a glass
  window, two dark slots either side, machinery round it, a coloured light bar at each corner. Red team:
  red/orange corner lights; blue team: cyan-blue corner lights.

Scenery (`refs\scenery\`), one colour only (no team versions), optional, after the rest:
- **14 tree:** a round leafy tree, bright green crown (oasis map).
- **15 snow tree:** a round bush or small tree covered in snow, dark branches showing.
- **16 crater:** a volcanic crater: a raised ring of dark red rock round a pool of glowing orange lava.
  Square base, about 4 x 4 blocks.
- **17 bridge:** a wooden plank bridge with two grey rails, spanning a chasm (model the bridge only).
- **18 boulders:** a cluster of round brown boulders (model about 8 of them on a flat patch).
- **19 coil building:** a city building: two big rounded blocks with nested ribbed rings on top,
  joined by a flat grey bridge section (city map).
- **20 pipe hall:** a long city building: rows of ribbed pipes and domes either side of a long grey
  central walkway (city map).
For scenery and bases use the folder name as the id, e.g. `views_v2\scenery\14_tree_oase\`.
