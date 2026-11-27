/*
 * interact.c - the A button on the map: people, treasure chests and event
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
#include "ps2.h"
#include "ps2_interact.h"
#include "ps2_motion.h"
#include "ps2_battle.h"

static void msg(Ps2Game *g, uint16_t s) { ps2_hook_message(g, s); }
static uint8_t *event_flag(Ps2Game *g, uint8_t subtype) { return &g->flags[FLAGS_EVENT + subtype]; }

/* loc_DDA2: Rolf speaks if alive, else the first living member */
static void pick_speaker(Ps2Game *g)
{
    if (g->chars[CHAR_ROLF].hp) g->character_index = CHAR_ROLF;
    else ps2_leading_character(g);
}

/* Remove a character from the party the way the ROM does (shift three words) */
static void remove_from_party(Ps2Game *g, uint16_t id)
{
    g->party[4] = g->party[5] = 0;                       /* move.l #0,($C610) */
    unsigned i = 0;
    while (i < 8 && g->party[i] != id) i++;
    for (unsigned k = 0; k < 3 && i + k + 1 < 8; k++)
        g->party[i + k] = g->party[i + k + 1];
    if (i + 3 < 8) g->party[i + 3] = 0;
    g->party_count_m1--;
}

/* ------------------------------------------------------------------------ */
/* Found items and treasure chests                                          */
/* ------------------------------------------------------------------------ */

bool ps2_give_found_item(Ps2Game *g, uint8_t item, uint8_t *flag)
{
    g->item_index = item;
    msg(g, 0x1702);                                      /* X has found ITEM */
    for (unsigned p = 0; p <= g->party_count_m1; p++) {
        unsigned id = g->party[p];
        g->character_index = (uint16_t)id;
        Ps2Stats *c = ps2_char(g, id);
        if (c->hp == 0) continue;
        g->inventory_offset = 0;
        for (unsigned i = 0; i < PS2_MAX_ITEMS; i++) {
            if (c->items[i] == 0) {
                msg(g, 0x1703);
                if (flag) (*flag)++;
                ps2_add_item(g, id, item);
                ps2_hook_sound(g, SFX_ITEM_RECEIVED);
                return true;
            }
            g->inventory_offset++;
        }
    }
    msg(g, 0x1704);                                      /* nobody can carry it */
    return false;
}

Ps2InteractResult ps2_open_chest(Ps2Game *g, uint8_t chest)
{
    if (chest == 0 || chest >= PS2_CHEST_COUNT) { msg(g, 0x1706); return PS2_INTERACT_DONE; }
    uint8_t *flag = &g->flags[FLAGS_CHESTS + chest];
    uint16_t content = ps2_chest_contents[chest];
    if (*flag & 0x80) {                                  /* locked */
        if (content != 0) { msg(g, 0x1707); return PS2_INTERACT_DONE; }
        *flag = 1;
        msg(g, 0x1705);                                  /* garbage */
        return PS2_INTERACT_DONE;
    }
    if (*flag != 0) { msg(g, 0x1706); return PS2_INTERACT_DONE; }   /* empty */
    if (content & 0x8000) {
        ps2_give_found_item(g, (uint8_t)content, flag);
        return PS2_INTERACT_DONE;
    }
    if (content == 0) {
        *flag = 1;
        msg(g, 0x1705);
        return PS2_INTERACT_DONE;
    }
    g->meseta_value = content;
    ps2_add_money(g, content);
    ps2_hook_sound(g, SFX_ITEM_RECEIVED);
    *flag = 1;
    msg(g, 0x1701);                                      /* found N meseta */
    ps2_leading_character(g);
    return PS2_INTERACT_DONE;
}

/* ------------------------------------------------------------------------ */
/* People                                                                   */
/* ------------------------------------------------------------------------ */

#define NPC_E6B0 0x00          /* offsets of the three tables in ps2_npc_text */
#define NPC_E70C 0x5C
#define NPC_E730 0x80

static uint16_t npc_line(uint8_t idx) { return (uint16_t)(0x1600 | idx); }

Ps2InteractResult ps2_talk(Ps2Game *g, uint8_t npc)
{
    g->character_index = 0;
    if (npc == 0) { msg(g, 0x1708); return PS2_INTERACT_DONE; }
    if (npc < 0x5D) {                                    /* Motavians */
        unsigned base = g->flags[FLAGS_EVENT + 0x27] ? NPC_E6B0 : NPC_E70C;   /* after Climatrol */
        msg(g, npc_line(ps2_npc_text[base + npc - 1]));
        return PS2_INTERACT_DONE;
    }
    if (npc < 0x80) {                                    /* Dezolians: need a cap */
        if (g->chars[CHAR_ROLF].hp != 0) {
            uint8_t cap = g->chars[CHAR_ROLF].equip[EQ_HEAD];
            if (cap == ITEM_MAGIC_CAP) { msg(g, npc_line(ps2_npc_text[NPC_E70C + npc - 1])); return PS2_INTERACT_DONE; }
            if (cap == ITEM_MOGIC_CAP) { msg(g, npc_line(ps2_npc_text[NPC_E730 + npc - 1])); return PS2_INTERACT_DONE; }
        }
        msg(g, npc >= 0x7B ? 0x1652 : 0x1651);           /* unintelligible */
        return PS2_INTERACT_DONE;
    }
    if (npc == 0x85) {                                   /* the "healer" who hurts you */
        msg(g, 0x1681);
        if (!ps2_hook_yes_no(g)) { msg(g, 0x1683); return PS2_INTERACT_DONE; }
        msg(g, 0x1682);
        for (unsigned p = 0; p <= g->party_count_m1; p++) {
            Ps2Stats *c = ps2_char(g, g->party[p]);
            c->hp = c->hp >= 10 ? (uint16_t)(c->hp - 10) : 0;
        }
        return PS2_INTERACT_DONE;
    }
    if (npc == 0x87) {                                   /* you get the Jet Scooter */
        msg(g, 0x1685);
        g->flags[FLAGS_EVENT + 0x06] = 1;                /* Event_flag_Jet_Scooter $C716 */
        g->scooter_y = 0x730;
        g->scooter_x = 0x590;
        return PS2_INTERACT_DONE;
    }
    if (npc == 0x88) return ps2_run_event(g, 0x32);      /* Event_EsperMansionEntrance */
    if (npc == 0x8F) return ps2_run_event(g, 0x33);      /* Event_Esper */
    if (npc >= 0x88 && g->flags[FLAGS_EVENT + 0x33] == 3) {   /* Event_flag_Lutz $C743 */
        msg(g, 0x16A1);
        return PS2_INTERACT_DONE;
    }
    msg(g, npc_line(ps2_npc_text[NPC_E730 + npc]));
    return PS2_INTERACT_DONE;
}

/* ------------------------------------------------------------------------ */
/* Events                                                                   */
/* ------------------------------------------------------------------------ */

static Ps2InteractResult start_battle(Ps2Game *g, uint16_t formation)
{
    g->battle.formation = formation;
    g->game_mode = GAMEMODE_BATTLE;
    return PS2_INTERACT_BATTLE;
}

static Ps2InteractResult cutscene(Ps2Game *g, uint16_t n)
{
    ps2_start_cutscene(g, n);
    return PS2_INTERACT_CUTSCENE;
}

/* Event_Talk on the overworld while on the Jet Scooter: get off. The
 * collision test for the landing spot belongs to the map code, so the
 * platform answers it through ps2_hook_can_land(). */
static Ps2InteractResult event_scooter_off(Ps2Game *g)
{
    bool ok = g->objects[0].id == OBJ_JET_SCOOTER && !g->cb.can_land
              ? ps2_motion_scooter_off(g)     /* ps2_map_frame is driving the map */
              : ps2_hook_can_land(g);
    if (!ok) { msg(g, 0x171E); return PS2_INTERACT_DONE; }
    msg(g, 0x171D);                                      /* let's walk from here */
    ps2_hook_sound(g, 0xE1);
    g->jet_scooter = 0;
    return PS2_INTERACT_DONE;
}

Ps2InteractResult ps2_run_event(Ps2Game *g, uint8_t ev)
{
    uint8_t *f = event_flag(g, ev);
    switch (ev) {
    case 0x00:                                           /* Event_Talk */
        if (g->map == MAP_MOTA_OVERWORLD && g->jet_scooter) return event_scooter_off(g);
        msg(g, 0x1708);
        return PS2_INTERACT_DONE;
    case 0x01: msg(g, 0x170A); return PS2_INTERACT_DONE; /* blown-up building */
    case 0x02: msg(g, 0x1709); return PS2_INTERACT_DONE; /* control tower */
    case 0x03: msg(g, 0x170B); return PS2_INTERACT_DONE; /* corpses */
    case 0x04: msg(g, 0x170F); return PS2_INTERACT_DONE; /* fake Maruera tree */
    case 0x05: msg(g, 0x1801); return PS2_INTERACT_DONE; /* TeimDarum_Idle */
    case 0x06:                                           /* the Jet Scooter */
        if (*f == 1) { (*f)++; msg(g, 0x1686); msg(g, 0x171C); }
        else msg(g, 0x171C);
        if (g->objects[0].id == OBJ_JET_SCOOTER)
            g->objects[0].facing = g->party_objs[0].facing;
        g->jet_scooter = 1;                              /* get on */
        return PS2_INTERACT_DONE;
    case 0x07:                                           /* piano: leave the dungeon */
        msg(g, 0x1711);
        if (ps2_hook_yes_no(g)) {
            g->map = g->dungeon_map; g->map_y = g->dungeon_y; g->map_x = g->dungeon_x;
            g->screen_changed = 1;
            ps2_hook_sound(g, SFX_TELEPORT);
            return PS2_INTERACT_MAP_CHANGED;
        }
        return PS2_INTERACT_DONE;
    case 0x08: case 0x09: case 0x0A: case 0x0B: case 0x0C: case 0x0D: case 0x0E:
        msg(g, 0x1719); msg(g, (uint16_t)(0x1712 + ev - 0x08));   /* newspapers */
        return PS2_INTERACT_DONE;
    case 0x0F: msg(g, 0x1720); return PS2_INTERACT_DONE;
    case 0x10:                                           /* Maruera tree */
        if (*f) { msg(g, 0x1708); return PS2_INTERACT_DONE; }
        msg(g, 0x1710);
        ps2_give_found_item(g, ITEM_MRURA_LEAF, f);
        return PS2_INTERACT_DONE;
    case 0x11:                                           /* the corpse with the letter */
        if (*f == 2) { msg(g, 0x170B); return PS2_INTERACT_DONE; }
        msg(g, 0x170B); msg(g, 0x170C);
        if (*f != 1) {
            if (!ps2_give_found_item(g, ITEM_SMALL_KEY, f)) return PS2_INTERACT_DONE;
        }
        ps2_give_found_item(g, ITEM_LETTER, f);
        return PS2_INTERACT_DONE;
    case 0x12:                                           /* the Recorder */
        if (*f) { msg(g, 0x1708); return PS2_INTERACT_DONE; }
        if (ps2_give_found_item(g, ITEM_RECORDER, f) && g->party_join_next == 3)
            g->party_join_next++;
        return PS2_INTERACT_DONE;
    case 0x13: case 0x14: case 0x15: case 0x16:          /* the four dam cards */
        if (*f) { msg(g, 0x1708); return PS2_INTERACT_DONE; }
        ps2_give_found_item(g, (uint8_t)(ev - 0x0E), f);
        return PS2_INTERACT_DONE;
    case 0x17:                                           /* Teim's cell */
        if (*f == 0 && ps2_find_party_item(g, ITEM_LETTER) == 0) {
            g->item_index = ITEM_LETTER;
            msg(g, 0x1808);
            (*f)++;
            ps2_remove_item(g, g->character_index, g->inventory_offset);
            g->item_index = ITEM_TEIM;
            ps2_add_item(g, g->character_index, ITEM_TEIM);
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
        if (g->chars[CHAR_NEI].hp == 0) { msg(g, 0x180E); return PS2_INTERACT_DONE; }
        msg(g, 0x180F); msg(g, 0x1810);
        if (!ps2_hook_yes_no(g)) { msg(g, 0x1822); return PS2_INTERACT_DONE; }
        msg(g, 0x1823);                                  /* YES: Nei goes alone */
        ps2_set_map_event(g, 0x0100);
        for (unsigned i = 0; i < 4; i++) g->party_backup[i] = g->party[i];
        g->party_count_backup = g->party_count_m1;
        g->party[0] = CHAR_NEI;                          /* Nei fights alone */
        g->party[1] = g->party[2] = g->party[3] = 0;
        g->party_count_m1 = 0;
        return start_battle(g, FORMATION_NEIFIRST);
    case 0x26:                                           /* after Neifirst */
        msg(g, g->party_count_m1 ? 0x183D : 0x1826);
        pick_speaker(g);
        if (g->party_count_m1 == 0) {                    /* Nei lost: restore the party */
            for (unsigned i = 0; i < 4; i++) g->party[i] = g->party_backup[i];
            g->party_count_m1 = g->party_count_backup;
            g->screen_changed = 1;
            return PS2_INTERACT_MAP_CHANGED;
        }
        g->game_mode = GAMEMODE_BATTLE;                  /* the rematch */
        return PS2_INTERACT_BATTLE;
    case 0x27:                                           /* Event_Climatrol: Nei dies */
        *f = 1;
        msg(g, 0x1827);
        pick_speaker(g);
        remove_from_party(g, CHAR_NEI);
        g->screen_changed = 1;
        return PS2_INTERACT_MAP_CHANGED;
    case 0x28:                                           /* Climatrol overflow */
        msg(g, 0x1825);
        g->screen_changed = 1;
        return PS2_INTERACT_MAP_CHANGED;
    case 0x29:                                           /* explosions (sprites only) */
        return cutscene(g, 0);
    case 0x2A:                                           /* back from Climatrol */
        msg(g, 0x1828);
        g->map = MAP_PASEO; g->map_y = 0x170; g->map_x = 0x20;
        g->screen_changed = 1;
        g->jet_scooter = 0;
        g->scene = SCENE_CLONE_LABS;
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
        for (unsigned ch = 0; ch < 8; ch++) g->gaira_saved_chars[ch] = g->chars[ch];
        for (unsigned ch = 0; ch < 8; ch++) ps2_remove_equipment(g, ch);
        for (unsigned ch = 0; ch < 8; ch++) {
            Ps2Stats *c = &g->chars[ch];
            c->tp = 0;
            c->equip[EQ_HEAD] = c->equip[EQ_RIGHT] = c->equip[EQ_LEFT] = 0;
            c->equip[EQ_BODY] = ITEM_PRSN_CLTHS;
            c->equip[EQ_LEGS] = 0;
            c->item_count = 2;
            c->items[0] = ITEM_PLSM_RING;                /* move.w #$0CFB */
            c->items[1] = 0x80 | ITEM_PRSN_CLTHS;        /* Prison Clothes, equipped */
            for (unsigned i = 2; i < 16; i++) c->items[i] = 0;
        }
        ps2_apply_all_equipment(g);
        return PS2_INTERACT_DONE;
    }
    case 0x2E:                                           /* Gaira's alarm */
        ps2_hook_sound(g, SFX_EXPLOSION);
        *f = 1;
        msg(g, 0x1812);
        return PS2_INTERACT_DONE;
    case 0x2F:
        *f = 1;
        g->scene = SCENE_GAIRA_CONTROL_PANEL;
        g->game_mode = GAMEMODE_SCENE;
        return PS2_INTERACT_SCENE;
    case 0x30: {                                         /* someone died on the map */
        msg(g, 0x1721);
        for (unsigned p = 0; p <= g->party_count_m1; p++)
            if (ps2_char(g, g->party[p])->hp) return PS2_INTERACT_DONE;
        g->game_mode = GAMEMODE_SEGA;
        return PS2_INTERACT_GAME_OVER;
    }
    case 0x31:                                           /* Shir has left */
        msg(g, 0x1722);
        ps2_set_map_event(g, 0);
        return PS2_INTERACT_DONE;
    case 0x32:                                           /* Esper Mansion entrance */
        if (g->chars[CHAR_ROLF].hp) {
            g->flags[FLAGS_EVENT + 0x32] = 1;            /* Event_flag_Esper_Mansion $C742 */
            msg(g, 0x1687);
        } else {
            msg(g, 0x1688);
        }
        return PS2_INTERACT_DONE;
    case 0x33: {                                         /* the Espers */
        uint8_t *lutz = &g->flags[FLAGS_EVENT + 0x33];
        msg(g, *lutz ? 0x1698 : 0x1697);
        if (*lutz) ps2_set_map_event(g, 0x0D00);
        (*lutz)++;
        return PS2_INTERACT_DONE;
    }
    case 0x34:                                           /* Lutz */
        g->scene = SCENE_ESPER_MANSION;
        g->game_mode = GAMEMODE_SCENE;
        return PS2_INTERACT_SCENE;
    case 0x35:                                           /* the Dark Force's door */
        msg(g, 0x171A);
        *f = 1;
        ps2_set_map_event(g, 0x0B00);
        g->screen_changed = 1;
        return PS2_INTERACT_MAP_CHANGED;
    case 0x36:
        msg(g, 0x1910);
        return start_battle(g, FORMATION_DARK_FORCE);
    case 0x37: {                                         /* Mother Brain */
        msg(g, 0x1813);
        ps2_set_map_event(g, 0);
        if (!ps2_hook_yes_no(g)) {                       /* first answer NO */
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
        *f = 1;
        ps2_set_map_event(g, 0x0F00);
        return start_battle(g, FORMATION_MOTHER_BRAIN);
    }
    case 0x38: {                                         /* after Mother Brain: full HP */
        g->character_index = 0;
        ps2_set_map_event(g, 0);
        unsigned dead = 0;
        for (unsigned p = 0; p <= g->party_count_m1; p++) {
            Ps2Stats *c = ps2_char(g, g->party[p]);
            if (c->hp == 0) dead++;
            c->hp = c->max_hp;
        }
        if (dead) msg(g, 0x181E);
        msg(g, 0x183B); msg(g, 0x181F);
        msg(g, 0x1831);
        return cutscene(g, 9);
    }
    case 0x39:                                           /* the Earthmen */
        ps2_hook_sound(g, MUSIC_EXCLAIM);
        msg(g, 0x1832);
        return cutscene(g, 10);
    case 0x3A: {                                         /* the Earthmen's speech */
        g->character_index = 0;
        msg(g, 0x1819);
        msg(g, ps2_hook_yes_no(g) ? 0x181A : 0x181B);
        msg(g, 0x181C); msg(g, 0x1833);
        if (ps2_hook_yes_no(g)) {
            msg(g, 0x1834);
        } else {
            msg(g, 0x1837);
            if (ps2_hook_yes_no(g)) msg(g, 0x183F);
            else { msg(g, 0x1838); msg(g, 0x1834); }
        }
        msg(g, 0x1821);
        g->game_mode = GAMEMODE_ENDING;
        return PS2_INTERACT_ENDING;
    }
    case 0x3B: case 0x3C: case 0x3D: case 0x3E: case 0x3F: case 0x40: {
        /* the opening text over the demo; also moves the saved position */
        switch (ev) {
        case 0x3B: g->save_y = 0x4A0; g->save_x = 0x1E0; break;
        case 0x3C: g->save_y = 0x120; break;
        case 0x3D: g->save_x = 0x760; break;
        case 0x3E: g->save_y = 0x340; break;
        case 0x3F: g->save_x = 0x3F0; break;
        }
        msg(g, (uint16_t)(0x1401 + ev - 0x3B));
        if (ev == 0x40) { g->game_mode = GAMEMODE_SEGA; return PS2_INTERACT_GAME_OVER; }
        return PS2_INTERACT_DONE;
    }
    default:
        return PS2_INTERACT_DONE;
    }
}

/* asm: Interact_TeimDarum */
static Ps2InteractResult teim_darum(Ps2Game *g, uint8_t sub)
{
    switch (sub) {
    case 0: return ps2_run_event(g, 0);
    case 1: msg(g, 0x1801); return PS2_INTERACT_DONE;
    case 2:                                              /* Teim meets Darum */
        msg(g, 0x1802); msg(g, 0x1803); msg(g, 0x1804); msg(g, 0x1805);
        msg(g, 0x1806);
        g->flags[FLAGS_EVENT + 0x05] = 1;                /* Event_flag_Darum_Teim $C715 */
        return cutscene(g, 3);
    default:
        g->character_index = 0;
        msg(g, 0x0006);
        return PS2_INTERACT_DONE;
    }
}

/* asm: InteractionTypes, with Interaction_type = type << 8 | subtype */
Ps2InteractResult ps2_run_interaction(Ps2Game *g, uint16_t w)
{
    uint8_t sub = (uint8_t)w;
    switch ((w >> 8) & 3) {
    case PS2_OBJ_EVENT:      return ps2_run_event(g, sub);
    case PS2_OBJ_NPC:        return ps2_talk(g, sub);
    case PS2_OBJ_CHEST:      return ps2_open_chest(g, sub);
    default:                 return teim_darum(g, sub);
    }
}

Ps2InteractResult ps2_interact(Ps2Game *g, const Ps2Facing *facing)
{
    ps2_hook_sound(g, SFX_SELECTION);
    if (!facing || !facing->present)
        return ps2_run_event(g, 0);                      /* nothing in front */
    return ps2_run_interaction(g, (uint16_t)(facing->type << 8 | facing->subtype));
}
