# The game logic, in C#

The Phantasy Star II game rules (battles, field menu, shops and scenes, events,
saves and the frame-by-frame map) are C# scripts in
`unity/Assets/PhantasyStar2/Core/`. Unity compiles them like any other script:
there is no native plugin or DLL to build, on any platform.

They started as a C translation of the Mega Drive disassembly
(innocenthedgehog/ps2disasm, US revision 2). That C version was converted to C#
line by line, checked to behave identically, and then removed from the repo
(it is in git history before the commit that deleted `ps2c/`).

## Where things are

| Path | What |
|---|---|
| `unity/Assets/PhantasyStar2/Core/` | The engine: `Ps2.Battle.cs`, `Ps2.Motion.cs` (map frame loop), `Ps2.Map.cs`, `Ps2.Interact.cs`, `Ps2.Field.cs`, `Ps2.Services.cs`, `Ps2.Scenes.cs`, `Ps2.Save.cs`, `Ps2.Core.cs`, `Ps2.Api.cs`; `Types.cs` (game state), `Consts.cs`, `Ids.cs`, `Data.cs` (ROM tables). |
| `unity/Assets/PhantasyStar2/Ps2Session.cs` | What the game uses: one running game with C# events for sound, messages, YES/NO and battle beats. |
| `unity/Assets/PhantasyStar2/Ps2TestScene.cs` | Debug view: collision-tile map, coloured boxes for actors, keyboard input. Scene: `Assets/Scenes/Ps2Test.unity`. |
| `unity/Assets/Editor/` | Menu **PS2 > Create Test Scene**, **PS2 > Verify** (650 checks), **PS2 > Logic Check**; the play check and the trace runner. |
| `ps2cs/golden/` | Results recorded from the C version, for checking the C# after changes. |
| `ps2cs/verify.ps1` | Runs the checks and the trace scenarios in Unity and compares them with `golden/`. |
| `ps2cs/story.ps1` | Plays the whole story by script in Unity (`Ps2StoryRun.cs`), with cheats; `-Fair` plays without them (`Ps2StoryFair.cs`), `-Fair -Resume` goes on from its last save. |
| `ps2cs/core`, `ps2cs/tests` | .NET projects that compile the same code outside Unity (build check only). |

## Driving the game

```csharp
var game = new Ps2Session(seed);
game.Message += id => dialogue.Enqueue(id);       // script id; GetTextContext() for names/numbers
game.Sound   += id => audio.Play(id);
game.BeginMap();

// fixed 60 Hz step
var f = game.MapFrame(held, pressed, uiBusy: dialogue.Count > 0 || menuOpen);
if (game.WaitingForAnswer) { /* show YES/NO; later: if (game.Answer(yes)) f = (FrameFlags)game.Result; */ }
if (f.HasFlag(FrameFlags.MapChanged)) game.BeginMap();
switch (game.Mode) { case GameMode.Battle: /* battle flow */ break;
                     case GameMode.Scene:  /* shop/house UI, then BeginMap */ break; }

for (int s = 0; s < Ps2Session.ActorSlots; s++)
    if (game.GetActor(s, out var a) && a.Flags.HasFlag(ActorFlags.OnScreen))
        Draw(a.id, a.frame, a.screenX - 128, a.screenY - 128);   // screen pixels, 320x224
Ps2.ps2_get_camera(game.Game, out var camX, out var camY, out var mapW, out var mapH);
```

The rules functions are static methods on `Ps2` taking `game.Game`:
battles `ps2_battle_start / ps2_battle_set_command / ps2_battle_round /
ps2_battle_victory`, shops `ps2_shop_*`, saves `ps2_save_to / ps2_load_from`
(1024-byte buffers in the cartridge's battery-RAM format), and so on.

- **Always step at 60 Hz** and never skip or merge frames: movement, NPC timers
  and the random numbers are per frame, so a seed plays out like the cartridge.
- **`uiBusy` must be true while any window is open.**
- **Messages are synchronous**: all of an interaction's messages arrive inside
  one `MapFrame` call; queue them.
- **YES/NO waits for the player** (`Ps2Transaction.cs`). A call that reaches a
  question is undone and runs again once there is an answer, without repeating
  its sounds and messages. While `WaitingForAnswer` is set, don't call
  `MapFrame` or change the state. Outside the map, start any rules call that can
  ask through `game.Run(...)`. A new field in `Ps2Game` must also go into
  `CopyFrom` (the choice check fails if it doesn't).
- Integer widths in the engine are the original 8/16/32-bit ones on purpose
  (wrap-around changes results). Keep the casts when editing.
- `PS2_BUGFIXES` (Player Settings > Scripting Define Symbols) turns on the
  disassembly's bug fixes. Only the default, cartridge-faithful build was
  compared with the C version.
- **Battles**: `Ps2BattleMenu` runs one (FIGHT / ORDERS / RUN) and turns what
  happens into text pages. A view only passes it button presses and shows
  `Message` or `Options`.
- The engine records the party's position only on map changes, so
  `Ps2Session.MapFrame` records the leader's spot when a frame starts a battle;
  `BeginMap()` then puts the party back there.
- **Which techniques a character knows**: `ps2_known_techs(game.Game, ch, battle)`.
  The lists (`Core/TechLists.cs`) come from `ps2.asm` via
  `ps2cs/tools/gen_tech_lists.py`.
- **Buildings and story scenes**: `Ps2SceneMenu` runs one when `game.Mode` is
  `Scene` (shops, hospital, clone lab, Data Memory, teleport, Rolf's house,
  Central Tower, library and the rest), with the same `Press` / `Message` /
  `Options` interface. Pass it an `IPs2SaveSlots` for the Data Memory, and say
  whether a cutscene led there. The order of questions around each rules call is
  decided there; naming companions isn't offered, and the song list shows numbers.
- A new game starts on the map and skips the opening, so the first visit to
  Rolf's house plays the scene where Nei joins.
- **The map menu**: `Ps2MapMenu` (items, techniques, equipment, status, party
  order), opened when `Ps2MapMenu.CanOpen(game)`; same interface again. Given the
  save slots (`new Ps2MapMenu(game, saves)`) it also offers SAVE, which the original
  doesn't have: the game is saved where the party stands (`ps2_save_here`), in the
  Data Memory's slots, and loading starts there.
- **Title, intro, ending, game over**: `Ps2FrontEnd`. The engine doesn't run
  these parts of the original, so they are staged here: a title menu over the
  title background (no logo or name), the opening narration from the script, a
  picture of each companion at the ending (no credits), and game over.
- **Battle and building pictures**: `Ps2Art.Enemy(id)` (each enemy's first
  frame, no animation), the battle background, and portraits (`Ps2SceneMenu.Picture`
  names the one to show).
- **Maps**: `Ps2Art.DrawMap` assembles any map from the engine's layouts and a
  block sheet per tileset and palette (23 sheets cover all 101 maps); a second
  pass draws what covers the characters. The sheets come from
  `python -I ps2cs/tools/gen_map_art.py <repo> <disassembly>`, which checks that
  the nine towns match `assets/maps/towns` pixel for pixel.
- In many dungeons one layer is only a 128-block strip (a separate plane, such
  as overhead pipes). It isn't drawn: only layers that cover the whole map are.
- Gaps: no sound or music; no map animation (water and the like stay still); no
  battle animations or party battle sprites; the original's opening walk and
  name entry are not there.

## Playing the story through

```
powershell -ExecutionPolicy Bypass -File ps2cs\story.ps1 [-Fair [-Resume]]
```

Plays the story by script through the real menus and reports in `ps2cs/out/story`
(or `story-fair`). Without `-Fair` the party is unbeatable and has money to spare,
which shows every story step can be reached (about 6 minutes). With `-Fair` it
plays as a player would: it heals early and often, trains beside each town before
going on, buys and wears the best gear, revives at clone labs, gives battle orders
(heals with techniques and Trimates, attacks bosses with techniques), saves after
each heal and loads that save after a lost fight. It finishes the game in about
20 minutes of computer time in one run (`-Resume` goes on after a stopped run; each
run stops after three hours); the party ends near level 50, well above the reference
play-through's, as its tactics are simpler. A file named `stop` in the output
folder ends a run.

## Checking after a change

```
powershell -ExecutionPolicy Bypass -File ps2cs\verify.ps1
```

Runs the 650 checks and 28 random scenarios (map walking, all 259 battle
formations, and random menu, shop, scene, event, save and map calls) inside
Unity, and compares them with the C version's recorded results. Each line holds
a hash of the whole game state and of every sound, message and battle event, so
any change in behaviour shows up. If you change the rules on purpose, the
scenarios will differ from `golden/` from then on.

The C# runs inside Unity in batch mode for this because Windows Application
Control on this PC blocks freshly built .NET programs.
