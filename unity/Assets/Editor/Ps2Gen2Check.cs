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
        // -ps2native: the dungeons gen2 rebuilt (gen_gen2_fields.py NATIVE): every floor
        // (the original's map + 256 * which of its gen2 floors), a stair into each, some things
        static readonly int[] NativeFloors =
        {
            27, 28, 28 + 256, 28 + 512, 29, 29 + 256, 30, 32, 34, 35, 18, 62, 62 + 256, 62 + 512, 62 + 768, 63, 63 + 256,
            2, 1, 2 + 256, 65, 83, 84, 85, 88, 86, 89, 87, 90, 91, 92, 95, 93, 96, 94, 97, 98, 99, 100,
        };
        // (floor, object slot): the door, a chest and Teim in Nido; the tower's door, organ and a
        // panel; the Maruera tree; Gaira's panel; a Motavian in Roron
        static readonly (int, int)[] NativeThings =
        {
            (27, 0), (28, 0), (29 + 256, 0), (63, 0), (63, 1), (63 + 256, 2), (18, 0), (65, 0), (30, 1),
        };
        // -ps2story: the pictures gen2 adds (Dezolis's ship, Motavia's lake) and its sprites for
        // chests, doors and characters: (map + 256 * gen2 floor, object slot to stand by, flag to set or -1)
        static readonly (int, int, int)[] Looks =
        {
            (27, 0, -1), (28, 0, -1), (1, 10, -1), (17, 2, -1), (100, 0, -1), (18, 0, -1),
        };
        static int lookAt;
        // -ps2battle: fights with gen2's monsters (Ps2Gen2Battle): enemy ids, one of each family
        static readonly int[] BattleEnemies = { 1, 4, 7, 10, 13, 19, 22, 28, 31, 37, 43, 49, 52, 64, 67, 70, 88, 94, 106, 115, 118, 121, 124, 125 };
        // -ps2party: the party fighting, four at a time (each with a weapon of their kind)
        static readonly int[][] PartyFights = { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 }, new[] { 2, 0, 5, 3 } };
        static readonly int[] Weapons = { Ids.ITEM_SWORD, Ids.ITEM_KNIFE, Ids.ITEM_SHOTGUN, Ids.ITEM_DAGGER, Ids.ITEM_SCALPEL, Ids.ITEM_SLASHER, Ids.ITEM_SWORD, Ids.ITEM_DAGGER };
        static int[] fighting;
        // -ps2techs: the same fights, each member casting a technique (Ids.TECH_*)
        static readonly int[][] TechFights = { new[] { 0x01, 0x04, 0x07, 0x0A }, new[] { 0x12, 0x15, 0x18, 0x27 }, new[] { 0x34, 0x0D, 0x03, 0x28 } };
        static bool castTechs;
        static int battleAt, battleShots;
        static double battleSince;
        static int nativeAt;
        static string nativeWas;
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
            Ps2Art.FillScreen = Array.IndexOf(a, "-ps2fill") >= 0;     // -ps2fill: in fill screen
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
            return $"mode {s.Session.Mode}, map {g.map}{(g.gen2_sub != 0 ? "/" + g.gen2_sub : "")}, gen2 {(g.gen2 != null ? g.gen2.gen2 : -1)}, leader ({lead.x},{lead.y}){scene}";
        }

        /// <summary>A new game on the map, the party a step from the object on the side it is met
        /// from (faceDown: from above); `flag` >= 0 sets that event flag first (an opened door).</summary>
        static void PlaceBy(Ps2TestScene s, int map, int slot, int flag)
        {
            var f = Ps2Gen2Fields.For(map);
            if (f == null) { s.PlayMap(map & 255, 0, 0); return; }
            s.PlayMap(map & 255, f.anchors[0].my, f.anchors[0].mx);
            map &= 255;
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

        static Buttons faceHeld;

        /// <summary>Motavia, at the lake's edge on gen2's map, Climatrol shut down (filled) or not.</summary>
        static void LakeAt(Ps2TestScene s, bool full)
        {
            var f = Ps2Gen2Fields.For(Ids.MAP_MOTA_OVERWORLD);
            s.PlayMap(Ids.MAP_MOTA_OVERWORLD, f.anchors[0].my, f.anchors[0].mx);
            var g = s.Session.Game;
            g.flags[Consts.FLAGS_EVENT + 0x25] = (byte)(full ? 1 : 0);
            (g.map_y, g.map_x) = f.NearestFree(1160, 1000);          /* just below the lake */
            g.gen2_pos_map = g.map;
            s.Session.BeginMap(); Ps2Art.MapLoaded();
        }

        static int CountObjects(Ps2TestScene s)
        {
            int n = 0;
            foreach (var o in s.Session.Game.objects) if (o.id != 0) n++;
            return n;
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
            // an error in a step ends the run with what was noted (not the same error every frame)
            try { Step(); }
            catch (Exception e)
            {
                Note("stopped by an error: " + e);
                string d = SessionState.GetString(KeyDir, "");
                if (d != "") Done(d);
            }
        }

        static void Step()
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
            else if (phase == 0 && t > 3 && Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2native") >= 0) { phase = 200; nativeAt = 0; until = t; }
            else if (phase == 0 && t > 3 && Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2story") >= 0) { phase = 300; until = t; }
            else if (phase == 0 && t > 3 && Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2battle") >= 0) { phase = 400; battleAt = 0; until = t; }
            else if (phase == 0 && t > 3 && Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2party") >= 0) { phase = 400; battleAt = 0; fighting = PartyFights[0]; until = t; }
            else if (phase == 0 && t > 3 && Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2techs") >= 0) { phase = 400; battleAt = 0; fighting = PartyFights[0]; castTechs = true; until = t; }
            // a fight with each: from the map, as a random encounter starts one; the party strong
            // enough to last (shots: the enemies standing, then while they act)
            else if (phase == 400 && t > until)
            {
                if (battleAt >= BattleEnemies.Length || fighting != null && battleAt >= PartyFights.Length) { phase = 99; until = t + 0.5; }
                else
                {
                    int want = BattleEnemies[battleAt], formation = -1;
                    for (int k = 0; k < Ps2.ps2_formations.Length && formation < 0; k++)
                        if (Ps2.ps2_formations[k].enemy1 == want) formation = k + 1;
                    if (formation < 0) { Note($"enemy {want}: no formation"); battleAt++; }
                    else
                    {
                        // each fight in another place (its battle room in the Gen 2 mode)
                        int[] places = { 0, 23, 50, 43, 36, 3, 20, 83, 30, 19, 48, 40 };
                        int pm = places[battleAt % places.Length];
                        var pf = Ps2Gen2Fields.For(pm);
                        if (pf != null && Ps2Art.Gen2) s.PlayMap(pm, pf.anchors[0].my, pf.anchors[0].mx);
                        else s.PlayMap(Ids.MAP_PASEO, 0x120, 0x2D0);
                        var g = s.Session.Game;
                        var rolf = g.chars[Ids.CHAR_ROLF];
                        rolf.max_hp = rolf.hp = 999; rolf.level = 50; rolf.defense = 999;
                        if (fighting != null)
                        {
                            fighting = PartyFights[battleAt];
                            g.party_count_m1 = (ushort)(fighting.Length - 1);
                            for (int k = 0; k < fighting.Length; k++)
                            {
                                int c = fighting[k];
                                g.party[k] = (ushort)c;
                                var st = g.chars[c];
                                st.max_hp = st.hp = 999; st.level = 50; st.defense = 999; st.attack_mod = 60; st.agility = 50;
                                st.equip[Consts.EQ_RIGHT] = (byte)Weapons[c];
                            }
                        }
                        g.battle.formation = (ushort)formation;
                        g.game_mode = (byte)Ids.GAMEMODE_BATTLE;
                        phase = 401; until = t + 3; battleShots = 0;
                    }
                }
            }
            else if (phase == 401 && t > until)
            {
                // the opening pages away, then the enemies standing
                if (s.Battle != null && s.Battle.Message != null) { press = (int)(t * 3) % 2 == 0 ? Buttons.A : Buttons.None; until = t + 0.4; }
                else
                {
                    Note($"enemy {BattleEnemies[battleAt]}: battle {s.Battle != null}, gen2 {Ps2Gen2Battle.Has(BattleEnemies[battleAt])}");
                    Shot(dir, $"b-{BattleEnemies[battleAt]}-stand.png"); phase = 402; until = t + 1; battleSince = t;
                    if (castTechs)
                        for (int k = 0; k < fighting.Length; k++)
                        {
                            var st = s.Session.Game.chars[fighting[k]];
                            int tech = TechFights[battleAt][k];
                            st.tp = st.max_tp = 999; st.battle_techs = 8;
                            bool heal = tech >= 0x27 && tech <= 0x2C || tech == 0x0D;
                            Ps2.ps2_battle_set_command(s.Session.Game, (uint)fighting[k], (ushort)Consts.CMD_TECH, (ushort)tech, (ushort)(heal ? fighting[k] : 0));
                        }
                }
            }
            else if (phase == 402 && t > until)
            {
                // FIGHT, then shots through the round (the enemies' turns among them)
                if (s.Battle == null || t > battleSince + 14 || battleShots >= (fighting != null ? 10 : 6)) { battleAt++; phase = 400; until = t + 0.5; }
                else if (s.Battle.Message == null) { press = Buttons.A; until = t + 0.6; }
                else
                {
                    Note($"   {s.Battle.Message?.Replace((char)10, ' ')} | {s.BattleInfo}");
                    if (System.Text.RegularExpressions.Regex.IsMatch(s.BattleInfo ?? "", fighting != null ? @" actor ([0-7]) hit" : @" actor (8|9|1[0-5]) hit"))
                    { Shot(dir, $"b-{BattleEnemies[battleAt]}-act{battleShots}.png"); battleShots++; }
                    press = Buttons.A; until = t + 0.35;
                }
            }
            // the ship: landed by it (as the roof scene leaves one), walking up into it opens its scene
            else if (phase == 300 && t > until) { s.PlayMap(Ids.MAP_DEZOLIS_SKURE, 0x4F0, 0x3C0); phase = 301; until = t + 3; }
            else if (phase == 301 && t > until) { Note("landed on Dezolis: " + Where(s)); Shot(dir, "s-ship.png"); phase = 302; until = t + 1.5; }
            else if (phase == 302) { held = Buttons.Up; if (s.SceneMenu != null || t > until) { held = 0; phase = 303; until = t + 1.5; } }
            else if (phase == 303 && t > until) { Note("walked into the ship: " + Where(s)); Shot(dir, "s-ship-scene.png"); afterMsg = 310; phase = 94; until = t + 0.3; }
            // Motavia's lake: dry before Climatrol, water after
            else if (phase == 310 && t > until) { LakeAt(s, false); phase = 311; until = t + 3; }
            else if (phase == 311 && t > until) { Note("the lake before Climatrol: " + Where(s)); Shot(dir, "s-lake-dry.png"); LakeAt(s, true); phase = 312; until = t + 3; }
            else if (phase == 312 && t > until) { Note("the lake after Climatrol: " + Where(s)); Shot(dir, "s-lake-full.png"); phase = 320; lookAt = 0; until = t + 0.5; }
            // things drawn with gen2's sprites
            else if (phase == 320 && t > until)
            {
                if (lookAt >= Looks.Length) { phase = 99; until = t + 0.5; }
                else
                {
                    var (key, slot, flag) = Looks[lookAt];
                    if (slot >= 0) PlaceBy(s, key, slot, flag);
                    else { var f = Ps2Gen2Fields.For(key); s.PlayMap(key & 255, f.anchors[0].my, f.anchors[0].mx); }
                    phase = 321; until = t + 3;
                }
            }
            else if (phase == 321 && t > until)
            {
                var (key, slot, _) = Looks[lookAt];
                string what = slot >= 0 ? $"object {slot} id {s.Session.Game.objects[slot].id:X}" : "";
                bool pic = Ps2Gen2Fields.FullSize(key, out var pb, out _);
                Note($"look {key & 255}/{key >> 8} {what}: {Where(s)}, picture {(pic ? pb.width + "x" + pb.height : "none")}");
                Shot(dir, $"s-look-{key & 255}-{key >> 8}.png"); lookAt++; phase = 320; until = t + 0.3;
            }
            // each floor, where its first known point puts the party
            else if (phase == 200 && t > until)
            {
                if (nativeAt >= NativeFloors.Length) { phase = 210; nativeAt = 0; until = t + 0.5; }
                else
                {
                    var f = Ps2Gen2Fields.For(NativeFloors[nativeAt]);
                    if (f == null) { Note($"floor {NativeFloors[nativeAt]}: no field"); nativeAt++; }
                    else { s.PlayMap(f.map, f.anchors[0].my, f.anchors[0].mx); phase = 201; until = t + 2.5; }
                }
            }
            else if (phase == 201 && t > until)
            {
                int key = NativeFloors[nativeAt];
                Note($"floor {key & 255}/{key >> 8}: {Where(s)}, {CountObjects(s)} objects");
                Shot(dir, $"g-{key & 255}-{key >> 8}.png"); nativeAt++; phase = 200; until = t + 0.4;
            }
            // a stair into each floor, taken back: standing where it puts one, walking into it
            else if (phase == 210 && t > until)
            {
                if (nativeAt >= NativeFloors.Length || !Ps2Art.Gen2) { phase = 220; thingAt = 0; until = t + 0.5; }
                else
                {
                    int key = NativeFloors[nativeAt];
                    var f = Ps2Gen2Fields.For(key);
                    held = 0;
                    bool found = false;
                    foreach (int other in NativeFloors)
                    {
                        var o = Ps2Gen2Fields.For(other);
                        if (o == null || f == null || found) continue;
                        foreach (var kv in o.links)
                        {
                            var to = kv.Value;
                            if (found || (to.map | to.sub << 8) != key) continue;
                            // the stair of this floor nearest where one arrives, and the way to it
                            long best = long.MaxValue; int dy = 0, dx = 0;
                            foreach (var b in f.triggers)
                            {
                                if (!f.links.ContainsKey(b.id)) continue;
                                int cy = b.y + b.h / 2 - (to.y + 8), cx = b.x + b.w / 2 - (to.x + 8);
                                long d = (long)cy * cy + (long)cx * cx;
                                if (d < best) { best = d; dy = Math.Abs(cy) >= Math.Abs(cx) ? Math.Sign(cy) : 0; dx = dy == 0 ? Math.Sign(cx) : 0; }
                            }
                            s.PlayMap(f.map, f.anchors[0].my, f.anchors[0].mx);
                            var g = s.Session.Game;
                            g.gen2_sub = key >> 8; g.map_y = to.y; g.map_x = to.x; g.gen2_falling = true;
                            s.Session.BeginMap(); Ps2Art.MapLoaded();
                            held = dy > 0 ? Buttons.Down : dy < 0 ? Buttons.Up : dx > 0 ? Buttons.Right : Buttons.Left;
                            found = true;
                        }
                    }
                    if (!found) { Note($"floor {key & 255}/{key >> 8}: no stair leads to it"); nativeAt++; }
                    else { nativeWas = Where(s); var keep = held; held = 0; faceHeld = keep; phase = 211; until = t + 1.5; }
                }
            }
            else if (phase == 211 && t > until) { phase = 212; until = t + 1.5; }
            else if (phase == 212)
            {
                held = faceHeld;
                if (t > until)
                {
                    held = 0;
                    int key = NativeFloors[nativeAt];
                    Note($"floor {key & 255}/{key >> 8} stair: from {nativeWas} to {Where(s)}");
                    nativeAt++; phase = 210; until = t + 1.5;
                }
            }
            // some of the things: below each, facing it, pressing A
            else if (phase == 220 && t > until)
            {
                if (thingAt >= NativeThings.Length) { phase = 99; until = t + 0.5; }
                else
                {
                    var (map, slot) = NativeThings[thingAt];
                    PlaceBy(s, map, slot, -1);
                    phase = 221; until = t + 3;
                }
            }
            else if (phase == 221 && t > until) { phase = 222; until = t + 0.6; }
            else if (phase == 222) { held = faceDown ? Buttons.Down : Buttons.Up; if (t > until) { held = 0; phase = 223; until = t + 0.4; } }
            else if (phase == 223) { press = Buttons.A; if (t > until) { phase = 224; until = t + 1.5; } }
            else if (phase == 224 && t > until)
            {
                var (map, slot) = NativeThings[thingAt];
                var o = s.Session.Game.objects[slot];
                Note($"floor {map & 255}/{map >> 8} object {slot} (id {o.id:X} at ({o.x},{o.y})): {Where(s)}, message '{s.MessageNow?.Replace((char)10, ' ')}'");
                Shot(dir, $"h-{map & 255}-{map >> 8}-{slot}.png");
                thingAt++; afterMsg = 220; phase = 94; until = t + 0.3;
            }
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
