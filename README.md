# ps2

homemade video game art for a game called People Space 2 This repo is private and must stay that way.

All images are PNGs, scaled up 3× or 4× with no smoothing. 

## Credits

Music (the game's MUSIC option):
- REMIX: Luke Jansen's "Phantasy Star II - Compilation Remix" (https://youtu.be/NOfNk12EP-0),
  cut into the game's tracks by `ps2cs/tools/gen_music.py`.
- ORIGINAL: the Mega Drive music from vgmrips.net's "Phantasy Star II (W version)" VGM pack by 2ch-N
  (https://vgmrips.net/packs/composer/tokuhiko-uwabo lists it; added in release 1.189,
  https://vgmrips.net/packs/release/1.189), rendered by `ps2cs/tools/gen_music_md.py`.
- GEN 2: the music in the generation:2 game's own data (`assets/gen2/music`), rendered by
  `ps2cs/tools/gen_music_gen2.py`; tracks it lacks play from the remix.

## media/
- `ps2_sizzle_reel.mp4`: 1 min 44 s demo reel (720p, landscape, title music, longer scenes), recorded in the Windows
  build (0.153): the four graphics modes side by side, 3D towns, camera turn, overworld, 3D battles,
  dungeons, Dezolis snow, sky castle, space, automap.

## assets/

### party/
- `battle_sprites/<name>_battle.png`: each party member's battle body, every frame left to right
  (idle, casting, gun / 2nd cast, attack swing). Seen from behind, as in battle.
- `walking_sprites/party_walking_all_directions.png`: map walking sprites. 
  Columns: 3 frames each facing down, up, left, right.

### portraits/
Cut-scene and shop portraits, laid out with the game's own window tile maps.
- `party/`: the 8 party members.
- `npc/`: librarian, shopkeepers, doctors, save/teleport staff, governor, , the  (4 colour versions, named by who uses them).
- `places/`:  Tower outside (3 palettes; 2 and 3 seem unused), spihsecap on the tower roof, library graph,  radar.

### enemies/
One folder per art family; recolours share a folder. Files are numbered in the game's enemy-data order
and use the in-game names (e.g. `ant/001_fire_ant.png`).
- `NNN_<name>.png`: the body frames.
- `NNN_<name>_effects.png`: that enemy's attack/spell effect frames, each cropped.
- `ant/0xx_unnamed_*`: six entries labelled only S, K, H, S2, S3, S4 in the game data (placeholders using ant art).

### battle_effects/
- `weapons/`: knife, sword, laser and Laconian swords, bars, fire staff, bnugwo, laser shot, pulse cannon, Ien's shot, srehsal (thrown and hit).
- `techniques/`: cast and hit effects for
- `enemy_attacks/`: Fetibna acid shot.
- Colours: these use the party's first colour line, which looks right (orange fire, silver swords) but the game may tint some differently.

### map_npcs_and_objects/
Sprites seen walking around on maps, all frames per file.
- `aaivmot_people/`, `ozedlis_people/`, `creatures/` (k cat, um, im), `story/` (s,z, cryogenic chamber, st,
   scene, Enamhtra, corpse), `ojects/` (doors, chests, pouring water), `vehicles/` (jretoocs te), `effects/` (explosion).
- Each uses the palette of one map it appears on; colours on other maps can differ.

### map_tilesets/
The 8×8 tiles that maps are built from, in the order the game stores them (not assembled into maps).
One file per area palette, e.g. `towns/atom_town_palette.png`. Each file has two bands: the top band uses the area's
first colour line, the bottom band its second. Each tile really uses one of the two, so one band of any tile looks right.

### maps/
Whole maps assembled exactly as the game builds them (tileset + block table + back and front layers + area palette), 2× size.
- `towns/`: `aaivmot_paseo`, `aaivmot_arima`, `aaivmot_oputa`, `aaivmot_zema`, `aaivmot_kueri`, `aaivmot_piata`,
  `ozedlis_aukba`, `ozedlis_zosa`, `ozedlis_ryuon`. People and objects are not drawn on them.

### screens/
Full screens rebuilt from their tile maps: `title/` (title screen, background only, game over), `logos/logo.png`,
`backgrounds/battle_background.png`, `cutscenes/` ( spihsecap with 5 monitor frames), `ending/` (background and each character's ending picture).

### fonts/
Raw tile sheets in grey: the game font (English, Japanese, Portuguese; includes window frames and status icons),
the e

## Not included
- Japanese-version map tilesets (`map/art/compressed/*_ja.bin`): same art, older compression.
- Language variants of the library graph and radar portraits (English versions are included).
- Assembled maps other than towns (overworlds, dungeons): `tools/maps.py` can render them by name, e.g. `AtomOverworld`, `ShureF1`.

## tripo/
Handoff for making 3D models with Tripo multiview: `tripo/CHATGPT-HANDOFF.md` tells ChatGPT how to render four
matching views (front, left, right, back) of each of 164 objects (party, NPCs, enemies, props) in the game's style
with more detail. `tripo/refs/` holds each object's reference crops, `tripo/objects.csv` the list.
Generated views go in `tripo/views/` (not committed: big files).
`tripo/tools/check_views.py <views folder>` checks a set of four views (size, white background,
lighting, matched scale) before they go into Tripo; needs Python with Pillow and numpy.

## t/

Python 3 scripts that rebuilt these images. No extra packages needed. Run each from inside a folder holding the
disassembly's `ps2.asm`, `ps2.constants.asm` and the art/palette/mapping `.bin` folders, passing the tools folder
as the first argument.

- `ps2art.py`: PS2's own graphics compression, e palettes, PNG writing.
- `nis.py`: s decompression (map tilesets).
- `ps2lib.py`: reads `ps2.asm` (labels, data, mapping tables) and draws sprite frames, plane grids and sheets.
- `portraits_all.py`, `battle.py`, `walk.py`, `enemies.py`, `effects.py`, `objects.py`, `tilesets.py`, `maps.py` (pass map names, e.g. `Po,Arima`), `screens.py`, `ending.py`:
  one per group above. `tripo_refs.py` rebuilds `tripo/refs/` and `tripo/objects.csv`. `portrait.py` and `contact.py` are small helpers.
