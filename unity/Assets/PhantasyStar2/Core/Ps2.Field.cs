/*
 * Ps2.Field.cs - the map menu: using, giving and dropping items, map techniques,
 * equipment and party order.
 *
 * asm: OpenMenuWindow, Menu_ItemEntry, ItemAction_*, UsedItem_*, Menu_TechEntry,
 * TechEffect_*, Menu_EqpEntry, Menu_StateEntry.
 *
 * The original spreads each action over several frames of window handling
 * (show text, wait, open the stats window, wait half a second, apply, play a
 * sound). Here each action is one function call that applies the rules and
 * emits the same messages and sounds in the same order. Text that waits for a
 * button press is the platform's business.
 */
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        // msg() is defined once in Ps2.Core.cs

        /* Map_TechEffect_SubtractTP */
        static void subtract_tp(Ps2Game g, uint caster, byte tech)
        {
            ps2_char(g, caster).tp -= ps2_techs[tech & 63].tp;
        }

        /* Map change requested by an item/technique (Screen_changed_flag = -1) */
        static void warp(Ps2Game g, ushort map, ushort y, ushort x)
        {
            g.map = map; g.map_y = y; g.map_x = x;
            g.screen_changed = 1;
        }

        /* ------------------------------------------------------------------------ */
        /* Telepipe / Ryuka and Escapipe / Hinas                                    */
        /* ------------------------------------------------------------------------ */

        /* asm: ItemAction_Telepipe. Back to the town of the last Data Memory save
         * on this planet (Paseo / Skure-side defaults). */
        static int do_telepipe(Ps2Game g, uint user, bool is_tech, byte tech)
        {
            msg(g, 0x0012);                                       /* body feels light */
            if (g.map > MAP_DEZOLIS_SKURE)
            {
                msg(g, 0x0027);                                   /* can't be used here */
                return PS2_FIELD_NO_EFFECT;
            }
            if (g.planet == 0)
            {
                warp(g, MAP_PASEO, 0x100, 0x1F0);
                if (g.save_planet == 0)
                {
                    warp(g, MAP_PASEO, 0x80, 0x110);
                    if (g.save_town == 0)
                        warp(g, g.save_map, g.save_y, g.save_x);
                }
            }
            else
            {
                warp(g, MAP_DEZOLIS_SKURE, 0x4F0, 0x3C0);
                if (g.save_planet != 0)
                {
                    warp(g, MAP_AUKBA, 0x60, 0x70);
                    if (g.save_town == 0)
                        warp(g, g.save_map, g.save_y, g.save_x);
                }
            }
            g.jet_scooter = 0;
            ps2_hook_sound(g, SFX_TELEPORT);
            if (is_tech) subtract_tp(g, user, tech);
            else ps2_remove_item(g, user, g.inventory_offset);
            return PS2_FIELD_MAP_CHANGED;
        }

        /* asm: ItemAction_Escapipe - back to the last dungeon entrance */
        static int do_escapipe(Ps2Game g, uint user, bool is_tech, byte tech)
        {
            msg(g, 0x0012);
            if (g.map < MAP_ESPER_MANSION_B1)
            {
                msg(g, 0x0027);
                return PS2_FIELD_NO_EFFECT;
            }
            warp(g, g.dungeon_map, g.dungeon_y, g.dungeon_x);
            ps2_hook_sound(g, SFX_TELEPORT);
            if (is_tech) subtract_tp(g, user, tech);
            else ps2_remove_item(g, user, g.inventory_offset);
            return PS2_FIELD_MAP_CHANGED;
        }

        /* ------------------------------------------------------------------------ */
        /* Items                                                                    */
        /* ------------------------------------------------------------------------ */

        /* GetItemEventFlag: the object in front must be an event object (type 0);
         * its subtype indexes the event flags. Returns the subtype or 0. */
        static uint facing_event(Ps2Facing f)
        {
            if (f == null || !f.present || f.type != 0) return 0;
            return f.subtype;
        }

        /* Healing items on the map (ItemAction_Monomate/Antidote/StarMist/MoonDew) */
        static int use_heal_item(Ps2Game g, uint user, uint target, byte item)
        {
            Ps2Stats t = ps2_char(g, target);
            g.character_index_2 = (ushort)target;
            switch (item)
            {
            case ITEM_MONOMATE: case ITEM_DIMATE: case ITEM_TRIMATE:
            {
                msg(g, 0x0001);                                   /* X uses ITEM */
                if (t.hp == 0) { msg(g, 0x0102); return PS2_FIELD_NO_EFFECT; } /* target is dead */
                if ((t.status & ST_POISON) != 0)
                {
                    msg(g, 0x010C);                               /* poison blocks healing */
                    ps2_remove_item(g, user, g.inventory_offset);
                    return PS2_FIELD_USED;
                }
                msg(g, 0x0002);
                ps2_remove_item(g, user, g.inventory_offset);
                ushort hp = t.hp;
                if (item == ITEM_MONOMATE) hp += 20;
                else if (item == ITEM_DIMATE) hp += 60;
                else hp = t.max_hp;
                if (hp >= t.max_hp) hp = t.max_hp;
                t.hp = hp;
                ps2_hook_sound(g, SFX_HEALED);
                return PS2_FIELD_USED;
            }
            case ITEM_ANTIDOTE:
                msg(g, 0x0001);
                if (t.hp == 0) { msg(g, 0x0102); return PS2_FIELD_NO_EFFECT; }
                if ((t.status & ST_POISON) == 0)
                {
                    msg(g, 0x0004);                               /* nothing happens */
                    ps2_remove_item(g, user, g.inventory_offset);
                    return PS2_FIELD_USED;
                }
                msg(g, 0x0003);
                ps2_remove_item(g, user, g.inventory_offset);
                t.status = 0;                                     /* move.w #0,(a2): status and paralysis */
                t.paralyze = 0;
                ps2_hook_sound(g, SFX_POISON_CURED);
                return PS2_FIELD_USED;
            case ITEM_STAR_MIST:
                msg(g, 0x0001); msg(g, 0x0010);
                ps2_remove_item(g, user, g.inventory_offset);
                for (uint p = 0; p <= g.party_count_m1; p++)
                {
                    Ps2Stats c = ps2_char(g, g.party[p]);
                    if ((c.status & ST_POISON) != 0 || c.hp == 0) continue;
                    c.hp = c.max_hp;
                }
                ps2_hook_sound(g, SFX_HEALED);
                return PS2_FIELD_USED;
            case ITEM_MOON_DEW:
                msg(g, 0x0001); msg(g, 0x0010);
                ps2_remove_item(g, user, g.inventory_offset);
                msg(g, t.hp == 0 ? (ushort)0x0005 : (ushort)0x0002);
                ps2_hook_sound(g, SFX_REVIVED);
                t.hp = t.max_hp;
                return PS2_FIELD_USED;
            }
            return PS2_FIELD_NO_EFFECT;
        }

        // static locals of ps2_field_use_item (the card cases)
        static readonly byte[] ps2_field_use_item_slot = { 0x1C, 0x1E, 0x20, 0x22 };
        static readonly ushort[] ps2_field_use_item_desc = { 0x001C, 0x001D, 0x001E, 0x001F };

        public static int ps2_field_use_item(Ps2Game g, uint user, uint offset, uint target,
                                             Ps2Facing facing)
        {
            Ps2Stats c = ps2_char(g, user);
            g.character_index = (ushort)user;
            g.inventory_offset = (ushort)offset;
            byte item = (byte)(c.items[offset & 15] & 0x7F);
            g.item_index = item;

            if (c.hp == 0) { msg(g, 0x0006); return PS2_FIELD_NO_EFFECT; }     /* user is dead */
            if ((ps2_items[item].flags & ITEMF_MAP_USE) == 0)
            {
                msg(g, 0x0001); msg(g, 0x0004);
                return PS2_FIELD_NO_EFFECT;
            }
            if (item == ITEM_NEI_SWORD)                           /* NeiSword_ItemSelected */
            {
                msg(g, 0x0012);
                if (g.map < MAP_NOAH_GROUND_F) { msg(g, 0x0027); return PS2_FIELD_NO_EFFECT; }
                warp(g, MAP_ESPER_MANSION_F1, 0x100, 0x100);
                ps2_hook_sound(g, SFX_TELEPORT);
                return PS2_FIELD_MAP_CHANGED;
            }
            if (item == ITEM_TEIM) { msg(g, 0x0025); return PS2_FIELD_NO_EFFECT; }
            if (item == ITEM_VISIPHONE)                           /* opens the Data Memory */
            {
                msg(g, 0x0028);
                g.scene = SCENE_DATA_MEMORY;
                g.game_mode = GAMEMODE_SCENE;
                return PS2_FIELD_SCENE;
            }

            uint ev = facing_event(facing);
            switch (item)
            {
            case ITEM_SMALL_KEY:
                if (facing != null && facing.present && facing.type == 2)      /* a chest */
                {
                    int flag = FLAGS_CHESTS + facing.subtype;
                    if ((g.flags[flag] & 0x80) != 0)
                    {
                        g.flags[flag] &= 0x7F;                    /* unlocked */
                        msg(g, 0x0001); msg(g, 0x0017);           /* the container opens */
                        return PS2_FIELD_USED;
                    }
                }
                msg(g, 0x0015);
                return PS2_FIELD_NO_EFFECT;

            case ITEM_DYNAMITE:
                if ((ev == 0x18 || ev == 0x19 || ev == 0x1A) && (g.flags[FLAGS_EVENT + ev] & 1) == 0)
                {
                    g.flags[FLAGS_EVENT + ev] |= 1;
                    msg(g, 0x0001);
                    ps2_start_cutscene(g, 4);                              /* door blown up */
                    ps2_remove_item(g, user, offset);
                    return PS2_FIELD_CUTSCENE;
                }
                msg(g, 0x0014);
                return PS2_FIELD_NO_EFFECT;

            case ITEM_KEY_TUBE:
                if (ev == 0x1B && (g.flags[FLAGS_EVENT + ev] & 1) == 0)
                {
                    g.flags[FLAGS_EVENT + ev] |= 1;
                    msg(g, 0x0018);
                    ps2_start_cutscene(g, 5);
                    ps2_remove_item(g, user, offset);
                    return PS2_FIELD_CUTSCENE;
                }
                msg(g, 0x0016);
                return PS2_FIELD_NO_EFFECT;

            case ITEM_MRURA_GUM:
                if (ev == 0x0F)
                {
                    msg(g, 0x0019);                               /* air bubbles: go underwater */
                    warp(g, MAP_UNDERWATER_PASSAGE, 0x170, 0x700);
                    g.dungeon_map = MAP_MOTA_OVERWORLD;
                    /* the ROM reads the position of the first map object ($E800) */
                    g.dungeon_y = (ushort)(facing.obj_y & 0xFFF0);
                    g.dungeon_x = (ushort)(facing.obj_x & 0xFFF0);
                    g.dungeon_gen2 = g.gen2 != null;                  /* (still the overworld's, gen2's place) */
                    return PS2_FIELD_MAP_CHANGED;
                }
                msg(g, 0x001A);
                return PS2_FIELD_NO_EFFECT;

            case ITEM_GREEN_CARD: case ITEM_BLUE_CARD: case ITEM_YELLOW_CARD: case ITEM_RED_CARD:
            {
                byte[] slot = ps2_field_use_item_slot;
                ushort[] desc = ps2_field_use_item_desc;
                uint k = (uint)(item - ITEM_GREEN_CARD);
                if (ev != 0)
                {
                    if (ev == slot[k] && (g.flags[FLAGS_EVENT + ev] & 1) == 0)     /* dam entrance */
                    {
                        g.flags[FLAGS_EVENT + ev] |= 1;
                        msg(g, 0x0018);                           /* X puts ITEM inside */
                        ps2_start_cutscene(g, 5);
                        return PS2_FIELD_CUTSCENE;
                    }
                    if (ev == slot[k] + 1u && (g.flags[FLAGS_EVENT + ev] & 1) == 0)   /* dam lock */
                    {
                        g.flags[FLAGS_EVENT + ev] |= 1;
                        ps2_set_map_event(g, 0x0008);
                        msg(g, 0x0018);
                        ps2_remove_item(g, user, offset);
                        msg(g, 0x001B);                           /* the dam locks open */
                        ps2_hook_sound(g, SFX_DAM_OPENED);
                        return PS2_FIELD_USED;
                    }
                }
                msg(g, desc[k]);                                  /* just describe the card */
                return PS2_FIELD_NO_EFFECT;
            }
            case ITEM_LETTER:    msg(g, 0x0020); return PS2_FIELD_NO_EFFECT;
            case ITEM_RECORDER:  msg(g, 0x0021); msg(g, 0x0022); return PS2_FIELD_NO_EFFECT;
            case ITEM_MRURA_LEAF: msg(g, 0x0011); return PS2_FIELD_NO_EFFECT;
            case ITEM_PLSM_RING: msg(g, 0x000F); return PS2_FIELD_NO_EFFECT;
            case ITEM_PRISM:     msg(g, 0x0007); return PS2_FIELD_NO_EFFECT;
            case ITEM_TELEPIPE:  return do_telepipe(g, user, false, 0);
            case ITEM_ESCAPIPE:  return do_escapipe(g, user, false, 0);
            case ITEM_HIDAPIPE:
                msg(g, 0x0013);
                if (g.map != MAP_MOTA_OVERWORLD && g.map != MAP_DEZOLIS_SKURE)
                {
                    msg(g, 0x0027);
                    return PS2_FIELD_NO_EFFECT;
                }
                ps2_hook_sound(g, SFX_HIDAPIPE);
                g.encounter_rate_decreased = 0xFFFF;
                ps2_remove_item(g, user, offset);
                return PS2_FIELD_USED;
            case ITEM_MONOMATE: case ITEM_DIMATE: case ITEM_TRIMATE:
            case ITEM_ANTIDOTE: case ITEM_STAR_MIST: case ITEM_MOON_DEW:
                return use_heal_item(g, user, target, item);
            default:
                /* other items with the map-use flag jump past the table in the ROM */
                msg(g, 0x0001); msg(g, 0x0004);
                return PS2_FIELD_NO_EFFECT;
            }
        }

        /* asm: loc_AE2E - if the item at `offset` is equipped, take it off first */
        static void unequip_if_equipped(Ps2Game g, uint ch, uint offset)
        {
            Ps2Stats c = ps2_char(g, ch);
            if ((c.items[offset] & 0x80) == 0) return;
            c.items[offset] &= 0x7F;
            ps2_remove_equipment(g, ch);
            byte item = c.items[offset];
            uint slot = (uint)(ps2_items[item].flags & ITEMF_SLOT_MASK);
            if (slot == SLOT_ONE_HAND)
            {
                if (c.equip[EQ_RIGHT] == item) c.equip[EQ_RIGHT] = 0;
                else c.equip[EQ_LEFT] = 0;
            }
            else if (slot == SLOT_TWO_HAND)
            {
                c.equip[EQ_RIGHT] = 0;
                c.equip[EQ_LEFT] = 0;
            }
            else if (slot >= 1)
            {
                c.equip[slot - 1] = 0;                            /* $1F + slot */
            }
            ps2_apply_equipment(g, ch);
        }

        /* asm: ItemAction_GiveEntry. Returns the message the original shows. */
        public static int ps2_field_give_item(Ps2Game g, uint from, uint offset, uint to)
        {
            Ps2Stats src = ps2_char(g, from), dst = ps2_char(g, to);
            g.character_index = (ushort)from;
            g.character_index_2 = (ushort)to;
            g.inventory_offset = (ushort)offset;
            byte item = (byte)(src.items[offset & 15] & 0x7F);
            g.item_index = item;
            bool blocked;
            if (dst.hp == 0)
            {
                msg(g, 0x0102);
                blocked = true;
            }
            else
            {
                blocked = ((dst.item_count >> 4) & 1) != 0;       /* receiver has 16 items */
                ushort s = 0x000A;                                /* can't carry more */
                if (item == ITEM_PLSM_RING) { s = 0x000F; blocked = true; }
                if (!blocked)
                {
                    s = 0x0024;                                   /* (same character) */
                    if (from != to)
                    {
                        s = 0x0008;                               /* X gives ITEM to Y */
                        if (src.hp == 0) s = 0x0009;
                    }
                }
                msg(g, s);
            }
            if (blocked) return PS2_FIELD_NO_EFFECT;
            unequip_if_equipped(g, from, offset);
            ps2_remove_item(g, from, offset);
            ps2_add_item(g, to, item);
            return PS2_FIELD_USED;
        }

        /* asm: ItemAction_TossEntry. `confirm` is the YES/NO answer. */
        public static int ps2_field_drop_item(Ps2Game g, uint ch, uint offset, bool confirm)
        {
            Ps2Stats c = ps2_char(g, ch);
            g.character_index = (ushort)ch;
            g.inventory_offset = (ushort)offset;
            byte item = (byte)(c.items[offset & 15] & 0x7F);
            g.item_index = item;
            if (c.hp == 0) { msg(g, 0x0006); return PS2_FIELD_NO_EFFECT; }
            if ((ps2_items[item].flags & ITEMF_SELLABLE) == 0)
            {
                msg(g, 0x000B);                                   /* not a good idea */
                return PS2_FIELD_NO_EFFECT;
            }
            msg(g, 0x000C);                                       /* really drop it? */
            msg(g, confirm ? (ushort)0x000E : (ushort)0x000D);
            if (!confirm) return PS2_FIELD_NO_EFFECT;
            unequip_if_equipped(g, ch, offset);
            ps2_remove_item(g, ch, offset);
            return PS2_FIELD_USED;
        }

        /* ------------------------------------------------------------------------ */
        /* Map techniques                                                           */
        /* ------------------------------------------------------------------------ */

        static void full_heal_if_ok(Ps2Stats t)
        {
            if ((t.status & ST_POISON) == 0 && t.hp != 0) t.hp = t.max_hp;
        }

        /* asm: Menu_TechEntry (loc_A5D4) and TechEffect_* */
        public static int ps2_field_use_tech(Ps2Game g, uint caster, byte tech, uint target,
                                             Ps2Facing facing)
        {
            Ps2Stats c = ps2_char(g, caster);
            g.character_index = (ushort)caster;
            g.character_index_2 = (ushort)target;
            if (c.hp == 0) { msg(g, 0x0006); return PS2_FIELD_NO_EFFECT; }
            if (c.map_techs == 0) { msg(g, 0x0101); return PS2_FIELD_NO_EFFECT; }
            if (c.tp < ps2_techs[tech & 63].tp)
                tech = 0;                                         /* not enough TP */
            if (tech < TECH_RES || tech > TECH_MUSIK)
            {
                msg(g, 0x0103);
                return PS2_FIELD_NO_EFFECT;
            }
            Ps2Stats t = ps2_char(g, target);
            switch (tech)
            {
            case TECH_RES: case TECH_GIRES: case TECH_NARES:
                msg(g, 0x0104);
                if (t.hp == 0) { msg(g, 0x0102); return PS2_FIELD_NO_EFFECT; }
                subtract_tp(g, caster, tech);
                if ((t.status & ST_POISON) != 0) { msg(g, 0x010B); return PS2_FIELD_USED; }
                goto heal_one;
            case TECH_REVER:
                subtract_tp(g, caster, tech);
                msg(g, t.hp == 0 ? (ushort)0x010A : (ushort)0x0104);
                goto heal_one;
            case TECH_SAR: case TECH_GISAR: case TECH_NASAR:
                subtract_tp(g, caster, tech);
                msg(g, 0x0108);
                for (uint p = 0; p <= g.party_count_m1; p++)
                {
                    Ps2Stats m = ps2_char(g, g.party[p]);
                    if ((m.status & ST_POISON) != 0 || m.hp == 0) continue;
                    ushort hp = m.hp;
                    if (tech == TECH_SAR) hp += 20;
                    else if (tech == TECH_GISAR) hp += 60;
                    else hp = m.max_hp;
                    m.hp = hp >= m.max_hp ? m.max_hp : hp;
                }
#if PS2_BUGFIXES
                ps2_hook_sound(g, SFX_HEALED);
#endif
                return PS2_FIELD_USED;
            case TECH_SAK:
                if (t.hp == 0) { msg(g, 0x0102); return PS2_FIELD_NO_EFFECT; }
                msg(g, 0x0107);
                subtract_tp(g, caster, tech);
                c.hp = 0;                                         /* the caster gives their life */
                full_heal_if_ok(t);
#if PS2_BUGFIXES
                ps2_hook_sound(g, SFX_HEALED);
#endif
                return PS2_FIELD_USED;
            case TECH_NASAK:
                subtract_tp(g, caster, tech);
                msg(g, 0x0106);
                c.hp = 0;
                for (uint p = 0; p <= g.party_count_m1; p++)
                    full_heal_if_ok(ps2_char(g, g.party[p]));
#if PS2_BUGFIXES
                ps2_hook_sound(g, SFX_HEALED);
#endif
                return PS2_FIELD_USED;
            case TECH_ANTI:
                msg(g, 0x0105);
                if (t.hp == 0) { msg(g, 0x0102); return PS2_FIELD_NO_EFFECT; }
                subtract_tp(g, caster, tech);
                if ((t.status & ST_POISON) == 0) { msg(g, 0x0109); msg(g, 0x0004); return PS2_FIELD_USED; }
                t.status = (byte)(t.status & ~ST_POISON);
#if PS2_BUGFIXES
                ps2_hook_sound(g, SFX_POISON_CURED);
#endif
                return PS2_FIELD_USED;
            case TECH_RYUKA:
                return do_telepipe(g, caster, true, tech);
            case TECH_HINAS:
                return do_escapipe(g, caster, true, tech);
            case TECH_MUSIK:
            {
                subtract_tp(g, caster, tech);
                uint ev = facing_event(facing);
                if (ev != 7) { msg(g, 0x0109); msg(g, 0x0004); return PS2_FIELD_USED; }
                msg(g, 0x0109);
                g.flags[FLAGS_EVENT + 0x24] = 1;                  /* Event_flag_Musik_door ($C734) */
                ps2_hook_sound(g, SFX_MUSIK);
                if ((g.flags[FLAGS_EVENT + ev] & 1) == 0)
                {
                    g.flags[FLAGS_EVENT + ev] |= 1;
                    ps2_start_cutscene(g, 5);
                    return PS2_FIELD_CUTSCENE;
                }
                return PS2_FIELD_USED;
            }
            }
            return PS2_FIELD_NO_EFFECT;

        heal_one:
            {
                ushort hp = t.hp;
                if (tech == TECH_REVER) hp += 30;
                else if (tech == TECH_RES) hp += 20;
                else if (tech == TECH_GIRES) hp += 60;
                else hp = t.max_hp;
                t.hp = hp >= t.max_hp ? t.max_hp : hp;
                ps2_hook_sound(g, tech == TECH_REVER ? (byte)SFX_REVIVED : (byte)SFX_HEALED);
                return PS2_FIELD_USED;
            }
        }

        /* ------------------------------------------------------------------------ */
        /* Equipment (Menu_EqpEntry)                                                */
        /* ------------------------------------------------------------------------ */

        /* Can `ch` equip the item at `offset`? 0 if so, else the refusal message. */
        public static ushort ps2_field_can_equip(Ps2Game g, uint ch, uint offset)
        {
            Ps2Stats c = ps2_char(g, ch);
            byte item = (byte)(c.items[offset & 15] & 0x7F);
            byte mask = ps2_items[item].equip_mask;
            if ((mask & (1u << (int)ch)) != 0) return 0;
            if (mask == 0) return 0x0205;                         /* can't be equipped */
            return ch == CHAR_NEI ? (ushort)0x0203 : (ushort)0x0201;   /* Nei "doesn't want to" */
        }

        /* asm: loc_AC82 - put `item` into equipment slot byte `slot` (EQ_*) */
        static void put_in_slot(Ps2Game g, uint ch, uint slot, byte item)
        {
            Ps2Stats c = ps2_char(g, ch);
            byte old = c.equip[slot];
            if ((ps2_items[old & 0x7F].flags & ITEMF_SLOT_MASK) == SLOT_TWO_HAND)
            {
                c.equip[EQ_RIGHT] = 0;
                c.equip[EQ_LEFT] = 0;
            }
            c.equip[slot] = item;
            if (old == 0) return;
            byte want = (byte)(old | 0x80);                       /* un-mark the old item */
            for (uint i = 0; i < PS2_MAX_ITEMS; i++)
            {
                if (c.items[i] == want) { c.items[i] &= 0x7F; break; }
            }
        }

        /* Equip or take off the item at `offset`. `hand` picks EQ_RIGHT or EQ_LEFT for
         * one-handed weapons (the RIGHT/LEFT window). */
        public static int ps2_field_equip(Ps2Game g, uint ch, uint offset, uint hand)
        {
            Ps2Stats c = ps2_char(g, ch);
            g.character_index = (ushort)ch;
            g.inventory_offset = (ushort)offset;
            if (c.hp == 0) { msg(g, 0x0006); return PS2_FIELD_NO_EFFECT; }
            if (c.item_count == 0) { msg(g, 0x0023); return PS2_FIELD_NO_EFFECT; }
            byte raw = c.items[offset & 15];
            byte item = (byte)(raw & 0x7F);
            g.item_index = item;
            ushort refuse = ps2_field_can_equip(g, ch, offset);
            if (refuse != 0) { msg(g, refuse); return PS2_FIELD_NO_EFFECT; }
            uint kind = (uint)(ps2_items[item].flags & ITEMF_SLOT_MASK);

            if ((raw & 0x80) != 0)                                /* already equipped: take it off */
            {
                ps2_remove_equipment(g, ch);
                c.items[offset] &= 0x7F;
                if (kind == SLOT_ONE_HAND)
                {
                    c.equip[c.equip[EQ_RIGHT] == item ? EQ_RIGHT : EQ_LEFT] = 0;
                }
                else if (kind == SLOT_TWO_HAND)
                {
                    c.equip[EQ_RIGHT] = 0; c.equip[EQ_LEFT] = 0;
                }
                else if (kind >= 1)
                {
                    c.equip[kind - 1] = 0;
                }
                msg(g, 0x0204);
                ps2_apply_equipment(g, ch);
                return PS2_FIELD_USED;
            }

            ps2_remove_equipment(g, ch);                          /* loc_AC42 */
            c.items[offset] |= 0x80;
            msg(g, 0x0202);
            if (kind == SLOT_TWO_HAND)
            {
                put_in_slot(g, ch, EQ_RIGHT, item);
                put_in_slot(g, ch, EQ_LEFT, item);
            }
            else if (kind == SLOT_ONE_HAND)
            {
                put_in_slot(g, ch, hand == EQ_LEFT ? (uint)EQ_LEFT : (uint)EQ_RIGHT, item);
            }
            else if (kind >= 1)
            {
                put_in_slot(g, ch, kind - 1, item);
            }
            ps2_apply_equipment(g, ch);                           /* loc_AD00 */
            return PS2_FIELD_USED;
        }

        /* ------------------------------------------------------------------------ */
        /* Party order (Menu_StateEntry, ORDER)                                     */
        /* ------------------------------------------------------------------------ */

        /* `order` lists the current members in their new order. */
        public static int ps2_field_reorder_party(Ps2Game g, ushort[] order)
        {
            if (g.party_count_m1 == 0)
            {
#if PS2_BUGFIXES
                msg(g, 0x0004);
#else
                msg(g, 0x0927);                                   /* BUG: wrong text pointer */
#endif
                return PS2_FIELD_NO_EFFECT;
            }
            uint n = g.party_count_m1 + 1u;
            ushort seen = 0;
            for (uint i = 0; i < n; i++)
            {
                bool ok = false;
                for (uint j = 0; j < n; j++) if (g.party[j] == order[i]) ok = true;
                if (!ok || (seen & (1u << (order[i] & 15))) != 0) return PS2_FIELD_NO_EFFECT;
                seen |= (ushort)(1u << (order[i] & 15));
            }
            for (uint i = 0; i < 4; i++) g.party_backup[i] = g.party[i];
            for (uint i = 0; i < n; i++) g.party[i] = order[i];
            return PS2_FIELD_USED;
        }
    }
}
