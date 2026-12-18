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
