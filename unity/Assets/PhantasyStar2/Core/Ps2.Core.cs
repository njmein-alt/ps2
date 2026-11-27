// Ps2.Core.cs - random numbers, host callbacks, party, inventory, new game and
// the inline helpers of ps2.h.
using System;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        // ---- ps2.h inline helpers ---------------------------------------------------

        /// <summary>Map_event_load / Map_event_run, written together as a word by the original.</summary>
        public static void ps2_set_map_event(Ps2Game g, ushort w)
        {
            g.flags[FLAGS_EVENT] = (byte)(w >> 8);
            g.flags[FLAGS_EVENT + 1] = (byte)w;
        }
        public static byte ps2_map_event_load(Ps2Game g) { return g.flags[FLAGS_EVENT]; }
        public static byte ps2_map_event_run(Ps2Game g) { return g.flags[FLAGS_EVENT + 1]; }

        /// <summary>The leader walks by the joypad script ps2_cutscene_data (played by ps2_map_frame).</summary>
        public static void ps2_start_cutscene(Ps2Game g, ushort n)
        {
            g.cutscene_flag = 1;
            g.cutscene_index = n;
            g.cutscene_frame = 0;
            g.cutscene_started = (short)n;
        }

        public static Ps2Stats ps2_char(Ps2Game g, uint id) { return g.chars[id & 7]; }
        public static uint ps2_party_size(Ps2Game g) { return g.party_count_m1 + 1u; }

        /// <summary>Shows a message (used by Field, Interact, Scenes and Services).</summary>
        static void msg(Ps2Game g, ushort s) { ps2_hook_message(g, s); }

        // ---- random numbers (asm: UpdateRNGSeed) ----------------------------------------------

        /// <summary>Returns the full d0 value the original leaves: low word = random,
        /// high word = high word of the previous seed.</summary>
        public static uint ps2_rng(Ps2Game g)
        {
            uint seed = g.rng_seed;
            if (seed == 0)
                seed = 0x2A6D365A;                 // reset value if the RNG is 0
            uint d0 = seed;                        // high word of d0 = old seed high word
            uint m = seed * 41u;                   // ((s << 2) + s) << 3) + s
            ushort lo = (ushort)m;
            ushort hi = (ushort)(m >> 16);
            ushort sum = (ushort)(lo + hi);
            d0 = (d0 & 0xFFFF0000u) | sum;
            g.rng_seed = ((uint)sum << 16) | lo;
            g.rng_last = d0;
            return d0;
        }

        // ---- host callbacks--------------------------------------------------------------

        public static void ps2_set_callbacks(Ps2Game g, Ps2Callbacks cb)
        {
            g.cb = cb ?? new Ps2Callbacks();
        }

        public static void ps2_hook_sound(Ps2Game g, byte id) { g.cb.sound?.Invoke(id); }
        public static void ps2_hook_message(Ps2Game g, ushort s) { g.cb.message?.Invoke(s); }
        public static bool ps2_hook_yes_no(Ps2Game g) { return g.cb.yes_no != null && g.cb.yes_no(); }
        public static bool ps2_hook_can_land(Ps2Game g) { return g.cb.can_land != null && g.cb.can_land(); }

        public static void ps2_hook_battle_action(Ps2Game g, Ps2BattleAction a)
        {
            if (g.cb.battle_action == null) return;
            Ps2BattleAction act = a;
            act.targets = 0;
            for (int f = 0; f < PS2_FIGHTERS; f++)
                if ((g.battle.fighter[f].bstat & BS_TARGET) != 0) act.targets |= 1 << f;
            g.cb.battle_action(act);
        }

        public static void ps2_hook_battle_hit(Ps2Game g, uint f, bool nd) { g.cb.battle_hit?.Invoke((int)f, nd); }
        public static void ps2_hook_battle_death(Ps2Game g, uint f) { g.cb.battle_death?.Invoke((int)f); }

        // ---- party ---------------------------------------------------------------------

        // Agility bonus for footwear (asm: AgilityIncreasesArray), Shoes..Garda Boots
        static readonly byte[] agility_increases = { 2, 3, 3, 5, 7, 7, 10, 8 };

        /// <summary>asm: SetCharInitialStats - load level-1 stats from each level table</summary>
        public static void ps2_set_initial_stats(Ps2Game g)
        {
            for (uint ch = 0; ch < PS2_CHAR_COUNT; ch++)
            {
                Ps2LevelEntry e = ps2_level_table[ch][0];
                Ps2Stats c = g.chars[ch];
                c.level = e.level;
                c.hp = c.max_hp = e.stat[LVSTAT_HP];
                c.tp = c.max_tp = e.stat[LVSTAT_TP];
                c.strength = e.stat[LVSTAT_STRENGTH];
                c.mental = e.stat[LVSTAT_MENTAL];
                c.agility = e.stat[LVSTAT_AGILITY];
                c.luck = e.stat[LVSTAT_LUCK];
                c.dexterity = e.stat[LVSTAT_DEXTERITY];
                c.attack = e.stat[LVSTAT_ATTACK];
                c.attack_mod = e.stat[LVSTAT_ATTACK];
                c.defense = e.stat[LVSTAT_DEFENSE];
                c.battle_techs = (byte)(e.techs >> 4);
                c.map_techs = (byte)(e.techs & 0x0F);
            }
        }

        static int footwear_bonus(byte legs)
        {
            int d = (int)(legs & 0x7F) - ITEM_SHOES;
            if (d < 0 || d > ITEM_GARDA_BOOTS - ITEM_SHOES)
                return -1;
            return agility_increases[d];
        }

        /// <summary>asm: loc_AD4C. attack_mod = attack + equipment attack; equipment defense
        /// and footwear agility are added on top of the current values.</summary>
        public static void ps2_apply_equipment(Ps2Game g, uint ch)
        {
            Ps2Stats c = ps2_char(g, ch);
            c.attack_mod = c.attack;
            for (uint s = 0; s < EQ_COUNT; s++)
            {
                uint it = (uint)(c.equip[s] & 0x7F);
                if (it == 0) continue;
                c.attack_mod += ps2_items[it].attack;
                c.defense += ps2_items[it].defense;
            }
            int b = footwear_bonus(c.equip[EQ_LEGS]);
            if (b >= 0 && (c.equip[EQ_LEGS] & 0x7F) != 0)
                c.agility += (ushort)b;
        }

        /// <summary>asm: loc_ADBE - the reverse of ps2_apply_equipment</summary>
        public static void ps2_remove_equipment(Ps2Game g, uint ch)
        {
            Ps2Stats c = ps2_char(g, ch);
            for (uint s = 0; s < EQ_COUNT; s++)
            {
                uint it = (uint)(c.equip[s] & 0x7F);
                if (it == 0) continue;
                c.attack_mod -= ps2_items[it].attack;
                c.defense -= ps2_items[it].defense;
            }
            int b = footwear_bonus(c.equip[EQ_LEGS]);
            if (b >= 0 && (c.equip[EQ_LEGS] & 0x7F) != 0)
                c.agility -= (ushort)b;
        }

        /// <summary>asm: SetCharEquipment</summary>
        public static void ps2_apply_all_equipment(Ps2Game g)
        {
            for (uint ch = 0; ch < PS2_CHAR_COUNT; ch++)
                ps2_apply_equipment(g, ch);
        }

        /// <summary>asm: DetectLeadingCharacter - first living party member (or the last
        /// member if all are dead). Also stored in character_index.</summary>
        public static uint ps2_leading_character(Ps2Game g)
        {
            for (uint p = 0; p <= g.party_count_m1; p++)
            {
                g.character_index = g.party[p];
                if (ps2_char(g, g.party[p]).hp != 0)
                    break;
            }
            return g.character_index;
        }

        // ---- inventory -----------------------------------------------------------------

        /// <summary>asm: RemoveItemFromInventory2. Removes the item at `offset` and shifts the
        /// rest up. An offset of 16 (item not found) behaves like the original, which
        /// wrote the zero into the first byte of the character's name.</summary>
        public static void ps2_remove_item(Ps2Game g, uint ch, uint offset)
        {
            Ps2Stats c = ps2_char(g, ch);
            c.item_count--;
            if (offset >= PS2_MAX_ITEMS)
            {
                if (offset == PS2_MAX_ITEMS)
                    c.name[0] = 0;
                return;
            }
            for (uint i = offset; i + 1 < PS2_MAX_ITEMS; i++)
                c.items[i] = c.items[i + 1];
            c.items[PS2_MAX_ITEMS - 1] = 0;
        }

        /// <summary>asm: AddItemToInventory2. Like the original, it writes at items[count-1]
        /// after incrementing and does not check for a full inventory.</summary>
        public static void ps2_add_item(Ps2Game g, uint ch, byte item)
        {
            Ps2Stats c = ps2_char(g, ch);
            c.item_count++;
            if (c.item_count >= 1 && c.item_count <= PS2_MAX_ITEMS)
                c.items[c.item_count - 1] = item;
            else if (c.item_count == PS2_MAX_ITEMS + 1)
                c.name[0] = item;                 // overflow lands in the name, as in the ROM
        }

        /// <summary>asm: FindInventoryItem. Searches the party in order. On success sets
        /// character_index and inventory_offset and returns 0; returns -1 if no one
        /// carries the item.</summary>
        public static int ps2_find_party_item(Ps2Game g, byte item)
        {
            for (uint p = 0; p <= g.party_count_m1; p++)
            {
                uint ch = g.party[p];
                g.character_index = (ushort)ch;
                Ps2Stats c = ps2_char(g, ch);
                g.inventory_offset = 0;
                for (uint i = 0; i < PS2_MAX_ITEMS; i++)
                {
                    if ((c.items[i] & 0x7F) == item)
                        return 0;
                    g.inventory_offset++;
                }
            }
            return -1;
        }

        /// <summary>asm: AddToCurrentMoney. The original compared the amount added, not the
        /// new total, against the cap.</summary>
        public static void ps2_add_money(Ps2Game g, uint amount)
        {
            g.money += amount;
#if PS2_BUGFIXES
            if (g.money >= 99999999u)
                g.money = 99999999u;
#else
            if (amount >= 99999999u)
                g.money = 99999999u;
#endif
        }

        /// <summary>asm: CheckSubtractMoney</summary>
        public static bool ps2_take_money(Ps2Game g, uint amount)
        {
            if (g.money < amount)
                return false;
            g.money -= amount;
            return true;
        }

        /// <summary>asm: CheckIfDoublePrice - prices double on Dezolis when Rolf wears a Magic Cap</summary>
        public static uint ps2_dezolis_price(Ps2Game g, uint price)
        {
            if (g.planet != 0 && g.chars[CHAR_ROLF].equip[EQ_HEAD] == ITEM_MAGIC_CAP)
                price += price;
            return price;
        }

        /// <summary>asm: CheckPlanetAndCaps - true when on Dezolis and the townspeople can't
        /// understand you (no Magic/Mogic Cap on Rolf, or Rolf is dead).</summary>
        public static bool ps2_dezolis_without_cap(Ps2Game g)
        {
            if (g.planet == 0)
                return false;
            if (g.chars[CHAR_ROLF].hp == 0)
                return true;
            byte cap = g.chars[CHAR_ROLF].equip[EQ_HEAD];
            return !(cap == ITEM_MAGIC_CAP || cap == ITEM_MOGIC_CAP);
        }

        // ---- new game (asm: loc_89EE in GameMode_Intro) ----------------------------

        // asm: CharInitialSetup - 16 bytes per character copied over the equipment
        // area: equipment[5], two technique bytes (overwritten by the level table),
        // item count, items. Equipped items carry bit 7. Rows are padded to 16.
        static readonly byte[][] char_initial_setup = {
            new byte[16] {0x00,0x56,0x00,0x2B,0x3F,0x0C,0x86,0x03,0xD6,0xAB,0xBF,0,0,0,0,0},           // Rolf
            new byte[16] {0x18,0x00,0x00,0x2C,0x40,0x00,0x84,0x03,0x98,0xAC,0xC0,0,0,0,0,0},           // Nei
            new byte[16] {0x17,0x6E,0x6E,0x2D,0x41,0x00,0x81,0x04,0x97,0xEE,0xAD,0xC1,0,0,0,0},        // Rudo
            new byte[16] {0x00,0x58,0x00,0x2B,0x3F,0x0C,0x8B,0x03,0xD8,0xAB,0xBF,0,0,0,0,0},           // Amy
            new byte[16] {0x00,0x00,0x58,0x2B,0x3F,0x0F,0x83,0x03,0xD8,0xAB,0xBF,0,0,0,0,0},           // Hugh
            new byte[16] {0x17,0x5A,0x00,0x2E,0x41,0x04,0x81,0x04,0x97,0xDA,0xAE,0xC1,0,0,0,0},        // Anna
            new byte[16] {0x00,0x57,0x00,0x2D,0x3F,0x0F,0x81,0x03,0xD7,0xAD,0xBF,0,0,0,0,0},           // Kain
            new byte[16] {0x00,0x57,0x00,0x2B,0x3F,0x08,0x85,0x03,0xD7,0xAB,0xBF,0,0,0,0,0},           // Shir
        };

        // asm: CharNames (US/PT versions)
        static readonly string[] char_names = { "ROLF", "NEI", "RUDO", "AMY", "HUGH", "ANNA", "KAIN", "SHIR" };

        /// <summary>asm: SetCharNames - copy Character_names into each character's record.
        /// (The ROM stores the name as tile codes; the port keeps ASCII.)</summary>
        public static void ps2_set_char_names(Ps2Game g)
        {
            for (uint ch = 0; ch < PS2_CHAR_COUNT; ch++)
            {
                byte[] name = g.chars[ch].name;
                for (int i = 0; i < name.Length; i++) name[i] = (byte)' ';
                for (uint i = 0; i < PS2_NAME_LEN && g.names[ch][i] != 0; i++)
                    name[4 + i] = g.names[ch][i];
            }
        }

        public static void ps2_new_game(Ps2Game g)
        {
            uint seed = g.rng_seed;               // RNG_seed lives outside the cleared area
            g.Clear();                            // leaves g.cb: the host's callbacks survive too
            g.rng_seed = seed;
            g.cutscene_started = -1;
            g.map = MAP_PASEO;
            g.map_y = 0x120;
            g.map_x = 0x2D0;
            g.save_map = g.dungeon_map = g.map;
            g.save_y = g.dungeon_y = g.map_y;
            g.save_x = g.dungeon_x = g.map_x;
            g.party_count_m1 = 0;                 // Rolf alone
            g.party[0] = CHAR_ROLF;
            g.party_joined = 0;
            g.party_join_next = 1;
            g.money = 200;
            for (uint i = 0; i < 4; i++)          // $C790: Shure's chests start locked
                g.flags[FLAGS_CHESTS + 0x10 + i] = 0x80;
            g.flags[FLAGS_CHESTS + CHEST_PRISM] = 1;      // move.w #$101: Prism and Nei Sword
            g.flags[FLAGS_CHESTS + CHEST_NEI_SWORD] = 1;  // chests start marked as opened
            for (uint ch = 0; ch < PS2_CHAR_COUNT; ch++)
            {
                Ps2Stats c = g.chars[ch];
                byte[] s = char_initial_setup[ch];
                Array.Copy(s, 0, c.equip, 0, EQ_COUNT);
                c.battle_techs = s[5];
                c.map_techs = s[6];
                c.item_count = s[7];
                Array.Copy(s, 8, c.items, 0, 8);
            }
            for (uint ch = 0; ch < PS2_CHAR_COUNT; ch++)
                for (int i = 0; i < PS2_NAME_LEN; i++)
                    g.names[ch][i] = i < char_names[ch].Length ? (byte)char_names[ch][i] : (byte)0;
            ps2_set_char_names(g);
            ps2_set_initial_stats(g);
            ps2_apply_all_equipment(g);
            g.game_mode = GAMEMODE_MAP;
        }
    }
}
