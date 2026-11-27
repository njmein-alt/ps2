# ps2c — Phantasy Star II game logic in C

A C translation of the game rules from the Mega Drive disassembly
[innocenthedgehog/ps2disasm](https://github.com/innocenthedgehog/ps2disasm)
(US revision 2). It is the engine half of a port. It covers state, rules and
data. It has no graphics, sound or input code: anything the original drew,
played or read from the joypad goes through the hooks in `include/ps2_hooks.h`.

```
make            # static libps2.a + tests/run_tests
make test       # 650 checks
make bugfixes   # rebuild with the disassembly's bug fixes on (PS2_BUGFIXES=1)

cmake -S . -B build && cmake --build build          # shared library (Unity plugin)
cmake -S . -B build -DPS2_SHARED=OFF                  # static (iOS/WebGL) + run_tests
```

## Using it from Unity

The library is built to be a native plugin:

- **Opaque handle, flat C API.** The host creates a game with `ps2_create()`
  and reads or changes it only through functions taking plain integers and
  POD structs (`include/ps2_api.h`). Nothing on the C# side depends on the C
  struct layout.
- **Callbacks registered at run time.** Sound, text, YES/NO questions and
  battle presentation go to function pointers set with `ps2_set_callbacks()`
  (`include/ps2_hooks.h`). Each callback receives a `void *user` the host
  chooses. Unset callbacks are no-ops.
- **Only `ps2_*` symbols are exported.** The library is built with hidden
  visibility and `PS2_API` (dllexport on Windows). `PS2_STATIC` builds a
  static library for iOS/WebGL (`"__Internal"`).
- **No globals.** Several games can run at once, e.g. a preview and the real
  one.
- **`bindings/unity/Ps2Native.cs`.** `[DllImport]` declarations for the API
  and the rules functions, plus a `Ps2Session` wrapper that turns the
  callbacks into C# events. The callbacks are static and annotated
  `MonoPInvokeCallback`, so they work under IL2CPP. A script checks the 105
  imports against the library's exports and the C prototypes, but the file
  hasn't been compiled under Unity yet.

Typical flow on the map: `ps2_map_begin` when the map loads (new game,
after a battle or scene, or when a frame reports `PS2_FRAME_MAP_CHANGED`),
then `ps2_map_frame(held, pressed, ui_busy)` once per 60 Hz frame. The
library moves the party, the townspeople and the Jet Scooter, scrolls the
camera, plays cutscene scripts, runs the A button and map events, and rolls
random encounters. The host only draws: `ps2_get_actor` for slots 0-47
(position, screen position, mapping frame, facing, flags), `ps2_get_camera`
for the scroll and `ps2_get_screen_shake` for the shaking events. While a
message or menu is up, pass `ui_busy = 1`. The original freezes the same
things while its windows are open.

**Test scene.** `bindings/unity/Ps2TestScene.cs` is a throwaway debug view.
Copy it and `Ps2Native.cs` into `Assets/`, put the built library in
`Assets/Plugins/` (on macOS the CMake build makes `ps2.bundle`; on Windows
it's `ps2.dll`), add the component to any GameObject, and press Play. It runs
the game at 60 Hz and draws the map from the collision data
(`ps2_get_tile_flags`): light tiles are floor, dark tiles are walls, blue
tiles are exits. Actors are coloured boxes with a dot showing their facing.
Messages show as script ids, battles are fought automatically, and scenes
only show their number. Keys: arrows/WASD to walk, Z/Space for A, Y to flip
the YES/NO answer, P to pause, N to step one frame, hold F for 4x speed, R
for a new game. It works with either the old Input Manager or the Input
System package.

Battles use `ps2_battle_start`, `ps2_battle_set_command` per character, and
`ps2_battle_round` until it returns Won/Lost/Escaped.

The step-level functions (`ps2_map_try_move`, `ps2_map_step_tile`,
`ps2_random_encounter`, `ps2_map_facing_get` + `ps2_interact`) are still
exported for hosts that want to do their own movement.

The code is plain C11 with no dependencies. It builds without warnings under
gcc and clang, and runs clean under AddressSanitizer and UBSan.

## Layout

| File | What it covers | Original routines |
|---|---|---|
| `src/game/battle.c` | Turn order, weapon attacks, guns, every technique, battle items, all enemy skills, status effects, the Dark Force curse, running, ambushes, EXP, meseta, level ups | `GameMode_Battle`, `BattleMode_*`, `Character_*`, `TechAction_*`, `Enemy_*`, `EnemyTech_*` |
| `src/game/field.c` | Map menu: use, give and drop items; map techniques; equip; party order | `Menu_*`, `ItemAction_*`, `TechEffect_*` |
| `src/game/services.c` | Weapon, armor and item shops; hospital; clone lab; Data Memory; teleport station; Rolf's house; Shir stealing | `Scene_*Store`, `Scene_Hospital`, `Scene_CloneLab`, `Scene_DataMemory`, `Scene_TeleportStation`, `Scene_RolfHouse`, `ProcessStealItem` |
| `src/game/interact.c` | A button: NPC dialogue choice, treasure chests, the event table (about 65 story events) | `Map_Interact`, `EventJumpTable`, `Interact_*` |
| `src/game/map.c` | Entering a map, block collision, exits and doors, holes, ladders, damage floors, random encounters, placing map objects, what the leader is facing | `Map_LoadData`, `loc_6DA4`, `loc_6F56`, `RunMapTransition`, `ProcessRandomBattle`, `Map_LoadObjects`, `Map_ChkTargetInteract`, `DecompressToRAM` |
| `src/game/motion.c` | The map frame by frame: the leader's 16-frame steps, the party following on the position trail, the five kinds of wandering townspeople, the Jet Scooter, doors and chests, the camera, cutscene joypad scripts, map events on load and per frame | `GameMode_Map(Loop)`, `RunObjects`, `Obj_MapCharacter`, `Obj_FollowingCharacter`, `Obj_MotaMan` … `Obj_MuskCat`, `Obj_JetScooter`, `Obj_Door`, `loc_8BBA`, `CutscenePtrs`, `Map_CheckInteractions`, `Map_EventLoad`, `Map_EventRun` |
| `src/game/scenes.c` | Central Tower and the item keeper, Library, roof spaceship, Ustvestia (Musik lessons), the Kueri inventor, the Governor, Gaira, Tyler's spaceship, Lutz | `Scene_CentralTower*`, `Scene_Library`, `Scene_Roof`, `Scene_UstvestiaHouse`, `Scene_InventorHouse`, `Scene_GairaControlPanel`, `Scene_TylerSpaceship`, `Scene_EsperMansion` |
| `src/game/save.c` | Saves in the real battery-RAM format (checksum, signature, backup slot) | `SaveData`, `LoadSavedData` |
| `src/game/party.c`, `inventory.c`, `newgame.c`, `rng.c` | Equipment stats, inventory, money, new game, the random number generator | `loc_AD4C`, `AddItemToInventory`, `UpdateRNGSeed`, … |
| `src/data/*.c` | Items, techniques, weapons, enemies, formations, encounter maps, level tables, shop stock, chests, NPC text indexes, map info and exits, map block layouts and collision tables, map object placement, character encoding | generated |

Every function's comment names the routine it came from, so you can read the
two side by side.

## Fidelity

- **Bugs are kept.** Integer widths follow the 68000 (word truncation, `divu`
  overflow and so on). That reproduces the original bugs, among them
  strong-hit damage wrap-around, the Shinb escape that almost never works,
  Agility Down lowering defense, fleeing bosses 1 time in 256, the money-cap
  check, and an enemy luck check that reads a stale register.
  `-DPS2_BUGFIXES=1` switches to the fixed versions, exactly where the
  disassembly's `bugfixes` flag does. `PS2_EXP_GAIN`, `PS2_MESETA_GAIN` and
  `PS2_DEZO_STEAL_FIX` mirror the other switches.
- **Same random number calls, same order.** So a given seed plays out like
  the cartridge.
- **The data is verified against the ROM.** `tools/gen_data.py` rebuilds
  `src/data/` from the disassembly and finds every table byte for byte in
  `ps2original_en02.bin`. Set `PS2DISASM=/path/to/ps2disasm` to run it.

### Known simplifications

- **Hit timing.** The ROM applies damage when an action starts and handles
  deaths at the animation's impact frame. Here hits and deaths are processed
  right after each action. Rules and outcomes match; only the timing differs.
- **Synchronous dialogue.** Multi-frame dialogues run as one call, and
  questions go through `ps2_hook_yes_no()`. A person you talk to stays frozen
  until a frame comes with `ui_busy = 0`. Some story events interleave text
  with a walking script. Here the text comes first and the walk follows.
- **Registers and sprites on the map.** Dezolians probe diagonally with
  whatever is left in register d6. That value is carried between the routines
  here, but at the start of a frame it depends on sprite and window code that
  isn't emulated, so it's taken to be 4. Sprite-table overflow isn't modeled,
  and the sprite-position code is the original (non-bugfix) version in both
  builds.
- **Objects that only animate.** Esper, Lutz, Neifirst, Mother Brain,
  explosions and similar objects are placed with their interaction boxes but
  don't move. Their animations are presentation for the host.
- **Messages are script IDs.** The text engine and the script text itself are
  not included. `ps2_get_text_context()` gives the names and numbers to fill in.

## Not translated

- **Title, intro, opening demo and ending.** Their map events (`Map_EventRun` mode 7, the opening texts) are translated, but the attract-mode sequence that starts them isn't.
- **Hardware-only code, by design.** Windows, text rendering, palettes, art decompression and the Z80 sound driver.
