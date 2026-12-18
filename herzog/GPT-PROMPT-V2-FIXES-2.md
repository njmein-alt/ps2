# Fixes, round 2 (paste into ChatGPT)

```
Two things to do in C:\Users\njmei\Documents\ps2-fresh\herzog\.

1. SNOW TREE: views_v2\scenery\15_snow_tree_eisfrei\ - redo LEFT and RIGHT.
   The bush is round, so it must look the same from every side. Now the front and back are wide and
   round but the left and right are narrow and tall. Make left and right as wide, as tall and as
   round as front.png, same snow caps, same dark branches, same ground line and image size
   (2560 x 3072). Attach front.png and back.png as the guide. Keep the light even and bright (dark
   branches dark brown, not black). Overwrite left.png and right.png only.
   Check: python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\scenery\15_snow_tree_eisfrei

2. HD MAPS: map0_abgrund is accepted (no seams, nothing moved). Do the other 7 maps the same way
   (map1_vulkan, map2_loch, map3_strand, map4_stadt, map5_eisfrei, map6_waldung, map7_oase), with
   the same instructions as before (GPT-PROMPT-V2-SCENERY.md, part 2), plus these three notes from
   checking map0:
   - Colours: map0 came out more orange and the water brighter cyan than the original. Keep the
     original colours: match the average colour of each area to the original piece.
   - Edges: smooth the pixel staircase on coastlines, riverbanks and tree edges into natural curves
     (map0 still shows some blocky steps). Do not move the edges, just smooth them.
   - Same ground texture style in every piece of a map (in map0 a few pieces use a net-like pattern
     on the dry ground and others a fluffy one). Attach the previous finished piece as the guide.
   Stitch each map when its 16 pieces are done and look at it next to maps\<map>.png.
```

# Fix 3: the jet (added after the Tripo model came out short and stubby)

```
3. JET: views_v2\commander\02_commander_jet_red, then _blue - redo ALL FOUR views.
   Measured against the sprite (refs\commander\02_commander_jet_red\frame48.png, top view), the
   proportions are wrong:
   - Wingspan: the sprite's wingspan is about the SAME as its length (30 x 32 sprite pixels, span =
     0.94 x length). The current views have a span of less than half the length (front view 1221 px
     wide vs side view 2581 px long). Make the wings much wider: a broad delta wing whose tips reach
     out to about 0.94 x the jet's length, swept back to the tail, with the two small canted tail
     fins near the wing roots, as in frame48.
   - Front and back must show the same wingspan (now front 1221 px, back 1723 px).
   - Flatter: the sprite reads as a low, flat jet. Height (bottom to top of the tail fin) about 0.25 x
     the length (now 0.42). Lower, smaller tail fin.
   - Keep: the long pointed nose with the blue/cyan canopy, the two grey gun pods along the sides
     pointing forward, red/orange armour with yellow stripes, the small belly mount for carrying a
     unit, the bright clean style of the current views.
   Framing: 3072 x 2560. Make the FRONT view first: wingspan filling about 84% of the width (8%
   margin each side). Then left and right at exactly that scale: the length is 1.06 x the wingspan,
   so the side view is about 89% of the width. Back at the same scale as front. Same ground line
   (bottom 8% from the bottom edge) and same height in all four. Left faces image-left, right faces
   image-right. Then the blue repaint.
   Check: python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py C:\Users\njmei\Documents\ps2-fresh\herzog\views_v2\commander\02_commander_jet_red
   and also measure: front width / side width should be about 0.94.
```
