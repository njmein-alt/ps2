# Tripo progress

- 2026-12-15 Phase 1: ROM run in Mednafen/BlastEm headless, screenshots captured. 13 sculpts x red/blue = 26 objects. Commander mech red proof in progress.
- Commander Mech red: front/left/right/back done 1920x2304, checked visually.
- Remaining: 12 red sculpts + 13 blue recolours = 25 objects / 100 views. Batches: commander jet+transport, units (8), bases (2), then blue repaints.
- 02_commander_jet_red: front/left/right/back done 2304x1920, checked visually.
- 05_fwa_motorcycle_red: front/left/right/back done 2304x1920, checked visually (rider in bulky red armour; no clear sprite in refs, generated from description + red/orange scheme).
- 06_amr51d_armored_car_red: front/left/right/back done 2304x1920, checked visually (no clear sprite in refs, generated from description + red/orange scheme).
- 07_tax52_tank_red: front/left/right/back done 2304x1920, checked visually (no clear sprite in refs, generated from description + red/orange scheme).
- 03_commander_transport_red: front/left/right/back done 2304x1920 (jet carrying red tank slung beneath), checked visually. No transport sprite in existing shots; based on jet views.
- 11_gmr34a_cannon_red: front/left/right/back done 1920x2304, checked visually. No cannon visible in gameplay/strategy refs; design from description + commander mech style ref.
- 12_home_base_red: front/left/right/back done 2304x1920, checked visually. Base cropped/enlarged from right side of gameplay-full/strategy-full.
- 13_minor_base_red: front/left/right/back done 2304x1920, checked visually. Smaller/simpler variant based on home base front; no distinct minor base in refs.
- 08_sam42_red: front/left/right/back done 2304x1920, checked visually. Ref: blue SAM-42 sprite crop (strategy-sam42.png, NN-enlarged) in refs/units/08_sam42_red/strategy.png, recoloured red/orange; twin silver missile tubes w/ red bands.
- 09_st57u_boat_red: front/left/right/back done 2304x1920, checked visually. No boat sprite in gameplay/strategy screenshots — generated from description + red/orange scheme. Front is slightly high-angle (regen returned same); sides/back eye-level orthographic.
- 10_supply_truck_red: front/left/right/back done 2304x1920, checked visually. No supply-truck sprite in gameplay/strategy screenshots — generated from description + red/orange scheme.
- 04_infantry_red: front/left/right/back done 1920x2304, checked visually (front regenerated once: first was too mech-like). No clear red infantry sprite in existing shots; generated from description + faction colours.
- 2026-12-15 Red batch complete: all 12 remaining red objects generated (48 views), visually checked. Total red 13/13. Next: 13 blue repaints.
- 2026-12-15 REF CAPTURE (Mednafen STRAND A): strategy icons captured all 8 units -> refs/units/*/strategy-icon.png. Minor base gameplay capture -> refs/bases/13_minor_base_red/gameplay-capture.png. Transport sprite not achieved (build confirm not triggered, commander SOS).
- VERIFY: tank/SAM OK, armored car plausible, motorcycle close. MATERIALLY WRONG: boat (white/silver hull vs all-red), supply (white/grey+blue lights vs all-red), cannon GRM-34A (twin silver vertical barrels round red base vs gatling+missile pods), infantry (bulky red armour cyan visor vs slim orange). Regenerate those 4, then blue repaints all 13.
- REGENS DONE: boat (white/silver hull), supply (white/grey+blue lights), cannon GRM-34A (twin silver barrels), infantry (bulky armour cyan visor) — 4 views each sprite-faithful, checked.
- BLUE REPAINTS DONE: all 13 objects x4 views = 52, checked. Total 26/26 objects, 104 views. Boat/infantry blue via exact hue remap (pixel-identical geometry); others model-generated per angle.

- 2026-12-17 Four-view repair pass: regenerated the clipped/high-camera views for commander jets/transports, armored cars, boats, SAM launcher and supply truck; repainted the new views in blue from the accepted red geometry. Normalized all 18 red/blue variants (72 PNGs) to 2304x1920, a shared subject height and ground line per vehicle/base, pure white exterior background, and readable dark-metal tones.
- Validation: official `tripo/tools/check_views.py` passed all 18 folders for size, white background, lighting threshold and matched top/feet bounds. Red/blue silhouettes were also compared after alignment. Visual review is still needed for view orientation and fine component details; the checker does not verify those.

- 2026-12-18 Remaining v2 handoff: generated and normalized 52 views for 06_amr51d_armored_car_blue, 07_tax52_tank (red/blue), 08_sam42 (red/blue), 10_supply_truck (red/blue), 11_gmr34a_cannon (red/blue), 12_home_base (red/blue), and 13_minor_base (red/blue). All 13 folders pass `tripo/tools/check_views.py` at 3072x2560 with white backgrounds, lighting threshold, and matched top/feet. Red/blue silhouette IoU ranges 0.914-0.995. The 09_st57u_boat draft views were left unnormalized after the user asked to skip the hovercraft. Facing directions and small internal details still need human visual review; the checker does not verify them.
