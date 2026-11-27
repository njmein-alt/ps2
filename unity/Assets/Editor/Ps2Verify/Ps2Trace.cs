// Ps2Trace.cs - the C# side of ps2cs/ref/trace.c. Same scenarios, same random
// inputs, same output lines: a hash of the whole game state and of the hook
// calls after every step. The output must be identical to the C program's.
//
// Keep this file in step with trace.c statement by statement: both draw from
// one LCG, so an extra or missing rnd() call makes every later line differ.
using System;
using System.Globalization;
using System.IO;
using PhantasyStar2;
using static PhantasyStar2.Ps2;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace Ps2Trace
{
    public static class Trace
    {
        static uint lcg;
        static uint ev;
        static long step_no, dump_step = -1;
        static TextWriter w;

        static uint rnd() { lcg = lcg * 1664525u + 1013904223u; return lcg >> 8; }
        static void fold(uint v) { ev = ev * 31u + v + 1u; }

        static void set_callbacks(Ps2Game g)
        {
            Ps2Callbacks cb = new Ps2Callbacks();
            cb.sound = id => fold(0x10000u + (uint)id);
            cb.message = s => fold(0x20000u + (uint)s);
            cb.yes_no = () => { int a = (int)(rnd() & 1); fold(0x30000u + (uint)a); return a != 0; };
            cb.can_land = () => { int a = (int)(rnd() & 1); fold(0x40000u + (uint)a); return a != 0; };
            cb.battle_action = a =>
            {
                fold(0x50000u + (uint)a.kind); fold((uint)a.actor); fold((uint)a.anim);
                fold((uint)a.sound); fold((uint)a.targets);
            };
            cb.battle_hit = (f, nd) => fold(0x60000u + (uint)f * 2u + (nd ? 1u : 0u));
            cb.battle_death = f => fold(0x70000u + (uint)f);
            ps2_set_callbacks(g, cb);
        }

        static void @out(Ps2Game g, string tag, long a, long b)
        {
            if (step_no == dump_step) StateHash.sh_dump = w;
            uint h = StateHash.state_hash(g);
            StateHash.sh_dump = null;
            w.Write(step_no.ToString(CultureInfo.InvariantCulture)); w.Write(' '); w.Write(tag); w.Write(' ');
            w.Write(a.ToString(CultureInfo.InvariantCulture)); w.Write(' ');
            w.Write(b.ToString(CultureInfo.InvariantCulture)); w.Write(' ');
            w.Write(h.ToString("x8")); w.Write(' '); w.Write(ev.ToString("x8")); w.Write('\n');
            step_no++;
        }

        static long B(bool v) { return v ? 1 : 0; }

        /* A random party with random stats and items, for coverage. */
        static void setup_party(Ps2Game g, uint n)
        {
            uint used = 1;                               /* Rolf */
            g.party[0] = CHAR_ROLF;
            for (uint i = 1; i < n; i++)
            {
                uint c;
                do c = 1 + rnd() % 7; while ((used & (1u << (int)c)) != 0);
                used |= 1u << (int)c;
                g.party[i] = (ushort)c;
            }
            g.party_count_m1 = (ushort)(n - 1);
            for (uint ch = 0; ch < PS2_CHAR_COUNT; ch++)
            {
                Ps2Stats c = g.chars[ch];
                c.level = (ushort)(1 + rnd() % 40);
                c.max_hp = (ushort)(20 + rnd() % 400); c.hp = c.max_hp;
                c.max_tp = (ushort)(rnd() % 200); c.tp = c.max_tp;
                c.strength = (ushort)(5 + rnd() % 150); c.mental = (ushort)(5 + rnd() % 150);
                c.agility = (ushort)(5 + rnd() % 150); c.luck = (ushort)(5 + rnd() % 150);
                c.dexterity = (ushort)(5 + rnd() % 150);
                c.attack = (ushort)(5 + rnd() % 200); c.attack_mod = c.attack;
                c.defense = (ushort)(5 + rnd() % 200);
                c.battle_techs = (byte)(rnd() % 16); c.map_techs = (byte)(rnd() % 16);
                c.exp = rnd() % 200000u;
                uint extra = rnd() % 6;
                for (uint k = 0; k < extra && c.item_count < 14; k++)
                    ps2_add_item(g, ch, (byte)(1 + rnd() % 0x7F));
            }
            g.money = rnd() % 100000u;
        }

        static void random_flags(Ps2Game g)
        {
            uint n = rnd() % 24;
            for (uint k = 0; k < n; k++)
            {
                uint i = 0x12 + rnd() % 0x6E;            /* event flags, not Map_event_load/run */
                g.flags[i] = (byte)(rnd() % 3);
            }
        }

        /* Fight the pending battle with random commands. */
        static void run_battle(Ps2Game g, ushort formation, uint max_rounds)
        {
            bool ambush = ps2_battle_start(g, formation);
            @out(g, "bstart", formation, B(ambush));
            int r = ambush ? ps2_battle_enemies_round(g) : PS2_BATTLE_CONTINUE;
            uint rounds = 0;
            while (r == PS2_BATTLE_CONTINUE && rounds < max_rounds)
            {
                if (rnd() % 16 == 0)
                {
                    bool ran = ps2_battle_try_run(g);
                    @out(g, "run", B(ran), 0);
                    if (ran) { r = PS2_BATTLE_ESCAPED; break; }
                    r = ps2_battle_enemies_round(g);
                }
                else
                {
                    for (uint p = 0; p <= g.party_count_m1; p++)
                    {
                        uint ch = g.party[p];
                        Ps2Stats c = ps2_char(g, ch);
                        ushort cmd = (ushort)(rnd() % 4), arg = 0, target;
                        if (cmd == CMD_TECH) arg = (ushort)(1 + rnd() % 63);
                        else if (cmd == CMD_ITEM) arg = c.item_count != 0 ? (ushort)(c.items[rnd() % c.item_count] & 0x7F) : (ushort)0;
                        else if (cmd == CMD_ATTACK) arg = (ushort)(rnd() & 1);
                        uint t = rnd() % 4;
                        target = t == 0 ? (ushort)0 : t == 1 ? g.battle.group2_start : g.party[rnd() % (g.party_count_m1 + 1u)];
                        ushort chk = ps2_battle_check_command(g, ch, cmd, arg);
                        fold(chk);
                        if (chk == 0) ps2_battle_set_command(g, ch, cmd, arg, target);
                        else ps2_battle_default_command(g, ch);
                    }
                    r = ps2_battle_round(g);
                }
                rounds++;
                @out(g, "round", r, rounds);
            }
            if (r == PS2_BATTLE_WON) { ps2_battle_victory(g); @out(g, "victory", 0, 0); }
            else if (r == PS2_BATTLE_LOST) { bool over = ps2_battle_defeat(g); @out(g, "defeat", B(over), 0); }
            else if (r == PS2_BATTLE_ESCAPED) { ps2_battle_escaped(g); @out(g, "escaped", 0, 0); }
            else { ps2_battle_restore_stats(g); @out(g, "restore", 0, 0); }
        }

        /* ---- map ------------------------------------------------------------------ */

        static readonly int[] dirs = { 0, PS2_BTN_UP, PS2_BTN_DOWN, PS2_BTN_LEFT, PS2_BTN_RIGHT,
                                       PS2_BTN_UP, PS2_BTN_LEFT, PS2_BTN_DOWN };

        static void trace_map(uint seed, long frames)
        {
            Ps2Game g = ps2_create(seed);
            set_callbacks(g);
            uint variant = rnd() % 4;
            if (variant != 0)
            {
                setup_party(g, 1 + rnd() % 4);
                random_flags(g);
                if (variant >= 2)
                {
                    uint m = rnd() % 0x63;
                    uint py = (rnd() % 48) * 16;
                    uint px = (rnd() % 48) * 16;
                    ps2_set_position(g, (int)m, (int)py, (int)px);
                    if (m == 0 && (rnd() & 1) != 0) ps2_set_jet_scooter(g, 1);
                }
            }
            ps2_map_begin(g);
            @out(g, "begin", g.map, variant);
            int held = 0, prev = 0, hold_left = 0, battles = 0;
            for (long f = 0; f < frames; f++)
            {
                if (hold_left == 0) { held = dirs[rnd() % 8]; hold_left = 1 + (int)(rnd() % 40); }
                hold_left--;
                int h = held;
                if (rnd() % 12 == 0) h |= PS2_BTN_A;
                if (rnd() % 200 == 0) h |= PS2_BTN_B;
                if (rnd() % 200 == 0) h |= PS2_BTN_C;
                int pressed = h & ~prev;
                prev = h;
                int busy = (rnd() % 64 == 0) ? 1 : 0;
                int fl = ps2_map_frame(g, h, pressed, busy);
                @out(g, "f", fl, g.game_mode);
                if (g.game_mode == GAMEMODE_BATTLE)
                {
                    run_battle(g, g.battle.formation, 40);
                    battles++;
                    if (g.game_mode != GAMEMODE_MAP || battles > 30) break;
                    ps2_map_begin(g);
                    @out(g, "begin", g.map, 1);
                }
                else if (g.game_mode == GAMEMODE_SCENE)
                {
                    ps2_set_game_mode(g, GAMEMODE_MAP);
                    ps2_map_begin(g);
                    @out(g, "begin", g.map, 2);
                }
                else if (g.game_mode != GAMEMODE_MAP)
                {
                    break;
                }
                else if ((fl & PS2_FRAME_MAP_CHANGED) != 0)
                {
                    ps2_map_begin(g);
                    @out(g, "begin", g.map, 3);
                }
            }
        }

        /* ---- battles -------------------------------------------------------------- */

        static void trace_battle(uint seed)
        {
            for (uint f = 1; f <= PS2_FORMATION_COUNT; f++)
            {
                Ps2Game g = ps2_create(seed + f * 7919u);
                set_callbacks(g);
                setup_party(g, 1 + rnd() % 4);
                if (rnd() % 4 == 0) random_flags(g);
                run_battle(g, (ushort)f, 60);
            }
        }

        /* ---- menus, shops, scenes, events ---------------------------------------- */

        static uint member(Ps2Game g) { return g.party[rnd() % (g.party_count_m1 + 1u)]; }
        static uint item_offset(Ps2Game g, uint ch, uint r)
        {
            uint n = g.chars[ch & 7].item_count;
            return n != 0 ? r % n : 0;
        }

        static void trace_misc(uint seed, long steps)
        {
            Ps2Game g = ps2_create(seed);
            set_callbacks(g);
            setup_party(g, 1 + rnd() % 4);
            random_flags(g);
            ps2_map_begin(g);
            byte[] img = new byte[PS2_SAVE_SIZE];
            byte[] sram = new byte[PS2_SRAM_SIZE];
            ushort loaded = g.map;                       /* the map the layouts were loaded for */
            for (long s = 0; s < steps; s++)
            {
                uint op = rnd() % 56;
                uint ch = member(g);
                uint ch2 = member(g);
                uint a = rnd();
                uint b = rnd();
                uint c = rnd();
                uint d = rnd();
                ushort ty = (ushort)((a % 64) * 16), tx = (ushort)((b % 64) * 16);
                long ret = 0, ret2 = 0;
                Ps2Facing fc = new Ps2Facing();
                Ps2Facing facing = null;
                if ((rnd() & 1) != 0)
                {
                    fc.present = (rnd() & 1) != 0; fc.type = (byte)(rnd() % 4); fc.subtype = (byte)(rnd() % 0x60);
                    fc.obj_x = (ushort)((rnd() % 48) * 16); fc.obj_y = (ushort)((rnd() % 48) * 16);
                    facing = fc;
                }
                switch (op)
                {
                case 0: if (g.chars[ch].item_count != 0) ret = ps2_field_use_item(g, ch, item_offset(g, ch, a), ch2, facing); break;
                case 1: if (g.chars[ch].item_count != 0) ret = ps2_field_give_item(g, ch, item_offset(g, ch, a), ch2); break;
                case 2: if (g.chars[ch].item_count != 0) ret = ps2_field_drop_item(g, ch, item_offset(g, ch, a), (b & 1) != 0); break;
                case 3: ret = ps2_field_use_tech(g, ch, (byte)(1 + a % 63), ch2, facing); break;
                case 4: if (g.chars[ch].item_count != 0) ret = ps2_field_can_equip(g, ch, item_offset(g, ch, a)); break;
                case 5: if (g.chars[ch].item_count != 0) ret = ps2_field_equip(g, ch, item_offset(g, ch, a), (b & 1) != 0 ? (uint)EQ_RIGHT : (uint)EQ_LEFT); break;
                case 6: ret = ps2_shop_enter(g, (int)(a % 3)); break;
                case 7: ret = (long)ps2_shop_price(g, (byte)(1 + a % 0x7F)); break;
                case 8: if (g.chars[ch].item_count < 14) ret = ps2_shop_buy(g, (int)(a % 3), (byte)(1 + b % 0x7F), ch, (c & 1) != 0); break;
                case 9: if (g.chars[ch].item_count != 0) ret = (long)ps2_shop_sell(g, ch, item_offset(g, ch, a), (b & 1) != 0); break;
                case 10: ps2_shop_leave(g, (int)(a % 3)); break;
                case 11: ret = B(ps2_process_steal(g, (int)(a % 4))); break;
                case 12: ret = (long)ps2_hospital_heal_price(g, (ushort)(a % 200)); break;
                case 13: ret = ps2_hospital_heal(g, (ushort)(a % 200)); break;
                case 14: ret = ps2_hospital_cure(g, ch); break;
                case 15: ret = (long)ps2_clone_lab_price(g, ch); break;
                case 16: ret = ps2_clone_lab_revive(g, ch); break;
                case 17: ps2_clone_lab_after_nei(g); break;
                case 18: { uint need; ret = B(ps2_exp_to_next_level(g, ch, out need)); ret2 = (long)need; } break;
                case 19: ps2_data_memory_mark(g, (ushort)(a % 16)); break;
                case 20: ret = B(ps2_teleport_available(g)); break;
                case 21: ret = ps2_teleport(g, (byte)(a % PS2_MAP_COUNT)); break;
                case 22: ps2_rolf_house_start(g); break;
                case 23: ret = ps2_rolf_house_visit(g); break;
                case 24: ret = ps2_central_tower_outside(g, a % 3); break;
                case 25: if (g.chars[ch].item_count != 0 && g.storage_count < 14) ret = ps2_storage_deposit(g, ch, item_offset(g, ch, a)); break;
                case 26: if (g.storage_count != 0 && g.chars[ch].item_count < 14) ret = ps2_storage_withdraw(g, a % g.storage_count, ch); break;
                case 27: ps2_storage_leave(g); break;
                case 28: ret = B(ps2_library_enter(g)); break;
                case 29: ps2_library_read(g, a % 5); break;
                case 30: ret = B(ps2_roof(g)); break;
                case 31: ret = B(ps2_ustvestia_song_available(g, a % 22)); ret2 = (long)ps2_ustvestia_fee(ch); break;
                case 32: ret = B(ps2_ustvestia_talk(g)); break;
                case 33: ret = ps2_ustvestia_lesson(g, ch); break;
                case 34: ps2_inventor(g); break;
                case 35: ret = ps2_governor(g); break;
                case 36: ps2_gaira_control_panel(g); break;
                case 37: ps2_tyler_spaceship(g); break;
                case 38: ret = ps2_esper_mansion(g); break;
                case 39: ret = ps2_talk(g, (byte)(a % 0x90)); break;
                case 40: ret = ps2_open_chest(g, (byte)(1 + a % 0x5D)); break;
                case 41: ret = ps2_run_event(g, (byte)(a % 0x60)); break;
                case 42: ret = ps2_interact(g, facing); break;
                case 43: { uint i = 0x20 + a % 0x40; if (g.chars[g.party[0]].item_count < 14)
                               ret = B(ps2_give_found_item(g, (byte)(1 + b % 0x7F), ref g.flags[i])); } break;
                case 44: ps2_save_image(g, img); ret = B(ps2_save_image_valid(img));
                         for (int i = 0; i < PS2_SAVE_SIZE; i++) fold(img[i]);
                         ps2_sram_write(sram, a % 8, img); break;
                case 45: { uint slot = a % 8; ret = B(ps2_sram_slot_used(sram, slot));
                           if (ps2_sram_read(sram, slot, img)) { ret2 = B(ps2_load_image(g, img)); ps2_map_begin(g); } } break;
                case 46: ps2_set_position(g, (int)(a % 0x63), (int)((b % 48) * 16), (int)((c % 48) * 16));
                         ps2_map_begin(g); break;
                case 47: if (g.map < 0x63) ret = ps2_map_transition(g, ty, tx); break;
                case 48: ret = B(ps2_random_encounter(g, ty, tx)); break;
                case 49: if (g.map < 0x63) ret = B(ps2_map_step_tile(g, ty, tx)); break;
                case 50: ret = ps2_map_try_move(g, ty, tx, (int)(c % 3) * 16 - 16, (int)(d % 3) * 16 - 16, ((c >> 4) & 1) != 0); break;
                case 51: ret = B(ps2_damage_floor_step(g)); break;
                case 52: { Ps2Facing f2 = ps2_map_facing(g, ty, tx, c % 4);
                           ret = B(f2.present); ret2 = f2.type * 256 + f2.subtype; } break;
                case 53: { int fl = ps2_get_tile_flags(g, (int)(a % 1024), (int)(b % 1024)); ret = fl; } break;
                case 54: if (g.map < 0x63) { for (int k = 0; k < 20; k++) ret = ps2_map_frame(g, (int)(rnd() % 16), 0, 0); } break;
                case 55: setup_party(g, 1 + a % 4); random_flags(g); break;
                }
                @out(g, "op", (long)op, ret * 65536 + ret2);
                if (g.game_mode == GAMEMODE_BATTLE)
                {
                    ushort fm = g.battle.formation;
                    if (fm >= 1 && fm <= PS2_FORMATION_COUNT) run_battle(g, fm, 30);
                }
                if (g.game_mode != GAMEMODE_MAP) ps2_set_game_mode(g, GAMEMODE_MAP);
                if (g.screen_changed != 0 || g.map != loaded) { ps2_map_begin(g); @out(g, "begin", g.map, 0); }
                loaded = g.map;
            }
        }

        /// <summary>Same arguments as the C program: map|battle|misc seed [count] [dump step].</summary>
        public static int Run(string[] argv, TextWriter output)
        {
            if (argv.Length < 2) return 2;
            w = output;
            uint seed = uint.Parse(argv[1], CultureInfo.InvariantCulture);
            long count = argv.Length > 2 ? long.Parse(argv[2], CultureInfo.InvariantCulture) : 0;
            dump_step = -1;
            for (int i = 2; i + 1 < argv.Length; i++)
                if (argv[i] == "dump") dump_step = long.Parse(argv[i + 1], CultureInfo.InvariantCulture);
            lcg = seed ^ 0x9E3779B9u;
            ev = 0;
            step_no = 0;
            if (argv[0] == "map") trace_map(seed, count);
            else if (argv[0] == "battle") trace_battle(seed);
            else if (argv[0] == "misc") trace_misc(seed, count);
            else return 2;
            return 0;
        }
    }
}
