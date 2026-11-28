// Ps2BattleCheck.cs - checks the battle menu (Ps2BattleMenu):
//   1. Only pressing FIGHT gives the same final state as calling the engine's rules
//      directly, for every formation (so the menu changes nothing by itself).
//   2. Orders given through the menu reach the engine, and an item used in battle works.
//   3. Random button presses in every formation never throw or get stuck.
//
// Menu: PS2 > Battle Check. Also run by ps2cs/verify.ps1.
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
    public static class Ps2BattleCheck
    {
        static readonly List<string> problems = new List<string>();

        static void Expect(bool ok, string what)
        {
            if (!ok) problems.Add(what);
        }

        static Ps2Session Party(uint seed, int size, int strength)
        {
            var s = new Ps2Session(seed);
            Ps2Game g = s.Game;
            for (int i = 0; i < size; i++) g.party[i] = (ushort)i;
            g.party_count_m1 = (ushort)(size - 1);
            for (int ch = 0; ch < 8; ch++)
            {
                Ps2Stats c = g.chars[ch];
                c.hp = c.max_hp = (ushort)(c.max_hp + strength);
                c.attack = (ushort)(c.attack + strength);
                c.attack_mod = (ushort)(c.attack_mod + strength);
                c.defense = (ushort)(c.defense + strength / 2);
                c.agility = (ushort)(c.agility + strength / 4);
            }
            return s;
        }

        static void ReadPages(Ps2BattleMenu m)
        {
            for (int n = 0; m.Message != null && n < 2000; n++) m.Press(Buttons.A);
        }

        /// <summary>Moves the cursor to the option whose value is `value` and confirms it.</summary>
        static bool Pick(Ps2BattleMenu m, int value)
        {
            ReadPages(m);
            for (int i = 0; i < m.Options.Count; i++)
            {
                if (m.CursorValue == value) { m.Press(Buttons.A); return true; }
                m.Press(Buttons.Down);
            }
            return false;
        }

        // ---- 1. FIGHT only equals the rules called directly ----------------------------

        static int FightOnly()
        {
            int compared = 0;
            for (int formation = 1; formation <= PS2_FORMATION_COUNT; formation++)
            {
                const int MaxRounds = 40;
                int size = 1 + formation % 4, strength = (formation * 7) % 300;

                var a = Party((uint)(1000 + formation), size, strength);
                Ps2Game g = a.Game;
                bool ambush = ps2_battle_start(g, (ushort)formation);
                int r = ambush ? ps2_battle_enemies_round(g) : PS2_BATTLE_CONTINUE;
                for (int i = 0; i < MaxRounds && r == PS2_BATTLE_CONTINUE; i++) r = ps2_battle_round(g);
                if (r == PS2_BATTLE_WON) ps2_battle_victory(g);
                else if (r == PS2_BATTLE_LOST) ps2_battle_defeat(g);
                else if (r == PS2_BATTLE_ESCAPED) ps2_battle_escaped(g);

                var b = Party((uint)(1000 + formation), size, strength);
                var m = new Ps2BattleMenu(b, formation);
                for (int i = 0; i < MaxRounds && !m.Done; i++)
                {
                    ReadPages(m);
                    if (!m.Done) Pick(m, 0);
                }
                ReadPages(m);
                m.Dispose();

                Expect(m.Done == (r != PS2_BATTLE_CONTINUE), $"formation {formation}: menu done {m.Done}, rules result {r}");
                Expect(Ps2Trace.StateHash.state_hash(a.Game) == Ps2Trace.StateHash.state_hash(b.Game),
                       $"formation {formation}: state differs from the rules called directly");
                compared++;
            }
            return compared;
        }

        // ---- 2. orders and items -------------------------------------------------------

        static void Orders()
        {
            var s = Party(77, 2, 200);
            Ps2Game g = s.Game;
            var m = new Ps2BattleMenu(s, 20);               // sturdy enough to last two rounds
            ReadPages(m);
            Expect(!m.Done, "orders: the battle ended before an order could be given");

            // STGY > ORDR > Rolf > DEFEND
            Expect(Pick(m, 3) && Pick(m, 1) && Pick(m, CHAR_ROLF) && Pick(m, CMD_DEFEND), "orders: could not order DEFEND");
            Expect(g.battle.cmd[CHAR_ROLF].command == CMD_DEFEND, "orders: DEFEND did not reach the engine");

            // technique: too little TP is refused and the order stays; with TP it is given and costs TP
            int first = ps2_known_techs(g, CHAR_ROLF, true)[0];
            ushort tp = g.chars[CHAR_ROLF].tp;
            g.chars[CHAR_ROLF].tp = 0;
            Expect(Pick(m, CHAR_ROLF) && Pick(m, CMD_TECH) && Pick(m, first), "orders: could not open TECHNIQUE");
            Expect(m.Message != null, "orders: a technique without TP was not refused");
            ReadPages(m);
            Expect(g.battle.cmd[CHAR_ROLF].command == CMD_DEFEND, "orders: a refused technique changed the order");
            g.chars[CHAR_ROLF].tp = tp;
            Expect(Pick(m, first), "orders: could not pick the technique");
            Expect(g.battle.cmd[CHAR_ROLF].command == CMD_TECH && g.battle.cmd[CHAR_ROLF].arg == first,
                   "orders: the technique did not reach the engine");
            Pick(m, -1);                                 // Done
            var cast = new StringBuilder();
            Pick(m, 0);                                  // FIGHT
            while (m.Message != null) { cast.Append(m.Message).Append(" | "); m.Press(Buttons.A); }
            Expect(g.chars[CHAR_ROLF].tp == tp - ps2_techs[first].tp,
                   $"orders: TP went from {tp} to {g.chars[CHAR_ROLF].tp} casting {ps2_tech_name(first)}");
            Expect(cast.ToString().Contains("uses " + ps2_tech_name(first)), "orders: the technique was not reported: " + cast);
            if (m.Done) { problems.Add("orders: the battle ended before the item test"); return; }

            // ORDERS > Rolf > ITEM > a Monomate > on Nei
            ps2_add_item(g, CHAR_ROLF, ITEM_MONOMATE);
            int slot = g.chars[CHAR_ROLF].item_count - 1;
            int count = g.chars[CHAR_ROLF].item_count;
            g.chars[CHAR_NEI].hp = 5;
            Expect(Pick(m, 3) && Pick(m, 1) && Pick(m, CHAR_ROLF) && Pick(m, CMD_ITEM) && Pick(m, slot) && Pick(m, CHAR_NEI),
                   "orders: could not give the item order");
            Ps2BattleCmd c = g.battle.cmd[CHAR_ROLF];
            Expect(c.command == CMD_ITEM && c.arg == ITEM_MONOMATE && c.target == CHAR_NEI,
                   $"orders: item order is {c.command}/{c.arg}/{c.target}");
            Pick(m, -1);                                 // Done
            var seen = new StringBuilder();
            Pick(m, 0);                                  // FIGHT
            while (m.Message != null) { seen.Append(m.Message).Append(" | "); m.Press(Buttons.A); }
            Expect(g.chars[CHAR_ROLF].item_count == count - 1, "orders: the Monomate was not used up");
            Expect(seen.ToString().Contains("recovers"), "orders: no healing was reported: " + seen);
            m.Dispose();
        }

        // ---- back to the same spot after a random encounter -----------------------------

        /// <summary>Outside Paseo's gate: where the town's exit puts the party.</summary>
        static void ToOverworld(Ps2Game g)
        {
            byte[] exit = ps2_overworld_exits[MAP_PASEO - 4];
            g.map = exit[0]; g.map_y = (ushort)(exit[1] << 4); g.map_x = (ushort)(exit[2] << 4);
        }

        static void ReturnAfterEncounter(StringBuilder report)
        {
            var s = Party(0x2A6D365A, 4, 900);                  // strong enough to win
            Ps2Game g = s.Game;
            ToOverworld(g);
            s.BeginMap();
            var dirs = new[] { Buttons.Left, Buttons.Down, Buttons.Right, Buttons.Down, Buttons.Left, Buttons.Up };
            int startY = g.map_y, startX = g.map_x, frames = 0;
            noise = 99;
            int resets = 0, moved = 0, lastY = 0, lastX = 0;
            Buttons walk = Buttons.Left;
            for (int hold = 0; frames < 200000 && s.Mode != GameMode.Battle; frames++, hold--)
            {
                if (hold <= 0) { walk = dirs[Next() % dirs.Length]; hold = 16 + (int)(Next() % 64); }
                var flags = s.MapFrame(walk, Buttons.None, false);
                if (g.party_objs[0].y != lastY || g.party_objs[0].x != lastX) { moved++; lastY = g.party_objs[0].y; lastX = g.party_objs[0].x; }
                // walked into a town or a building: go back out to the overworld
                if (s.Mode != GameMode.Battle && ((flags & FrameFlags.MapChanged) != 0 || s.Mode != GameMode.Map))
                {
                    g.game_mode = (byte)GAMEMODE_MAP;
                    ToOverworld(g);
                    s.BeginMap();
                    resets++;
                }
            }
            if (s.Mode != GameMode.Battle)
            {
                problems.Add($"return: no random encounter in {frames} frames (map {g.map}, leader {g.party_objs[0].x},{g.party_objs[0].y}, steps {g.encounter_step_counter}, resets {resets}, frames moved {moved}, cutscene {g.cutscene_flag}, event {g.flags[0x10]})");
                return;
            }
            int y = g.party_objs[0].y, x = g.party_objs[0].x;
            Expect(y != startY || x != startX, "return: the leader had not moved when the battle began");

            var m = new Ps2BattleMenu(s, ps2_battle_formation(g));
            for (int i = 0; i < 200 && !m.Done; i++) { ReadPages(m); if (!m.Done) Pick(m, 0); }
            ReadPages(m);
            Expect(m.Done && s.Mode == GameMode.Map, $"return: battle ended as {m.Outcome}, mode {s.Mode}");
            m.Dispose();
            s.BeginMap();
            Expect(g.party_objs[0].y == y && g.party_objs[0].x == x,
                   $"return: left at ({x},{y}), came back at ({g.party_objs[0].x},{g.party_objs[0].y})");
            report.Append($"return after an encounter: met after {frames} frames at ({x},{y})\n");
        }

        // ---- the technique lists agree with the level tables ----------------------------

        static void TechLists(StringBuilder report)
        {
            for (int ch = 0; ch < 8; ch++)
            {
                int battle = ps2_level_table[ch][0].techs >> 4, map = ps2_level_table[ch][0].techs & 0x0F;
                for (int level = 1; level < PS2_LEVELS; level++)
                {
                    battle += ps2_level_table[ch][level].techs >> 4;
                    map += ps2_level_table[ch][level].techs & 0x0F;
                }
                Expect(battle <= ps2_char_battle_techs[ch].Length && map <= ps2_char_map_techs[ch].Length,
                       $"tech lists: character {ch} learns {battle}/{map} but the lists hold " +
                       $"{ps2_char_battle_techs[ch].Length}/{ps2_char_map_techs[ch].Length}");
                report.Append($"tech lists: character {ch} learns {battle} battle of {ps2_char_battle_techs[ch].Length}, " +
                              $"{map} map of {ps2_char_map_techs[ch].Length}\n");
            }
        }

        // ---- 3. random presses ---------------------------------------------------------

        static uint noise;
        static uint Next() { noise = noise * 1664525u + 1013904223u; return noise >> 8; }

        static void RandomPresses(StringBuilder report)
        {
            var outcomes = new Dictionary<BattleOutcome, int>();
            var buttons = new[] { Buttons.A, Buttons.A, Buttons.A, Buttons.A, Buttons.Down, Buttons.Down, Buttons.Up, Buttons.B };
            for (int formation = 1; formation <= PS2_FORMATION_COUNT; formation++)
            {
                noise = (uint)(formation * 2654435761u);
                try
                {
                    var s = Party((uint)formation, 1 + formation % 4, (formation * 13) % 500);
                    int shift = formation % 5;               // other characters' technique lists too
                    for (int i = 0; i <= s.Game.party_count_m1; i++) s.Game.party[i] = (ushort)(i + shift);
                    for (int ch = 0; ch < 8; ch++)           // everything learned, plenty of TP
                    {
                        s.Game.chars[ch].battle_techs = (byte)ps2_char_battle_techs[ch].Length;
                        s.Game.chars[ch].tp = s.Game.chars[ch].max_tp = 900;
                    }
                    for (int ch = 0; ch < 8; ch++)
                        for (int k = 0; k < 4; k++) ps2_add_item(s.Game, (uint)ch, (byte)(1 + Next() % 0x7F));
                    var m = new Ps2BattleMenu(s, formation);
                    for (int i = 0; i < 6000 && !m.Done; i++) m.Press(buttons[Next() % buttons.Length]);
                    outcomes.TryGetValue(m.Outcome, out int n);
                    outcomes[m.Outcome] = n + 1;
                    if (m.Done)
                        Expect(s.Mode == GameMode.Map || s.Mode == GameMode.Sega,
                               $"random {formation}: ended in mode {s.Mode}");
                    else
                        Expect(m.Message != null || m.Options.Count > 0, $"random {formation}: stuck with nothing to press");
                    m.Dispose();
                }
                catch (Exception e) { problems.Add($"random {formation}: {e.GetType().Name} {e.Message}"); }
            }
            report.Append("random presses:");
            foreach (var kv in outcomes) report.Append($" {(kv.Key == BattleOutcome.None ? "unfinished" : kv.Key.ToString())} {kv.Value},");
            report.Append('\n');
        }

        public static string RunAll()
        {
            problems.Clear();
            var report = new StringBuilder();
            int compared = FightOnly();
            report.Append($"fight only: {compared} formations compared with the rules\n");
            TechLists(report);
            Orders();
            ReturnAfterEncounter(report);
            RandomPresses(report);
            foreach (var p in problems) report.Append("FAIL ").Append(p).Append('\n');
            report.Append($"battle check: {problems.Count} failures\n");
            return report.ToString();
        }

        [MenuItem("PS2/Battle Check")]
        public static void Menu() => Debug.Log("[ps2]\n" + RunAll());
    }
}
