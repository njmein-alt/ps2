/*
 * map.c - map rules: entering a map, exits, random encounters, damage floors.
 *
 * asm: Map_LoadData (logic part), RunMapTransition, ProcessRandomBattle,
 * loc_7108.
 *
 * Tile collision, map objects and the interaction boxes are here too; the
 * frame-by-frame movement that uses them is in motion.c.
 */
#include <string.h>
#include "ps2.h"
#include "ps2_map.h"
#include "ps2_interact.h"

void ps2_map_enter(Ps2Game *g)
{
    const Ps2MapInfo *m = &ps2_maps[g->map % PS2_MAP_COUNT];
    const Ps2MapLayout *l = &ps2_map_layouts[g->map % PS2_MAP_COUNT];
    g->planet = m->planet;
    g->map_type = m->tileset & 0x0F;
    g->camera_max_y = (uint16_t)((m->camera_max << 4) & 0xF00);
    g->camera_max_x = (uint16_t)((m->camera_max << 8) & 0xF00);
    g->formations_index[0] = m->formations[0];
    g->formations_index[1] = m->formations[1];
    ps2_decompress(ps2_map_layout_data + l->bg, g->layout_bg, sizeof g->layout_bg);
    ps2_decompress(ps2_map_layout_data + l->fg, g->layout_fg, sizeof g->layout_fg);
    g->collide_bg = (m->collision_flags & 0x70) != 0;
    {   /* $FFFFF712: bit 3 -> bit 15, bit 2 -> bit 14; nonzero = the camera stops at the edges */
        unsigned f = m->collision_flags & 0x0F;
        g->scroll_mode = (uint16_t)((f & 3) | (f & 8 ? 0x8000 : 0) | (f & 4 ? 0x4000 : 0));
    }
    g->collision_table = l->collision;
    ps2_hook_sound(g, m->music);
}

static void go(Ps2Game *g, const uint8_t *p);
static void go(Ps2Game *g, const uint8_t *p)
{
    g->map = p[0];
    g->map_y = (uint16_t)(p[1] << 4);
    g->map_x = (uint16_t)(p[2] << 4);
    g->screen_changed = 1;
}

Ps2TransResult ps2_map_transition(Ps2Game *g, uint16_t y, uint16_t x)
{
    uint8_t ty = (uint8_t)(y >> 4), tx = (uint8_t)(x >> 4);
    uint8_t ty2 = (uint8_t)(ty + 2), tx2 = (uint8_t)(tx + 2);
    const uint8_t *p = &ps2_map_transitions[ps2_maps[g->map % PS2_MAP_COUNT].transitions];
    for (; *p != 0xFF; p += 6) {
        /* the exit tile must be inside [y, y+2] x [x, x+2] (byte compares) */
        if (ty > p[0] || ty2 < p[0] || tx > p[1] || tx2 < p[1]) continue;
        uint8_t type = p[2];
        if (type == 0) {                                     /* loc_6F1C: another map */
            if (g->map < MAP_ESPER_MANSION_B1 && p[3] >= MAP_ESPER_MANSION_B1) {
                /* entering a dungeon: remember the way out (Escapipe) */
                g->dungeon_map = g->map;
                g->dungeon_y = y & 0xFFF0;
                g->dungeon_x = x & 0xFFF0;
                g->encounter_rate_decreased = 0;
            }
            ps2_hook_sound(g, SFX_MAP_CHANGED);
            go(g, p + 3);
            return PS2_TRANS_MAP;
        }
        if (type == SCENE_ROLF_HOUSE && p[3] == 0x37 && g->chars[CHAR_ROLF].hp == 0) {
            ps2_run_event(g, 0x03);                         /* Interaction_type $303 */
            return PS2_TRANS_EVENT;
        }
        if (type == SCENE_ROLF_HOUSE && p[3] == 0x3E && !g->flags[FLAGS_EVENT + 0x02])
            return PS2_TRANS_BLOCKED;                       /* control tower closed */
        if (type == SCENE_ROLF_HOUSE && p[3] == 0x3E) {
            ps2_hook_sound(g, SFX_MAP_CHANGED);
            go(g, p + 3);
            return PS2_TRANS_MAP;
        }
        g->scene = type;                                    /* a building */
        g->portrait = p[3];
        g->scene_param[0] = p[4];                           /* $FFFFF764 */
        g->scene_param[1] = p[5];                           /* $FFFFF766 */
        g->game_mode = GAMEMODE_SCENE;
        g->map_y = y & 0xFFF0;
        g->map_x = x & 0xFFF0;
        return PS2_TRANS_SCENE;
    }
    /* walked off the edge of a town or dungeon floor */
    if (g->map < MAP_ESPER_MANSION_B1)
        return PS2_TRANS_NONE;
    ps2_hook_sound(g, SFX_MAP_CHANGED);
    go(g, ps2_overworld_exits[g->map - 4]);
    return PS2_TRANS_MAP;
}

bool ps2_random_encounter(Ps2Game *g, uint16_t y, uint16_t x)
{
    if (!g->encounter_step_flag) return false;
    /* only on whole tiles (the overworld scooter uses another alignment) */
    if (g->map == MAP_MOTA_OVERWORLD && g->jet_scooter) {
        if ((y & 0xF) || (x & 0xF)) return false;
    } else {
        if (((y + 8) & 0xF) || ((x + 8) & 0xF)) return false;
    }
    g->encounter_step_flag = 0;
    uint16_t group;
    if (g->map == MAP_MOTA_OVERWORLD) {
        unsigned base = ENC_MOTA;
        if (g->flags[FLAGS_EVENT + 0x27]) base += ENC_MOTA_AFTER;     /* after Climatrol */
        if (g->jet_scooter) base += ENC_MOTA_SCOOTER;
        unsigned idx = ((y & 0x700u) >> 6) * 3 + ((x & 0xF00u) >> 8);  /* 12 per row */
        group = ps2_encounter_maps[(base + idx) % 448];
        g->encounter_step_counter++;
        if (!g->jet_scooter) g->encounter_step_counter++;
        if (!g->encounter_rate_decreased) g->encounter_step_counter += 2;
    } else if (g->map == MAP_DEZOLIS_SKURE) {
        unsigned idx = ((y & 0x700) >> 5) + ((x & 0x700) >> 8);
        group = ps2_encounter_maps[ENC_DEZO + idx % 64];
        g->encounter_step_counter += 2;
        if (!g->encounter_rate_decreased) g->encounter_step_counter += 2;
    } else {
        group = g->flags[FLAGS_EVENT + 0x27] ? g->formations_index[1] : g->formations_index[0];
        if (group == 0) return false;                       /* no enemies here */
        g->encounter_step_counter += 2;
    }
    g->encounter_step_counter &= 0xFF;
    uint32_t r = ps2_rng(g);
    if ((r & 0xFF) >= (uint16_t)(g->encounter_step_counter >> 3))
        return false;
    g->encounter_step_counter = 0;
    unsigned pick = (r >> 16) & 7;                          /* swap d0: the high word */
    g->battle.formation = ps2_encounter_groups[group % PS2_ENCOUNTER_GROUPS][pick];
    g->game_mode = GAMEMODE_BATTLE;
    return true;
}

bool ps2_damage_floor_step(Ps2Game *g)
{
    ps2_hook_sound(g, SFX_DANGEROUS_FLOOR);
    bool down = false;
    for (unsigned p = 0; p <= g->party_count_m1; p++) {
        unsigned id = g->party[p];
        Ps2Stats *c = ps2_char(g, id);
        if (c->hp == 0) continue;
        if (--c->hp == 0) { g->character_index = (uint16_t)id; down = true; }
    }
    return down;
}

/* ------------------------------------------------------------------------ */
/* Layouts and collision                                                    */
/* ------------------------------------------------------------------------ */

size_t ps2_decompress(const uint8_t *src, uint8_t *dst, size_t max)
{
    size_t n = 0;
    for (;;) {
        uint8_t reps = *src++;
        if (reps & 0x80) return n;                       /* bmi: end */
        uint8_t buf[32] = {0};
        uint32_t used = 0;
        for (unsigned r = 0; r < reps; r++) {
            uint8_t val = *src++;
            uint32_t mask = (uint32_t)src[0] << 24 | (uint32_t)src[1] << 16 | (uint32_t)src[2] << 8 | src[3];
            src += 4;
            used |= mask;
            for (unsigned i = 0; i < 32; i++)
                if (mask & (0x80000000u >> i)) buf[i] = val;
        }
        if (reps == 0 || used != 0xFFFFFFFFu)            /* the rest is stored as is */
            for (unsigned i = 0; i < 32; i++)
                if (!(used & (0x80000000u >> i))) buf[i] = *src++;
        for (unsigned i = 0; i < 32 && n < max; i++) dst[n++] = buf[i];
    }
}

static const uint8_t ladder_table[23][3] = {               /* asm: loc_718A */
    {0xFF,0x00,0x00}, {0xFF,0x0C,0x00}, {0xFF,0x00,0x10}, {0xFF,0x00,0x0B}, {0xFF,0x02,0x00},
    {0xFF,0x00,0x00}, {0xFF,0x01,0xFE}, {0xFF,0x03,0x0D}, {0x02,0x00,0x00}, {0x02,0x00,0x00},
    {0xFD,0x00,0x00}, {0xFD,0x00,0x00}, {0xFD,0x00,0xF3}, {0xFF,0xFE,0x10}, {0xFF,0x03,0xFD},
    {0x02,0x00,0x00}, {0x02,0x00,0x00}, {0xFD,0x00,0x00}, {0xFD,0x00,0x00}, {0xFD,0x00,0x00},
    {0xFF,0x00,0x00}, {0xFF,0x00,0x00}, {0xFF,0xF0,0x00},
};

uint8_t ps2_map_collision_at(const Ps2Game *g, int y, int x, bool use_bg,
                             uint8_t *block, unsigned *bit)
{
    int my = g->camera_max_y, mx = g->camera_max_x;
    if (y < 0) y += my; else if (my && y >= my) y -= my;    /* the map wraps */
    if (x < 0) x += mx; else if (mx && x >= mx) x -= mx;
    unsigned idx = ((unsigned)(y & 0xFE0) >> 5) * ((unsigned)mx >> 5) + ((unsigned)(x & 0xFE0) >> 5);
    const uint8_t *layout = use_bg ? g->layout_bg : g->layout_fg;
    uint8_t b = idx < sizeof g->layout_bg ? layout[idx] : 0;
    if (block) *block = b;
    if (bit) *bit = ((unsigned)(y >> 3) & 2) | ((unsigned)(x >> 4) & 1);
    return ps2_map_collision[g->collision_table][b];
}

Ps2MoveResult ps2_map_try_move(Ps2Game *g, uint16_t y, uint16_t x, int dy, int dx, bool facing_up)
{
    unsigned bit;
    int py = (int)y + dy, px = (int)x + dx;
    uint8_t c = ps2_map_collision_at(g, py, px, g->collide_bg, NULL, &bit);
    if (!(c & (1u << bit))) return PS2_MOVE_OK;
    if (g->map_type == 2 && !facing_up) return PS2_MOVE_BLOCKED;   /* town doors: walk up into them */
    if (c & (1u << (bit + 4))) {
        int my = g->camera_max_y, mx = g->camera_max_x;
        if (py < 0) py += my; else if (my && py >= my) py -= my;
        if (px < 0) px += mx; else if (mx && px >= mx) px -= mx;
        if (ps2_map_transition(g, (uint16_t)py, (uint16_t)px) != PS2_TRANS_NONE)
            return PS2_MOVE_EXIT;
    }
    return PS2_MOVE_BLOCKED;
}

bool ps2_map_step_tile_flag(Ps2Game *g, uint16_t y, uint16_t x, uint16_t *step_flag);
bool ps2_map_step_tile(Ps2Game *g, uint16_t y, uint16_t x)
{
    return ps2_map_step_tile_flag(g, y, x, NULL);
}

/* step_flag: the leader's $30, set when a step starts; a damage floor only
 * hurts while it is set (loc_7108). NULL = always. */
bool ps2_map_step_tile_flag(Ps2Game *g, uint16_t y, uint16_t x, uint16_t *step_flag)
{
    uint8_t block; unsigned bit;
    bool bg = g->map_type == 2 ? true : g->collide_bg;
    uint8_t c = ps2_map_collision_at(g, y, x, bg, &block, &bit);
    if (!(c & (1u << (bit + 4)))) return false;
    unsigned map = g->map, type = g->map_type;

    if (type == 2 && (block == 0x53 || block == 0x72)) {   /* the edge of a town */
        ps2_hook_sound(g, SFX_MAP_CHANGED);
        go(g, ps2_overworld_exits[map - 4]);
        return true;
    }
    if (type == 3) {
        if (block == 0x63) goto damage;
        if (block >= 0x50 && block <= 0x62) {
            if (map == MAP_CREVICE_B1) {
                g->map--; g->map_y = 0xC0; g->map_x = 0x60;
                g->screen_changed = 1;
                ps2_hook_sound(g, SFX_FELL_IN_HOLE);
                return true;
            }
            if (map == MAP_CREVICE_GROUND_F) {
                g->map--;
                g->map_y = 0x220; g->map_x = 0x2C0;
                if (y < 0x100) { g->map_y = 0xA0; g->map_x = 0x340; }
                g->screen_changed = 1;
                ps2_hook_sound(g, SFX_FELL_IN_HOLE);
                return true;
            }
        }
    }
    if (type == 5) {
        if (block == 0x1A || block == 0x46 || block == 0x77 || block == 0x78) goto damage;
        if (block == 0x3A) goto ladder;
    }
    if (type == 6) {
        if (block == 0x33) {                               /* loc_70D6: towards Mother Brain */
            if (y > 0x218 || g->flags[0x47] /* Event_flag_Mother_Brain $C747 */) return false;
            g->map_y = y & 0xFFF0;
            g->map_x = 0x210;
            g->screen_changed = 1;
            ps2_set_map_event(g, 0x0E00);
            return true;
        }
        if (block == 4) goto ladder;
    }
    return ps2_map_transition(g, y, x) != PS2_TRANS_NONE;

damage:
    if (step_flag) {
        if (!*step_flag) return false;
        *step_flag = 0;
    }
    if (ps2_damage_floor_step(g)) ps2_run_event(g, 0x30);
    return true;

ladder: {
        int k = (int)map - 0x4E;
        if (k < 0) k = 0;
        const uint8_t *t = ladder_table[k % 23];
        g->map = (uint16_t)(g->map + (int8_t)t[0]);
        g->map_y = (uint16_t)((y & 0xFFF0) + (int8_t)t[1] * 32);
        g->map_x = (uint16_t)((x & 0xFFF0) + (int8_t)t[2] * 32);
        g->screen_changed = 1;
        ps2_hook_sound(g, SFX_FELL_IN_HOLE);
        return true;
    }
}

/* ------------------------------------------------------------------------ */
/* Map objects                                                              */
/* ------------------------------------------------------------------------ */

static void put_object(Ps2Game *g, unsigned slot, uint16_t id, uint16_t typesub, uint16_t x, uint16_t y)
{
    if (slot >= PS2_MAP_OBJECTS) return;
    memset(&g->objects[slot], 0, sizeof g->objects[slot]);
    g->objects[slot].id = id;
    g->objects[slot].type = (uint8_t)(typesub >> 8);
    g->objects[slot].subtype = (uint8_t)typesub;
    g->objects[slot].x = x;
    g->objects[slot].y = y;
}

bool ps2_map_load_objects(Ps2Game *g)
{
    unsigned map = g->map;
    memset(g->objects, 0, sizeof g->objects);
    const uint8_t *p = ps2_map_object_data + 6u * ps2_map_object_lists[map % PS2_MAP_COUNT];
    unsigned slot = 0, n = 32;
#if PS2_BUGFIXES
    if (map == 0) {                                       /* keep slot 0 for the Jet Scooter */
        slot = 1; n = 31;
        p += 6;      /* and the bug-fixed ObjectData_MotaWorldMap drops its scooter record */
    }
#endif
    for (; n && (p[0] | p[1]); n--, p += 6, slot++) {
        uint16_t w = (uint16_t)(p[0] << 8 | p[1]);
        put_object(g, slot, (uint16_t)(((p[0] >> 2) & 0x3F) + 0x14), w & 0x3FF,
                   (uint16_t)(p[2] << 8 | p[3]), (uint16_t)(p[4] << 8 | p[5]));
    }
    if (map == 0 && g->flags[FLAGS_EVENT + 0x06] && !ps2_map_event_load(g))
        put_object(g, 0, OBJ_JET_SCOOTER, 0x0006, g->scooter_x, g->scooter_y);  /* event 6 */

    if (map <= MAP_RYUON)
        g->flags[FLAGS_TOWN + map] = (uint8_t)map;        /* the teleport station knows it */

    /* arriving in each town moves the story on (who waits at Rolf's house) */
    static const struct { uint8_t map, need; uint16_t sy, sx; } towns[] = {
        { MAP_PASEO, 0xFF, 0xF0, 0x450 }, { MAP_ARIMA, 1, 0xF0, 0x530 }, { MAP_OPUTA, 2, 0x1F0, 0x250 },
        { MAP_ZEMA, 4, 0x6B0, 0x4B0 }, { MAP_KUERI, 5, 0x5F0, 0xF0 }, { MAP_PIATA, 6, 0x6B0, 0x8D0 },
    };
    int park = -1;
    for (unsigned i = 0; i < 6; i++) {
        if (map != towns[i].map) continue;
        park = (int)i;
        if (g->party_join_next == towns[i].need) g->party_join_next++;
    }
    if (g->flags[FLAGS_EVENT + 0x06] == 2 && park >= 0) {  /* scooter waits outside town */
        g->scooter_y = towns[park].sy;
        g->scooter_x = towns[park].sx;
    }

    if (map == MAP_DARUM_TUBE && ps2_find_party_item(g, ITEM_TEIM) == 0) {
        ps2_remove_item(g, g->character_index, g->inventory_offset);
        ps2_start_cutscene(g, 2);                         /* Teim meets Darum */
        g->interaction_pending = true;                    /* then Interact_TeimDarum 2 */
        g->interaction_type = 0x302;
        ps2_hook_sound(g, 0x8F);
        return true;
    }
    if (map == MAP_ESPER_MANSION_F1) {
        if (!g->flags[FLAGS_CHESTS + CHEST_PRISM])
            put_object(g, slot, OBJ_DEZO_TREASURE_CHEST, 0x200 | CHEST_PRISM, 0xD8, 0xF8);
        if (!g->flags[FLAGS_CHESTS + CHEST_NEI_SWORD])
            put_object(g, slot, OBJ_DEZO_TREASURE_CHEST, 0x200 | CHEST_NEI_SWORD, 0xD8, 0xF8);
    }
    if (map == MAP_NOAH_GROUND_F && !g->flags[0x45])      /* Event_flag_Dark_Force $C745 */
        put_object(g, slot, OBJ_DEZO_TREASURE_CHEST, 0x0035, 0x210, 0xD8);  /* the Dark Force event */
    return false;
}

static const int8_t hitboxes[14][4] = {                 /* asm: loc_7278 (dx, w, dy, h) */
    {-8,0x0F,-24,0x0F}, {-8,0x0F,8,0x0F}, {-24,0x0F,-8,0x0F}, {8,0x0F,-8,0x0F},
    {-8,0x0F,-8,0x0F}, {-16,0x1F,-16,0x1F}, {-16,0x1F,-8,8}, {-16,0x1F,0,0x0F},
    {-8,0x3F,-48,0x5F}, {-32,0x3F,-64,0x3F}, {-88,-80,-24,0x28}, {-32,0x38,-8,0x10},
    {-16,0x1F,-8,7}, {-16,0x1F,-8,0x0F},
};

Ps2Facing ps2_map_facing(const Ps2Game *g, uint16_t y, uint16_t x, unsigned dir)
{
    Ps2Facing f = {0};
    const int8_t *a = hitboxes[dir & 3];
    int x0 = (int16_t)x + a[0], x1 = x0 + (uint8_t)a[1];
    int y0 = (int16_t)y + a[2], y1 = y0 + (uint8_t)a[3];
    for (unsigned i = 0; i < PS2_MAP_OBJECTS; i++) {
        const Ps2MapObj *o = &g->objects[i];
        if (!o->id) continue;
        unsigned hb = o->id - 1 < 69 ? ps2_object_hitbox[o->id - 1] : 4;
        if (hb == 0 || hb >= 14) continue;
        const int8_t *t = hitboxes[hb];
        int ox = (int16_t)o->x + t[0];
        if ((uint16_t)ox > (uint16_t)x1) continue;        /* unsigned compares, as in the ROM */
        if ((uint16_t)(ox + (uint8_t)t[1]) < (uint16_t)x0) continue;
        int oy = (int16_t)o->y + t[2];
        if ((uint16_t)oy > (uint16_t)y1) continue;
        if ((uint16_t)(oy + (uint8_t)t[3]) < (uint16_t)y0) continue;
        f.present = true;
        f.type = o->type;
        f.subtype = o->subtype;
        break;
    }
    f.obj_x = g->objects[0].x;
    f.obj_y = g->objects[0].y;
    return f;
}
