# Herzog Zwei: fix the remaining four-view sets for Tripo (handoff for ChatGPT)

## Folder
Everything is in `C:\Users\njmei\Documents\ps2-fresh\herzog\`.
- Current views: `C:\Users\njmei\Documents\ps2-fresh\herzog\views\<group>\<id>\front.png`, `left.png`, `right.png`, `back.png`
  (groups: `commander`, `units`, `bases`). The object list with descriptions is `objects.csv`.
- Overwrite the fixed view in the same place with the same file name.
- Already made into 3D models (do NOT redo): mech, infantry, motorcycle and cannon, red and blue.
  They are in `C:\Users\njmei\Documents\ps2-fresh\herzog\models\`.

## What is wrong
The 18 remaining sets were checked with `check_views.py`. Tripo needs the four views of one object to show it
at the **same scale**: one pixel must be the same real size in every view. These sets break that rule, and some
are cut off at the frame edge or shot from too high.

| Object (red and blue unless named) | Folder | Fix |
|---|---|---|
| 02 commander jet | `views\commander\02_commander_jet_*` | Blue back: nose/tail cut at the top edge, redo. Both: grey haze round the plane, background must be pure white. Keep the plane's underside on the same line in all four. |
| 03 commander transport | `views\commander\03_commander_transport_*` | Blue front and blue left: tank touches the bottom edge (and the front touches the left edge), redo with margin. Red back: cut at the top and right edges, redo. Both: grey haze. |
| 06 armoured car | `views\units\06_amr51d_armored_car_*` | Left and right are drawn smaller than front and back. Front and back are shot slightly from above: camera at mid height. |
| 07 tank | `views\units\07_tax52_tank_*` | Left and right are about half the scale of front and back. |
| 08 SAM-42 | `views\units\08_sam42_blue` | Blue left: missile tubes cut at the top edge, redo. (Red SAM is fine.) |
| 09 boat | `views\units\09_st57u_boat_*` | Front and back are shot from above (whole deck visible): redo at eye level. Left and right are smaller than front and back. |
| 10 supply truck | `views\units\10_supply_truck_*` | Left and right are smaller than front and back. Blue right: wheels touch the bottom edge. |
| 12 home base | `views\bases\12_home_base_*` | The four views are at different scales (roof and base lines differ). Redo all four at one scale. |
| 13 minor base | `views\bases\13_minor_base_*` | Same as the home base. |

**Lighting (all sets, worst on blue):** 20-45% of each figure is near-black. Tripo loses detail in black areas.
Use soft, bright, even light so dark metal reads as dark grey with visible panel lines, not black.

## How to get the same scale for long vehicles
The side view of a long vehicle is much wider than its front view. Fit the **side view** to the frame first
(about 8% margin left and right), then make the front and back views at **exactly that scale**: the front and
back will be narrower with more white space round them. Do NOT enlarge the front to fill the frame.
Check: the vehicle's height in pixels (ground to roof) must be the same in all four images, and the ground line
must be at the same height in all four.

## How to run it
Make the red version first, then the blue as a repaint of the accepted red views (same as before).
For each view to fix, one request:
1. Attach the object's views that are already correct (for scale and design), then the view being replaced.
2. Paste the prompt below with the gaps filled.
3. Save the accepted image over the old file straight away.

## Prompt (one per view)

```
The attached images are four-view studio renders of [NAME] from Herzog Zwei: [DESCRIPTION from objects.csv].
The first images are accepted views of the same object; match their design, colours and details exactly.

Make a new [FRONT / LEFT SIDE / RIGHT SIDE / BACK] view of exactly the same object.
- Same design, colours, proportions and details as the accepted views; nothing added, removed or redesigned.
- Same SCALE as the accepted views: the object's height in pixels from ground to roof is [N] px, and its
  ground line is [M] px from the top of the image. Same image size: [W] x [H].
- Camera exactly [in front of / to the left of / to the right of / behind] the object at half its height,
  looking straight at it (orthographic-style, long lens, no looking down onto the top).
- For the LEFT SIDE view the object faces image-left; for the RIGHT SIDE view it faces image-right.
- The whole object in frame with white space on every side; nothing touching an edge.
- Soft, bright, even light from all around; dark metal shows as dark grey with readable detail, never black;
  no strong shadows, no glow, no haze.
- Plain pure white background, no floor, no ground shadow, no vignette.
- Sharp and in focus everywhere.
```

To get [N], [M], [W] and [H]: open an accepted view of the same object and read the height of the object in
pixels and where its bottom is. If no view of an object is correct yet (home base, minor base), pick the side
view as the reference and match the others to it.

## Checking a result
Run the checker on the object's folder (needs Python with Pillow and numpy):
```
python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py C:\Users\njmei\Documents\ps2-fresh\herzog\views\<group>\<id>
```
It prints for each view `top` and `feet` (top and bottom of the object, as a fraction of the image height).
For a matched set, `feet` is the same in all four views, and `top` too (within about 0.02).
A dark-pixel warning on dark armour is acceptable only if the panel detail is still visible by eye.
Also check by eye: same details in all four views, left view faces left, red and blue match.

## Object list still to do
02_commander_jet, 03_commander_transport, 06_amr51d_armored_car, 07_tax52_tank, 08_sam42 (blue left only),
09_st57u_boat, 10_supply_truck, 12_home_base, 13_minor_base, each red and blue.
08_sam42_red is ready for Tripo as it is.
