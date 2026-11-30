// Ps2Gen2Check.cs - plays the Gen 2 mode's own maps (Core/Ps2.Gen2.cs) in the Game view:
// Paseo on gen2's layout - standing, walking, a shop door, leaving it, a town gate - with
// screenshots and a log.
//
//   Unity -projectPath unity -executeMethod PhantasyStar2.EditorTools.Ps2Gen2Check.Run -ps2shots <folder>
//
// (Not batch mode: the Game view has to draw for the screenshots.)
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    [InitializeOnLoad]
    public static class Ps2Gen2Check
    {
        const string KeyDir = "ps2gen2check.dir";
        static double t0 = -1, until, giveUp;
        static int phase, town = 5, dirIndex, floorAt, thingAt;
        // (map, object slot): the dams' control panels (0x38), doors (0x3B, 0x3C) and the lab's 0x37
        static int fallAt;
        static readonly int[] FallFloors = { 69, 71, 22, 21 };      // Naval F2 and F4, the Crevice's two upper floors
        static int afterMsg = 90;
        static double since;
        static bool faceDown;
        static int doorAt, doorFlag, doorY;
        // (map, object slot): the doors that a card or dynamite opens
        static readonly (int, int)[] Doors = { (48, 0), (43, 0), (41, 0), (36, 0), (51, 0), (53, 0) };
        static readonly (int, int)[] Things =
        {
            (49, 2), (42, 2), (46, 2), (38, 3), (48, 0), (43, 0), (41, 0), (36, 0), (51, 0), (53, 0), (50, 3),
            (16, 4), (16, 5), (17, 2), (56, 0), (60, 1),
        };
        static readonly int[] DungeonFloors =
        {
            15, 22, 21, 20, 67, 68, 69, 70, 71, 19, 54, 55, 56, 57, 58, 59, 60, 61, 17, 16,
            13, 14, 64, 23, 24, 25, 26, 48, 49, 43, 44, 45, 46, 47, 40, 41, 42, 36, 37, 38, 39,
            51, 50, 52, 53, 76, 77, 78, 79, 80, 81, 82, 72, 73, 74, 75,
        };
        static Buttons held;
        static readonly StringBuilder log = new StringBuilder();

        static Ps2Gen2Check()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(KeyDir, ""))) return;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            string dir = Path.GetFullPath("Gen2Check");
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-ps2shots") dir = a[i + 1];
            // -ps2original: the same steps with the original's graphics, to compare
            Ps2Art.Gen2 = Array.IndexOf(a, "-ps2original") < 0;
            Directory.CreateDirectory(dir);
            SessionState.SetString(KeyDir, dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Ps2Test.unity");
            var gv = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            gv.maximized = true;
            gv.Focus();
            EditorApplication.EnterPlaymode();
        }

        static void Note(string s) { log.Append(s).Append('\n'); Debug.Log("[ps2 gen2] " + s); }

        static string Where(Ps2TestScene s)
        {
            var g = s.Session.Game;
            s.Session.GetActor(0, out var lead);
            string scene = s.SceneMenu == null ? "" : $", scene {s.SceneMenu.Scene} '{s.SceneMenu.Message?.Replace('\n', ' ')}'";
            return $"mode {s.Session.Mode}, map {g.map}, gen2 {(g.gen2 != null ? g.gen2.gen2 : -1)}, leader ({lead.x},{lead.y}){scene}";
        }

        /// <summary>A new game on the map, the party a step from the object on the side it is met
        /// from (faceDown: from above); `flag` >= 0 sets that event flag first (an opened door).</summary>
        static void PlaceBy(Ps2TestScene s, int map, int slot, int flag)
        {
            var f = Ps2Gen2Fields.For(map);
            s.PlayMap(map, f.anchors[0].my, f.anchors[0].mx);
            var g = s.Session.Game;
            if (flag >= 0) { g.flags[Consts.FLAGS_EVENT + flag] = 1; s.Session.BeginMap(); }
            // where the object stands in the game now (gen2's place in the Gen 2 mode)
            int oy = g.objects[slot].y, ox = g.objects[slot].x;
            faceDown = false;
            int py = (oy + 16) & ~15;
            if (g.gen2 != null)
                foreach (var (gs, b) in g.gen2.gates)
                    if (gs == slot) { faceDown = oy < b.y + 16; py = faceDown ? b.y - 16 : b.y + b.h; }
            g.map_y = (ushort)py; g.map_x = (ushort)((ox - 8) & ~15); g.gen2_pos_map = g.gen2 != null ? map : -1;
            s.Session.BeginMap(); Ps2Art.MapLoaded();
        }

        static void Done(string dir)
        {
            File.WriteAllText(Path.Combine(dir, "gen2check.txt"), log.ToString());
            SessionState.EraseString(KeyDir);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }

        static void Shot(string dir, string name) => ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));

        static void Tick()
        {
            string dir = SessionState.GetString(KeyDir, "");
            if (!EditorApplication.isPlaying) return;
            var s = UnityEngine.Object.FindFirstObjectByType<Ps2TestScene>();
            if (s == null || s.Session == null) return;
            if (t0 < 0) t0 = EditorApplication.timeSinceStartup;
            double t = EditorApplication.timeSinceStartup - t0;
            Buttons press = Buttons.None;

            // -ps2dungeon: only Shure - a stair, the pit, a chest
            if (phase == 0 && t > 3 && !Ps2Art.Gen2) { phase = 90; until = t; }
            else if (phase == 0 && t > 3 && Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2panels") >= 0) { phase = 90; until = t; }
            else if (phase == 0 && t > 3 && Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2dungeon") >= 0) { phase = 50; until = t; }
            else if (phase == 50 && t > until) { s.PlayMap(Ids.MAP_SHURE_GROUND_F, 624, 784); phase = 51; until = t + 2; }
            else if (phase == 51 && t > until) { Note("Shure in: " + Where(s)); Shot(dir, "d1-shure-in.png"); phase = 52; until = t + 1; }
            // beside the first stair, then walking into it
            else if (phase == 52 && t > until) { s.PlayMap(Ids.MAP_SHURE_GROUND_F, 256, 352); phase = 53; until = t + 1.5; }
            else if (phase == 53 && t > until) { Note("by the stair: " + Where(s)); Shot(dir, "d2-stair.png"); phase = 54; until = t + 5; }
            else if (phase == 54)
            {
                held = t < until - 4.75 ? Buttons.Up : Buttons.Right;
                if (s.Session.Game.map != Ids.MAP_SHURE_GROUND_F || t > until) { held = 0; phase = 55; until = t + 1.5; }
            }
            else if (phase == 55 && t > until) { Note("up the stair: " + Where(s)); Shot(dir, "d3-floor1.png"); phase = 56; until = t + 0.5; }
            // the pit on floor 2: from beside it, walking in drops to floor 1
            else if (phase == 56 && t > until)
            {
                s.PlayMap(Ids.MAP_SHURE_F2, 416, 768);
                var g = s.Session.Game;
                var f = g.gen2;
                bool placed = false;
                for (int y = 0; y < f.h - 16 && !placed; y += 16)
                    for (int x = 16; x < f.w - 16 && !placed; x += 16)
                        if (!f.CellSolid(y, x) && !f.CellSolid(y, x + 16) && !f.CellPit(y, x) && f.TriggerAt(y, x, id => f.steps.ContainsKey(id)) < 0 &&
                            f.CellPit(y, x + 16))
                        {
                            g.map_y = (ushort)y; g.map_x = (ushort)x; g.gen2_pos_map = g.map; g.game_mode = (byte)GameMode.Map;
                            s.Session.BeginMap(); Ps2Art.MapLoaded(); placed = true;
                        }
                phase = 57; until = t + 1.5;
            }
            else if (phase == 57 && t > until) { Note("by the pit: " + Where(s)); Shot(dir, "d4-pit.png"); phase = 58; until = t + 4; }
            else if (phase == 58) { held = Buttons.Right; if (s.Session.Game.map != Ids.MAP_SHURE_F2 || t > until) { held = 0; phase = 59; until = t + 1.5; } }
            else if (phase == 59 && t > until) { Note("fell: " + Where(s)); Shot(dir, "d5-fell.png"); phase = 60; until = t + 0.5; }
            // a chest on the ground floor: standing under it, facing it, and the button
            else if (phase == 60 && t > until) { s.PlayMap(Ids.MAP_SHURE_GROUND_F, 256, 352); var g = s.Session.Game; g.map_y = 256; g.map_x = 272; g.gen2_pos_map = g.map; s.Session.BeginMap(); Ps2Art.MapLoaded(); phase = 61; until = t + 1.5; }
            else if (phase == 61 && t > until) { Note("under the chest: " + Where(s)); Shot(dir, "d6-chest.png"); phase = 62; until = t + 0.6; }
            else if (phase == 62) { held = Buttons.Up; if (t > until) { held = 0; phase = 63; until = t + 1; } }
            else if (phase == 63 && t > until) { press = Buttons.A; if (t > until + 0.3) { phase = 64; until = t + 2; } }
            else if (phase == 64 && t > until) { Note($"after the button: {Where(s)}, message '{s.MessageNow?.Replace((char)10, ' ')}'"); Shot(dir, "d7-opened.png"); phase = 70; floorAt = 0; until = t + 1; }
            // every dungeon floor loaded where one of its arrivals puts the party
            else if (phase == 70 && t > until)
            {
                if (floorAt >= DungeonFloors.Length) { phase = 90; thingAt = 0; until = t + 0.5; }
                else
                {
                    var f = Ps2Gen2Fields.For(DungeonFloors[floorAt]);
                    if (f == null) { Note($"floor {DungeonFloors[floorAt]}: no field"); floorAt++; }
                    else { s.PlayMap(f.map, f.anchors[0].my, f.anchors[0].mx); phase = 71; until = t + 2.5; }
                }
            }
            else if (phase == 71 && t > until) { Note($"floor {DungeonFloors[floorAt]}: " + Where(s)); Shot(dir, $"f-{DungeonFloors[floorAt]}.png"); floorAt++; phase = 70; until = t + 0.4; }
            // the dams' control panels and doors: standing below each, facing it, pressing A
            else if (phase == 90 && t > until)
            {
                if (thingAt >= Things.Length) { phase = 12; town = 13; until = t + 0.5; if (!Ps2Art.Gen2 || Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2panels") >= 0) { phase = 100; doorAt = 0; } }
                else
                {
                    var (map, slot) = Things[thingAt];
                    PlaceBy(s, map, slot, -1);
                    phase = 96; until = t + 3;
                }
            }
            else if (phase == 96 && t > until) { phase = 91; until = t + 0.6; }
            else if (phase == 91) { held = faceDown ? Buttons.Down : Buttons.Up; if (t > until) { held = 0; phase = 92; until = t + 0.4; } }
            else if (phase == 92) { press = Buttons.A; if (t > until) { phase = 93; until = t + 1.5; } }
            else if (phase == 93 && t > until)
            {
                var (map, slot) = Things[thingAt];
                Note($"map {map} object {slot}: {Where(s)}, message '{s.MessageNow?.Replace((char)10, ' ')}'");
                {
                    var o = s.Session.Game.objects[slot]; var L = s.Session.Game.party_objs[0];
                    Note($"   object id {o.id:X} at ({o.x},{o.y}) sprite ({o.sprite_x},{o.sprite_y}) hitbox {o.hitbox} render {o.render:X} routine {o.routine}; leader sprite ({L.sprite_x},{L.sprite_y}) facing {L.facing}");
                }
                Shot(dir, $"p-{map}-{slot}.png");
                thingAt++; phase = 94; until = t + 0.3;
            }
            else if (phase == 99 && t > until) { Done(dir); return; }
            // the Esper Mansion: its door espers bar the way until spoken to, then step aside;
            // the cryogenic chamber opens and Lutz's scene begins
            else if (phase == 110 && t > until) { s.PlayMap(Ids.MAP_ESPER_MANSION_F1, 464, 240); phase = 111; until = t + 3; }
            else if (phase == 111 && t > until) { s.Session.GetActor(0, out var a0); doorY = a0.y; phase = 112; until = t + 1.5; }
            else if (phase == 112)
            {
                held = Buttons.Up;
                if (t > until) { held = 0; s.Session.GetActor(0, out var a1); Note($"mansion door, before talking: walked {doorY - a1.y} px up ({Where(s)})"); Shot(dir, "m1-door.png"); phase = 113; until = t + 0.4; }
            }
            else if (phase == 113) { press = Buttons.A; if (t > until) { phase = 114; until = t + 1.2; } }
            else if (phase == 114 && t > until)
            {
                Note($"mansion door, spoken to: message '{s.MessageNow?.Replace((char)10, ' ')}', flag {s.Session.Game.flags[Consts.FLAGS_EVENT + 0x32]}");
                afterMsg = 115; phase = 94; until = t + 0.3;
            }
            else if (phase == 115 && t > until) { phase = 116; until = t + 1.5; }
            else if (phase == 116 && t > until) { s.Session.GetActor(0, out var a0); doorY = a0.y; phase = 117; until = t + 2; }
            else if (phase == 117)
            {
                held = Buttons.Up;
                if (t > until)
                {
                    held = 0; s.Session.GetActor(0, out var a1);
                    var g = s.Session.Game;
                    Note($"mansion door, after: walked {doorY - a1.y} px up; espers at x {g.objects[0].x} and {g.objects[1].x} ({Where(s)})");
                    Shot(dir, "m2-inside.png"); phase = 118; until = t + 0.5;
                }
            }
            // a later visit: the espers already aside
            else if (phase == 118 && t > until)
            {
                s.PlayMap(Ids.MAP_ESPER_MANSION_F1, 464, 240);
                var g = s.Session.Game; g.flags[Consts.FLAGS_EVENT + 0x32] = 1; g.map_y = 464; g.map_x = 240; g.gen2_pos_map = -1;
                s.Session.BeginMap(); Ps2Art.MapLoaded();
                phase = 119; until = t + 3;
            }
            else if (phase == 119 && t > until)
            {
                var g = s.Session.Game;
                Note($"mansion, a later visit: espers at x {g.objects[0].x} and {g.objects[1].x}, frames {g.objects[0].frame} {g.objects[1].frame}");
                Shot(dir, "m3-later.png"); phase = 120; until = t + 0.3;
            }
            else if (phase == 120 && t > until)
            {
                s.PlayMap(Ids.MAP_ESPER_MANSION_B1, 224, 256);
                var g = s.Session.Game; g.flags[Consts.FLAGS_EVENT + 0x33] = 2; g.map_y = 224; g.map_x = 256; g.gen2_pos_map = -1;
                s.Session.BeginMap(); Ps2Art.MapLoaded();
                phase = 121; since = t; until = t + 45;
            }
            else if (phase == 121 && (t > until || s.Session.Mode != GameMode.Map || s.SceneMenu != null))
            {
                Note($"chamber: after {t - since:F0} s: {Where(s)}");
                Shot(dir, "m4-chamber.png"); phase = 130; fallAt = 0; until = t + 1.5;
            }
            // walking off a ledge: Naval's void (down to the floor below, or on down), the
            // Crevice's holes (where gen2 lands one)
            else if (phase == 130 && t > until)
            {
                if (fallAt >= FallFloors.Length || !Ps2Art.Gen2) { phase = 99; until = t + 0.5; }
                else
                {
                    int map = FallFloors[fallAt];
                    var f = Ps2Gen2Fields.For(map);
                    s.PlayMap(map, f.anchors[0].my, f.anchors[0].mx);
                    var g = s.Session.Game;
                    bool placed = false;
                    for (int y = 16; y < f.h - 16 && !placed; y += 16)
                        for (int x = 16; x < f.w - 32 && !placed; x += 16)
                        {
                            bool here = !f.CellSolid(y, x) && !f.CellPit(y, x) && f.TriggerAt(y, x, id => f.steps.ContainsKey(id) || f.holes.ContainsKey(id)) < 0;
                            bool drop = !f.CellSolid(y, x + 16) && (f.CellPit(y, x + 16) || f.TriggerAt(y, x + 16, id => f.holes.ContainsKey(id)) >= 0);
                            if (!here || !drop) continue;
                            g.map_y = (ushort)y; g.map_x = (ushort)x; g.gen2_pos_map = map;
                            s.Session.BeginMap(); Ps2Art.MapLoaded(); placed = true;
                        }
                    if (!placed) { Note($"floor {map}: no ledge found"); fallAt++; }
                    else { phase = 131; until = t + 2; }
                }
            }
            else if (phase == 131 && t > until) { Note($"floor {FallFloors[fallAt]}, on the ledge: " + Where(s)); Shot(dir, $"n-{FallFloors[fallAt]}-ledge.png"); phase = 132; until = t + 3; }
            else if (phase == 132) { held = Buttons.Right; if (s.Session.Game.map != FallFloors[fallAt] || t > until) { held = 0; phase = 133; until = t + 3; } }
            else if (phase == 133 && t > until) { Note($"floor {FallFloors[fallAt]}, stepped off: " + Where(s)); Shot(dir, $"n-{FallFloors[fallAt]}-fell.png"); fallAt++; phase = 130; until = t + 0.3; }
            // the doors: shut, the gap cannot be walked; open (their flag set), it can
            else if (phase == 100 && t > until)
            {
                if (doorAt >= Doors.Length * 2) { phase = 110; until = t + 0.5; }
                else
                {
                    var (map, slot) = Doors[doorAt / 2];
                    bool open = doorAt % 2 == 1;
                    PlaceBy(s, map, slot, open ? doorFlag : -1);
                    if (!open) doorFlag = s.Session.Game.objects[slot].subtype;
                    phase = 101; until = t + 3;
                }
            }
            else if (phase == 101 && t > until) { s.Session.GetActor(0, out var a0); doorY = a0.y; phase = 102; until = t + 2.5; }
            else if (phase == 102)
            {
                held = faceDown ? Buttons.Down : Buttons.Up;
                if (t > until)
                {
                    held = 0;
                    s.Session.GetActor(0, out var a1);
                    var (map, slot) = Doors[doorAt / 2];
                    Note($"door on map {map} {(doorAt % 2 == 1 ? "open" : "shut")}: walked {Math.Abs(a1.y - doorY)} px towards it ({Where(s)})");
                    doorAt++; phase = 100; until = t + 0.3;
                }
            }
            // the message away: A and B in turn, for at most 6 s
            else if (phase == 94) { phase = 95; giveUp = t + 6; }
            else if (phase == 95)
            {
                bool busy = s.SceneMenu != null || s.PendingMessages > 0 || s.Choosing;
                if (busy && t < giveUp) { if (t > until) { press = (int)(t * 2) % 2 == 0 ? Buttons.A : Buttons.B; until = t + 0.35; } }
                else { if (busy) Note("  (the message stayed up)"); phase = afterMsg; afterMsg = 90; until = t + 0.3; }
            }
            else if (phase == 0 && t > 3) { s.PlayMap(Ids.MAP_PASEO, 0x120, 0x2D0); phase = 1; until = t + 2; }           // a new game's place
            else if (phase == 1 && t > until) { Note("start: " + Where(s)); Shot(dir, "g2-1-start.png"); phase = 2; until = t + 3; }
            else if (phase == 2) { held = t < until - 1.5 ? Buttons.Down : Buttons.Left; if (t > until) { held = 0; Note("walked: " + Where(s)); Shot(dir, "g2-2-walk.png"); phase = 80; until = t + 1; } }
            else if (phase == 80 && t > until) { phase = 81; until = t + 0.35; }
            else if (phase == 81) { held = Buttons.Right; if (t > until) { held = 0; Shot(dir, "g2-2-right.png"); phase = 3; until = t + 1; } }
            else if (phase == 3 && t > until) { s.PlayMap(Ids.MAP_PASEO, 96, 928); phase = 4; until = t + 1.5; }     // before the weapon store
            else if (phase == 4 && t > until) { Note("before the store: " + Where(s)); Shot(dir, "g2-3-door.png"); phase = 5; until = t + 4; }
            else if (phase == 5) { held = Buttons.Up; if (s.SceneMenu != null || t > until) { held = 0; Note("walked up: " + Where(s)); phase = 6; until = t + 1.5; } }
            else if (phase == 6 && t > until) { Shot(dir, "g2-4-store.png"); phase = 7; until = t + 1; }
            else if (phase == 7 && t > until)
            {
                if (s.SceneMenu != null || s.PendingMessages > 0) { press = Buttons.B; until = t + 0.6; }
                else { Note("left the store: " + Where(s)); phase = 8; until = t + 1.5; }
            }
            else if (phase == 8 && t > until) { Shot(dir, "g2-5-out.png"); phase = 9; until = t + 1; }
            else if (phase == 9 && t > until) { s.PlayMap(Ids.MAP_PASEO, 144, 32); phase = 10; until = t + 4; }       // by the west gate
            else if (phase == 10) { held = Buttons.Left; if (s.Session.Game.map != Ids.MAP_PASEO || t > until) { held = 0; Note("west gate: " + Where(s)); phase = 11; until = t + 2; } }
            else if (phase == 11 && t > until) { Shot(dir, "g2-6-gate.png"); phase = 30; until = t + 0.5; dirIndex = 0; }
            // on the overworld outside Paseo: walk to the nearest entrance (across, then up or down)
            else if (phase == 30 && t > until) { phase = 32; until = t + 8; }
            else if (phase == 32)
            {
                var g = s.Session.Game;
                if (g.map == Ids.MAP_PASEO || t > until || g.gen2 == null)
                {
                    held = 0;
                    if (g.map == Ids.MAP_PASEO) { Note("back into Paseo: " + Where(s)); Shot(dir, "g2-7-back-in.png"); }
                    else Note("did not get back into Paseo: " + Where(s));
                    phase = 31; until = t + 1;
                }
                else
                {
                    s.Session.GetActor(0, out var lead);
                    Ps2Gen2Field.Box best = default; int bestD = int.MaxValue;
                    foreach (var b in g.gen2.triggers)
                    {
                        if (!g.gen2.steps.ContainsKey(b.id)) continue;
                        int d = Math.Abs(b.y + b.h / 2 - lead.y) + Math.Abs(b.x + b.w / 2 - lead.x);
                        if (d < bestD) { bestD = d; best = b; }
                    }
                    int cx = best.x + best.w / 2, cy = best.y + best.h / 2;
                    held = Math.Abs(cx - lead.x) > 8 ? (cx > lead.x ? Buttons.Right : Buttons.Left)
                                                     : (cy > lead.y ? Buttons.Down : Buttons.Up);
                }
            }
            else if (phase == 31 && t > until) { s.PlayMap(Ids.MAP_DEZOLIS_SKURE, 0x4F0, 0x3C0); phase = 33; until = t + 3; }
            else if (phase == 33 && t > until) { Note("Dezolis: " + Where(s)); Shot(dir, "g2-8-dezolis.png"); phase = 40; until = t + 0.5; }
            // the jet scooter on gen2's Motavia: riding from where the story hands it over
            else if (phase == 40 && t > until)
            {
                s.PlayMap(Ids.MAP_MOTA_OVERWORLD, 0x730, 0x590);
                var g = s.Session.Game;
                g.map_y = 0x730; g.map_x = 0x590; g.flags[Consts.FLAGS_EVENT + 0x06] = 1; g.jet_scooter = 1; g.scooter_y = 0x730; g.scooter_x = 0x590; g.scooter_gen2 = false;
                s.Session.BeginMap(); Ps2Art.MapLoaded();
                phase = 41; until = t + 2;
            }
            else if (phase == 41 && t > until) { Note("scooter: " + Where(s) + $", scooter {s.Session.Game.scooter_y},{s.Session.Game.scooter_x}"); Shot(dir, "g2-9-scooter.png"); phase = 42; until = t + 6; }
            else if (phase == 42) { held = t < until - 3 ? Buttons.Down : Buttons.Left; if (t > until) { held = 0; Note("scooter sailed: " + Where(s)); Shot(dir, "g2-10-sailed.png"); phase = 12; until = t + 0.5; } }
            // the other towns, each where the overworld puts the party: a look and a walk
            else if (phase == 12 && t > until)
            {
                if (town > 12) { phase = 20; until = t + 0.5; }
                else
                {
                    int y = 0x100, x = 0x100;
                    byte[] tr = Ps2.ps2_map_transitions;
                    for (int from = 3; from >= 0; from--)                // from an overworld (maps 0-3)
                        for (int k = Ps2.ps2_maps[from].transitions; k + 5 < tr.Length && tr[k] != 0xFF; k += 6)
                            if (tr[k + 2] == 0 && tr[k + 3] == town) { y = tr[k + 4] << 4; x = tr[k + 5] << 4; }
                    s.PlayMap(town, y, x); phase = 13; until = t + 1.5;
                }
            }
            else if (phase == 13 && t > until) { Note($"town {town}: " + Where(s)); Shot(dir, $"g2-town-{town}.png"); phase = 14; until = t + 2; }
            else if (phase == 14) { held = Buttons.Up; if (t > until) { held = 0; Note($"town {town} walked: " + Where(s)); town++; phase = 12; until = t + 0.5; } }
            else if (phase == 20 && t > until)
            {
                File.WriteAllText(Path.Combine(dir, "gen2check.txt"), log.ToString());
                SessionState.EraseString(KeyDir);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
                return;
            }
            Buttons h = held | press;
            s.scriptedInput = () => h;
        }
    }
}
