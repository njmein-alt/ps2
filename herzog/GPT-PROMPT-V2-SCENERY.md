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

# Part 2: the 8 maps at maximum resolution (paste after the scenery, or on its own)

```
Remake the 8 game maps at the highest resolution you can, to get rid of the pixelation, keeping
everything exactly where it is. Everything is in C:\Users\njmei\Documents\ps2-fresh\herzog\.

The maps: maps\map0_abgrund.png ... maps\map7_oase.png, 2048 x 2048 each, seen straight down from
above. Target: 8192 x 8192 per map (4x), crisp and detailed, no visible pixels.

Because one image cannot hold that much detail, each map is already cut into 16 overlapping
pieces: maps\pieces\<map>\r0c0.png ... r3c3.png (576 x 576 each; row r, column c). For each piece:
- Repaint it at 4x: output exactly 2304 x 2304, the whole piece, nothing cropped or added.
- Keep EVERY shape exactly in place: coastlines, rivers, cliffs, roads, lava, trees, rocks,
  buildings, bases and their lights. Same layout, same colours; only the detail improves.
  Pixel steps become smooth curves and real texture: grass blades and clumps, sand grains,
  snow drifts, rock cracks, lava glow pattern, water ripples, metal panels and pipes, wood planks.
- Seen straight down, flat even light, no shadows added, no perspective, no vignette, no border,
  no text. Keep the edges of the piece matching its neighbours (the pieces overlap by 32 px at 1x).
- Same style for all 16 pieces of one map (do them in order r0c0, r0c1, ... r3c3, and attach the
  previous finished piece as the style guide for the next).
Save each to maps_hd\pieces\<map>\r<r>c<c>.png (make the folders).

When all 16 pieces of a map are saved, join them (it blends the overlaps):
  python -I C:\Users\njmei\Documents\ps2-fresh\herzog\tools\hz_map_pieces.py stitch C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd\pieces C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd
That writes maps_hd\<map>.png at 8192 x 8192. Look at it: no seams, nothing moved compared with
maps\<map>.png. Redo any piece with a seam or a moved shape, then stitch again.
Start with map0_abgrund; show it before doing the other 7.
```
