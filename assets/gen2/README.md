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
