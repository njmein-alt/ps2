# Phantasy Star generation:2 extraction — handoff

Nov 29, 2026 · Nathan

## Summary

All art, sound effects, music and field maps from *Sega Ages 2500 Vol. 17: Phantasy Star generation:2* (PS2, NTSC-J, SLPM-62553) are extracted and on `main` of the private repo [njmein-alt/ps2](https://github.com/njmein-alt/ps2), under `assets/gen2/`.

- **Art:** 934 PNGs from the five graphics archives.
- **Mapping:** `mapping.csv` pairs every gen2 image with the matching Genesis art in `assets/`, with a confidence level.
- **Audio:** 67 sound effects and 25 music tracks rendered to WAV.
- **Maps:** every field map assembled into one image (9 towns, 2 overworlds, 96 dungeons and interiors), plus the renderer `tools/gen2_maps.py`.
- **Source disc:** a .bin/.cue on the user's PC, `C:\Users\njmei\Downloads\segaages2500\Sega Ages 2500 Series Vol. 17 - Phantasy Star Generation2\Sega Ages 2500 Series Vol. 17 - Phantasy Star Generation 2 [NTSC-J] [SLPM-62553]\`.

The repo is private and must stay private: everything here is Sega's copyrighted art and audio, for private use only.

## Repo layout on main

Everything was merged through pull requests #2–#5.

| Full path | Contents | Size |
| --- | --- | --- |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2 | Root of all gen2 material | ~800 MB |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/MONDAT | Monster sprites, parts and effect sheets (334) | — |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/BTLDAT | Battle backgrounds, party battle sprites, technique effects, battle portraits (219) | — |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/BTLSYS | Battle HUD, more backgrounds and effects, game over (67) | — |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/EVENT | Cutscene art, character intros, action pictures, story text (87) | — |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/MAPDATA | Tilesets, NPC portraits, walking sprites, talk backdrops, font (227) | — |
| https://github.com/njmein-alt/ps2/blob/main/assets/gen2/mapping.csv | gen2 → original art pairings (1,044 rows) | — |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/sfx | `000.wav`–`066.wav` sound effects | 1.4 MB |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/music | `00.wav`, `02.wav`–`25.wav` rendered music | 388 MB |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/maps/towns | 9 assembled towns, e.g. `0081-paseo.png` | — |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/maps/overworld | `0075-motavia.png`, `0114-dezolis.png` | — |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/maps/other | 96 dungeons and interiors | 279 MB (all maps) |
| https://github.com/njmein-alt/ps2/blob/main/assets/gen2/README.md | Folder guide, mapping legend, audio notes, map format | — |
| https://github.com/njmein-alt/ps2/blob/main/assets/gen2/HANDOFF.md | This handoff | — |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/maps/collision | Collision masks per map, `objects.json` | 1.7 MB |
| https://github.com/njmein-alt/ps2/blob/main/tools/gen2_maps.py | Standalone map renderer | — |
| https://github.com/njmein-alt/ps2/blob/main/tools/gen2_collision.py | Collision extractor and write-up | — |

Art file names are the entry number inside the source archive (e.g. `MONDAT/0300.png` = entry 300 of `MONDAT.DAT`). `MAPDATA/0002_font_layer0`–`3` is the font split into its four 2-bit layers; `MAPDATA/0307`/`0308` have `_palN` recolours.

## Disc and archive formats

No disassembly was needed for the art: it sits in data archives with a documented compression ([Data Crystal notes](https://datacrystal.tcrf.net/wiki/Phantasy_Star_Generation_2/Notes)).

1. **Disc image:** the .bin is raw MODE2/2352. Each sector's 2,048 user bytes start at offset 24; the result is a plain ISO 9660 image.
2. **Disc files:** `SLPM_625.53` (game executable), `MAPDATA.DAT`, `EVENT.DAT`, `BTLDAT.DAT`, `BTLSYS.DAT`, `MONDAT.DAT`, `SOUND.DAT`, and `MODULE/*.IRX` (IOP drivers).
3. **DAT archives:** u32 entry count N, then N+1 u32 offsets in 2,048-byte sectors.
4. **CM compression** (all archives except `SOUND.DAT`): `"CM"`, u32 decoded size, u32 encoded size, then the literal/copy stream, then a flag bitstream read LSB first. Flag 0 copies one byte; flag 1 reads a u16 LE `LLLLOOOOOOOOOOOO` and copies L+3 bytes from distance O+1.
5. **SGGG images:** `"SGGG"`, u32 1, u16 width, u16 height, 4 unknown bytes, then a 256 × RGBA palette at 0x10 and 8-bit pixels at 0x410. The palette is in PS2 CLUT order (swap index bits 3 and 4), and alpha runs 0–0x80. Pixels are stored in 512-px-wide column blocks, each written top to bottom. Some files append extra palettes after the pixels.

The executable is MIPS R5900 (Emotion Engine). The LLVM disassembler in the workspace handles it, but nothing here needed it except reading one data table (see Maps).

## Art and mapping.csv

`mapping.csv` (https://github.com/njmein-alt/ps2/blob/main/assets/gen2/mapping.csv) has one row per pairing: `gen2`, `original`, `confidence`, `note`. Every gen2 image has at least one row.

| Confidence | Rows | Meaning |
| --- | --- | --- |
| high | 275 | Clearly the same thing |
| medium | 186 | Same subject, minor doubt |
| low | 91 | Right enemy family; which colour variant pairs with which is a guess |
| loose | 492 | No true equivalent; `original` is the nearest counterpart (empty if none), `note` explains |

Notable decisions:

- **Original file names are inconsistent.** Portraits use `p-r-portrait-2` = Rolf and `p-r-portrait` = Rudo, but endings use `e-r-2` = Rudo and `e-r` = Rolf. Pairings follow what each picture shows.
- **Enemies:** `MONDAT.DAT` has 45 groups, each a data entry plus a parts sheet, body sheet and usually an effects sheet per colour variant. 38 groups match Genesis families; gen2 recoloured them, so variant pairing is often by colour guess. `MONDAT/0138`–`0146` (finned eel) has no Genesis counterpart. Bosses: Nei First `0364`–`0367`, Dark Force `0369`–`0373`, Mother Brain `0375`–`0378`.
- **Party:** BTLDAT `0054`–`0117` are battle sprites per character; `0212`–`0219` back views and `0220`–`0227` faces. EVENT `0071`–`0077` match the original ending pictures.
- **Loose groups:** technique effects by element (fire → Foi, wind → Zan, lightning → Tsu, explosions → Gra, dark → Megid, rings → Deban); tilesets by area; talk backdrops to the nearest portrait (Genesis drew backdrops into portraits).
- **Maps:** the 9 towns pair `high` with `assets/maps/towns/`; overworlds and dungeons pair `loose` with tilesets, since the originals have no assembled versions.

## Audio

All audio is in `SOUND.DAT`: 27 uncompressed entries in Sony's PS2 sound-bank format. Entry 26 is the sound-effect bank; entries 0–25 are music.

- **Entry layout:** six u32 at the start: HD offset and size, BD offset and size, SQ offset and size.
- **HD (instrument header):** `IECS` chunks — `Vers`, `Head`, `Prog` (programs and key splits), `Sset` (sample sets), `Smpl` (base note at byte 11, volume at 16, SPU ADSR1/2 at 18/20), `Vagi` (BD offset and sample rate per sample).
- **BD:** PS-ADPCM samples (16-byte blocks; flag 4 = loop start, flag 1 = end, 2 = repeat).
- **SQ:** MIDI-like sequence. Header has ticks per quarter (480). An event whose last data byte has bit 7 set has no delta time after it. Note-off carries only the key. NRPN 99 = 0 marks loop start and 99 = 1 loop end.

**Sound effects** (https://github.com/njmein-alt/ps2/tree/main/assets/gen2/sfx): 67 mono 11 kHz clips, 0.1–2 s, in bank order. The game stores no names. In-game pitch may differ slightly from the raw sample.

**Music** (https://github.com/njmein-alt/ps2/tree/main/assets/gen2/music): a custom Python player renders each sequence with the game's instruments, volumes, panning, envelopes and pitch bends at 44.1 kHz stereo. Looping songs play once, repeat the loop once, then fade over 8 s. Entry 01 equals 00 and is left out; `17.wav` is a 4 s jingle. Not modelled: SPU reverb and vibrato/LFO, so renders are drier than in-game. Tracks 00/01 have two channels asking for a missing program (18); they stay silent. Renders were checked for tuning and levels but not listened to.

## Maps

Every field map is a stack of tile layers in `MAPDATA.DAT`; the tile sheet for each layer comes from a table in the executable. The renderer is https://github.com/njmein-alt/ps2/blob/main/tools/gen2_maps.py — run `python3 gen2_maps.py MAPDATA.DAT SLPM_625.53 OUT_DIR [map numbers]`.

1. **Header:** 4 × u32 — layer count P, width and height in 32 × 32 tiles, 7.
2. **Layer records** at 0x20: P × 16 bytes — tileset slot, blend (0 alpha, 1 additive), opacity %.
3. **Tile planes:** P grids of W × H u16, row-major, starting at 0x20 + 16 × P. After them: u32 NPC count + 28-byte NPC records, the collision plane (W × H u16), then u32 trigger count + 12-byte trigger records (u32 id, u16 x, y, w, h). Low byte = tile in a 512 × 512 sheet (16 × 16 tiles); bit 15 = horizontal flip, bit 14 = vertical flip; 0 = empty.
4. **Draw order:** last layer first, layer 0 on top. Shadow layers sit at about 40% opacity.
5. **Tileset table:** `SLPM_625.53` offset 0x14be60, one record per map in map order. Each record lists one `MAPDATA.DAT` entry per layer, then exits as triples (0x270F… id, flags, target map), ending in 65535. Neighbouring maps share sheets, so file order alone gives scrambled maps.

| Full path | Maps |
| --- | --- |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/maps/towns | Paseo 0081, Arima 0087, Oputa 0092, Zema 0097, Kueri 0102, Piata 0107 (Motavia); Aukba 0119, Zosa 0123, Ryuon 0128 (Dezolis) |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/maps/overworld | Motavia 0075, Dezolis 0114 |
| https://github.com/njmein-alt/ps2/tree/main/assets/gen2/maps/other | 96 dungeons and interiors, by entry number |

**Correction (Nov 29):** the first renders assumed P+1 layer records, which shifted every map 8 tiles sideways with a wrap. All maps were re-rendered with the right offset and `tools/gen2_maps.py` is fixed.

Town names were confirmed by matching layouts against the originals. Paseo and Zema were inspected at full size; the rest only on an overview sheet. Entries 0315, 0325 and 0326 look like maps but are not real field maps and were skipped.

## Collision

Collision masks for every map are in https://github.com/njmein-alt/ps2/tree/main/assets/gen2/maps/collision (white = solid on foot), with `objects.json` holding NPC positions and trigger rectangles. The tool is https://github.com/njmein-alt/ps2/blob/main/tools/gen2_collision.py; its header documents the routines.

- **Data:** each collision cell's low byte picks a 32 × 32 shape in `MAPDATA` entry 112 (512 × 512 sheet). At start-up (0x1006c0) the sheet becomes a 1-bit bitmap at 0x16E8000: bit set where the palette index is not 0. Cell 0 is free.
- **Point test** (0x112a78, 0x112c30): `cell = plane[(y/32)*W + x/32] & 0xff`; solid if `cell != 0` and the bit at (`(cell & 15)*32 + x%32`, `(cell >> 4)*32 + y%32`) is set.
- **Walking** (0x115100, called from 0x10cb..): axes moved separately; 28 × 28 box; three points on the leading edge (±14 px, 14 px ahead); a blocked step shrinks 1 px at a time; corner slide probes 16–23 px sideways and nudges 4 px.
- **Other blockers** (0x115520): out of bounds is solid except on the two wrapping overworlds; NPCs block as 31 × 31 boxes (some types 51 × 39); returns 1 for map, 2 for NPC. A trigger with id 50 makes solid pixels passable while a flag is set (not traced further).
- **Jet scooter** (0x115348, 0x116818, movement at 0x10d5e0): uses `MAPDATA` entry 309 (180 × 120 u16) decompressed to 0x1010000, 32 × 32 box, and moves only where the bit is set (sea).
- **Debug flag:** a non-zero word at 0x24952C makes 0x115100 skip collision entirely.

## Known gaps, open items and housekeeping

- [ ] Delete the merged branches `gen2-art`, `gen2-mapping`, `gen2-audio`, `gen2-maps` and `gen2-handoff` on GitHub; the session's GitHub access can't delete branches.
- [ ] Delete the leftover `art_zips` folder on the PC, next to the .bin/.cue; local copies `PSGen2_art` and `PSGen2_sfx` sit beside it.
- [ ] Save the extraction scripts for art, sound effects and music in the repo. Only `tools/gen2_maps.py` is there; the others lived in the session workspace.
- [ ] Listen to the music renders and flag tracks with wrong balance or envelopes.
- [ ] Name the 67 sound effects by ear.
- [ ] Add reverb/vibrato to the music player if closer-to-game renders are wanted.
- [ ] Draw people, chests and doors on the maps (NPC records are in `maps/collision/objects.json`, sprites in `MAPDATA` 0307).
- [ ] Pair technique effect sheets individually with Genesis techniques (now only by element).
- [ ] Confirm the low-confidence enemy variant pairings in `mapping.csv`.

Open question: which uses are planned for the homebrew game. The art and audio are Sega's, so anything released or shared publicly would need replacements.
