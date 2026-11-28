// Ps2.Scenes.cs - the remaining story scenes.
//
// asm: Scene_CentralTowerOutside, Scene_CentralTowerRoom (item storage),
// Scene_Library, Scene_Roof, Scene_UstvestiaHouse, Scene_InventorHouse,
// Scene_CentralTowerGovernor, Scene_GairaControlPanel, Scene_TylerSpaceship,
// Scene_EsperMansion.
//
// Like Ps2.Services.cs: dialogue choices come in as arguments or through
// ps2_hook_yes_no(); the original script ids go out through
// ps2_hook_message(). Picture changes and fades are left to the platform.
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        // msg() is defined in Ps2.Core.cs

        /* `cmpi.w #1,(Event_flag_Nei_dead)` reads $C736-$C737 as a word: true when
         * the Nei-dead byte is 0 and the Climatrol byte is 1. */
        static bool word_c736_is_1(Ps2Game g)
        {
            return ((g.flags[0x36] << 8) | g.flags[0x37]) == 1;
        }
        private const int F_CONTROL_TOWER = 0x12;
        private const int F_RECORDER = 0x22;
        private const int F_NEI_DEAD = 0x36;
        private const int F_CLIMATROL = 0x37;
        private const int F_SPACESHIP = 0x3F;
        private const int F_LUTZ = 0x43;
        private const int F_NEI_WEAPONS = 0x44;

        static bool rolf_has(Ps2Game g, byte item)
        {
            return g.chars[CHAR_ROLF].hp != 0 && ps2_find_party_item(g, item) == 0;
        }

        static void to_scene(Ps2Game g, ushort scene, ushort portrait)
        {
            g.scene = scene;
            g.portrait = portrait;
            g.screen_changed = 1;
        }

        /* ------------------------------------------------------------------------ */
        /* Central Tower                                                            */
        /* ------------------------------------------------------------------------ */

        static readonly byte[] ps2_central_tower_outside_portrait = { 0x14, 0x08, 0x18 };

        /* Outside the tower. Returns the scene to go to (CentralTowerRoom, Library,
         * Roof or Governor), or 0xFFFF to leave. `choice` is the option picked
         * (0 room, 1 library, 2 roof) when the option window is shown. */
        public static ushort ps2_central_tower_outside(Ps2Game g, uint choice)
        {
            if (rolf_has(g, ITEM_RECORDER))
            {
                msg(g, 0x0D04);
                to_scene(g, SCENE_CENTRAL_TOWER_GOVERNOR, 0x17);
                return g.scene;
            }
            if (word_c736_is_1(g))
            {
                msg(g, 0x0D02); msg(g, 0x0D03);
                to_scene(g, SCENE_CENTRAL_TOWER_GOVERNOR, 0x17);
                return g.scene;
            }
            msg(g, 0x0D01);
            if (choice > 2) return 0xFFFF;
            if (choice == 2 && g.flags[F_SPACESHIP] == 0) return 0xFFFF;   /* roof locked */
            to_scene(g, (ushort)(SCENE_CENTRAL_TOWER_ROOM + choice), ps2_central_tower_outside_portrait[choice]);
            return g.scene;
        }

        /* The item keeper in the tower room stores up to 16 items (at $C627). */
        public static int ps2_storage_deposit(Ps2Game g, uint ch, uint offset)
        {
            Ps2Stats c = ps2_char(g, ch);
            g.character_index = (ushort)ch;
            g.inventory_offset = (ushort)offset;
            if (c.item_count == 0) { msg(g, 0x0E0C); return PS2_SHOP_DECLINED; }
            msg(g, 0x0E03);
            byte item = (byte)(c.items[offset & 15] & 0x7F);
            g.item_index = item;
            int r = PS2_SHOP_DECLINED;
            if (g.storage_count == 16)
            {
                msg(g, 0x0E05);                                  /* storage full */
                r = PS2_SHOP_FULL;
            }
            else if ((ps2_items[item].flags & ITEMF_STORABLE) == 0)
            {
                msg(g, 0x0E06);                                  /* can't keep that */
            }
            else
            {
                msg(g, 0x0E04);
                if ((c.items[offset] & 0x80) != 0)               /* loc_AE2E: unequip first */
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
                g.storage_count++;                               /* AddItemToInventory2 with id $18 */
                if (g.storage_count <= 16) g.storage[g.storage_count - 1] = item;
                r = PS2_SHOP_OK;
            }
            msg(g, 0x0E07);                                      /* anything else? */
            return r;
        }

        public static int ps2_storage_withdraw(Ps2Game g, uint offset, uint ch)
        {
            if (g.storage_count == 0) { msg(g, 0x0E0A); return PS2_SHOP_DECLINED; }
            msg(g, 0x0E09);
            Ps2Stats c = ps2_char(g, ch);
            g.character_index_2 = (ushort)ch;
            if (c.item_count == 16) { msg(g, 0x0E0E); return PS2_SHOP_FULL; }
            if (offset >= g.storage_count) return PS2_SHOP_DECLINED;
            byte item = g.storage[offset];
            g.item_index = item;
            msg(g, 0x0E0B);
            for (uint i = offset; i + 1 < 16; i++) g.storage[i] = g.storage[i + 1];
            g.storage[15] = 0;
            g.storage_count--;
            ps2_add_item(g, ch, item);
            msg(g, 0x0E07);
            return PS2_SHOP_OK;
        }

        /* Leaving the room: Shir may steal a Visiphone (level 10+) */
        public static void ps2_storage_leave(Ps2Game g)
        {
            msg(g, 0x0E08);
            ps2_process_steal(g, PS2_STEAL_ROOM);
        }

        /* ------------------------------------------------------------------------ */
        /* Library                                                                  */
        /* ------------------------------------------------------------------------ */

        /* asm: LibraryTextIndArray (US) */
        static readonly byte[] library_topics = { 0x04, 0x05, 0x08, 0x0A, 0x0D };

        /* Entering: with the Recorder the librarian analyses it and hands over the
         * Key Tube. Returns true in that case. */
        public static bool ps2_library_enter(Ps2Game g)
        {
            if (rolf_has(g, ITEM_RECORDER))
            {
                msg(g, 0x1010); msg(g, 0x1012); msg(g, 0x1013);
                ps2_remove_item(g, g.character_index, g.inventory_offset);
                g.item_index = ITEM_KEY_TUBE;
                ps2_add_item(g, g.character_index, ITEM_KEY_TUBE);
                ps2_hook_sound(g, SFX_ITEM_RECEIVED);
                return true;
            }
            g.character_index = 0;
            msg(g, 0x1001);
            ushort hint = 0x1016;                                /* advice for where you are in the story */
            if (g.flags[F_RECORDER] != 0)
            {
                hint = 0x1017;
                if (g.flags[F_CLIMATROL] != 0)
                {
                    hint = 0x1018;
                    if (g.flags[F_SPACESHIP] != 0) hint = 0x1019;
                }
            }
            msg(g, hint);
            msg(g, 0x1015);
            return false;
        }

        public static void ps2_library_read(Ps2Game g, uint topic)
        {
            msg(g, (ushort)(0x1000 | library_topics[topic % 5]));
            msg(g, 0x1003);                                      /* read anything else? */
        }

        /* ------------------------------------------------------------------------ */
        /* Roof: the spaceship to Dezolis                                           */
        /* ------------------------------------------------------------------------ */

        public static bool ps2_roof(Ps2Game g)
        {
            msg(g, 0x0F01);
            if (!ps2_hook_yes_no(g)) { msg(g, 0x0F03); return false; }
            msg(g, 0x0F02);
            g.map = MAP_DEZOLIS_SKURE; g.map_y = 0x4F0; g.map_x = 0x3C0;
            ps2_hook_sound(g, SFX_SPACESHIP_DEPARTED);
            ps2_hook_sound(g, SFX_SPACESHIP_LANDED);
            g.game_mode = GAMEMODE_MAP;
            return true;
        }

        /* ------------------------------------------------------------------------ */
        /* Ustvestia: piano lessons teach Musik                                     */
        /* ------------------------------------------------------------------------ */

        /* asm: Ustvestia_MusicPointers - songs he plays, with the event flag that
         * unlocks each (0 = always) */
        public static readonly byte[][] ps2_ustvestia_songs = new byte[22][] {
            new byte[] { MUSIC_PHANTASY, 0 }, new byte[] { MUSIC_RESTORATION, 0 }, new byte[] { MUSIC_PLEASURE, 0 }, new byte[] { MUSIC_ADVANCED, 0 },
            new byte[] { MUSIC_STEP_UP, 0 }, new byte[] { MUSIC_BRACKY_NEWS, 0 }, new byte[] { MUSIC_MY_HOME, 0 }, new byte[] { MUSIC_PRESSURE, 0 },
            new byte[] { MUSIC_DREAM, 0 }, new byte[] { MUSIC_RISE_OR_FALL, 0 }, new byte[] { MUSIC_MOVEMENT, 0 }, new byte[] { MUSIC_OVER, 0 },
            new byte[] { MUSIC_SECRET_WAYS, 0x06 }, new byte[] { MUSIC_MYSTERY, 0x06 }, new byte[] { MUSIC_THE_PLACE_OF_DEATH, 0x2F },
            new byte[] { MUSIC_SILENT_ZONE, 0x2F }, new byte[] { MUSIC_EXCITING_TOWN, 0x2F }, new byte[] { MUSIC_VIOLATION, 0x2F },
            new byte[] { MUSIC_POWER, 0x2F }, new byte[] { MUSIC_UNDER, 0x34 }, new byte[] { MUSIC_EXCLAIM, 0x34 }, new byte[] { MUSIC_NEVER_DREAM, 0x34 },
        };

        public static bool ps2_ustvestia_song_available(Ps2Game g, uint song)
        {
            byte f = ps2_ustvestia_songs[song % 22][1];
            return f == 0 || g.flags[FLAGS_EVENT + f] != 0;
        }

        /* Lesson fee: 2000 for men, 5000 for women (odd character ids) */
        public static uint ps2_ustvestia_fee(uint ch) { return (ch & 1) != 0 ? 5000u : 2000u; }

        /* Take a lesson. Returns PS2_SHOP_OK when `ch` learned (or already knew)
         * Musik. */
        public static int ps2_ustvestia_lesson(Ps2Game g, uint ch)
        {
            g.character_index = (ushort)ch;
            uint fee = ps2_ustvestia_fee(ch);
            g.meseta_value = fee;
            msg(g, (ushort)((ch & 1) != 0 ? 0x0A09 : 0x0A08));
            if (!ps2_hook_yes_no(g)) { msg(g, 0x0A04); return PS2_SHOP_DECLINED; }
            if (!ps2_take_money(g, fee)) { msg(g, 0x0A0A); return PS2_SHOP_NO_MONEY; }
            msg(g, 0x0A0B);
            ps2_hook_sound(g, SFX_MUSIK);
            msg(g, 0x0A0C);
            Ps2Stats c = ps2_char(g, ch);
            if ((c.map_techs & 0x80) == 0)                       /* bit 7 = knows Musik */
            {
                c.map_techs |= 0x80;
                c.map_techs++;                                   /* one more map technique */
                msg(g, 0x0A0D);
            }
            return PS2_SHOP_OK;
        }

        /* The conversation leading to the lesson: "hear me play?" then "learn?".
         * Returns true if the player wants a lesson (then call
         * ps2_ustvestia_lesson), false if they listened to songs or left. */
        public static bool ps2_ustvestia_talk(Ps2Game g)
        {
            msg(g, 0x0A01);
            if (ps2_hook_yes_no(g)) { msg(g, 0x0A02); return false; }  /* pick a song */
            msg(g, 0x0A03);
            if (!ps2_hook_yes_no(g)) { msg(g, 0x0A04); return false; }
            msg(g, 0x0A05);
            if (!ps2_hook_yes_no(g)) { msg(g, 0x0A06); return false; }
            msg(g, 0x0A07);
            return true;
        }

        /* ------------------------------------------------------------------------ */
        /* The inventor in Kueri: Maruera Leaf -> Maruera Gum                       */
        /* ------------------------------------------------------------------------ */

        public static void ps2_inventor(Ps2Game g)
        {
#if PS2_BUGFIXES
            if (g.flags[FLAGS_EVENT + 0x10] == 2) { msg(g, 0x0B08); return; }
#endif
            msg(g, 0x0B01);
            if (ps2_find_party_item(g, ITEM_MRURA_LEAF) != 0)
            {
                msg(g, 0x0B02);
                if (ps2_hook_yes_no(g)) msg(g, 0x0B03);
                else { msg(g, 0x0B04); msg(g, 0x0B03); }
                return;
            }
            msg(g, 0x0B05);
            if (!ps2_hook_yes_no(g)) { msg(g, 0x0B07); return; }
            ps2_remove_item(g, g.character_index, g.inventory_offset);
            g.item_index = ITEM_MRURA_GUM;
            ps2_add_item(g, g.character_index, ITEM_MRURA_GUM);
#if PS2_BUGFIXES
            g.flags[FLAGS_EVENT + 0x10]++;
#endif
            ps2_hook_sound(g, SFX_ITEM_RECEIVED);
            msg(g, 0x0B06);
        }

        /* ------------------------------------------------------------------------ */
        /* The Governor                                                             */
        /* ------------------------------------------------------------------------ */

        /// <summary>The opening, after the dream (asm: Intro_EventStartGame, loc_D5EA): the hero
        /// walks to the Central Tower (cutscene 0), then the Governor gives the first mission.</summary>
        public static void ps2_start_opening(Ps2Game g)
        {
            g.scene = SCENE_CENTRAL_TOWER_GOVERNOR;
            g.portrait = 0x17;
            ps2_start_cutscene(g, 0);
            g.game_mode = GAMEMODE_MAP;
        }

        public static int ps2_governor(Ps2Game g)
        {
            if (g.flags[F_NEI_DEAD] != 0)
            {
                msg(g, 0x1111);
                g.map = MAP_PASEO; g.map_y = 0x100; g.map_x = 0x1F0;
                g.jet_scooter = 0;
                return PS2_GOV_LEAVE;
            }
            if (ps2_find_party_item(g, ITEM_RECORDER) == 0)
            {
                g.character_index = 0;
                msg(g, 0x1107);
                to_scene(g, SCENE_LIBRARY, 8);                   /* take it to the library */
                return PS2_GOV_LIBRARY;
            }
            g.character_index = 0;
            if (!word_c736_is_1(g))
            {
                msg(g, 0x1101); msg(g, 0x1105);                  /* the first mission */
                g.scene = SCENE_ROLF_HOUSE_START;
                g.portrait = 0x37;
                ps2_start_cutscene(g, 1);
                return PS2_GOV_FIRST_MISSION;
            }
            msg(g, 0x110A);
            msg(g, 0x110C); msg(g, 0x110D); msg(g, 0x110F); msg(g, 0x1110);
            g.flags[F_NEI_DEAD] = 1;
            g.flags[F_CONTROL_TOWER] = 1;                        /* Piata's control tower opens */
            return PS2_GOV_LEAVE;
        }

        /* ------------------------------------------------------------------------ */
        /* Gaira's control panel and Tyler's spaceship                              */
        /* ------------------------------------------------------------------------ */

        public static void ps2_gaira_control_panel(Ps2Game g)
        {
            msg(g, 0x1901);
            ps2_hook_sound(g, SFX_EXPLOSION);
            ps2_hook_sound(g, 0xE0);
            g.scene = SCENE_TYLER_SPACESHIP;
            g.portrait = 0x1C;
            g.screen_changed = 1;
        }

        /* Tyler rescues the party: equipment and items come back, HP/TP refilled */
        public static void ps2_tyler_spaceship(Ps2Game g)
        {
            msg(g, 0x1902); msg(g, 0x1903); msg(g, 0x1904); msg(g, 0x1905);
            msg(g, 0x1907); msg(g, 0x1908);
            for (uint ch = 0; ch < 8; ch++) ps2_remove_equipment(g, ch);
            for (uint ch = 0; ch < 8; ch++)
            {
                Ps2Stats c = g.chars[ch];
                Ps2Stats s = g.gaira_saved_chars[ch];
                c.hp = c.max_hp;
                c.tp = c.max_tp;
                for (uint i = 0; i < EQ_COUNT; i++) c.equip[i] = s.equip[i];
                c.item_count = s.item_count;
                for (uint i = 0; i < PS2_MAX_ITEMS; i++) c.items[i] = s.items[i];
            }
            ps2_apply_all_equipment(g);
            g.map = MAP_PASEO; g.map_y = 0x170; g.map_x = 0x3D0;
            g.game_mode = GAMEMODE_MAP;
            g.jet_scooter = 0;
            g.scene = SCENE_CENTRAL_TOWER_GOVERNOR;
            g.portrait = 0x17;
            ps2_start_cutscene(g, 8);
        }

        /* ------------------------------------------------------------------------ */
        /* Lutz in the Esper Mansion                                                */
        /* ------------------------------------------------------------------------ */

        static readonly byte[] nei_equipment = {
            ITEM_NEIMET, ITEM_NEI_CROWN, ITEM_NEI_ARMOR, ITEM_NEI_CAPE,
            ITEM_NEI_SHIELD, ITEM_NEI_EMEL, ITEM_NEI_SLASHER, ITEM_NEI_SHOT,
        };

        public static int ps2_esper_mansion(Ps2Game g)
        {
            g.character_index = 0;
            if (g.flags[F_LUTZ] == 2)
            {
                msg(g, 0x190B); msg(g, 0x190E);
                ps2_set_map_event(g, 0);
                g.flags[FLAGS_CHESTS + CHEST_PRISM] = 0;         /* the Prism chest can be opened */
                g.flags[F_LUTZ] = 3;
                g.map = MAP_ESPER_MANSION_F1; g.map_y = 0x100; g.map_x = 0x100;
                return PS2_LUTZ_PRISM;
            }
            if (g.flags[F_NEI_WEAPONS] == 0)
            {
                msg(g, 0x168F);
                uint have = 0;
                for (uint i = 0; i < 8; i++)
                    if (ps2_find_party_item(g, nei_equipment[i]) == 0) have++;
                if (have == 8)
                {
                    g.flags[F_NEI_WEAPONS] = 1;
#if PS2_BUGFIXES
                    msg(g, 0x1690); msg(g, 0x1693);
#else
                    msg(g, 0x1690);
#endif
                    g.flags[FLAGS_CHESTS + CHEST_NEI_SWORD] = 0; /* the Nei Sword chest */
                    return PS2_LUTZ_NEI_SWORD;
                }
                return PS2_LUTZ_NOTHING;
            }
            msg(g, 0x1913);
            if (ps2_find_party_item(g, ITEM_NEI_SWORD) != 0) return PS2_LUTZ_NOTHING;
            msg(g, 0x1911);
            if (g.chars[CHAR_ROLF].hp != 0) g.character_index = CHAR_ROLF; else ps2_leading_character(g);
            if (ps2_hook_yes_no(g))
            {
                msg(g, 0x1695);
                g.map = MAP_NOAH_GROUND_F; g.map_y = 0x6B0; g.map_x = 0x200;  /* off to Noah */
                return PS2_LUTZ_TO_NOAH;
            }
            msg(g, 0x1912);
            for (uint p = 0; p <= g.party_count_m1; p++)         /* loc_B9D8: rest */
            {
                Ps2Stats c = ps2_char(g, g.party[p]);
                if (c.hp == 0) continue;
                c.hp = c.max_hp; c.tp = c.max_tp;
            }
            ps2_hook_sound(g, SFX_HEALED);
            return PS2_LUTZ_REST;
        }
    }
}
