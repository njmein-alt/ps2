// Ps2SceneCheck.cs - checks the building screens (Ps2SceneMenu):
//   1. Walk through the main services and check their effect: buying, selling,
//      healing, reviving, saving and loading, teleporting, the library, regrouping.
//   2. Every building entrance in the map data, and every story scene, survives
//      random button presses and can always be left.
//
// Menu: PS2 > Scene Check. Also run by ps2cs/verify.ps1.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using static PhantasyStar2.Ps2;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2SceneCheck
    {
        static readonly List<string> problems = new List<string>();
        static readonly StringBuilder said = new StringBuilder();

        static void Expect(bool ok, string what)
        {
            if (!ok) problems.Add(what);
        }

        struct Door
        {
            public int map, scene, portrait, param0, param1;
        }

        static List<Door> Doors()
        {
            var doors = new List<Door>();
            byte[] t = ps2_map_transitions;
            for (int map = 0; map < PS2_MAP_COUNT; map++)
                for (int p = ps2_maps[map].transitions; p + 5 < t.Length && t[p] != 0xFF; p += 6)
                    if (t[p + 2] != 0)
                        doors.Add(new Door { map = map, scene = t[p + 2], portrait = t[p + 3], param0 = t[p + 4], param1 = t[p + 5] });
            return doors;
        }

        static Door Find(int scene, int map)
        {
            foreach (var d in Doors())
                if (d.scene == scene && d.map == map) return d;
            return new Door { map = map, scene = scene };
        }

        static void Enter(Ps2Game g, Door d)
        {
            g.map = (ushort)d.map;
            g.scene = (ushort)d.scene;
            g.portrait = (ushort)d.portrait;
            g.scene_param[0] = (ushort)d.param0;
            g.scene_param[1] = (ushort)d.param1;
            g.game_mode = (byte)GAMEMODE_SCENE;
        }

        /// <summary>Reads pages until the choices open (or the scene ends).</summary>
        static void Read(Ps2SceneMenu m)
        {
            for (int n = 0; !m.Done && !m.Choosing && n < 500; n++)
            {
                said.Append(m.Message).Append(' ');
                m.Press(Buttons.A);
            }
            if (m.Message != null) said.Append(m.Message).Append(' ');
        }

        static bool Pick(Ps2SceneMenu m, int value, string what)
        {
            Read(m);
            for (int i = 0; i < m.Options.Count; i++)
            {
                if (m.CursorValue == value) { m.Press(Buttons.A); return true; }
                m.Press(m.Columns > 0 ? Buttons.Right : Buttons.Down);      // a grid steps along its rows
            }
            problems.Add($"{what}: no choice {value} among [{string.Join(", ", m.Options)}]");
            return false;
        }

        /// <summary>Leaves by pressing B until the screen closes.</summary>
        static bool Leave(Ps2SceneMenu m)
        {
            for (int n = 0; n < 600 && !m.Done; n++)
            {
                if (m.Message != null) said.Append(m.Message).Append(' ');
                m.Press(Buttons.B);
            }
            return m.Done;
        }

        static Ps2SceneMenu Open(Ps2Session s, Door d, IPs2SaveSlots saves = null)
        {
            said.Clear();
            Enter(s.Game, d);
            return new Ps2SceneMenu(s, saves ?? new Ps2MemorySaves());
        }

        static void End(Ps2SceneMenu m, Ps2Session s, string what)
        {
            Expect(Leave(m), what + ": could not leave");
            Expect(s.Mode == GameMode.Map, $"{what}: ended in mode {s.Mode}");
            m.Dispose();
        }

        // ---- 1. the services -------------------------------------------------------------

        static void ItemShop()
        {
            var s = new Ps2Session(1);
            Ps2Game g = s.Game;
            var m = Open(s, Find(SCENE_ITEM_STORE, MAP_PASEO));
            int count = g.chars[CHAR_ROLF].item_count;
            Pick(m, 0, "shop buy");                                   // BUY
            Pick(m, ITEM_MONOMATE, "shop buy");
            Pick(m, CHAR_ROLF, "shop buy");
            Expect(g.money == 180 && g.chars[CHAR_ROLF].item_count == count + 1,
                   $"shop buy: money {g.money}, items {g.chars[CHAR_ROLF].item_count}");
            Read(m);
            m.Press(Buttons.B);                                       // stop buying
            Pick(m, 1, "shop sell");                                  // SELL
            Pick(m, CHAR_ROLF, "shop sell");
            Pick(m, count, "shop sell");                              // the Monomate just bought
            Read(m);
            Expect(m.Options.Count == 2 && said.ToString().Contains("Let's say 10"), "shop sell: no offer: " + said);
            Expect(!said.ToString().Contains("That's too bad"), "shop sell: the refusal line showed with the offer");
            Pick(m, 1, "shop sell");                                  // YES
            Expect(g.money == 190 && g.chars[CHAR_ROLF].item_count == count, $"shop sell: money {g.money}");
            End(m, s, "item shop");
        }

        static void WeaponShop()
        {
            var s = new Ps2Session(2);
            Ps2Game g = s.Game;
            g.money = 100000;
            var door = Find(SCENE_WEAPON_STORE, MAP_PASEO);
            byte unusable = 0;
            foreach (byte item in ps2_store_items[door.param1])
                if (item != 0 && (ps2_items[item].equip_mask & 1) == 0) { unusable = item; break; }
            Expect(unusable != 0, "weapon shop: Rolf can use everything here, the question is untested");
            var m = Open(s, door);
            int count = g.chars[CHAR_ROLF].item_count;
            Pick(m, unusable, "weapon shop");
            Pick(m, CHAR_ROLF, "weapon shop");
            Pick(m, 0, "weapon shop");                                // NO, don't buy it anyway
            Expect(g.money == 100000 && g.chars[CHAR_ROLF].item_count == count, "weapon shop: NO still bought it");
            Pick(m, unusable, "weapon shop");
            Pick(m, CHAR_ROLF, "weapon shop");
            Pick(m, 1, "weapon shop");                                // YES
            Expect(g.money == 100000 - ps2_items[unusable].price && g.chars[CHAR_ROLF].item_count == count + 1,
                   "weapon shop: YES did not buy it");
            End(m, s, "weapon shop");
        }

        static void HospitalAndCloneLab()
        {
            var s = new Ps2Session(3);
            Ps2Game g = s.Game;
            g.money = 1000;
            g.chars[CHAR_ROLF].hp = 3;
            var door = Find(SCENE_HOSPITAL, MAP_PASEO);
            var m = Open(s, door);
            Pick(m, 0, "hospital");                                   // HEAL
            Pick(m, 1, "hospital");                                   // YES
            Expect(g.chars[CHAR_ROLF].hp == g.chars[CHAR_ROLF].max_hp && g.money == 1000 - door.param0,
                   $"hospital: hp {g.chars[CHAR_ROLF].hp}, money {g.money}, rate {door.param0}");
            End(m, s, "hospital");

            g.party_count_m1 = 1; g.party[1] = CHAR_NEI;
            g.chars[CHAR_NEI].hp = 0;
            int price = g.chars[CHAR_NEI].level * 20, money = (int)g.money;
            m = Open(s, Find(SCENE_CLONE_LABS, MAP_PASEO));
            Pick(m, CHAR_NEI, "clone lab");
            Pick(m, 1, "clone lab");                                  // YES
            Expect(g.chars[CHAR_NEI].hp == g.chars[CHAR_NEI].max_hp && g.money == money - price,
                   $"clone lab: hp {g.chars[CHAR_NEI].hp}, money {g.money}");
            End(m, s, "clone lab");
        }

        static void SaveAndLoad()
        {
            var s = new Ps2Session(4);
            Ps2Game g = s.Game;
            g.money = 4321;
            var saves = new Ps2MemorySaves();
            var m = Open(s, Find(SCENE_DATA_MEMORY, MAP_PASEO), saves);
            Pick(m, 1, "data memory");                                // YES, save
            Pick(m, 2, "data memory");                                // slot 3
            foreach (char c in "SAVE") Pick(m, c, "data memory: file name " + c);
            Pick(m, 102, "data memory: END");
            Read(m);
            m.Dispose();
            var image = saves.Read(2);
            Expect(image != null && saves.Read(0) == null, "data memory: nothing saved in slot 3");
            if (image == null) return;
            Expect(ps2_save_name(image) == "SAVE", $"data memory: the file is called '{ps2_save_name(image)}'");
            // the slot list shows the name
            m = Open(s, Find(SCENE_DATA_MEMORY, MAP_PASEO), saves);
            Pick(m, 1, "data memory again");
            Read(m);
            Expect(m.Options.Count > 2 && m.Options[2].Contains("SAVE"), "data memory: the slot list does not show the name: " + string.Join(", ", m.Options));
            Leave(m);
            m.Dispose();
            var t = new Ps2Session(5);
            Expect(ps2_load_from(t.Game, image) != 0 && t.Game.money == 4321 && t.Game.map == MAP_PASEO,
                   $"data memory: loaded money {t.Game.money}, map {t.Game.map}");
        }

        static void Teleport()
        {
            var s = new Ps2Session(6);
            Ps2Game g = s.Game;
            g.money = 500;
            g.flags[FLAGS_TOWN] = (byte)MAP_PASEO;
            g.flags[FLAGS_TOWN + 1] = (byte)MAP_ARIMA;
            var m = Open(s, Find(SCENE_TELEPORT_STATION, MAP_PASEO));
            Pick(m, MAP_ARIMA, "teleport");
            Pick(m, 1, "teleport");                                   // YES
            Expect(g.map == MAP_ARIMA && g.money == 440, $"teleport: map {g.map}, money {g.money}");
            End(m, s, "teleport");
        }

        static void Library()
        {
            var s = new Ps2Session(7);
            var m = Open(s, new Door { map = MAP_PASEO, scene = SCENE_LIBRARY });
            Pick(m, 4, "library");                                    // MOTHER BRAIN, a speech over three entries
            Read(m);
            string heard = said.ToString().Replace('\n', ' ');
            Expect(heard.Contains("huge computer") && heard.Contains("who made Mother"),
                   "library: the speech is incomplete: " + heard);
            End(m, s, "library");
        }

        static void FirstArrivalHome()
        {
            var s = new Ps2Session(9);
            var m = Open(s, Find(SCENE_ROLF_HOUSE, MAP_PASEO));
            End(m, s, "first arrival home");
            Expect(s.Game.party_count_m1 == 1 && s.Game.party[1] == CHAR_NEI && s.Game.party_joined == 1,
                   $"first arrival home: party {s.Game.party_count_m1 + 1}, joined {s.Game.party_joined}");
            Expect(said.ToString().Contains("Nei"), "first arrival home: Nei's lines did not show: " + said);
        }

        static void RolfHouse()
        {
            var s = new Ps2Session(8);
            Ps2Game g = s.Game;
            // Nei and two companions have joined; Rolf and Nei are out
            g.party_count_m1 = 1; g.party[1] = CHAR_NEI;
            g.party_joined = g.party_join_next = 3;
            var m = Open(s, Find(SCENE_ROLF_HOUSE, MAP_PASEO));
            Read(m);
            Expect(said.ToString().Contains("NEI"), "Rolf's house: the roster does not name Nei: " + said);
            Pick(m, 0, "regroup");                                    // REGROUP
            Pick(m, 3, "regroup");                                    // the companion with id 3
            Pick(m, 2, "regroup");
            Read(m);
            Expect(g.party_count_m1 == 3 && g.party[0] == CHAR_ROLF && g.party[1] == CHAR_NEI && g.party[2] == 3 && g.party[3] == 2,
                   $"regroup: party {g.party_count_m1 + 1}: {g.party[0]},{g.party[1]},{g.party[2]},{g.party[3]}");
            End(m, s, "Rolf's house");
            NewName();
        }

        /// <summary>Rudo comes to the door, is asked whether he wants a new name, and is named
        /// ZED in the letter grid; then Amy keeps hers (NO).</summary>
        static void NewName()
        {
            var s = new Ps2Session(9);
            Ps2Game g = s.Game;
            g.party_count_m1 = 1; g.party[1] = CHAR_NEI;
            g.party_joined = 1; g.party_join_next = 2;
            var m = Open(s, Find(SCENE_ROLF_HOUSE, MAP_PASEO));
            Pick(m, 1, "new name: YES");
            foreach (char c in "ZED") Pick(m, c, "new name: letter " + c);
            Pick(m, 102, "new name: END");
            Read(m);
            Expect(s.GetChar(2).Name == "ZED", $"new name: Rudo is called '{s.GetChar(2).Name}'");
            Expect(said.ToString().Contains("ZED"), "new name: the new name was not said: " + said);
            End(m, s, "new name");

            g.party_join_next = 3;
            m = Open(s, Find(SCENE_ROLF_HOUSE, MAP_PASEO));
            string before = s.GetChar(3).Name;
            Pick(m, 0, "new name: NO");
            Read(m);
            Expect(s.GetChar(3).Name == before, $"new name: answering NO changed the name to '{s.GetChar(3).Name}'");
            End(m, s, "new name, NO");
        }

        // ---- the maps ---------------------------------------------------------------------

        static readonly (int map, string file)[] towns =
        {
            (0x04, "t-m-p"), (0x05, "t-m-a"), (0x06, "t-m-o"), (0x07, "t-m-z"), (0x08, "t-m-k"),
            (0x09, "t-m-p-2"), (0x0A, "t-d-a"), (0x0B, "t-d-z"), (0x0C, "t-d-r"),
        };

        static void Maps()
        {
            var screenPixels = new Color32[320 * 224];
            for (int map = 0; map < PS2_MAP_COUNT; map++)
            {
                var sheet = Ps2Art.Blocks(map);
                var s = new Ps2Session(1);
                s.Game.map = (ushort)map;
                ps2_map_enter(s.Game);
                bool drawn = Ps2Art.DrawMap(s.Game, screenPixels, 320, 224, 0, 0, false);
                Expect(sheet != null && sheet.w == 512 && sheet.h == 2048 && (drawn || s.Game.camera_max_x == 0 || s.Game.camera_max_y == 0),
                       $"map {map}: no art");

                // the layer the collision map uses is one that gets drawn
                Ps2Art.FullLayers(map, (s.Game.camera_max_x >> 5) * (s.Game.camera_max_y >> 5), out bool back, out bool front);
                Expect(s.Game.collide_bg ? back : front, $"map {map}: the collision layer does not cover the map");

                // what is drawn does not depend on the map loaded before
                if (drawn)
                {
                    var first = (Color32[])screenPixels.Clone();
                    var after = new Ps2Session(1);
                    for (int i = 0; i < after.Game.layout_bg.Length; i++) after.Game.layout_bg[i] = after.Game.layout_fg[i] = (byte)(i * 7);
                    after.Game.map = (ushort)map;
                    ps2_map_enter(after.Game);
                    var again = new Color32[320 * 224];
                    Ps2Art.DrawMap(after.Game, again, 320, 224, 0, 0, false);
                    int changed = 0;
                    for (int i = 0; i < again.Length; i++)
                        if (again[i].r != first[i].r || again[i].g != first[i].g || again[i].b != first[i].b) changed++;
                    Expect(changed == 0, $"map {map}: {changed} pixels depend on the previous map");
                }
            }
            // the towns, drawn by the game's own routine, against the repo's pictures (2x)
            string folder = System.IO.Path.Combine(Application.dataPath, "..", "..", "assets", "maps", "towns");
            foreach (var (map, file) in towns)
            {
                var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                picture.LoadImage(System.IO.File.ReadAllBytes(System.IO.Path.Combine(folder, file + ".png")));
                Color32[] want = picture.GetPixels32();               // bottom row first
                var s = new Ps2Session(1);
                s.Game.map = (ushort)map;
                ps2_map_enter(s.Game);
                int w = s.Game.camera_max_x, h = s.Game.camera_max_y, wrong = 0;
                Expect(picture.width == w * 2 && picture.height == h * 2, $"town {file}: size {w}x{h}");
                if (picture.width != w * 2 || picture.height != h * 2) continue;
                var got = new Color32[w * h];
                Ps2Art.DrawMap(s.Game, got, w, h, 0, 0, false);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color32 a = got[y * w + x], b = want[(picture.height - 1 - y * 2) * picture.width + x * 2];
                        if (a.r != b.r || a.g != b.g || a.b != b.b) wrong++;
                    }
                Expect(wrong == 0, $"town {file}: {wrong} pixels differ from the repo's picture");
                UnityEngine.Object.DestroyImmediate(picture);
            }
        }

        // ---- the pictures ----------------------------------------------------------------

        static void Pictures()
        {
            for (int id = 1; id < PS2_ENEMY_COUNT; id++)
            {
                var art = Ps2Art.Enemy(id);
                Expect(art != null && art.w >= 8 && art.h >= 8 && art.w <= 320 && art.h <= 224,
                       $"enemy picture {id} {ps2_enemy_name(id)}: " + (art == null ? "missing" : art.w + "x" + art.h));
            }
            for (int who = 0; who < 8; who++) Expect(Ps2Art.Screen("face_" + who) != null, "face " + who);
            Expect(Ps2Art.Screen("battle") != null, "battle background");
            // every door in the game, and every story scene reached from another, has its picture
            var wanted = new List<Door>(Doors());
            wanted.Add(new Door { map = MAP_PASEO, scene = SCENE_CENTRAL_TOWER_GOVERNOR, portrait = 0x17 });
            wanted.Add(new Door { map = MAP_PASEO, scene = SCENE_CENTRAL_TOWER_ROOM, portrait = 0x14 });
            wanted.Add(new Door { map = MAP_PASEO, scene = SCENE_LIBRARY, portrait = 8 });
            wanted.Add(new Door { map = MAP_PASEO, scene = SCENE_TYLER_SPACESHIP, portrait = 0x1C });
            foreach (var d in wanted)
            {
                var s = new Ps2Session(1);
                var m = Open(s, d);
                var art = Ps2Art.Screen(m.Picture);
                Expect(art != null, $"scene {d.scene} on map {d.map}, portrait {d.portrait}: no picture '{m.Picture}'");
                m.Dispose();
            }
        }

        // ---- 2. everything survives random presses --------------------------------------

        static uint noise;
        static uint Next() { noise = noise * 1664525u + 1013904223u; return noise >> 8; }

        static int RandomVisits(StringBuilder report)
        {
            var visits = Doors();
            foreach (int scene in new[] { SCENE_ROLF_HOUSE_START, SCENE_CENTRAL_TOWER_ROOM, SCENE_LIBRARY, SCENE_CENTRAL_TOWER_GOVERNOR,
                                          SCENE_GAIRA_CONTROL_PANEL, SCENE_TYLER_SPACESHIP, SCENE_ESPER_MANSION })
                visits.Add(new Door { map = MAP_PASEO, scene = scene });
            var buttons = new[] { Buttons.A, Buttons.A, Buttons.A, Buttons.A, Buttons.A, Buttons.Down, Buttons.Down, Buttons.Up, Buttons.B };
            var seen = new HashSet<int>();
            int count = 0;
            for (int round = 0; round < 6; round++)
                for (int v = 0; v < visits.Count; v++)
                {
                    Door d = visits[v];
                    noise = (uint)((round * 1000 + v + 1) * 2654435761u);
                    string what = $"visit scene {d.scene} on map {d.map}, round {round}";
                    try
                    {
                        var s = new Ps2Session(noise);
                        Ps2Game g = s.Game;
                        if (round > 0)
                        {
                            int size = 1 + (int)(Next() % 4);
                            for (int i = 1; i < size; i++) g.party[i] = (ushort)i;
                            g.party_count_m1 = (ushort)(size - 1);
                            g.party_joined = (ushort)(1 + Next() % 7);
                            g.party_join_next = (ushort)(g.party_joined + Next() % 2);
                            g.money = Next() % 3 == 0 ? Next() % 50 : 90000 + Next() % 1000;
                            for (int ch = 0; ch < 8; ch++)
                            {
                                if (Next() % 4 == 0) g.chars[ch].hp = 0;
                                else if (Next() % 2 == 0) g.chars[ch].hp = 1;
                                if (Next() % 4 == 0) g.chars[ch].status |= (byte)ST_POISON;
                                for (uint extra = Next() % 12; extra > 0 && g.chars[ch].item_count < 16; extra--)
                                    ps2_add_item(g, (uint)ch, (byte)(1 + Next() % 0x7F));
                            }
                            for (int f = 0x12; f < 0x80; f++)
                                if (Next() % 5 == 0) g.flags[f] = (byte)(1 + Next() % 2);
                            for (int f = 0; f < 12; f++)
                                if (Next() % 2 == 0) g.flags[FLAGS_TOWN + f] = (byte)(MAP_PASEO + Next() % 9);
                            g.storage_count = (byte)(Next() % 17);
                            for (int i = 0; i < g.storage_count; i++) g.storage[i] = (byte)(1 + Next() % 0x7F);
                        }
                        Enter(g, d);
                        var m = new Ps2SceneMenu(s, new Ps2MemorySaves(), Next() % 2 == 0);
                        for (int i = 0; i < 400 && !m.Done; i++) m.Press(buttons[Next() % buttons.Length]);
                        Expect(Leave(m), what + ": could not leave");
                        if (m.Done) Expect(s.Mode != GameMode.Scene && s.Mode != GameMode.Battle, $"{what}: ended in mode {s.Mode}");
                        m.Dispose();
                        seen.Add(d.scene);
                        count++;
                    }
                    catch (Exception e) { problems.Add($"{what}: {e.GetType().Name} {e.Message}"); }
                    if (problems.Count > 20) return count;
                }
            report.Append($"random visits: {count} visits, {visits.Count} entrances and story scenes, {seen.Count} kinds of scene\n");
            return count;
        }

        public static string RunAll()
        {
            problems.Clear();
            var report = new StringBuilder();
            foreach (var test in new Action[] { ItemShop, WeaponShop, HospitalAndCloneLab, SaveAndLoad, Teleport, Library, FirstArrivalHome, RolfHouse, Pictures, Maps })
            {
                try { test(); }
                catch (Exception e) { problems.Add($"{test.Method.Name}: {e}"); }
            }
            report.Append("services: item shop, weapon shop, hospital, clone lab, data memory, teleport, library, Rolf's house\n");
            RandomVisits(report);
            foreach (var p in problems) report.Append("FAIL ").Append(p).Append('\n');
            report.Append($"scene check: {problems.Count} failures\n");
            return report.ToString();
        }

        [MenuItem("PS2/Scene Check")]
        public static void Menu() => Debug.Log("[ps2]\n" + RunAll());
    }
}
