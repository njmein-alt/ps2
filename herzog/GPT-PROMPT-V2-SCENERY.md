# Prompt for the v2 scenery views (paste into ChatGPT)

```
Make four views (front, left, right, back) of 7 scenery objects for 3D reconstruction in Tripo.
Everything is in C:\Users\njmei\Documents\ps2-fresh\herzog\.

REFERENCES: refs\scenery\<id>\<name>.png. Each is a piece cut from a video game's map, 4x enlarged,
seen STRAIGHT DOWN from above, with some ground round it. Use it for the outline seen from above,
the layout of parts and the colours. Model ONLY the object, not the surrounding ground (except where
noted). Design the sides so they agree with the top view.

STYLE: the same as the accepted v2 views; look at these first:
  views_v2\units\07_tax52_tank_red\   views_v2\bases\12_home_base_red\
Bright, clean, saturated game-art 3D render: crisp shapes, readable detail, no photo realism,
no dirt or grime. One colour version only (no red/blue team versions).

THE OBJECTS (save to views_v2\scenery\<id>\front.png, left.png, right.png, back.png):
14_tree_oase           a round leafy tree: thick short brown trunk, a full rounded crown of bright
                       green leaf clumps with lighter green highlights. Portrait 2560 x 3072.
15_snow_tree_eisfrei   a round bush or small tree covered in snow: white snow caps over dark
                       brown-black branches that show through, a little light-grey shading.
                       Portrait 2560 x 3072.
16_crater_vulkan       a volcanic crater on a square patch of dark red rock: a raised, rough ring of
                       dark red/maroon rock with a dark inner rim, round a pool of glowing orange and
                       yellow lava with a few dark crusts. Include the square rock base (about 4 x 4
                       times the ring's wall height wide). Lava is the only bright part; keep it
                       evenly lit, no glow effects. Landscape 3072 x 2560.
17_bridge_abgrund      a wooden plank bridge: dark brown planks laid across, two grey metal rails
                       running its length, short sturdy end posts. Model the bridge only, as if
                       lifted out of the chasm (no cliffs, no ground). Landscape 3072 x 2560;
                       front/back look along the bridge, left/right show its full length.
18_boulders_waldung    a cluster of about 8 round brown boulders with soft light highlights, sitting
                       on a small flat patch of dark-brown earth with a little green moss. Landscape
                       3072 x 2560.
19_coil_building_stadt a city building: two big rounded-rectangle blocks with nested, ribbed rings on
                       top (grey and dark blue with thin cyan lines), joined in the middle by a flat
                       grey bridge section with railings, on a low brown base. Landscape 3072 x 2560.
20_pipe_hall_stadt     a long low city building: rows of ribbed grey/blue pipes and small domes on
                       both sides of a long, flat grey central walkway that runs its full length,
                       brown base. Landscape 3072 x 2560; left/right show the full length.

FOR EACH VIEW use this prompt:
  The attached image is a straight top-down view, from a video game map, of [DESCRIPTION above].
  [If renders are attached first: they are accepted views of the same model; match them exactly.]
  Create a studio product render of a high-quality, detailed 3D model of this object, seen from
  the [FRONT / LEFT SIDE / RIGHT SIDE / BACK], in the style of the attached reference views.
  Match the reference's outline from above, layout of parts and colours. Nothing added.
  Soft, bright, even light from all around; dark parts show as dark grey/brown with detail, never
  black. Pure white background, no floor, no shadow. Camera exactly [in front of / left of /
  right of / behind] the object at half its height, looking straight at it, long lens, not looking
  down onto the top. Bottom of the object 8% from the bottom edge. White space on every side,
  nothing touching an edge. Sharp everywhere. One single view per image: no grids, no extra views.

KEEP THE FOUR VIEWS MATCHING:
- Make the widest view first (for long objects, the LEFT side, about 8% margin left and right);
  then the other three at exactly that scale: same height in pixels and same ground line.
- Same parts, same colours, same image size in all four.
- "Front" is the top of the reference image; "left" is the reference's left side.

CHECK each folder and redo any view it flags:
  python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py <folder>
Then look at all four side by side (the checker cannot see a top view or a grid of small views).
Do not touch views_v2\commander, units or bases.
```
