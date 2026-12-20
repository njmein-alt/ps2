# HD map repaint investigation

These files are ImageGen test outputs. The original map and maps_hd folders were not replaced. Generated images are 1254 x 1254 pixels. Source project tiles are 2304 x 2304 pixels.

Selected samples:
- map3_strand/r1c1-bright.png: layout correlation 0.985, largest mean RGB-channel difference 19.0.
- map4_stadt/r1c1.png: layout correlation 0.943, largest mean RGB-channel difference 4.8.
- map5_eisfrei/r1c1-bright.png: layout correlation 0.934, largest mean RGB-channel difference 6.3.
- map6_waldung/r1c1.png: layout correlation 0.956, largest mean RGB-channel difference 18.7.
- map7_oase/r1c1.png: layout correlation 0.971, largest mean RGB-channel difference 8.3.

Metrics use the project's check_map_pieces.py method: compare RGB averages and grayscale correlation after resizing both images to 144 x 144. Passing its layout >= 0.70 and color difference <= 30 tests is a coarse check, not proof that terrain features or seams align. The existing test also checks enlargement correlation, which is not reported above. A constrained adjacent map3 pair (r1c1-constrained.png and r1c2-constrained.png) had a shared-overlap mean absolute RGB difference of 17/255; the selected bright variant has not had an adjacent bright variant checked.

Built-in ImageGen prompt used for maps 4, 6, and 7, each with its existing HD r1c1 tile as the input:

Use case: precise-object-edit. This is a single tile of a playable top-down strategy game map. Edit the supplied image in place as a faithful HD remaster. Preserve exactly the entire image content, visual layout and coordinate geometry. All roads, coastlines, rivers, terrain boundaries and landmarks must trace the existing outlines. All buildings, bridges and other structures must remain in precisely the same location, orientation, size, and silhouette. Preserve the original biome, terrain types, palette, colors, land and water proportions and overall brightness. The only permitted change is to replace pixel noise and blockiness with finer, coherent hand-painted terrain and architectural materials, with the finish of a detailed top-down strategy game. Retain the flat straight-down orthographic view, exact framing, and all four edges without cropping, shifting or scaling. No new or missing buildings, roads, terrain, objects, units, text, grid lines or borders; no map redesign.

Built-in ImageGen prompt used for map 3 bright sample:

Use case: precise-object-edit. This is one tile of a playable top-down strategy game map. Edit the supplied image into a faithful HD remaster. Preserve the exact terrain layout, shorelines, islands, structures, their coordinates and scale. Preserve the original palette and brightness: the water is very bright vivid sky blue, approximately RGB (93, 155, 244) on average, not dark navy, teal or deep blue; match its light bright blue color precisely. Keep the existing brown earth and green vegetation colors. Add fine detailed texture only inside the existing terrain areas; do not change any terrain boundary or move any features. Keep the upper right base and the partial base at lower left exactly in their original positions and shapes. Keep all four edges and full square composition unchanged. Keep the same straight-down orthographic view. No new structures or objects, no missing features, no text or border.

Built-in ImageGen prompt used for map 5 bright sample:

Use case: precise-object-edit. This is one tile of a playable top-down strategy game map. Edit the supplied image into a faithful HD remaster. Preserve the exact terrain layout, outlines, landmarks, structures, their coordinates and scale. The very bright vivid electric blue water is the dominant region: keep it the SAME BRIGHT ELECTRIC BLUE as the source image, not dark navy, not desaturated, not dark teal. Preserve the original palette, including the brightness and color balance of the water; target a bright blue resembling RGB (15, 100, 235) on average. Add fine detailed texture only inside the existing terrain areas; do not change any terrain boundary or move any features. Keep all four edges and full square composition unchanged. Keep the same straight-down orthographic view. No new structures or objects, no missing features, no text or border.
