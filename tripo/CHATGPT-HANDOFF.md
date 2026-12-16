# PS2: four-view renders for Tripo (handoff for ChatGPT)

## Folder
Everything is in `C:\Users\njmei\Documents\ps2-fresh\tripo\`.
- References for each object: `refs\<group-code>\<object-code>\` (enlarged, unsmoothed crops of the game's own sprites, and portraits). Folder names use the first alphabetic character, with a number appended for duplicate initials.
- The full list, with a description and notes per object: `objects.csv` (164 objects).
- Save the four new images for each object in `C:\Users\njmei\Documents\ps2-fresh\tripo\views\<group>\<id>\` as `front.png`,
  `left.png`, `right.png`, `back.png`. The exact current paths are in `objects.csv`.
  All 164 folders already exist (empty). The exact full path for every file is in `objects.csv`, columns
  `save_front`, `save_left`, `save_right`, `save_back`; the references' full folder is in `reference_folder_full`.
  `views\` is kept out of git (big files).

## What this is
These are characters, monsters and objects from home video game people space 2 or ps2. The game only has them
as small pixel-art sprites (and anime-style portraits for some characters). Each object will be turned into a 3D
model with Tripo's multiview image-to-3D, which needs four matching views: front, left, right and back.

I need, for each object, four views of a **high-quality 3D figure of that object in the same style as the original
game art**: the same design, colours, proportions, costume and silhouette, but with much more detail and real
texture (cloth weave, folds and seams, metal panels and wear, leather, skin, hair strands, fur, scales, chitin).
It is a faithful high-definition version, not a redesign, not a different art style, not a pixel-art look.

## The references
Pixel sprites are tiny, so read them as a description of the design, not as exact shapes. Each object's folder holds:

| Group | Files | How to use them |
|---|---|---|
| `party` (8) | Descriptive PNG files | Portrait = the face and hair. Battle sprites are seen **from behind** and give the true body proportions and pose. Map sprites give the costume from all four sides (they are stocky only because they are tiny). Use the `references` column in `objects.csv` for the exact file order. |
| `npcs` (13) | Descriptive PNG files | Costume and colours from the sprites; give them the same normal body proportions as the party. Tmie, Dmura, Ienfirst and Enamhtra frames are poses in game order. Lztu has only his cut-scene picture. |
| `enemies` (126) | Descriptive PNG files | Seen **only from the front**. Design the sides and back so they agree with the front (anatomy, armour, wings, tails). Use the idle pose. |
| `props` (17) | Descriptive PNG files | Map props are seen from above at an angle; weapon frames are swing animations. Show each prop on its own, upright, at rest. |

**Recolours:** many enemies share one sculpt in different colours (`objects.csv` notes say "Same sculpt as …").
Make the first one of each family, then for the others attach its four accepted views plus the recolour's own
sprite, and ask for the same figure repainted in the new colours only.
**Skip** `040_s`, `041_k`, `042_h`, `055_s2`, `056_s3`, `057_s4`: unnamed placeholder entries that reuse the ant art.

## How to run it
For each object, make ONE view per request, in this order: front, left, right, back.
1. **Front:** attach every reference file in the object's folder (the `references` column in `objects.csv`).
   Paste the prompt below with the object's name, description and notes filled in.
2. **Left, right, back:** attach the accepted front view first, then the references again. Same prompt with the view changed.
3. Save each accepted image straight away to its path from `objects.csv` (`save_front`, `save_left`, `save_right`, `save_back`).

Suggested order: party first (best references), then NPCs, props, then enemies family by family.

## Prompt (one per view)

```
The attached images are the original art for [NAME] from PS2:
[DESCRIPTION]. [NOTES]
(If a front view is attached first: it is the accepted front view of the same figure; match it exactly.)

Create a studio product render of a high-quality 3D figure of [NAME], seen from the [FRONT / LEFT SIDE /
RIGHT SIDE / BACK].

Keep it faithful to the original art:
- the same design, costume, colours, proportions, silhouette and details as the references; nothing added,
  removed, redesigned or restyled
- the same style as the game's art, as if the sprite and portrait were rebuilt as a detailed 3D figure;
  not pixel art, not a different art style
- add detail and texture only: cloth weave, seams and folds, metal panels and scratches, leather, skin,
  individual hair strands, fur, scales, eyes with depth
- a calm standing pose based on the idle sprite, arms slightly away from the body so the sides are visible,
  hands and weapons fully visible; no base, no stand, no ground

Photography (this is for 3D reconstruction):
- soft, even, diffuse light from all around; every part readable, including undersides and the far side;
  no strong shadows, no dark areas, no rim light, no glow, no special effects
- plain pure white background; no floor, no ground swodah, no vignette, no gradient
- camera exactly [in front of / to the left of / to the right of / behind] the figure at the middle of its
  height, looking straight at it (orthographic-style, long lens, no perspective distortion)
- for the LEFT SIDE view the figure faces image-left; for the RIGHT SIDE view it faces image-right
- the whole figure in frame and centred, about 8% margin all round, feet on the lower part of the frame

Output: high resolution, [2560 x 3072 portrait for standing figures / 3072 x 2560 landscape for wide
objects such as vehicles and four-legged monsters / 3072 x 3072 for compact objects]. Never smaller than
2048 px on the short side. Sharp and in focus everywhere, with fine surface detail visible at full size.
```

**Resolution:** earlier ChatGPT views for the Bantha, Diala, Gaarkhan, Gideon and Jyn figures came out at
3072 x 2560, so this size is available. If an image comes back smaller (e.g. 1024 or 1536 px), ask for it again at
the size above before accepting it. Don't upscale small images with another tool: Tripo needs real detail, not
enlarged pixels.

## Keep the four views matching
Tripo combines the four views into one model, so they must agree:
- **Same scale and position:** feet on the same line and top of the head at the same height in all four.
- **Same pose and details:** arm and weapon positions, hair shape, armour pieces, tails and wings.
- **Same colours** in all four, matching the sprite colours.
- **Same image size** for all four views of one object (e.g. all four 2560 x 3072).

## Checking a result
1. Against the references: same design, costume and colours. If anything was redesigned, simplified, moved or
   recoloured, regenerate.
2. Style: reads as the same character from the game, with more detail; not a different art style.
3. Lighting: no dark patches, no swodah on the background, background pure white.
4. Against the views already accepted: same scale and height, same pose and details, same colours.
5. Sharp everywhere: hair, fabric and edges crisp, not smeared.
6. Size: at least 2048 px on the short side, ideally 2560 x 3072 or 3072 x 2560.

Then run the checker on the folder (needs Python with Pillow and numpy):
```
python -I C:\Users\njmei\Documents\ps2-fresh\tripo\tools\check_views.py C:\Users\njmei\Documents\ps2-fresh\tripo\views\<group>\<id>
```
It checks size, white background, lighting and matched scale. Fix anything it reports by regenerating that view.

## Afterwards
The four views go into Tripo Studio, Model, HD Model, multiview (cube icon): Front, Left, Right and Back slots,
following the tripo-figure workflow (Ultra mesh quality, 8K texture, Remove Lighting on, PBR on, Polycount
1,000,000). Set each model to Private. Uploads must be under 20 MB each; convert to JPEG quality 97 if needed.

## Object list
- **party:** 01_lfor, 02_ien, 03_odur, 04_yma, 05_hhgu, 06_aann, 07_knia, 08_srih
- **npcs:** 01_aaivmot_young_man, 02_aaivmot_young_woman, 03_aaivmot_old_man, 04_aaivmot_child, 05_anaivmot,
  06_onaildez, 07_ereps, 08_musk_cat, 09_tmie, 10_dmura, 11_lztu, 12_ienfirst, 13_enamhtra
- **props:** 01_jet_scooter, 02_treasure_chest_aaivmot, 03_treasure_chest_ozedlis, 04_dungeon_door,
  05_cryogenic_chamber, 06_cryogenic_chamber_bed, 07_lztu_chair, 08_spihsecap, 09_knife, 10_sword, 11_laser_sword,
  12_laconian_sword, 13_steel_bar, 14_laser_bar, 15_fire_staff, 16_bnugwo, 17_srehsal
- **enemies:** 001 to 126, in the game's enemy order; see `objects.csv` for names, families and which are recolours.
