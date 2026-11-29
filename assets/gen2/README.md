# Phantasy Star generation:2 art

Images extracted from *Sega Ages 2500 Vol. 17: Phantasy Star generation:2* (PS2, NTSC-J, SLPM-62553).
Each folder matches the disc archive it came from; file numbers are the entry index inside that archive.

| Folder | Contents |
|---|---|
| `MONDAT` | Monster sprites |
| `BTLDAT` | Battle animations and effects |
| `BTLSYS` | Battle menus, icons and HUD |
| `MAPDATA` | Map tilesets, field character sprites, NPCs |
| `EVENT` | Cutscene artwork (640×448) |

- `MAPDATA/0002_font_layer0`–`3`: the font sheet, stored as four 2-bit layers packed into one image.
- `MAPDATA/0307`, `0308`: NPC sprites; `_palN` files are the same sheet drawn with the extra palettes stored in the file.

## mapping.csv

Maps each gen2 image to the matching original art elsewhere under `assets/`, one row per pair.

- `gen2`: path under `assets/gen2/`. `original`: path under `assets/` (a folder when the exact file is unclear; empty when nothing matches).
- `confidence`: `high` (clearly the same thing), `medium` (same subject, minor doubt), `low` (right family, but which colour variant matches which is a guess), `loose` (no true equivalent; `original` is the nearest counterpart and `note` describes how they line up, empty when there is nothing close).
- Enemies: gen2 redrew the monsters with new colour schemes, so the family is reliable but the variant pairing inside a family is often a colour guess. Each gen2 monster variant has a parts sheet, a body sheet and usually an effects sheet; effects sheets point at the original `-effects.png` when one exists.
- Loose rows cover technique/weapon effect sheets (grouped by element: fire→Foi, wind→Zan, lightning→Tsu, and so on), map tilesets (by area: Motavia towns, Dezolis towns, the four dams, tech dungeons), talk-scene backdrops (Genesis drew these into the portraits), menu/HUD sheets, cutscene stills and text images.
- MONDAT 0138–0146 is a gen2-only monster family with no Genesis counterpart.

## sfx/ and music/

Audio from `SOUND.DAT` (27 entries in Sony's PS2 sound-bank format: an instrument header, ADPCM samples and, for music, a MIDI-style sequence).

- `sfx/000.wav`–`066.wav`: the 67 samples in the sound-effect bank (entry 26), mono, 11 kHz, in bank order. The game stores no names.
- `music/NN.wav`: each music entry rendered to 44.1 kHz stereo by a custom player (`NN` = entry number). Songs that loop play once through, repeat the loop section once and fade out. Entry 01 is identical to 00 and is left out.
- The renders use the game's own instruments, notes, volumes, panning and envelopes, but not the console's reverb or vibrato, so they sound drier than in-game.

## maps/

Every field map assembled into one image, 32 px per tile (full game resolution), made with `tools/gen2_maps.py`.

- `towns/`: Paseo, Arima, Oputa, Zema, Kueri, Piata (Motavia) and Aukba, Zosa, Ryuon (Dezolis), checked against the originals in `assets/maps/towns/`.
- `overworld/`: Motavia and Dezolis.
- `other/`: dungeons and interiors, named by their `MAPDATA.DAT` entry number.
- `collision/`: one black-and-white image per map (white = solid on foot), `0309-motavia-water.png` (where the jet scooter can go) and `objects.json` (NPC positions and trigger rectangles per map). Made with `tools/gen2_collision.py`.
- People and objects are not drawn on the maps.

### How a map is assembled

1. A map entry in `MAPDATA.DAT` starts with 4 × u32: layer count, width and height in tiles, and 7.
2. Next comes one 16-byte record per layer (tileset slot, blend mode 0 = normal / 1 = additive, opacity in %).
3. Then each layer is a grid of u16 tile words, row by row. The low byte picks one of 256 tiles in a 512×512 tileset (16×16 tiles of 32×32 px). Bit 15 flips horizontally, bit 14 vertically, and tile 0 is empty.
4. Layers are drawn from last to first, so layer 0 is on top. Shadow layers use about 40 % opacity.
5. After the layers: a u32 NPC count and 28-byte NPC records, the collision plane (one u16 per tile), then a u32 trigger count and 12-byte trigger records (id, x, y, width, height in pixels: doors, exits, shops).
6. Which tileset image each layer uses is not in the map file. The game executable (`SLPM_625.53`, table at 0x14be60) has one record per map, in map order, listing a `MAPDATA.DAT` entry for each layer, followed by the map's exits. Tilesets are often shared between neighbouring maps, so the table is needed.

### How collision works

Read from the game executable; `tools/gen2_collision.py` has the addresses.

- **Shapes, not just tiles.** Each collision cell picks one of the 32×32 shapes in `MAPDATA/0112.png` (full block, half blocks, slopes, circles). Cell 0 is free. A pixel is solid when its cell's shape is white at that spot, so collision is per pixel.
- **The walker is a 28×28 box.** X and Y are moved separately. Each move tests three points on the leading edge (14 px ahead, at −14, 0 and +14 px across).
- **Blocked steps shrink.** If a point is solid, the step is cut by 1 px and retried, so the character stops flush against walls.
- **Corner sliding.** If a step is fully blocked, the game probes 16–23 px to either side; if one side is clear it nudges the character 4 px that way.
- **Map edges** are solid, except on the two overworlds, which wrap around.
- **NPCs and objects** block as a 31×31 box each (some object types use a 51×39 box shifted up).
- **Jet scooter** uses its own grid (`MAPDATA.DAT` entry 309, Motavia only) with the opposite rule: it can only move where that grid is solid, which is the sea.
