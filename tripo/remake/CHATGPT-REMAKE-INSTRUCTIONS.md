# PS2 3D mode: new renders for the 20 weakest models (instructions for ChatGPT)

## What this is

The game's 3D mode uses models made with Tripo from pictures of the original Mega Drive tiles. A review of
every model found 20 that look poor in the game (melted shapes, dented panels, smeared textures). Each one
needs new, cleaner pictures so the model can be made again with Tripo's multiview image-to-3D.

Your job: for each object below, create **four matching views (front, left, right, back)** of a clean,
high-quality 3D version of the object. A few flat objects need a **top** view as well; the table says which.

## Folders

Everything is in `C:\Users\njmei\Documents\ps2-fresh\tripo\`. All paths below start there.

- `remake\current\<name>.jpg`: how the model looks in the game **now** (two camera angles side by side).
  This shows what is wrong. Do not copy its faults.
- The **design** references are the game tile (`tile.png` or a `tiles\...png` file) and, where there is one,
  the earlier target render (`render.png`) and its earlier views (`front.jpg` and so on). The tile is the
  truth for design and colour. The earlier render shows the agreed style.
- Save the new pictures in `remake\views\<save folder>\` as `front.png`, `left.png`, `right.png`, `back.png`
  (and `top.png` where asked). `remake\views\` is kept out of git.

## Style (the same for every object)

- A faithful high-definition version of the game tile: the same design, colours, proportions and silhouette.
  Nothing added, removed or redesigned. Not pixel art.
- The agreed look of the set: realistic, lightly weathered, **chunky and rounded**, with crisp panel lines.
  `buildings\motavia\01_red_shop\render.png` and `buildings\motavia\05_twin_tower\front.jpg` are the style guide.
- **Flat panels must be truly flat and edges straight.** The current models fail mostly here.
- **Big, simple, solid shapes.** No thin wires, loose cables, tiny greebles, see-through gratings or deep
  holes: Tripo melts them. Show fine detail as surface texture (panel lines, rivets, paint wear) instead.
- These models are seen small, from above at about 42 degrees. The **roof or top must have clear detail**,
  and the object must read from its outline alone.

## Photography (for 3D reconstruction)

- Soft, even, diffuse light from all around. No strong shadows, no dark areas, no glow, no rim light.
- Plain pure white background. No floor, no ground shadow, no gradient.
- Camera level with the middle of the object, looking straight at it, long lens (no perspective distortion).
  For `top.png` the camera looks straight down, with the object's front at the bottom of the image.
- Whole object in frame, centred, about 8% margin. The base on the same line in all side views.
- Left view: the object's front faces image-left. Right view: the front faces image-right.
- Size 3072 x 3072 (or 3072 x 2560 for wide objects, 2560 x 3072 for tall ones). Never under 2048 px on the
  short side. All views of one object the same size. Sharp everywhere. Do not upscale small images.

## How to run it

One view per request, in this order: front, left, right, back (then top where asked).

1. **Front:** attach the object's design references and its `remake\current\` picture. Use the prompt below.
2. **Other views:** attach the accepted front view first, then the same references. Same prompt, view changed.
3. Save each accepted picture straight away under the names above.

Round objects (flower pot, pod, dome) and objects that are the same on all sides (pines, unit) still need
four views, but they may be near-identical.

## Prompt (one per view)

```
The attached images show [NAME] from the 16-bit game PS2: [REFERENCE LIST, e.g. "image 1 is the original
game tile, image 2 is an earlier 3D render in the agreed style, image 3 is the current 3D model, which has
these faults: FAULTS"].
(If a front view is attached first: it is the accepted front view of the same object; match it exactly.)

Create a studio product render of a clean, high-quality 3D model of [NAME], seen from the
[FRONT / LEFT SIDE / RIGHT SIDE / BACK / TOP].

Design: [WHAT THE NEW RENDER MUST SHOW].
- the same design, colours, proportions and silhouette as the game tile; nothing added or redesigned
- realistic, lightly weathered, chunky and rounded, with crisp panel lines; not pixel art
- flat panels truly flat, edges straight, shapes big, simple and solid; no thin wires, no loose parts,
  no see-through gratings; fine detail as surface texture only
- clear detail on the top surface

Photography (this is for 3D reconstruction):
- soft, even, diffuse light from all around; no strong shadows, no dark areas, no glow
- plain pure white background; no floor, no ground shadow, no gradient
- camera level with the middle of the object, looking straight at it, long lens, no perspective distortion
  (for TOP: camera straight above, the object's front at the bottom of the image)
- the whole object in frame and centred, about 8% margin

Output: [3072 x 3072 / 3072 x 2560 / 2560 x 3072], sharp and in focus everywhere.
```

## The objects

Ranks follow the review (1 = worst). "Now" is the picture of the current model in `remake\current\`.

### 1. Pine trees (also used, recoloured, as the Dezolis snow firs)
- Save folder: `01_pines` — 3072 x 3072
- References: `overland\motavia\02_pines\tile.png`, `overland\motavia\02_pines\render.png`; now: `o_pines.jpg`
- Faults now: looks like green crystal shards; texture smeared; no trunks or branch layers.
- Must show: a tight clump of 5 to 7 conifers on one small round base, each a clear cone of three or four
  solid stepped branch layers with a short trunk. Dark green with lighter tips, as in the tile. Solid
  stylised foliage masses, no single needles, no gaps between the trees at the base.

### 2. Generator machine
- Save folder: `02_engine` — 3072 x 2560
- References: `overland\motavia\04_machine_engine\tile.png`, `render.png`, `front.jpg`, `back.jpg`; now: `o_engine.jpg`
- Faults now: a melted lump; no part can be told from another.
- Must show: the tile's machine as a few clearly separate solid parts (block body, cylinders, end caps) in
  the tile's teal and white metal, with hard edges between parts.

### 3. Ribbed pillar rack
- Save folder: `03_rack` — 3072 x 3072
- References: `overland\motavia\05_machine_rack\tile.png`, `render.png`, `front.jpg`, `back.jpg`; now: `o_rack.jpg`
- Faults now: melted, with holes through it.
- Must show: a solid frame holding a row of thick ribbed pillars. Ribs deep and evenly spaced. No gaps
  that go right through the object.

### 4. Console bank (dungeon wall machinery)
- Save folder: `04_console` — 3072 x 2560
- References: `textures\walls\tiles\s5_b059__Blue_Dam_Roron.png` to `s5_b062__Blue_Dam_Roron.png` (the four
  tiles sit side by side on the map), `textures\wall_models\tripo\concepts.png`; now: `w_console.jpg`
- Faults now: a crumpled cube with a mushy texture.
- Must show: one wall-height bank of control consoles, a plain box shape with a sloped desk, screens and
  button rows on the front, vents on top. Blue Dam teal. Back plain and flat (it stands against a wall).

### 5. Clinic
- Save folder: `05_clinic` — 3072 x 2560
- References: `buildings\motavia\04_clinic\tile.png`, `render.png`, `front.jpg`, `left.jpg`, `back.jpg`; now: `b_clinic.jpg`
- Faults now: blotchy patchwork texture; the roof is almost blank from above.
- Must show: even, clean wall colour with panel lines; a roof with clear detail (panels, a vent, the cross
  sign standing up at the front edge). Door on the front only.

### 6. Red shop
- Save folder: `06_red_shop` — 3072 x 2560
- References: `buildings\motavia\01_red_shop\tile.png`, `render.png`, `front.jpg`, `left.jpg`, `back.jpg`; now: `b_red_shop.jpg`
- Faults now: flat pure red with no shading detail; panels dented.
- Must show: the same shop with flat, straight panels; the red broken up by panel lines, trim and light
  wear; a dark open doorway as in the tile (no glass doors); a detailed roof.

### 7. Blue shop
- Save folder: `07_blue_shop` — 3072 x 2560
- References: `buildings\motavia\02_blue_shop\tile.png`, `render.png`, `front.jpg`, `left.png`, `back.jpg`; now: `b_blue_shop.jpg`
- Faults now: dented panels; plain roof.
- Must show: flat, straight panels and a detailed roof. Otherwise as the earlier render.

### 8. Blue house
- Save folder: `08_blue_house` — 3072 x 2560
- References: `buildings\motavia\03_blue_house\tile.png`, `render.png`, `front.jpg`, `left.jpg`, `back.jpg`; now: `b_blue_house.jpg`
- Faults now: dented walls, crumpled sides.
- Must show: flat walls, straight corners, the sides as clean as the front.

### 9. Small blue unit
- Save folder: `09_unit` — 3072 x 3072
- References: `buildings\motavia\09_unit\tile.png`, `render.png`, `front.jpg`; now: `b_unit.jpg`
- Faults now: dented walls; the machinery on the roof is melted.
- Must show: a small box unit with flat walls and a vent hatch; the roof machinery as two or three simple
  solid blocks and a pipe, clearly separate. No door.

### 10. Biodome
- Save folder: `10_dome` — 3072 x 3072
- References: `overland\motavia\03_dome\tile.png`, `render.png`, `front.jpg`, `left.jpg`, `back.jpg`, `right.jpg`; now: `o_dome.jpg`
- Faults now: the glass facets are crumpled and noisy.
- Must show: a smooth glass dome with a regular, clean frame of ribs, green trees visible inside as a soft
  mass, on a low ring base. The glass drawn as a smooth, lightly tinted surface, not see-through clutter.

### 11. Vent tower
- Save folder: `11_vent` — 2560 x 3072
- References: `overland\motavia\06_machine_vent\tile.png`, `render.png`, `front.jpg`, `back.jpg`; now: `o_vent.jpg`
- Faults now: the ribs have melted together.
- Must show: a tower with thick, deep, evenly spaced ribs or louvres, each one clearly apart from the next.

### 12. Robot wall panel
- Save folder: `12_robot` — 3072 x 3072, **add `top.png`**
- References: `textures\walls\tiles\s5_b065__Blue_Dam_Roron.png`, `textures\wall_models\tripo\concepts.png`; now: `w_robot.jpg`
- Faults now: the front is fine; the back is a featureless slab with holes.
- Must show: a thick, solid wall panel with the robot shape in relief on the front, as in the tile. Back a
  clean flat plate with a few panel lines and rivets, no holes. Edges square.

### 13. Twin-barrel turret
- Save folder: `13_turret` — 3072 x 3072
- References: `overland\motavia\08_machine_turret\tile.png`, `render.png`, `front.jpg`, `back.jpg`; now: `o_turret.jpg`
- Faults now: soft shape; lines that look like cracks.
- Must show: a round base, a boxy head and two short thick barrels, all with hard, clean edges. Panel
  lines few and straight.

### 14. Sphere-cluster pod
- Save folder: `14_pod` — 3072 x 3072
- References: `overland\motavia\07_machine_pod\tile.png`, `render.png`; now: `o_pod.jpg`
- Faults now: blotchy white patches on the spheres.
- Must show: the cluster of smooth spheres on its base, each sphere one even colour with a soft highlight
  band painted on, not blown-out white.

### 15. Flower pot (round planter)
- Save folder: `15_flower_pot` — 3072 x 3072
- References: `buildings\motavia\10_flower_pot\tile.png`, `render.png`, `front.jpg`; now: `b_flower_pot.jpg`
- Faults now: the pot rim is jagged.
- Must show: a round planter with a smooth, thick, even rim, filled with a low solid mound of flowers and
  leaves. No gravel pad or ground under it.

### 16. Walkway bridge section
- Save folder: `16_walkway` — 3072 x 2560, **add `top.png`**
- References: `textures\walkway\walkway_concept.png`, `textures\walkway\walkway_views.jpg`,
  `textures\t_walkway.png` (the deck pattern); now: `b_walkway.jpg`
- Faults now: the deck is wavy; the rails are bent.
- Must show: one square deck section, perfectly flat, with the blue striped pattern; a low, **thick solid**
  rail wall on the left and right sides only (not thin bars); steel beams underneath. Both open ends
  identical so sections join.

### 17. Noah statues (two objects)
- Save folders: `17_statue_gold`, `17_statue_red` — 2560 x 3072
- References: `textures\walls\tiles\s6_b024__Noah.png` (gold), `s6_b027__Noah.png` (red),
  `textures\wall_models\tripo\concepts.png`, `textures\wall_models\tripo\views.jpg`; now: `w_statue_gold.jpg`, `w_statue_red.jpg`
- Faults now: wings melted, faces vague.
- Must show: a winged statue on a plinth; wings thick and solid, held close to the body, with large simple
  feather shapes; a clear face. Make the gold one first; for the red one attach the accepted gold views and
  ask for the same statue repainted in the red tile's colours only.

### 18. Skure hatch and grating plates (six objects)
- Save folders: `18_skure_17`, `18_skure_18`, `18_skure_24`, `18_skure_25`, `18_skure_26`, `18_skure_27`
  — 3072 x 3072, **`top.png` and `front.png` only**
- References: `textures\walls\tiles\s1_b017__Dezolis_overworld_Skure.png` (and `b018`, `b024` to `b027`),
  `textures\wall_models\preview.jpg`; now: `w_skure_17.jpg` and so on
- Faults now: very low-resolution texture; stepped, blocky shape.
- Must show: each tile as a square metal floor plate seen from straight above, filling the frame edge to
  edge (no margin, no white border) so it can sit next to its neighbours. Hatch lids, grating bars, rivets
  and bevels with real depth. `front.png` shows the plate's side profile: a low slab, about one fifth as
  high as it is wide.

### 19. Big pipes and pipe catwalk (three objects)
- Save folders: `19_pipe_down`, `19_pipe_across`, `19_catwalk` — 3072 x 3072, **add `top.png`**
- References: `textures\walls\tiles\s5_b073__Climatrol.png` (pipes running down the map),
  `s5_b074__Climatrol.png` (running across), `textures\wall_models\preview.jpg`;
  `textures\dungeon\pipe_catwalk__Blue_Dam-Roron.png`, `textures\dungeon_catwalk\preview.jpg`;
  now: `w_pipe73_15.jpg`, `w_pipe74_15.jpg`, `d_catwalk_10.jpg`
- Faults now: low-resolution textures that streak along the pipes; no surface relief.
- Must show: one block-sized section of thick parallel pipes on a dark base plate, with flanges, bolt
  rings and seams; the pipes run off both ends of the section, cut flat, so sections join. The catwalk: a
  raised conduit with rings, a low solid rail and small lights, on a dark floor plate. The other dungeon
  colours are made in the game by shifting the colour, so one colour of each is enough.

### 20. Tanks and twin units (two objects)
- Save folders: `20_tanks`, `20_units` — 3072 x 2560
- References: `textures\walls\tiles\s5_b063__Blue_Dam_Roron.png`, `s5_b064__Blue_Dam_Roron.png` (tanks),
  `s5_b066__Blue_Dam_Roron.png`, `s5_b067__Blue_Dam_Roron.png` (twin units),
  `textures\wall_models\tripo\concepts.png`; now: `w_tanks.jpg`, `w_units.jpg`
- Faults now: the shapes are good; the texture is soft.
- Must show: the same shapes as now, with sharper surface detail: panel lines, gauges, labels, bolt rows,
  light wear. Blue Dam teal.

## Checking a result

1. Against the game tile: same design and colours. Anything redesigned or recoloured: make it again.
2. Against the faults listed: the fault is gone (flat panels flat, ribs apart, no holes, clear roof).
3. Light: no dark patches, no shadow on the background, background pure white.
4. Against the views already accepted: same scale, same height, same details, same colours.
5. No thin or loose parts anywhere.
6. Size: at least 2048 px on the short side; all views of one object the same size.

## Afterwards (not ChatGPT's job)

The views go into Tripo multiview (HD v3.1, about 1M faces, 8K PBR, lighting removed, Private). The new
models replace the `model.glb` files, and `tools\gen_3d_models.cjs` and `tools\gen_3d_textures.py` make the
game's small copies.
