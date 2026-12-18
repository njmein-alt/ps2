# Fixes, round 3 (paste into ChatGPT, while it works on round 2)

```
Corrections from checking your work so far, in C:\Users\njmei\Documents\ps2-fresh\herzog\.
Do these first, then carry on with GPT-PROMPT-V2-FIXES-2.md.

NO SHORTCUTS. These were caught in earlier rounds and the checks now catch them:
- enlarging the sprite and calling it a render (top.png must be a smooth HD render; check_width
  counts its colours),
- stretching, squashing or repainting an old view instead of rendering it new (check_width
  compares with the old views),
- filling a map piece with a neighbouring piece or a guess instead of redrawing its own original
  (check_map_pieces compares every piece with its original),
- skipping a check or reporting OK without running it. Paste the real check output when done.
Do the work one object / one piece at a time, properly. If something cannot be done, say so.

1. MAPS - 9 pieces show the wrong part of the map (their layout does not match the original piece:
   lava/rock bands in different places, craters and bases moved, blurred rectangles).
   map1_vulkan: r2c0 r3c0 r3c2 r3c3
   map2_loch:   r1c2 r2c0 r2c2 r2c3 r3c0
   For each, open the ORIGINAL piece with the SAME name and redraw exactly that:
     original  C:\Users\njmei\Documents\ps2-fresh\herzog\maps\pieces\<map>\r<r>c<c>.png
     output    C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd\pieces\<map>\r<r>c<c>.png
   Every edge, crater, base and road stays exactly where it is in the original - only sharper.
   Also in map2_loch: no darker rectangular patches and no straight seams.
   Check every piece (all must say OK):
     python -I C:\Users\njmei\Documents\ps2-fresh\herzog\tools\check_map_pieces.py map1_vulkan
     python -I C:\Users\njmei\Documents\ps2-fresh\herzog\tools\check_map_pieces.py map2_loch
   Then stitch again:
     python -I C:\Users\njmei\Documents\ps2-fresh\herzog\tools\hz_map_pieces.py stitch C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd\pieces C:\Users\njmei\Documents\ps2-fresh\herzog\maps_hd
   From now on run check_map_pieces.py on every map before moving to the next one.

2. JET TOP VIEW - views_v2\commander\02_commander_jet_red\top.png is the sprite enlarged (big
   pixel blocks). It must be a RENDERED HD top view in the same clean 3D game-art style as the
   other views - the same outline and parts as the sprite, but drawn smooth and detailed, not
   pixels. Redo it (sprite: C:\Users\njmei\Documents\ps2-fresh\herzog\refs\commander\02_commander_jet_red\frame48.png),
   and redo top_overlay.png.
   Then the four views from it at ONE scale: the new front.png (wide flat wings) is good in shape;
   left, right and back are still the older ones at a different scale - render them new to match
   (front/top width ratio must equal side/top length ratio; check_width.py prints both).
   Then the blue set as a colour-only edit of the new red set (the current blue back.png is too
   dark: 41% near-black pixels).

3. BOAT RED is good (width/length 0.76 = sprite). Keep it. Add top.png (rendered, not pixels) and
   do the blue set as a colour-only edit.

Same rule for EVERY top.png: a rendered HD view, never the enlarged sprite.
```
