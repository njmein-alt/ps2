/*
 * Ps2.Services.cs - shops, hospital, clone lab, data memory, teleport station and
 * Rolf's house.
 *
 * asm: Scene_WeaponStore / Scene_ArmorStore / Scene_ItemStore,
 * Scene_Hospital, Scene_CloneLab, Scene_DataMemory, Scene_TeleportStation,
 * Scene_RolfHouse(Start), ProcessStealItem.
 *
 * The scenes are dialogue state machines in the ROM; here each customer
 * decision is a function. They emit the same script messages so the text
 * engine can show the original dialogue.
 */
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        // msg() is defined once in Ps2.Core.cs

        /* asm: StoreEquipItemArray - six items per store, indexed by the store id the
         * building passes to the scene ($FFFFF766) */
        public static readonly byte[][] ps2_store_items = new byte[PS2_STORE_COUNT][] {
            new byte[6] {0x11,0x12,0x14,0x0E,0x0F,0x00}, new byte[6] {0x17,0x2B,0x2C,0x2D,0x47,0x48}, new byte[6] {0x56,0x57,0x58,0x59,0x6E,0x6F},
            new byte[6] {0x57,0x59,0x5C,0x5F,0x6F,0x70}, new byte[6] {0x11,0x12,0x14,0x0E,0x0F,0x00}, new byte[6] {0x19,0x1A,0x2D,0x2E,0x2F,0x49},
            new byte[6] {0x58,0x60,0x5C,0x5F,0x70,0x71}, new byte[6] {0x11,0x12,0x14,0x0E,0x0F,0x00}, new byte[6] {0x1C,0x1D,0x3F,0x41,0x4A,0x4B},
            new byte[6] {0x5D,0x5E,0x5B,0x64,0x74,0x72}, new byte[6] {0x11,0x12,0x13,0x14,0x0E,0x0F}, new byte[6] {0x30,0x31,0x32,0x42,0x4C,0x4D},
            new byte[6] {0x5A,0x61,0x63,0x73,0x71,0x76}, new byte[6] {0x11,0x12,0x13,0x0E,0x0F,0x10}, new byte[6] {0x1B,0x1F,0x33,0x34,0x35,0x43},
            new byte[6] {0x62,0x63,0x73,0x75,0x76,0x77}, new byte[6] {0x11,0x0E,0x00,0x00,0x00,0x00}, new byte[6] {0x25,0x3B,0x40,0x44,0x4E,0x53},
            new byte[6] {0x5E,0x64,0x68,0x6A,0x76,0x78}, new byte[6] {0x12,0x10,0x00,0x00,0x00,0x00}, new byte[6] {0x26,0x3A,0x3B,0x43,0x45,0x52},
            new byte[6] {0x5A,0x5E,0x68,0x6A,0x73,0x79}, new byte[6] {0x13,0x0F,0x00,0x00,0x00,0x00}, new byte[6] {0x18,0x3A,0x3C,0x46,0x52,0x53},
            new byte[6] {0x56,0x61,0x69,0x6B,0x75,0x77},
        };

        /* asm: StealItemArray - what Shir may steal on leaving a shop */
        static readonly byte[][] steal_items = new byte[4][] {
            new byte[8] { ITEM_FIRE_STAFF, ITEM_DAGGER, ITEM_LASER_KNIFE, ITEM_DAGGER, ITEM_LASER_KNIFE, ITEM_DAGGER, ITEM_LASER_SHOT, ITEM_DAGGER },
            new byte[8] { ITEM_GR_SLEEVES, ITEM_SIL_CROWN, ITEM_JWL_CROWN, ITEM_SIL_CROWN, ITEM_JWL_CROWN, ITEM_SIL_CROWN, ITEM_SHUNE_BOOTS, ITEM_SIL_CROWN },
            new byte[8] { ITEM_TRIMATE, ITEM_HIDAPIPE, ITEM_TRIMATE, ITEM_HIDAPIPE, ITEM_TRIMATE, ITEM_STAR_MIST, ITEM_TRIMATE, ITEM_MOON_DEW },
            new byte[8] { ITEM_VISIPHONE, ITEM_VISIPHONE, ITEM_VISIPHONE, ITEM_VISIPHONE, ITEM_VISIPHONE, ITEM_VISIPHONE, ITEM_VISIPHONE, ITEM_VISIPHONE },
        };

        /* ------------------------------------------------------------------------ */
        /* Shir's stealing                                                          */
        /* ------------------------------------------------------------------------ */

        public static bool ps2_process_steal(Ps2Game g, int table)
        {
#if PS2_DEZO_STEAL_FIX
            if (g.planet != 0) return false;
#endif
            bool shir = false;
            for (uint p = 0; p <= g.party_count_m1; p++)
                if (g.party[p] == CHAR_SHIR) shir = true;
            if (!shir) return false;
            Ps2Stats s = g.chars[CHAR_SHIR];
            if (table == PS2_STEAL_ROOM && s.level < 10) return false;
            if (s.hp == 0) return false;
            if (s.item_count == 16) return false;
#if PS2_BUGFIXES
            uint alive = 0;
            for (uint p = 0; p <= g.party_count_m1; p++)
                if (ps2_char(g, g.party[p]).hp != 0) alive++;
            if (alive <= 1) return false;
#endif
            if ((ps2_rng(g) & 0x0F) != 0) return false;          /* 1 in 16 */
            byte item = steal_items[table][ps2_rng(g) & 7];
            g.item_index = item;
            ps2_add_item(g, CHAR_SHIR, item);
            g.party_join_next++;                                 /* she'll come back to Rolf's house */
            g.party[4] = g.party[5] = 0;                         /* move.l #0,($C610) */
            uint i = 0;                                          /* remove Shir from the party */
            while (i < 8 && g.party[i] != CHAR_SHIR) i++;
            /* the ROM shifts the next three words up one place and clears the fourth */
            for (uint k = 0; k < 3 && i + k + 1 < 8; k++)
                g.party[i + k] = g.party[i + k + 1];
            if (i + 3 < 8) g.party[i + 3] = 0;
            g.party_count_m1--;
            ps2_set_map_event(g, 0x0C00);                        /* "Shir is gone" event */
            return true;
        }

        /* ------------------------------------------------------------------------ */
        /* Shops                                                                    */
        /* ------------------------------------------------------------------------ */

        public static ushort ps2_shop_enter(Ps2Game g, int kind)
        {
            if (ps2_dezolis_without_cap(g))
            {
                msg(g, 0x0810);                                  /* they can't understand you */
                return 0x0810;
            }
            ushort s = (ushort)(kind == PS2_SHOP_WEAPONS ? 0x0601 : kind == PS2_SHOP_ARMOR ? 0x0701 : 0x0801);
            msg(g, s);
            return 0;
        }

        public static uint ps2_shop_price(Ps2Game g, byte item)
        {
            return ps2_dezolis_price(g, ps2_items[item & 0x7F].price);
        }

        public static int ps2_shop_buy(Ps2Game g, int kind, byte item, uint ch, bool buy_anyway)
        {
            ushort @base = (ushort)(kind == PS2_SHOP_WEAPONS ? 0x0600 : kind == PS2_SHOP_ARMOR ? 0x0700 : 0x0800);
            g.character_index = (ushort)ch;
            g.item_index = item;
            Ps2Stats c = ps2_char(g, ch);
            if (c.item_count == 16)
            {
                msg(g, kind == PS2_SHOP_ITEMS ? (ushort)0x0809 : (ushort)(@base + 9));  /* can't carry more */
                return PS2_SHOP_FULL;
            }
            if (kind != PS2_SHOP_ITEMS && (ps2_items[item].equip_mask & (1u << (int)ch)) == 0)
            {
                msg(g, (ushort)(@base + 3));                     /* X can't use it - buy anyway? */
                if (!buy_anyway)
                {
                    msg(g, (ushort)(@base + 4));
                    return PS2_SHOP_DECLINED;
                }
            }
            uint price = ps2_shop_price(g, item);
            g.meseta_value = price;
            if (!ps2_take_money(g, price))
            {
                msg(g, kind == PS2_SHOP_ITEMS ? (ushort)0x0807 : (ushort)(@base + 5)); /* not enough money */
                return PS2_SHOP_NO_MONEY;
            }
            ps2_add_item(g, ch, item);
            ps2_hook_sound(g, SFX_ITEM_RECEIVED);
            msg(g, kind == PS2_SHOP_ITEMS ? (ushort)0x080A : (ushort)(@base + 7));
            return PS2_SHOP_OK;
        }

        /* Item shop SELL. Returns the price offered (0 if the shop won't buy it).
         * With `confirm` the item is sold. */
        public static uint ps2_shop_sell(Ps2Game g, uint ch, uint offset, bool confirm)
        {
            Ps2Stats c = ps2_char(g, ch);
            g.character_index = (ushort)ch;
            g.inventory_offset = (ushort)offset;
            if (c.item_count == 0) { msg(g, 0x080F); return 0; }
            byte item = (byte)(c.items[offset & 15] & 0x7F);
            g.item_index = item;
            if ((ps2_items[item].flags & ITEMF_SELLABLE) == 0)
            {
                msg(g, item == ITEM_TEIM ? (ushort)0x080E : (ushort)0x0805);     /* "You must be joking!" for Teim */
                return 0;
            }
            uint price = (uint)(ps2_items[item].price >> 1);
            if (g.planet != 0 && g.chars[CHAR_ROLF].equip[EQ_HEAD] == ITEM_MAGIC_CAP)
                price = 10;                                      /* Magic Cap on Dezolis: 10 meseta */
            g.meseta_value = price;
            msg(g, 0x0803);
            if (!confirm) { msg(g, 0x080B); return price; }
            /* unequip, remove, get paid (AddToCurrentMoney, with its cap bug) */
            if ((c.items[offset] & 0x80) != 0)
            {
                ps2_remove_equipment(g, ch);
                c.items[offset] &= 0x7F;
                uint kind = (uint)(ps2_items[item].flags & ITEMF_SLOT_MASK);
                if (kind == SLOT_ONE_HAND) c.equip[c.equip[EQ_RIGHT] == item ? EQ_RIGHT : EQ_LEFT] = 0;
                else if (kind == SLOT_TWO_HAND) { c.equip[EQ_RIGHT] = 0; c.equip[EQ_LEFT] = 0; }
                else if (kind >= 1) c.equip[kind - 1] = 0;
                ps2_apply_equipment(g, ch);
            }
            ps2_remove_item(g, ch, offset);
            ps2_add_money(g, price);
            msg(g, 0x080C);
            return price;
        }

        public static void ps2_shop_leave(Ps2Game g, int kind)
        {
            msg(g, (ushort)(kind == PS2_SHOP_WEAPONS ? 0x0608 : kind == PS2_SHOP_ARMOR ? 0x0708 : 0x080D));
            ps2_process_steal(g, kind == PS2_SHOP_WEAPONS ? PS2_STEAL_WEAPON :
                                 kind == PS2_SHOP_ARMOR ? PS2_STEAL_ARMOR : PS2_STEAL_ITEM);
        }

        /* ------------------------------------------------------------------------ */
        /* Hospital                                                                 */
        /* ------------------------------------------------------------------------ */

        /* Price to HEAL the party: rate (set per town) times the number of living
         * members missing HP or TP. 0 = nobody needs it. */
        public static uint ps2_hospital_heal_price(Ps2Game g, ushort town_rate)
        {
            uint n = 0;
            for (uint p = 0; p <= g.party_count_m1; p++)
            {
                Ps2Stats c = ps2_char(g, g.party[p]);
                if (c.hp == 0) continue;
                if (c.hp != c.max_hp || c.tp != c.max_tp) n++;
            }
            if (n == 0) return 0;
            return ps2_dezolis_price(g, (uint)(ushort)(n * town_rate));
        }

        public static int ps2_hospital_heal(Ps2Game g, ushort town_rate)
        {
            uint price = ps2_hospital_heal_price(g, town_rate);
            if (price == 0) { msg(g, 0x0509); msg(g, 0x050A); return PS2_SHOP_DECLINED; }
            g.meseta_value = price;
            if (!ps2_take_money(g, price)) { msg(g, 0x0504); return PS2_SHOP_NO_MONEY; }
            for (uint p = 0; p <= g.party_count_m1; p++)
            {
                Ps2Stats c = ps2_char(g, g.party[p]);
                if (c.hp == 0) continue;                         /* the dead stay dead */
                c.hp = c.max_hp;
                c.tp = c.max_tp;
            }
            ps2_hook_sound(g, SFX_HEALED);
            msg(g, 0x050A);
            return PS2_SHOP_OK;
        }

        public static int ps2_hospital_cure(Ps2Game g, uint ch)
        {
            Ps2Stats c = ps2_char(g, ch);
            g.character_index = (ushort)ch;
            uint price = ps2_dezolis_price(g, 10);
            g.meseta_value = price;
            if ((c.status & ST_POISON) == 0)
            {
                msg(g, c.hp == 0 ? (ushort)0x0508 : (ushort)0x0502);            /* dead / not poisoned */
                msg(g, 0x050A);
                return PS2_SHOP_DECLINED;
            }
            msg(g, 0x0503);
            if (!ps2_take_money(g, price)) { msg(g, 0x0504); return PS2_SHOP_NO_MONEY; }
            c.status = (byte)(c.status & ~ST_POISON);
            ps2_hook_sound(g, SFX_POISON_CURED);
            msg(g, 0x050A);
            return PS2_SHOP_OK;
        }

        /* ------------------------------------------------------------------------ */
        /* Clone lab                                                                */
        /* ------------------------------------------------------------------------ */

        public static uint ps2_clone_lab_price(Ps2Game g, uint ch)
        {
            Ps2Stats c = ps2_char(g, ch);
            if (c.hp != 0) return 0;
            return (uint)c.level * 20;                           /* level x 20 meseta */
        }

        public static int ps2_clone_lab_revive(Ps2Game g, uint ch)
        {
            g.character_index = (ushort)ch;
            uint price = ps2_clone_lab_price(g, ch);
            if (price == 0) { msg(g, 0x0402); return PS2_SHOP_DECLINED; }
            g.meseta_value = price;
            msg(g, 0x0403);
            if (!ps2_take_money(g, price)) { msg(g, 0x040A); return PS2_SHOP_NO_MONEY; }
            Ps2Stats c = ps2_char(g, ch);
            c.hp = c.max_hp;
            ps2_hook_sound(g, SFX_REVIVED);
            msg(g, 0x0406); msg(g, 0x0405);
            return PS2_SHOP_OK;
        }

        /* After Nei's death the clone lab revives everyone else for free (and
         * explains that Nei can't be cloned). */
        public static void ps2_clone_lab_after_nei(Ps2Game g)
        {
            msg(g, 0x0408);
            bool dead = false;
            for (uint p = 0; p <= g.party_count_m1; p++)
                if (ps2_char(g, g.party[p]).hp == 0) dead = true;
            if (!dead) return;
            msg(g, 0x040B);
            for (uint p = 0; p <= g.party_count_m1; p++)
            {
                uint id = g.party[p];
                g.character_index = (ushort)id;
                Ps2Stats c = ps2_char(g, id);
                if (c.hp == 0)
                {
                    c.hp = c.max_hp;
                    ps2_hook_sound(g, SFX_REVIVED);
                    msg(g, 0x0406);
                }
            }
            msg(g, 0x0404);
        }

        /* ------------------------------------------------------------------------ */
        /* Data memory                                                              */
        /* ------------------------------------------------------------------------ */

        /* EXP still needed for the next level (the Data Memory's report). Returns
         * false at level 50. (C leaves *need untouched then; here it is set to 0.) */
        public static bool ps2_exp_to_next_level(Ps2Game g, uint ch, out uint need)
        {
            need = 0;
            Ps2Stats c = ps2_char(g, ch);
            if (c.level == 50) return false;
            need = ps2_level_table[ch][c.level % PS2_LEVELS].exp - c.exp;
            return true;
        }

        /* Record where the game was saved (used by Telepipe/Ryuka). `town` is the
         * Data Memory's id ($FFFFF766). Call before ps2_save(). */
        public static void ps2_data_memory_mark(Ps2Game g, ushort town)
        {
            g.save_town = town;
            g.save_planet = g.planet;
            g.save_map = g.map;
            g.save_y = g.map_y;
            g.save_x = g.map_x;
            g.raw_c600[0x84] = (byte)(g.chars[CHAR_ROLF].level >> 8);   /* $C684: Rolf's level */
            g.raw_c600[0x85] = (byte)g.chars[CHAR_ROLF].level;
        }

        /* ------------------------------------------------------------------------ */
        /* Teleport station                                                         */
        /* ------------------------------------------------------------------------ */

        /* asm: TeleportLocCoord - teleport building in each town (tiles: y, x) */
        static readonly byte[][] teleport_coords = new byte[9][] {
            new byte[2] {0x12,0x07}, new byte[2] {0x1C,0x13}, new byte[2] {0x14,0x39}, new byte[2] {0x08,0x29}, new byte[2] {0x16,0x05},
            new byte[2] {0x1A,0x27}, new byte[2] {0x1A,0x19}, new byte[2] {0x14,0x13}, new byte[2] {0x06,0x0F},
        };

        /* Can the station send you anywhere? (any known town other than this one) */
        public static bool ps2_teleport_available(Ps2Game g)
        {
            for (uint i = 0; i < 12; i++)
            {
                byte t = g.flags[FLAGS_TOWN + i];
                if (t != 0 && t != g.map) return true;
            }
            return false;
        }

        public static int ps2_teleport(Ps2Game g, byte town_map)
        {
            if (ps2_dezolis_without_cap(g)) { msg(g, 0x0810); return PS2_SHOP_DECLINED; }
            uint price = ps2_dezolis_price(g, 60);
            g.meseta_value = price;
            if (!ps2_take_money(g, price)) { msg(g, 0x0C07); return PS2_SHOP_NO_MONEY; }
            msg(g, 0x0C08);                                      /* "Teleport on! Bye-bye!" */
            g.map = town_map;
            if (town_map < MAP_PASEO)
            {
                g.map = MAP_DEZOLIS_SKURE;
                g.map_y = 0x4F0;
                g.map_x = 0x3C0;
            }
            else
            {
                uint k = (uint)(town_map - MAP_PASEO) % 9;
                g.map_y = (ushort)(teleport_coords[k][0] << 4);
                g.map_x = (ushort)(teleport_coords[k][1] << 4);
            }
            ps2_hook_sound(g, SFX_TELEPORT);
            g.screen_changed = 1;
            return PS2_SHOP_OK;
        }

        /* ------------------------------------------------------------------------ */
        /* Rolf's house                                                             */
        /* ------------------------------------------------------------------------ */

        static void reset_all_battle_commands(Ps2Game g)        /* loc_F550 */
        {
            for (uint ch = 0; ch < PS2_CHAR_COUNT; ch++)
                ps2_battle_default_command(g, ch);
        }

        /* The first visit (Scene_RolfHouseStart): Nei joins. */
        public static void ps2_rolf_house_start(Ps2Game g)
        {
            reset_all_battle_commands(g);
            msg(g, 0x0901);
            g.character_index = CHAR_ROLF;
            for (ushort s = 0x0902; s <= 0x0907; s++) msg(g, s);
            g.party_count_m1 = 1;
            g.party_joined = 1;
            g.party[0] = CHAR_ROLF; g.party[1] = CHAR_NEI;
            g.party[2] = 0; g.party[3] = 0;
        }

        /* Arriving home. Returns what happens: a new companion, Shir coming back,
         * or nothing new (then the house menu is shown). */
        public static int ps2_rolf_house_visit(Ps2Game g)
        {
            if (g.party_joined == g.party_join_next)
            {
                g.character_index = 8;
                msg(g, 0x0908);
                msg(g, (ushort)(0x092A + g.party_count_m1));
                msg(g, 0x092E);
                return PS2_HOUSE_NOTHING_NEW;
            }
            if (g.party_join_next == 8)                          /* Shir returns */
            {
                g.party_join_next--;
                g.party_count_m1++;
                g.party[g.party_count_m1 & 7] = CHAR_SHIR;
                msg(g, 0x0927);
                msg(g, 0x0928);
                return PS2_HOUSE_SHIR_RETURNS;
            }
            g.party_joined++;
            msg(g, 0x090C);                                      /* a knock at the door */
            return PS2_HOUSE_NEW_MEMBER;                         /* g->party_joined = their id */
        }

        /* REORGANIZE: Rolf (and Nei until Climatrol) plus up to the chosen members. */
        public static void ps2_rolf_house_reorganize(Ps2Game g, ushort[] chosen, uint n)
        {
            if (g.party_joined == 1) return;                     /* only Nei so far */
            reset_all_battle_commands(g);
            for (uint i = 0; i < 4; i++) g.party[i] = 0;
            g.party_count_m1 = 0;
            if (g.flags[FLAGS_EVENT + 0x27] == 0)                /* Event_flag_Climatrol $C737 */
            {
                g.party_count_m1 = 1;
                g.party[1] = CHAR_NEI;
            }
            for (uint i = 0; i < n && g.party_count_m1 < 3; i++)
            {
                g.party_count_m1++;
                g.party[g.party_count_m1] = chosen[i];
                if (g.party_joined == 2) break;
            }
        }
    }
}
