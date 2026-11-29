/*
 * Ps2.Interact.cs - the A button on the map: people, treasure chests and event
 * spots, plus the story events that share the same table.
 *
 * asm: Map_Interact, InteractionTypes, Interact_Event / EventJumpTable,
 * Interact_NPC, Interact_TreasureChest, Interact_AddItem, Interact_TeimDarum.
 *
 * Events run several frames in the ROM (Interaction_routine counts the
 * steps). Here each one runs to completion in one call; questions go through
 * ps2_hook_yes_no(). Sprite work in cutscene events (explosions, walking
 * characters) is left to the platform; walking scripts start with
 * ps2_start_cutscene() and are played by ps2_map_frame().
 */
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        /* msg() is defined in Ps2.Core.cs */
        /* C: returns &g->flags[FLAGS_EVENT + subtype]; here: the index into g.flags */
        static int event_flag(Ps2Game g, byte subtype) { return FLAGS_EVENT + subtype; }

        /* loc_DDA2: Rolf speaks if alive, else the first living member */
        static void pick_speaker(Ps2Game g)
        {
            if (g.chars[CHAR_ROLF].hp != 0) g.character_index = CHAR_ROLF;
            else ps2_leading_character(g);
        }

        /* Remove a character from the party the way the ROM does (shift three words) */
        static void remove_from_party(Ps2Game g, ushort id)
        {
            g.party[4] = g.party[5] = 0;                         /* move.l #0,($C610) */
            uint i = 0;
            while (i < 8 && g.party[i] != id) i++;
            for (uint k = 0; k < 3 && i + k + 1 < 8; k++)
                g.party[i + k] = g.party[i + k + 1];
            if (i + 3 < 8) g.party[i + 3] = 0;
            g.party_count_m1--;
        }

        /* ------------------------------------------------------------------------ */
        /* Found items and treasure chests                                          */
        /* ------------------------------------------------------------------------ */

        /* C: uint8_t *flag. No caller in the C code passes NULL, so the
           "if (flag)" test is always true here. */
        public static bool ps2_give_found_item(Ps2Game g, byte item, ref byte flag)
        {
            g.item_index = item;
            msg(g, 0x1702);                                      /* X has found ITEM */
            for (uint p = 0; p <= g.party_count_m1; p++)
            {
                uint id = g.party[p];
                g.character_index = (ushort)id;
                Ps2Stats c = ps2_char(g, id);
                if (c.hp == 0) continue;
                g.inventory_offset = 0;
                for (uint i = 0; i < PS2_MAX_ITEMS; i++)
                {
                    if (c.items[i] == 0)
                    {
                        msg(g, 0x1703);
                        flag++;
                        ps2_add_item(g, id, item);
                        ps2_hook_sound(g, SFX_ITEM_RECEIVED);
                        return true;
                    }
                    g.inventory_offset++;
                }
            }
            msg(g, 0x1704);                                      /* nobody can carry it */
            return false;
        }

        public static int ps2_open_chest(Ps2Game g, byte chest)
        {
            if (chest == 0 || chest >= PS2_CHEST_COUNT) { msg(g, 0x1706); return PS2_INTERACT_DONE; }
            int flag = FLAGS_CHESTS + chest;                     /* index into g.flags */
            ushort content = ps2_chest_contents[chest];
            if ((g.flags[flag] & 0x80) != 0)                     /* locked */
            {
                if (content != 0) { msg(g, 0x1707); return PS2_INTERACT_DONE; }
                g.flags[flag] = 1;
                msg(g, 0x1705);                                  /* garbage */
                return PS2_INTERACT_DONE;
            }
            if (g.flags[flag] != 0) { msg(g, 0x1706); return PS2_INTERACT_DONE; }   /* empty */
            if ((content & 0x8000) != 0)
            {
                ps2_give_found_item(g, (byte)content, ref g.flags[flag]);
                return PS2_INTERACT_DONE;
            }
            if (content == 0)
            {
                g.flags[flag] = 1;
                msg(g, 0x1705);
                return PS2_INTERACT_DONE;
            }
            g.meseta_value = content;
            ps2_add_money(g, content);
            ps2_hook_sound(g, SFX_ITEM_RECEIVED);
            g.flags[flag] = 1;
            msg(g, 0x1701);                                      /* found N meseta */
            ps2_leading_character(g);
            return PS2_INTERACT_DONE;
        }

        /* ------------------------------------------------------------------------ */
        /* People                                                                   */
        /* ------------------------------------------------------------------------ */

        const int NPC_E6B0 = 0x00;         /* offsets of the three tables in ps2_npc_text */
        const int NPC_E70C = 0x5C;
        const int NPC_E730 = 0x80;

        static ushort npc_line(byte idx) { return (ushort)(0x1600 | idx); }

        public static int ps2_talk(Ps2Game g, byte npc)
        {
            g.character_index = 0;
            if (npc == 0) { msg(g, 0x1708); return PS2_INTERACT_DONE; }
            if (npc < 0x5D)                                      /* Motavians */
            {
                uint @base = g.flags[FLAGS_EVENT + 0x27] != 0 ? (uint)NPC_E6B0 : (uint)NPC_E70C;   /* after Climatrol */
                msg(g, npc_line(ps2_npc_text[@base + (uint)npc - 1]));
                return PS2_INTERACT_DONE;
            }
            if (npc < 0x80)                                      /* Dezolians: need a cap */
            {
                if (g.chars[CHAR_ROLF].hp != 0)
                {
                    byte cap = g.chars[CHAR_ROLF].equip[EQ_HEAD];
                    if (cap == ITEM_MAGIC_CAP) { msg(g, npc_line(ps2_npc_text[NPC_E70C + npc - 1])); return PS2_INTERACT_DONE; }
                    if (cap == ITEM_MOGIC_CAP) { msg(g, npc_line(ps2_npc_text[NPC_E730 + npc - 1])); return PS2_INTERACT_DONE; }
                }
                msg(g, npc >= 0x7B ? (ushort)0x1652 : (ushort)0x1651);   /* unintelligible */
                return PS2_INTERACT_DONE;
            }
            if (npc == 0x85)                                     /* the "healer" who hurts you */
            {
                msg(g, 0x1681);
                if (!ps2_hook_yes_no(g)) { msg(g, 0x1683); return PS2_INTERACT_DONE; }
                msg(g, 0x1682);
                for (uint p = 0; p <= g.party_count_m1; p++)
                {
                    Ps2Stats c = ps2_char(g, g.party[p]);
                    c.hp = c.hp >= 10 ? (ushort)(c.hp - 10) : (ushort)0;
                }
                return PS2_INTERACT_DONE;
            }
            if (npc == 0x87)                                     /* you get the Jet Scooter */
            {
                msg(g, 0x1685);
                g.flags[FLAGS_EVENT + 0x06] = 1;                 /* Event_flag_Jet_Scooter $C716 */
                g.scooter_y = 0x730;
                g.scooter_x = 0x590;
                g.scooter_gen2 = false;
                return PS2_INTERACT_DONE;
            }
            if (npc == 0x88) return ps2_run_event(g, 0x32);      /* Event_EsperMansionEntrance */
            if (npc == 0x8F) return ps2_run_event(g, 0x33);      /* Event_Esper */
            if (npc >= 0x88 && g.flags[FLAGS_EVENT + 0x33] == 3) /* Event_flag_Lutz $C743 */
            {
                msg(g, 0x16A1);
                return PS2_INTERACT_DONE;
            }
            msg(g, npc_line(ps2_npc_text[NPC_E730 + npc]));
            return PS2_INTERACT_DONE;
        }

        /* ------------------------------------------------------------------------ */
        /* Events                                                                   */
        /* ------------------------------------------------------------------------ */

        static int start_battle(Ps2Game g, ushort formation)
        {
            g.battle.formation = formation;
            g.game_mode = GAMEMODE_BATTLE;
            return PS2_INTERACT_BATTLE;
        }

        static int cutscene(Ps2Game g, ushort n)
        {
            ps2_start_cutscene(g, n);
            return PS2_INTERACT_CUTSCENE;
        }

        /* Event_Talk on the overworld while on the Jet Scooter: get off. The
         * collision test for the landing spot belongs to the map code, so the
         * platform answers it through ps2_hook_can_land(). */
        static int event_scooter_off(Ps2Game g)
        {
            bool ok = g.objects[0].id == OBJ_JET_SCOOTER && g.cb.can_land == null
                      ? ps2_motion_scooter_off(g)     /* ps2_map_frame is driving the map */
                      : ps2_hook_can_land(g);
            if (!ok) { msg(g, 0x171E); return PS2_INTERACT_DONE; }
            msg(g, 0x171D);                                      /* let's walk from here */
            ps2_hook_sound(g, 0xE1);
            g.jet_scooter = 0;
            return PS2_INTERACT_DONE;
        }

        public static int ps2_run_event(Ps2Game g, byte ev)
        {
            int f = event_flag(g, ev);                           /* index into g.flags; only used for ev <= 0x40 */
            switch (ev)
            {
            case 0x00:                                           /* Event_Talk */
                if (g.map == MAP_MOTA_OVERWORLD && g.jet_scooter != 0) return event_scooter_off(g);
                msg(g, 0x1708);
                return PS2_INTERACT_DONE;
            case 0x01: msg(g, 0x170A); return PS2_INTERACT_DONE; /* blown-up building */
            case 0x02: msg(g, 0x1709); return PS2_INTERACT_DONE; /* control tower */
            case 0x03: msg(g, 0x170B); return PS2_INTERACT_DONE; /* corpses */
            case 0x04: msg(g, 0x170F); return PS2_INTERACT_DONE; /* fake Maruera tree */
            case 0x05: msg(g, 0x1801); return PS2_INTERACT_DONE; /* TeimDarum_Idle */
            case 0x06:                                           /* the Jet Scooter */
                if (g.flags[f] == 1) { g.flags[f]++; msg(g, 0x1686); msg(g, 0x171C); }
                else msg(g, 0x171C);
                if (g.objects[0].id == OBJ_JET_SCOOTER)
                    g.objects[0].facing = g.party_objs[0].facing;
                g.jet_scooter = 1;                               /* get on */
                return PS2_INTERACT_DONE;
            case 0x07:                                           /* piano: leave the dungeon */
                msg(g, 0x1711);
                if (ps2_hook_yes_no(g))
                {
                    g.map = g.dungeon_map; g.map_y = g.dungeon_y; g.map_x = g.dungeon_x;
                    gen2_back_to_entrance(g);
                    g.screen_changed = 1;
                    ps2_hook_sound(g, SFX_TELEPORT);
                    return PS2_INTERACT_MAP_CHANGED;
                }
                return PS2_INTERACT_DONE;
            case 0x08: case 0x09: case 0x0A: case 0x0B: case 0x0C: case 0x0D: case 0x0E:
                msg(g, 0x1719); msg(g, (ushort)(0x1712 + ev - 0x08));   /* newspapers */
                return PS2_INTERACT_DONE;
            case 0x0F: msg(g, 0x1720); return PS2_INTERACT_DONE;
            case 0x10:                                           /* Maruera tree */
                if (g.flags[f] != 0) { msg(g, 0x1708); return PS2_INTERACT_DONE; }
                msg(g, 0x1710);
                ps2_give_found_item(g, ITEM_MRURA_LEAF, ref g.flags[f]);
                return PS2_INTERACT_DONE;
            case 0x11:                                           /* the corpse with the letter */
                if (g.flags[f] == 2) { msg(g, 0x170B); return PS2_INTERACT_DONE; }
                msg(g, 0x170B); msg(g, 0x170C);
                if (g.flags[f] != 1)
                {
                    if (!ps2_give_found_item(g, ITEM_SMALL_KEY, ref g.flags[f])) return PS2_INTERACT_DONE;
                }
                ps2_give_found_item(g, ITEM_LETTER, ref g.flags[f]);
                return PS2_INTERACT_DONE;
            case 0x12:                                           /* the Recorder */
                if (g.flags[f] != 0) { msg(g, 0x1708); return PS2_INTERACT_DONE; }
                if (ps2_give_found_item(g, ITEM_RECORDER, ref g.flags[f]) && g.party_join_next == 3)
                    g.party_join_next++;
                return PS2_INTERACT_DONE;
            case 0x13: case 0x14: case 0x15: case 0x16:          /* the four dam cards */
                if (g.flags[f] != 0) { msg(g, 0x1708); return PS2_INTERACT_DONE; }
                ps2_give_found_item(g, (byte)(ev - 0x0E), ref g.flags[f]);
                return PS2_INTERACT_DONE;
            case 0x17:                                           /* Teim's cell */
                if (g.flags[f] == 0 && ps2_find_party_item(g, ITEM_LETTER) == 0)
                {
                    g.item_index = ITEM_LETTER;
                    msg(g, 0x1808);
                    g.flags[f]++;
                    ps2_remove_item(g, g.character_index, g.inventory_offset);
                    g.item_index = ITEM_TEIM;
                    ps2_add_item(g, g.character_index, ITEM_TEIM);
                    ps2_hook_sound(g, SFX_ITEM_RECEIVED);
                    return PS2_INTERACT_DONE;
                }
                msg(g, 0x1807);
                return PS2_INTERACT_DONE;
            case 0x18: case 0x19: case 0x1A: msg(g, 0x170D); return PS2_INTERACT_DONE;
            case 0x1B: case 0x24:           msg(g, 0x170E); return PS2_INTERACT_DONE;
            case 0x1C: case 0x1D: case 0x1E: case 0x1F:
            case 0x20: case 0x21: case 0x22: case 0x23: msg(g, 0x171B); return PS2_INTERACT_DONE;
            case 0x25:                                           /* Neifirst */
                msg(g, 0x180A); msg(g, 0x180C);
                if (g.chars[CHAR_NEI].hp == 0) { msg(g, 0x180E); return PS2_INTERACT_DONE; }
                msg(g, 0x180F); msg(g, 0x1810);
                if (!ps2_hook_yes_no(g)) { msg(g, 0x1822); return PS2_INTERACT_DONE; }
                msg(g, 0x1823);                                  /* YES: Nei goes alone */
                ps2_set_map_event(g, 0x0100);
                for (uint i = 0; i < 4; i++) g.party_backup[i] = g.party[i];
                g.party_count_backup = g.party_count_m1;
                g.party[0] = CHAR_NEI;                           /* Nei fights alone */
                g.party[1] = g.party[2] = g.party[3] = 0;
                g.party_count_m1 = 0;
                return start_battle(g, FORMATION_NEIFIRST);
            case 0x26:                                           /* after Neifirst */
                msg(g, g.party_count_m1 != 0 ? (ushort)0x183D : (ushort)0x1826);
                pick_speaker(g);
                if (g.party_count_m1 == 0)                       /* Nei lost: restore the party */
                {
                    for (uint i = 0; i < 4; i++) g.party[i] = g.party_backup[i];
                    g.party_count_m1 = g.party_count_backup;
                    g.screen_changed = 1;
                    return PS2_INTERACT_MAP_CHANGED;
                }
                g.game_mode = GAMEMODE_BATTLE;                   /* the rematch */
                return PS2_INTERACT_BATTLE;
            case 0x27:                                           /* Event_Climatrol: Nei dies */
                g.flags[f] = 1;
                msg(g, 0x1827);
                pick_speaker(g);
                remove_from_party(g, CHAR_NEI);
                g.screen_changed = 1;
                return PS2_INTERACT_MAP_CHANGED;
            case 0x28:                                           /* Climatrol overflow */
                msg(g, 0x1825);
                g.screen_changed = 1;
                return PS2_INTERACT_MAP_CHANGED;
            case 0x29:                                           /* explosions (sprites only) */
                return cutscene(g, 0);
            case 0x2A:                                           /* back from Climatrol */
                msg(g, 0x1828);
                g.map = MAP_PASEO; g.map_y = 0x170; g.map_x = 0x20;
                g.screen_changed = 1;
                g.jet_scooter = 0;
                g.scene = SCENE_CLONE_LABS;
                return cutscene(g, 6);
            case 0x2B:
                msg(g, 0x171F);
                pick_speaker(g);
                return PS2_INTERACT_DONE;
            case 0x2C: case 0x2D: {                              /* captured: taken to Gaira */
                msg(g, 0x1839);
                ps2_set_map_event(g, 0x0006);
                /* keep a copy of the characters (to $FFFFDA00), take everything away
                   and dress everyone in prison clothes */
                for (uint ch = 0; ch < 8; ch++) g.gaira_saved_chars[ch].CopyFrom(g.chars[ch]);
                for (uint ch = 0; ch < 8; ch++) ps2_remove_equipment(g, ch);
                for (uint ch = 0; ch < 8; ch++)
                {
                    Ps2Stats c = g.chars[ch];
                    c.tp = 0;
                    c.equip[EQ_HEAD] = c.equip[EQ_RIGHT] = c.equip[EQ_LEFT] = 0;
                    c.equip[EQ_BODY] = ITEM_PRSN_CLTHS;
                    c.equip[EQ_LEGS] = 0;
                    c.item_count = 2;
                    c.items[0] = ITEM_PLSM_RING;                 /* move.w #$0CFB */
                    c.items[1] = 0x80 | ITEM_PRSN_CLTHS;         /* Prison Clothes, equipped */
                    for (uint i = 2; i < 16; i++) c.items[i] = 0;
                }
                ps2_apply_all_equipment(g);
                return PS2_INTERACT_DONE;
            }
            case 0x2E:                                           /* Gaira's alarm */
                ps2_hook_sound(g, SFX_EXPLOSION);
                g.flags[f] = 1;
                msg(g, 0x1812);
                return PS2_INTERACT_DONE;
            case 0x2F:
                g.flags[f] = 1;
                g.scene = SCENE_GAIRA_CONTROL_PANEL;
                g.game_mode = GAMEMODE_SCENE;
                return PS2_INTERACT_SCENE;
            case 0x30: {                                         /* someone died on the map */
                msg(g, 0x1721);
                for (uint p = 0; p <= g.party_count_m1; p++)
                    if (ps2_char(g, g.party[p]).hp != 0) return PS2_INTERACT_DONE;
                g.game_mode = GAMEMODE_SEGA;
                return PS2_INTERACT_GAME_OVER;
            }
            case 0x31:                                           /* Shir has left */
                msg(g, 0x1722);
                ps2_set_map_event(g, 0);
                return PS2_INTERACT_DONE;
            case 0x32:                                           /* Esper Mansion entrance */
                if (g.chars[CHAR_ROLF].hp != 0)
                {
                    g.flags[FLAGS_EVENT + 0x32] = 1;             /* Event_flag_Esper_Mansion $C742 */
                    msg(g, 0x1687);
                }
                else
                {
                    msg(g, 0x1688);
                }
                return PS2_INTERACT_DONE;
            case 0x33: {                                         /* the Espers */
                int lutz = FLAGS_EVENT + 0x33;                   /* index into g.flags */
                msg(g, g.flags[lutz] != 0 ? (ushort)0x1698 : (ushort)0x1697);
                if (g.flags[lutz] != 0) ps2_set_map_event(g, 0x0D00);
                g.flags[lutz]++;
                return PS2_INTERACT_DONE;
            }
            case 0x34:                                           /* Lutz */
                g.scene = SCENE_ESPER_MANSION;
                g.game_mode = GAMEMODE_SCENE;
                return PS2_INTERACT_SCENE;
            case 0x35:                                           /* the Dark Force's door */
                msg(g, 0x171A);
                g.flags[f] = 1;
                ps2_set_map_event(g, 0x0B00);
                g.screen_changed = 1;
                return PS2_INTERACT_MAP_CHANGED;
            case 0x36:
                msg(g, 0x1910);
                return start_battle(g, FORMATION_DARK_FORCE);
            case 0x37: {                                         /* Mother Brain */
                msg(g, 0x1813);
                ps2_set_map_event(g, 0);
                if (!ps2_hook_yes_no(g))                         /* first answer NO */
                {
#if PS2_BUGFIXES
                    msg(g, 0x1816); msg(g, 0x1817);
#else
                    msg(g, 0x1816);
#endif
                    return PS2_INTERACT_DONE;
                }
                msg(g, 0x1814);
                if (ps2_hook_yes_no(g)) { msg(g, 0x1817); return PS2_INTERACT_DONE; }
                msg(g, 0x1818);                                  /* second answer NO: fight */
                g.flags[f] = 1;
                ps2_set_map_event(g, 0x0F00);
                return start_battle(g, FORMATION_MOTHER_BRAIN);
            }
            case 0x38: {                                         /* after Mother Brain: full HP */
                g.character_index = 0;
                ps2_set_map_event(g, 0);
                uint dead = 0;
                for (uint p = 0; p <= g.party_count_m1; p++)
                {
                    Ps2Stats c = ps2_char(g, g.party[p]);
                    if (c.hp == 0) dead++;
                    c.hp = c.max_hp;
                }
                if (dead != 0) msg(g, 0x181E);
                msg(g, 0x183B); msg(g, 0x181F);
                msg(g, 0x1831);
                g.interaction_pending = true;                    /* loc_E288: Event_Earthmen once the walk ends */
                g.interaction_type = 0x39;
                return cutscene(g, 9);
            }
            case 0x39:                                           /* the Earthmen */
                ps2_hook_sound(g, MUSIC_EXCLAIM);
                msg(g, 0x1832);
                g.interaction_pending = true;                    /* loc_E2C4: then their speech */
                g.interaction_type = 0x3A;
                return cutscene(g, 10);
            case 0x3A: {                                         /* the Earthmen's speech */
                g.character_index = 0;
                msg(g, 0x1819);
                msg(g, ps2_hook_yes_no(g) ? (ushort)0x181A : (ushort)0x181B);
                msg(g, 0x181C); msg(g, 0x1833);
                if (ps2_hook_yes_no(g))
                {
                    msg(g, 0x1834);
                }
                else
                {
                    msg(g, 0x1837);
                    if (ps2_hook_yes_no(g)) msg(g, 0x183F);
                    else { msg(g, 0x1838); msg(g, 0x1834); }
                }
                msg(g, 0x1821);
                g.game_mode = GAMEMODE_ENDING;
                return PS2_INTERACT_ENDING;
            }
            case 0x3B: case 0x3C: case 0x3D: case 0x3E: case 0x3F: case 0x40: {
                /* the opening text over the demo; also moves the saved position */
                switch (ev)
                {
                case 0x3B: g.save_y = 0x4A0; g.save_x = 0x1E0; break;
                case 0x3C: g.save_y = 0x120; break;
                case 0x3D: g.save_x = 0x760; break;
                case 0x3E: g.save_y = 0x340; break;
                case 0x3F: g.save_x = 0x3F0; break;
                }
                msg(g, (ushort)(0x1401 + ev - 0x3B));
                if (ev == 0x40) { g.game_mode = GAMEMODE_SEGA; return PS2_INTERACT_GAME_OVER; }
                return PS2_INTERACT_DONE;
            }
            default:
                return PS2_INTERACT_DONE;
            }
        }

        /* asm: Interact_TeimDarum */
        static int teim_darum(Ps2Game g, byte sub)
        {
            switch (sub)
            {
            case 0: return ps2_run_event(g, 0);
            case 1: msg(g, 0x1801); return PS2_INTERACT_DONE;
            case 2:                                              /* Teim meets Darum */
                msg(g, 0x1802); msg(g, 0x1803); msg(g, 0x1804); msg(g, 0x1805);
                msg(g, 0x1806);
                g.flags[FLAGS_EVENT + 0x05] = 1;                 /* Event_flag_Darum_Teim $C715 */
                return cutscene(g, 3);
            default:
                g.character_index = 0;
                msg(g, 0x0006);
                return PS2_INTERACT_DONE;
            }
        }

        /* asm: InteractionTypes, with Interaction_type = type << 8 | subtype */
        public static int ps2_run_interaction(Ps2Game g, ushort w)
        {
            byte sub = (byte)w;
            switch ((w >> 8) & 3)
            {
            case PS2_OBJ_EVENT:      return ps2_run_event(g, sub);
            case PS2_OBJ_NPC:        return ps2_talk(g, sub);
            case PS2_OBJ_CHEST:      return ps2_open_chest(g, sub);
            default:                 return teim_darum(g, sub);
            }
        }

        public static int ps2_interact(Ps2Game g, Ps2Facing facing)
        {
            ps2_hook_sound(g, SFX_SELECTION);
            if (facing == null || !facing.present)
                return ps2_run_event(g, 0);                      /* nothing in front */
            return ps2_run_interaction(g, (ushort)(facing.type << 8 | facing.subtype));
        }
    }
}
