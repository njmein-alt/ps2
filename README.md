# ps2

homemade video game art for a game called People Space 2 This repo is private and must stay that way.

All images are PNGs, scaled up 3× or 4× with no smoothing. No ROMs or original `.bin` files are stored here.

## assets/

### party/
- `battle_sprites/<name>_battle.png`: each party member's battle body, every frame left to right
  (idle, casting, gun / 2nd cast, attack swing). Seen from behind, as in battle.
- `walking_sprites/party_walking_all_directions.png`: map walking sprites. Rows: Rolf, Nei, Rudo, Amy, Hugh, Anna, Kain, Shir.
  Columns: 3 frames each facing down, up, left, right.

### portraits/
Cut-scene and shop portraits, laid out with the game's own window tile maps.
- `party/`: the 8 party members.
- `npc/`: librarian, shopkeepers, doctors, save/teleport staff, governor, Ustvestia, the Dezolian (4 colour versions, named by who uses them).
- `places/`: Central Tower outside (3 palettes; 2 and 3 seem unused), spaceship on the tower roof, library graph, Gaira radar.

### enemies/
One folder per art family; recolours share a folder. Files are numbered in the game's enemy-data order
and use the in-game names (e.g. `ant/001_fire_ant.png`).
- `NNN_<name>.png`: the body frames.
- `NNN_<name>_effects.png`: that enemy's attack/spell effect frames, each cropped.
- `ant/0xx_unnamed_*`: six entries labelled only S, K, H, S2, S3, S4 in the game data (placeholders using ant art).

### battle_effects/
- `weapons/`: knife, sword, laser and Laconian swords, bars, fire staff, bowgun, laser shot, pulse cannon, Nei's shot, slasher (thrown and hit).
- `techniques/`: cast and hit effects for Foi, Gra, Zan, Tsu, Gaj, Shift, Sak, Deban, Megid, Gen, Eijia.
- `enemy_attacks/`: Fanbite acid shot.
- Colours: these use the party's first colour line, which looks right (orange fire, silver swords) but the game may tint some differently.

### map_npcs_and_objects/
Sprites seen walking around on maps, all frames per file.
- `motavia_people/`, `dezolis_people/`, `creatures/` (musk cat, Darum, Teim), `story/` (Espers, Lutz, cryogenic chamber, Neifirst,
  Mother Brain scene, Earthman, corpse), `objects/` (doors, chests, pouring water), `vehicles/` (jet scooter), `effects/` (explosion).
- Each uses the palette of one map it appears on; colours on other maps can differ.

### map_tilesets/
The 8×8 tiles that maps are built from, in the order the game stores them (not assembled into maps).
One file per area palette, e.g. `towns/mota_town_palette.png`. Each file has two bands: the top band uses the area's
first colour line, the bottom band its second. Each tile really uses one of the two, so one band of any tile looks right.

### maps/
Whole maps assembled exactly as the game builds them (tileset + block table + back and front layers + area palette), 2× size.
- `towns/`: `motavia_paseo`, `motavia_arima`, `motavia_oputa`, `motavia_zema`, `motavia_kueri`, `motavia_piata`,
  `dezolis_aukba`, `dezolis_zosa`, `dezolis_ryuon`. People and objects are not drawn on them.

### screens/
Full screens rebuilt from their tile maps: `title/` (title screen, background only, game over), `logos/sega_logo.png`,
`backgrounds/battle_background.png`, `cutscenes/` (Lutz, Tyler's spaceship with 5 monitor frames), `ending/` (background and each character's ending picture).

### fonts/
Raw tile sheets in grey: the game font (English, Japanese, Portuguese; includes window frames and status icons),
the ending credits font, and the title copyright text.

## Not included
- Japanese-version map tilesets (`map/art/compressed/*_ja.bin`): same art, older compression.
- Language variants of the library graph and radar portraits (English versions are included).
- Assembled maps other than towns (overworlds, dungeons): `tools/maps.py` can render them by name, e.g. `MotaOverworld`, `ShureF1`.

## t2/
Handoff for making 3D models with Tripo multiview: `t2/CHATGPT-HANDOFF.md` tells ChatGPT how to render four
matching views (front, left, right, back) of each of 164 objects (party, NPCs, enemies, props) in the game's style
with more detail. `t2/r/` holds each object's reference crops, `t2/objects.csv` the list.
Generated views go in `t2/v/` (not committed: big files).

## t/

Python 3 scripts that rebuilt these images. No extra packages needed. Run each from inside a folder holding the
disassembly's `ps2.asm`, `ps2.constants.asm` and the art/palette/mapping `.bin` folders, passing the tools folder
as the first argument.

- `ps2art.py`: PS2's own graphics compression, Mega Drive palettes, PNG writing.
- `nemesis.py`: Nemesis decompression (map tilesets).
- `ps2lib.py`: reads `ps2.asm` (labels, data, mapping tables) and draws sprite frames, plane grids and sheets.
- `portraits_all.py`, `battle.py`, `walk.py`, `enemies.py`, `effects.py`, `objects.py`, `tilesets.py`, `maps.py` (pass map names, e.g. `Paseo,Arima`), `screens.py`, `ending.py`:
  one per group above. `tripo_refs.py` rebuilds `t2/r/` and `t2/objects.csv`. `portrait.py` and `contact.py` are small helpers.
