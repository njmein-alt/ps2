// Ps2MapMenuCheck.cs - checks the map menu (Ps2MapMenu):
//   1. Using, giving and dropping items, equipping, a healing technique, the party
//      order and the status pages do what they say.
//   2. Random presses with random parties, items and places never throw, and the
//      menu can always be closed.
//
// Menu: PS2 > Map Menu Check. Also run by ps2cs/verify.ps1.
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
    public static class Ps2MapMenuCheck
    {
        static readonly List<string> problems = new List<string>();
        static readonly StringBuilder said = new StringBuilder();

        static void Expect(bool ok, string what)
        {
            if (!ok) problems.Add(what);
        }

        static void Read(Ps2MapMenu m)
        {
            for (int n = 0; !m.Done && !m.Choosing && n < 500; n++)
            {
                said.Append(m.Message).Append(' ');
                m.Press(Buttons.A);
            }
            if (m.Message != null) said.Append(m.Message).Append(' ');
        }

        static bool Pick(Ps2MapMenu m, int value, string what)
        {
            Read(m);
            for (int i = 0; i < m.Options.Count; i++)
            {
                if (m.CursorValue == value) { m.Press(Buttons.A); return true; }
                m.Press(Buttons.Down);
            }
            problems.Add($"{what}: no choice {value} among [{string.Join(", ", m.Options)}]");
            return false;
        }

        static bool Close(Ps2MapMenu m)
        {
            for (int n = 0; n < 600 && !m.Done; n++) m.Press(Buttons.B);
            return m.Done;
        }

        // explore mode (the EXPLORE option): on the Motavia overworld a step that would roll for a
        // fight never starts one; with it off, fights come as before
        static void ExploreMode()
        {
            int Fights(bool explore)
            {
                var s = new Ps2Session(9);
                s.BeginMap();
                var g = s.Game;
                g.map = MAP_MOTA_OVERWORLD;
                int n = 0;
                try
                {
                    Ps2.explore_mode = explore;
                    for (int i = 0; i < 4000; i++)
                    {
                        g.encounter_step_flag = 1;
                        g.encounter_rate_decreased = 0;
                        ushort y = (ushort)(0x448 + 16 * (i % 8)), x = (ushort)(0x698 + 16 * (i / 8 % 8));
                        if (Ps2.ps2_random_encounter(g, y, x)) n++;
                    }
                }
                finally { Ps2.explore_mode = false; }
                return n;
            }
            int on = Fights(false), off = Fights(true);
            Expect(on > 0 && off == 0, $"explore mode: {on} fights in 4000 steps without it, {off} with it");
        }

        // the same by walking: Rolf goes back and forth on the Motavia overworld for 40 seconds of
        // game time (a direction held 1 s, then the other); a fight is finished at once
        static void WalkingFights()
        {
            string seen = "";
            int Walk(bool explore, bool gen2)
            {
                var keep = Ps2.ps2_gen2_field;
                Ps2.ps2_gen2_field = gen2 ? (gg, key) => Ps2Gen2Fields.For(key) : (Func<Ps2Game, int, Ps2Gen2Field>)null;
                var s = new Ps2Session(11);
                var g = s.Game;
                g.map = MAP_MOTA_OVERWORLD; g.map_y = (ushort)(Ps2.ps2_overworld_exits[0][1] << 4); g.map_x = (ushort)(Ps2.ps2_overworld_exits[0][2] << 4);   // outside Paseo
                g.game_mode = GAMEMODE_MAP;
                s.BeginMap();
                string from = $"{g.party_objs[0].x:X},{g.party_objs[0].y:X}";
                int fights = 0;
                try
                {
                    Ps2.explore_mode = explore;
                    for (int f = 0; f < 2400; f++)
                    {
                        var dir = (f / 60) % 2 == 0 ? Buttons.Right : Buttons.Left;
                        var r = s.MapFrame(dir, f % 60 == 0 ? dir : Buttons.None, false);
                        if ((r & FrameFlags.Battle) != 0 || g.game_mode == GAMEMODE_BATTLE)
                        {
                            fights++;
                            g.game_mode = GAMEMODE_MAP;
                        }
                    }
                }
                finally { Ps2.explore_mode = false; Ps2.ps2_gen2_field = keep; }
                var L = g.party_objs[0];
                seen += $" [{(gen2 ? "gen2" : "original")}{(explore ? " explore" : "")}: {fights} fights, leader {from} to {L.x:X},{L.y:X}]";
                return fights;
            }
            int on = Walk(false, false), off = Walk(true, false), on2 = Walk(false, true), off2 = Walk(true, true);
            Expect(on > 0 && off == 0 && on2 > 0 && off2 == 0, "walking on the overworld for 40 s:" + seen);
        }

        static Ps2Session Two(uint seed)
        {
            var s = new Ps2Session(seed);
            s.BeginMap();
            s.Game.party_count_m1 = 1;
            s.Game.party[1] = CHAR_NEI;
            said.Clear();
            return s;
        }

        static int Slot(Ps2Game g, int ch, int item)
        {
            for (int i = 0; i < g.chars[ch].item_count; i++)
                if ((g.chars[ch].items[i] & 0x7F) == item) return i;
            return -1;
        }

        static void Items()
        {
            var s = Two(1);
            Ps2Game g = s.Game;
            Expect(Ps2MapMenu.CanOpen(s), "map menu: cannot open on a fresh map");
            ps2_add_item(g, CHAR_ROLF, ITEM_MONOMATE);
            g.chars[CHAR_NEI].hp = 2;
            int count = g.chars[CHAR_ROLF].item_count;
            var m = new Ps2MapMenu(s);
            // use a Monomate on Nei
            Pick(m, 0, "use"); Pick(m, CHAR_ROLF, "use"); Pick(m, Slot(g, CHAR_ROLF, ITEM_MONOMATE), "use");
            Pick(m, 0, "use"); Pick(m, CHAR_NEI, "use");
            Read(m);
            int healed = Math.Min(2 + 20, (int)g.chars[CHAR_NEI].max_hp);
            Expect(g.chars[CHAR_NEI].hp == healed && g.chars[CHAR_ROLF].item_count == count - 1,
                   $"use: Nei HP {g.chars[CHAR_NEI].hp}, Rolf items {g.chars[CHAR_ROLF].item_count}: {said}");

            // give an item to Nei, then drop it: NO keeps it, YES removes it
            ps2_add_item(g, CHAR_ROLF, ITEM_ANTIDOTE);
            int his = g.chars[CHAR_ROLF].item_count, hers = g.chars[CHAR_NEI].item_count;
            m.Press(Buttons.B);                                          // back to the top
            Pick(m, 0, "give"); Pick(m, CHAR_ROLF, "give"); Pick(m, Slot(g, CHAR_ROLF, ITEM_ANTIDOTE), "give");
            Pick(m, 1, "give"); Pick(m, CHAR_NEI, "give");
            Read(m);
            Expect(g.chars[CHAR_ROLF].item_count == his - 1 && g.chars[CHAR_NEI].item_count == hers + 1, "give: the item did not move");
            Expect(Close(m), "give: could not close");

            m = new Ps2MapMenu(s);
            Pick(m, 0, "drop"); Pick(m, CHAR_NEI, "drop"); Pick(m, Slot(g, CHAR_NEI, ITEM_ANTIDOTE), "drop");
            Pick(m, 2, "drop"); Pick(m, 0, "drop NO");
            Read(m);
            Expect(g.chars[CHAR_NEI].item_count == hers + 1, "drop: NO dropped it");
            Pick(m, CHAR_NEI, "drop"); Pick(m, Slot(g, CHAR_NEI, ITEM_ANTIDOTE), "drop"); Pick(m, 2, "drop"); Pick(m, 1, "drop YES");
            Read(m);
            Expect(g.chars[CHAR_NEI].item_count == hers, "drop: YES kept it");
            Expect(Close(m), "drop: could not close");
        }

        /// <summary>Leaving a building puts the party back where it stood, in front of the door
        /// (asm: loc_6EE6 keeps Characters_RAM's tile), not on the door tile inside the walls.</summary>
        static void BuildingExit()
        {
            var s = Two(9);
            Ps2Game g = s.Game;
            var L = g.party_objs[0];
            ushort y = L.y, x = L.x;
            for (int n = 0; n < 240 && s.Mode == GameMode.Map; n++)
            {
                if (L.x_step == 0 && L.y_step == 0) { y = L.y; x = L.x; }    // where it stands between steps
                s.MapFrame(Buttons.Up, Buttons.None, false);
            }
            Expect(s.Mode == GameMode.Scene, $"exit: walking up from the start did not reach Rolf's house (mode {s.Mode}, at {L.x:X},{L.y:X})");
            if (s.Mode != GameMode.Scene) return;
            g.game_mode = GAMEMODE_MAP;                                      // leave, as the scene's end does
            s.BeginMap();
            Expect((L.y & 0xFFF0) == (y & 0xFFF0) && (L.x & 0xFFF0) == (x & 0xFFF0),
                   $"exit: back at {L.x:X},{L.y:X}, not where the party stood ({x & 0xFFF0:X},{y & 0xFFF0:X})");
        }

        /// <summary>SAVE (this remake's own): saves where the party stands; loading starts there.</summary>
        static void SaveAnywhere()
        {
            var s = Two(5);
            Ps2Game g = s.Game;
            var plain = new Ps2MapMenu(s);
            Read(plain);
            Expect(!System.Linq.Enumerable.Contains(plain.Options, "SAVE"), "save: offered without save slots");
            Close(plain);

            var L = g.party_objs[0];
            L.x = (ushort)(L.x + 0x20); L.y = (ushort)(L.y + 0x10);     // somewhere the map was not entered
            var slots = new Ps2MemorySaves();
            var m = new Ps2MapMenu(s, slots);
            Pick(m, 5, "save"); Pick(m, 1, "save in slot 2");
            Read(m);
            var image = slots.Read(1);
            Expect(image != null, "save: nothing written to slot 2");
            if (image == null) return;
            var back = new Ps2Game();
            Expect(ps2_load_from(back, image) == 1, "save: the image does not load");
            Expect(back.map == g.map && back.map_y == (L.y & 0xFFF0) && back.map_x == (L.x & 0xFFF0),
                   $"save: loads at map {back.map} {back.map_x:X},{back.map_y:X}, not {g.map} {L.x & 0xFFF0:X},{L.y & 0xFFF0:X}");
            // the same slot again: asked first, and NO keeps the old one
            Expect(Close(m), "save: could not close");
            g.money += 100;
            m = new Ps2MapMenu(s, slots);
            Pick(m, 5, "save again"); Pick(m, 1, "slot 2 again"); Pick(m, 0, "erase it? NO");
            Read(m);
            var kept = new Ps2Game();
            ps2_load_from(kept, slots.Read(1));
            Expect(kept.money == g.money - 100, "save: NO still overwrote the slot");
            Expect(Close(m), "save: could not close after NO");
        }

        static void Equipment()
        {
            var s = Two(2);
            Ps2Game g = s.Game;
            // take off whatever Rolf holds, then put it back
            int slot = -1;
            for (int i = 0; i < g.chars[CHAR_ROLF].item_count; i++)
                if ((g.chars[CHAR_ROLF].items[i] & 0x80) != 0) { slot = i; break; }
            Expect(slot >= 0, "equip: Rolf starts with nothing worn");
            if (slot < 0) return;
            int attack = g.chars[CHAR_ROLF].attack_mod, defense = g.chars[CHAR_ROLF].defense;
            int item = g.chars[CHAR_ROLF].items[slot] & 0x7F;
            var m = new Ps2MapMenu(s);
            Pick(m, 2, "equip"); Pick(m, CHAR_ROLF, "equip"); Pick(m, slot, "take off");
            Read(m);
            Expect((g.chars[CHAR_ROLF].items[slot] & 0x80) == 0 &&
                   (g.chars[CHAR_ROLF].attack_mod < attack || g.chars[CHAR_ROLF].defense < defense),
                   $"take off: {ps2_item_name(item)} still worn");
            Pick(m, slot, "put on");
            if ((ps2_items[item].flags & ITEMF_SLOT_MASK) == SLOT_ONE_HAND) Pick(m, EQ_RIGHT, "hand");
            Read(m);
            Expect((g.chars[CHAR_ROLF].items[slot] & 0x80) != 0 && g.chars[CHAR_ROLF].defense == defense,
                   $"put on: {ps2_item_name(item)} not worn again");
            Expect(Close(m), "equip: could not close");
        }

        static void TechniqueAndOrder()
        {
            var s = Two(3);
            Ps2Game g = s.Game;
            // Nei's first map technique is Res
            g.chars[CHAR_NEI].map_techs = 1;
            g.chars[CHAR_NEI].tp = g.chars[CHAR_NEI].max_tp = 40;
            g.chars[CHAR_ROLF].hp = 1;
            var m = new Ps2MapMenu(s);
            Pick(m, 1, "technique"); Pick(m, CHAR_NEI, "technique"); Pick(m, TECH_RES, "technique"); Pick(m, CHAR_ROLF, "technique");
            Read(m);
            Expect(g.chars[CHAR_NEI].tp == 40 - ps2_techs[TECH_RES].tp && g.chars[CHAR_ROLF].hp == g.chars[CHAR_ROLF].max_hp,
                   $"technique: Nei TP {g.chars[CHAR_NEI].tp}, Rolf HP {g.chars[CHAR_ROLF].hp}: {said}");
            Expect(Close(m), "technique: could not close");

            m = new Ps2MapMenu(s);
            Pick(m, 4, "order"); Pick(m, CHAR_NEI, "order"); Pick(m, CHAR_ROLF, "order");
            Read(m);
            Expect(g.party[0] == CHAR_NEI && g.party[1] == CHAR_ROLF, $"order: {g.party[0]}, {g.party[1]}");
            Expect(Close(m), "order: could not close");

            said.Clear();
            m = new Ps2MapMenu(s);
            Pick(m, 3, "status"); Pick(m, CHAR_ROLF, "status");
            Read(m);
            Expect(said.ToString().Contains("Strength " + g.chars[CHAR_ROLF].strength) && said.ToString().Contains("Defense"),
                   "status: pages are missing: " + said);
            Expect(Close(m), "status: could not close");
        }

        static void Telepipe()
        {
            var s = Two(4);
            Ps2Game g = s.Game;
            g.map = MAP_MOTA_OVERWORLD; g.map_y = 0x3A0; g.map_x = 0x490;
            s.BeginMap();
            ps2_add_item(g, CHAR_ROLF, ITEM_TELEPIPE);
            var m = new Ps2MapMenu(s);
            Pick(m, 0, "telepipe"); Pick(m, CHAR_ROLF, "telepipe"); Pick(m, Slot(g, CHAR_ROLF, ITEM_TELEPIPE), "telepipe");
            Pick(m, 0, "telepipe");
            for (int n = 0; n < 50 && !m.Done; n++) m.Press(Buttons.A);
            Expect(m.Done && g.map == MAP_PASEO, $"telepipe: menu done {m.Done}, map {g.map}");
            var flags = s.MapFrame(Buttons.None, Buttons.None, false);
            Expect((flags & FrameFlags.MapChanged) != 0, "telepipe: the map frame did not report the change");
        }

        // WARP (not in the original): every town, dungeon floor and quarter of the open land, chosen
        // in the menu, puts the party on that map on a square it can stand on
        static void Warp()
        {
            void Go(string what, int target, params int[] picks)
            {
                var s = Two(5);
                Ps2Game g = s.Game;
                var m = new Ps2MapMenu(s);
                Pick(m, 7, what);
                foreach (var p in picks) if (!Pick(m, p, what)) return;
                for (int n = 0; n < 50 && !m.Done; n++) m.Press(Buttons.A);
                if (!m.Done || g.map != target) { problems.Add($"warp {what}: menu done {m.Done}, map {g.map} not {target}: {said}"); return; }
                var flags = s.MapFrame(Buttons.None, Buttons.None, false);
                Expect((flags & FrameFlags.MapChanged) != 0, $"warp {what}: the map frame did not report the change");
                var o = g.party_objs[0];
                byte c = ps2_map_collision_at(g, o.y, o.x, g.collide_bg, out _, out uint bit);
                Expect(((c >> (int)bit) & 1) == 0, $"warp {what}: the party stands in a wall at {o.y:X},{o.x:X} on map {g.map}");
            }
            foreach (var (name, id) in Ps2MapMenu.Towns) Go(name, id, 0, id);
            for (int i = 0; i < Ps2MapMenu.Dungeons.Length; i++)
            {
                var (name, floors) = Ps2MapMenu.Dungeons[i];
                foreach (var (floor, id) in floors)
                    if (floors.Length == 1) Go(name, id, 1, i); else Go(name + " " + floor, id, 1, i, id);
            }
            foreach (int land in new[] { MAP_MOTA_OVERWORLD, MAP_DEZOLIS_SKURE })
                for (int q = 0; q < Ps2MapMenu.Quarters.Length; q++) Go($"field {land} {Ps2MapMenu.Quarters[q]}", land, 2, land, q);
        }

        // ---- the title, narration, ending and game over -----------------------------------

        static void FrontEnd()
        {
            var title = Ps2FrontEnd.Title(false);
            Expect(title.Waiting && title.Options.Count == 0 && title.Picture.StartsWith("title_full"), "title: waits for Start, no menu yet");
            title.Press(Buttons.Start);
            Expect(!title.Waiting && title.Options.Count > 0 && title.Choice == FrontChoice.None, "title: Start opens the menu");
            title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.NewGame, $"title: {title.Choice}");
            // the smooth animation option: last on the menu, switched in place
            bool was = Ps2Art.Tweening;
            title = Ps2FrontEnd.Title(false);
            title.Press(Buttons.A);
            title.Press(Buttons.Down); title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.None && Ps2Art.Tweening != was && title.Options[1] == (was ? "SMOOTH ANIM OFF" : "SMOOTH ANIM ON"),
                   $"title smooth option: {title.Choice} {Ps2Art.Tweening} {title.Options[1]}");
            title.Press(Buttons.A);
            Expect(Ps2Art.Tweening == was, "title smooth option: switched back");
            // the graphics option, switched in place too: original, Gen 2 and round again
            string graphics = Ps2Art.GraphicsName;
            title.Press(Buttons.Down);
            for (int step = 1; step <= 2; step++)
            {
                title.Press(Buttons.A);
                string want = (step == 1) == (graphics == "ORIGINAL") ? "GEN 2" : "ORIGINAL";
                Expect(title.Choice == FrontChoice.None && Ps2Art.GraphicsName == want && title.Options[2] == "GRAPHICS " + want,
                       $"title graphics option, press {step}: {title.Choice} {Ps2Art.GraphicsName} {title.Options[2]}");
            }
            Expect(Ps2Art.GraphicsName == graphics, "title graphics option: round to where it was");
            // the 3D option, its own switch: the graphics stay as they were
            bool threeD = Ps2Art.ThreeD;
            title.Press(Buttons.Down); title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.None && Ps2Art.ThreeD != threeD && Ps2Art.GraphicsName == graphics && title.Options[3] == (threeD ? "3D OFF" : "3D ON"),
                   $"title 3D option: {title.Choice} {Ps2Art.ThreeD} {Ps2Art.GraphicsName} {title.Options[3]}");
            title.Press(Buttons.A);
            Expect(Ps2Art.ThreeD == threeD, "title 3D option: switched back");
            // the fill screen option, switched in place too
            bool fill = Ps2Art.FillScreen;
            title.Press(Buttons.Down); title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.None && Ps2Art.FillScreen != fill && title.Options[4] == (fill ? "SCREEN FIT" : "SCREEN FILL"),
                   $"title fill option: {title.Choice} {Ps2Art.FillScreen} {title.Options[4]}");
            title.Press(Buttons.A);
            Expect(Ps2Art.FillScreen == fill, "title fill option: switched back");
            // the speed walk option, last on the menu, switched in place too
            bool walk = Ps2Art.SpeedWalk;
            title.Press(Buttons.Down); title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.None && Ps2Art.SpeedWalk != walk && title.Options[5] == (walk ? "WALK NORMAL" : "WALK FAST"),
                   $"title walk option: {title.Choice} {Ps2Art.SpeedWalk} {title.Options[5]}");
            title.Press(Buttons.A);
            Expect(Ps2Art.SpeedWalk == walk, "title walk option: switched back");
            // the music option, last on the menu: remix, original, Gen 2 and round again
            int musicWas = Ps2Art.Music;
            title.Press(Buttons.Down);
            for (int step = 1; step <= 3; step++)
            {
                title.Press(Buttons.A);
                Expect(title.Choice == FrontChoice.None && Ps2Art.Music == (musicWas + step) % 3 && title.Options[6] == "MUSIC " + Ps2Art.MusicName,
                       $"title music option, press {step}: {title.Choice} {Ps2Art.Music} {title.Options[6]}");
            }
            // the explore option (no random battles), last on the menu, switched in place
            bool explore = Ps2Art.Explore;
            title.Press(Buttons.Down); title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.None && Ps2Art.Explore != explore && title.Options[7] == (explore ? "BATTLES ON" : "BATTLES OFF"),
                   $"title explore option: {title.Choice} {Ps2Art.Explore} {title.Options[7]}");
            title.Press(Buttons.A);
            Expect(Ps2Art.Explore == explore, "title explore option: switched back");
            // the frames-a-second option, last on the menu, switched in place
            bool fps = Ps2Art.ShowFps;
            title.Press(Buttons.Down); title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.None && Ps2Art.ShowFps != fps && title.Options[8] == (fps ? "FPS OFF" : "FPS ON"),
                   $"title fps option: {title.Choice} {Ps2Art.ShowFps} {title.Options[8]}");
            title.Press(Buttons.A);
            Expect(Ps2Art.ShowFps == fps, "title fps option: switched back");
            Expect(title.Options[9] == "BENCHMARK", $"title benchmark line: {title.Options[9]}");
            title.Press(Buttons.Down); title.Press(Buttons.Down); title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.NewGame, $"title: Down from the last line: {title.Choice}");
            title = Ps2FrontEnd.Title(true);
            title.Press(Buttons.Start);
            title.Press(Buttons.A);
            Expect(title.Choice == FrontChoice.Continue, $"title with a save: {title.Choice}");

            var intro = Ps2FrontEnd.Intro("ROLF");
            var told = new StringBuilder();
            for (int i = 0; i < 80 && intro.Choice == FrontChoice.None; i++)
            {
                Expect(intro.Message != null && intro.Message.Split('\n').Length <= 3 && !intro.Message.Contains("{"),
                       "intro: bad page " + intro.Message);
                told.Append(intro.Message).Append(' ');
                intro.Press(Buttons.A);
            }
            string story = told.ToString().Replace('\n', ' ');
            Expect(intro.Choice == FrontChoice.NewGame && story.Contains("Mother Brain") && story.Contains("I am ROLF") &&
                   story.Contains("nightmares") && !story.Contains("Algo system"), "intro: incomplete: " + story);   // the dream only: the narration is the title's demo
            intro = Ps2FrontEnd.Intro("ROLF");
            intro.Press(Buttons.B);
            Expect(intro.Choice == FrontChoice.NewGame, "intro: B did not skip");

            var s = new Ps2Session(5);
            s.Game.party_count_m1 = 2; s.Game.party[1] = CHAR_NEI; s.Game.party[2] = 3;
            var ending = Ps2FrontEnd.Ending(s);
            var shown = new List<string>();
            string first = ending.Message ?? "";
            int credits = 0;
            for (int i = 0; i < 40 && ending.Choice == FrontChoice.None; i++)
            {
                if (ending.Credits) credits++;
                shown.Add(ending.Picture);
                ending.Press(Buttons.A);
            }
            // every companion in the original's order (whoever is in the party), Rolf, the planet:
            // the last words, then the staff credits
            Expect(string.Join(",", shown).StartsWith("ending_2,ending_3,ending_6,ending_7,ending_4,ending_5,ending_0,ending,ending")
                   && credits > 5 && first.Contains("We shall make") && ending.Choice == FrontChoice.ToTitle,
                   $"ending: {string.Join(",", shown)}; credits {credits}; first '{first}'");
            foreach (var key in new[] { "title", "title_full", "title_full_push", "gameover", "ending", "ending_0", "ending_2", "ending_3", "ending_4", "ending_5", "ending_6", "ending_7" })
            {
                var art = Ps2Art.Screen(key);
                Expect(art != null && art.w == 320 && art.h == 224, "screen art: " + key);
            }
            var over = Ps2FrontEnd.GameOver();
            over.Press(Buttons.A);
            Expect(over.Choice == FrontChoice.ToTitle, "game over: " + over.Choice);
        }

        // ---- random presses -------------------------------------------------------------

        static uint noise;
        static uint Next() { noise = noise * 1664525u + 1013904223u; return noise >> 8; }

        static void RandomPresses(StringBuilder report)
        {
            var buttons = new[] { Buttons.A, Buttons.A, Buttons.A, Buttons.A, Buttons.Down, Buttons.Down, Buttons.Down, Buttons.Up, Buttons.B };
            int opened = 0, left = 0;
            for (int run = 0; run < 1500 && problems.Count < 20; run++)
            {
                noise = (uint)((run + 1) * 2654435761u);
                try
                {
                    var s = new Ps2Session(noise);
                    Ps2Game g = s.Game;
                    int size = 1 + (int)(Next() % 4), shift = (int)(Next() % 5);
                    for (int i = 0; i < size; i++) g.party[i] = (ushort)(i + shift);
                    g.party_count_m1 = (ushort)(size - 1);
                    for (int ch = 0; ch < 8; ch++)
                    {
                        if (Next() % 6 == 0) g.chars[ch].hp = 0;
                        else if (Next() % 2 == 0) g.chars[ch].hp = 1;
                        if (Next() % 4 == 0) g.chars[ch].status |= (byte)ST_POISON;
                        g.chars[ch].map_techs = (byte)(Next() % (uint)(ps2_char_map_techs[ch].Length + 1));
                        if (Next() % 5 == 0 && g.chars[ch].map_techs > 0) g.chars[ch].map_techs |= 0x80;
                        g.chars[ch].tp = (ushort)(Next() % 200);
                        for (uint extra = Next() % 12; extra > 0 && g.chars[ch].item_count < 16; extra--)
                            ps2_add_item(g, (uint)ch, (byte)(1 + Next() % 0x7F));
                    }
                    g.map = (ushort)(Next() % 0x63);
                    g.map_y = (ushort)((Next() % 40) * 16); g.map_x = (ushort)((Next() % 40) * 16);
                    s.BeginMap();
                    if (!Ps2MapMenu.CanOpen(s)) continue;
                    opened++;
                    var m = new Ps2MapMenu(s);
                    for (int i = 0; i < 500 && !m.Done; i++) m.Press(buttons[Next() % buttons.Length]);
                    if (!m.Done || s.Mode != GameMode.Map || g.screen_changed != 0 || g.cutscene_flag != 0) left++;
                    Expect(Close(m), $"random {run}: could not close");
                    m.Dispose();
                }
                catch (Exception e) { problems.Add($"random {run}: {e.GetType().Name} {e.Message}"); }
            }
            report.Append($"random presses: {opened} menus\n");
        }

        // pointing at a letter of the name grid: the presses found reach it, by the grid's own moves
        static void GridPointing()
        {
            const int n = 30, w = 9;
            for (int from = 0; from < n; from++)
                for (int to = 0; to < n; to++)
                {
                    int c = from;
                    var path = Ps2TestScene.GridPath(from, to, n, w);
                    foreach (var b in path)
                        c = b == Buttons.Left ? (c + n - 1) % n : b == Buttons.Right ? (c + 1) % n
                          : b == Buttons.Up ? (c >= w ? c - w : Math.Min(n - 1, c + (n - 1) / w * w))
                          : c + w < n ? c + w : c % w;
                    Expect(c == to && path.Count <= 8, $"grid pointing {from} -> {to}: reached {c} in {path.Count}");
                }
        }

        public static string RunAll()
        {
            problems.Clear();
            var report = new StringBuilder();
            foreach (var test in new Action[] { Items, BuildingExit, SaveAnywhere, Equipment, TechniqueAndOrder, Telepipe, Warp, FrontEnd, GridPointing, ExploreMode, WalkingFights })
            {
                try { test(); }
                catch (Exception e) { problems.Add($"{test.Method.Name}: {e}"); }
            }
            report.Append("actions: use, give, drop, equip, technique, order, status, Telepipe, WARP to every place; title, intro, ending, game over\n");
            RandomPresses(report);
            foreach (var p in problems) report.Append("FAIL ").Append(p).Append('\n');
            report.Append($"map menu check: {problems.Count} failures\n");
            return report.ToString();
        }

        [MenuItem("PS2/Map Menu Check")]
        public static void Menu() => Debug.Log("[ps2]\n" + RunAll());
    }
}
