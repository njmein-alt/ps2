# Handoff: building ps2c into Unity

This is for whoever picks up the Unity side. `ps2c` is the game logic of the
original, translated to C (see `README.md`). It has no graphics or sound. Unity
loads it as a native plugin, drives it once per frame and draws what it reports.

## Where things stand

| Part | State |
|---|---|
| C library (`src/`, `include/`) | Done for battles, field menu, shops and scenes, events, saves and the frame-by-frame map. 650 tests pass. It builds without warnings under gcc and runs clean under ASan/UBSan. |
| Shared-library build (Linux) | Built and tested: the tests pass when linked against `libps2.so`, and only `ps2_*` symbols are exported. |
| Windows, macOS, Android, iOS and WebGL builds | **Not built yet.** The CMake file supports them. The commands are below. |
| `bindings/unity/Ps2Native.cs` | 105 `[DllImport]`s, checked by script against the exports and the C prototypes. **Never compiled by a C# compiler.** |
| `bindings/unity/Ps2TestScene.cs` | Debug view: collision-tile map, coloured boxes for actors, keyboard input. **Never compiled or run.** |

Expect the first Unity compile to surface a few small C# errors. Fix them in
the `.cs` files, because the C API is stable (`PS2_API_VERSION` 2).

## 1. Build the native library

Requirements: CMake 3.13+ and a C11 compiler (Visual Studio 2019 16.8+ on
Windows, Xcode clang on macOS, gcc/clang on Linux). There are no other
dependencies. Run these from the `ps2c/` folder.

### Windows (x64) → `ps2.dll`
```
cmake -S . -B build-win -A x64
cmake --build build-win --config Release
```
The output is `build-win/Release/ps2.dll`. Unity's editor is 64-bit, so don't
build Win32.

### macOS → `ps2.bundle` (Apple Silicon + Intel in one)
```
cmake -S . -B build-mac -DCMAKE_OSX_ARCHITECTURES="arm64;x86_64" -DCMAKE_BUILD_TYPE=Release
cmake --build build-mac
```
The output is `build-mac/ps2.bundle`. If macOS quarantines it ("cannot be
opened"), run `xattr -dr com.apple.quarantine ps2.bundle`.

### Linux → `libps2.so`
```
cmake -S . -B build-linux -DCMAKE_BUILD_TYPE=Release && cmake --build build-linux
```

### Android → `libps2.so` per ABI
```
cmake -S . -B build-android-arm64 -DCMAKE_TOOLCHAIN_FILE=$ANDROID_NDK/build/cmake/android.toolchain.cmake \
      -DANDROID_ABI=arm64-v8a -DANDROID_PLATFORM=android-23 -DCMAKE_BUILD_TYPE=Release
cmake --build build-android-arm64
```
Repeat with `armeabi-v7a` if the project still targets 32-bit ARM.

### iOS and WebGL: no build, ship the C source
Unity compiles plain `.c` files itself for these platforms (Xcode for iOS,
Emscripten for WebGL). Copy every file from `src/game/`, `src/data/` and
`include/` into one flat folder, `Assets/Plugins/ps2src/`, and set that
folder's files to iOS and WebGL only in the import settings. The C# side
already switches to `"__Internal"` on those platforms. A static library also
works (`cmake -S . -B build-ios -DPS2_SHARED=OFF -G Xcode -DCMAKE_SYSTEM_NAME=iOS`),
but the source route avoids per-architecture builds.

### Optional switches
`-DPS2_BUGFIXES=ON` turns on the disassembly's bug fixes. It changes rules,
not the API. Keep it OFF if you want the game to play out like the cartridge
for a given seed.

## 2. Set up the Unity project

```
Assets/
  Plugins/
    x86_64/ps2.dll            (Windows: Editor + Standalone, x86_64)
    macOS/ps2.bundle          (Editor + Standalone, macOS, Any CPU)
    Linux/libps2.so           (Editor + Standalone, Linux x86_64)
    Android/arm64-v8a/libps2.so  (Android, ARM64)
    ps2src/*.c *.h            (iOS + WebGL only)
  PhantasyStar2/
    Ps2Native.cs
    Ps2TestScene.cs
```

- Check every binary's **import settings** (select it in the Project window).
  A plugin that isn't ticked for the Editor causes `DllNotFoundException` when
  you press Play.
- The native library loads only once per Editor session. After replacing a
  `.dll`/`.bundle`/`.so`, **restart Unity**, or the old one stays in use (or
  the file is locked on Windows).
- Scripting backend: Mono or IL2CPP both work. The callbacks are static and
  marked `MonoPInvokeCallback` for IL2CPP.
- Input: `Ps2TestScene` works with the old Input Manager or the Input System
  package. If the project uses only the Input System, that's handled by
  `#if ENABLE_INPUT_SYSTEM`.

## 3. First run: the test scene

1. Make a new empty scene with the default Main Camera.
2. Create an empty GameObject and add **Ps2TestScene**.
3. Press Play. You should see Paseo as tiles:
   - light = floor, dark = walls, blue = exits
   - red box = Rolf, green = townspeople, yellow = chests, brown = doors
4. Use the controls listed in the comment block at the top of
   `Ps2TestScene.cs` (arrows/WASD to walk, Z/Space for A, P to pause, N to
   step one frame, R for a new game).

Checks:
- Rolf takes one tile per 16 frames, and townspeople wander in whole tiles.
- Walking north from the start enters Rolf's house (scene 1, A to return).
- Leaving Paseo through the west gate goes to the overworld, which wraps.
- Talking to someone shows a script id, and that person stays put (shown
  white) until you close it.
- The console prints `[ps2] new game, seed 0x2A6D365A`. If you see "plugin is
  too old" instead, a stale binary is loaded.

## 4. How the real game should drive it

Use `Ps2Session` (in `Ps2Native.cs`). It owns the native handle and turns
callbacks into C# events.

```csharp
var game = new Ps2Session(seed);
game.Message += id => dialogue.Enqueue(id);       // script id; GetTextContext() for names/numbers
game.Sound   += id => audio.Play(id);             // SFX/music ids (see include/ps2_ids.h)
game.AskYesNo = () => lastYesNoAnswer;            // synchronous: see notes
game.BeginMap();

// fixed 60 Hz step (accumulate Time.deltaTime; don't use Update's rate)
var f = game.MapFrame(held, pressed, uiBusy: dialogue.Count > 0 || menuOpen);
if (f.HasFlag(FrameFlags.MapChanged)) game.BeginMap();     // load the new map's art too
switch (game.Mode) { case GameMode.Battle: /* battle flow */ break;
                     case GameMode.Scene:  /* shop/house UI, then set Map + BeginMap */ break; }

// drawing: 48 actor slots (0 leader, 1-15 party, 16-47 map objects)
for (int s = 0; s < Native.ActorSlots; s++)
    if (game.GetActor(s, out var a) && a.Flags.HasFlag(ActorFlags.OnScreen))
        Draw(a.id, a.frame, a.screenX - 128, a.screenY - 128);   // screen pixels, 320x224
Native.ps2_get_camera(game.Handle, out var camX, out var camY, out var mapW, out var mapH);
```

Things that matter:
- **Always step at 60 Hz.** Movement, NPC timers and the random number calls
  are per frame. To keep a seed matching the cartridge, never skip or merge
  frames.
- **`pressed` = newly pressed this frame**, and `held` = currently down.
- **`uiBusy` must be true while any window is open.** The original freezes
  the leader, encounters and some events then.
- **Dialogue is synchronous.** An interaction sends all its messages through
  the callback inside the `MapFrame` call. Queue them and show them one by
  one with `uiBusy` set.
- **YES/NO questions are also synchronous.** `AskYesNo` must answer
  immediately. For a real choice window, the options are (a) a modal choice
  before the call, or (b) a small C change: split the affected events at the
  question. See `src/game/interact.c`, where every `ps2_hook_yes_no` call is
  a split point. (b) is the proper fix and a good first C task.
- **Battles:** `ps2_battle_start(formation)`, then per round
  `ps2_battle_set_command` per character and `ps2_battle_round`. The
  `BattleActionPlayed`/`BattleHit`/`BattleDeath` events give the animation
  beats. Finish with `ps2_battle_victory`/`_defeat`/`_escaped`, then
  `BeginMap()`. `Ps2TestScene.AutoBattle` is a minimal loop.
- **Saves:** `ps2_save_to`/`ps2_load_from` use 1024-byte buffers in the
  original battery-RAM format. Write them to `Application.persistentDataPath`.
- **Threading:** a session isn't thread-safe. Call it from one thread (the
  main thread is fine, since a frame costs microseconds).

## 5. Art

Art is a separate track. The repo's `assets/` and `tools/` already have the
sprites and tilesets. Mapping:
- `ActorInfo.id` is an `OBJ_*` id (`include/ps2_ids.h`). `frame` is the
  original mapping-frame index (facing + walk frame: 0 up, 3 down, 6 left,
  9 right, +1/+2 for walk frames). The Motavian and Musk Cat use their own
  values (1, 4, 0xC, 0xD, 0x10, 0x11).
- Map tiles: `g->layout_bg/fg` hold one byte per 32×32 block
  (`ps2_get_tile_flags(y, x) >> 8` gives the block number). A tileset per map
  type turns those into pictures. The layout bytes aren't exposed through
  the C# API yet. Add an accessor if the renderer needs the raw layout.

## 6. Known gaps (see README "Known simplifications")

- Message text: only script ids for now. The text engine and script data are
  the next C task.
- Shops, houses and other scenes have rule functions (`ps2_shop_*`,
  `ps2_hospital_*`...) but no menu flow. Unity has to build those screens.
- The title, intro, opening demo and ending aren't translated.
- Static story objects (Mother Brain, Lutz, explosions) don't animate in the
  library. Animate them in Unity.

## 7. Troubleshooting

| Symptom | Cause |
|---|---|
| `DllNotFoundException: ps2` | Plugin not enabled for the Editor or platform, wrong CPU architecture, or (macOS) quarantined bundle |
| `EntryPointNotFoundException` | Stale binary. Rebuild from this tree and restart Unity |
| Editor crashes on Play | Usually a struct mismatch. Check `Ps2Native.cs` structs against `include/ps2_api.h`; all are blittable `int`/`byte`/`ushort` |
| IL2CPP: callbacks never fire or crash | A callback lost its `[MonoPInvokeCallback]` attribute or became non-static |
| Nothing moves | `MapFrame` isn't being called, or `uiBusy` is stuck true |
| Different results from the same seed | Frames skipped or doubled, or `PS2_BUGFIXES` differs between builds |

To re-check the C side after changes, run `make test` (Linux/macOS), or build
with `cmake -DPS2_SHARED=OFF` and run `run_tests`.
