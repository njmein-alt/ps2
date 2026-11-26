/* api.c - host-facing accessors (include/ps2_api.h) */
#include <stdlib.h>
#include <string.h>
#include "ps2_api.h"
#include "ps2_save.h"
#include "ps2_map.h"

int32_t ps2_api_version(void) { return PS2_API_VERSION; }

Ps2Game *ps2_create(uint32_t rng_seed)
{
    Ps2Game *g = calloc(1, sizeof *g);
    if (!g) return NULL;
    g->rng_seed = rng_seed;
    ps2_new_game(g);
    return g;
}

void ps2_destroy(Ps2Game *g) { free(g); }

static void stats_info(const Ps2Stats *c, Ps2CharInfo *o)
{
    memset(o, 0, sizeof *o);
    o->status = c->status; o->paralyze = c->paralyze;
    o->hp = c->hp; o->max_hp = c->max_hp; o->tp = c->tp; o->max_tp = c->max_tp;
    o->level = c->level; o->exp = (int32_t)c->exp;
    o->strength = c->strength; o->mental = c->mental; o->agility = c->agility;
    o->luck = c->luck; o->dexterity = c->dexterity; o->attack = c->attack;
    o->attack_mod = c->attack_mod; o->defense = c->defense;
    for (int i = 0; i < EQ_COUNT; i++) o->equip[i] = c->equip[i];
    o->battle_techs = c->battle_techs; o->map_techs = c->map_techs; o->item_count = c->item_count;
    for (int i = 0; i < PS2_MAX_ITEMS; i++) o->items[i] = c->items[i];
}

void ps2_get_char(const Ps2Game *g, int32_t id, Ps2CharInfo *out)
{
    stats_info(&g->chars[id & 7], out);
    memcpy(out->name, g->names[id & 7], PS2_NAME_LEN);
}
void ps2_get_enemy(const Ps2Game *g, int32_t slot, Ps2CharInfo *out) { stats_info(&g->battle.enemies[slot & 15], out); }
void ps2_set_char_hp_tp(Ps2Game *g, int32_t id, int32_t hp, int32_t tp)
{
    g->chars[id & 7].hp = (uint16_t)hp; g->chars[id & 7].tp = (uint16_t)tp;
}

int32_t ps2_get_party_count(const Ps2Game *g) { return g->party_count_m1 + 1; }
int32_t ps2_get_party_member(const Ps2Game *g, int32_t i) { return g->party[i & 7]; }
int32_t ps2_get_money(const Ps2Game *g) { return (int32_t)g->money; }
void    ps2_set_money(Ps2Game *g, int32_t m) { g->money = (uint32_t)m; }
int32_t ps2_get_game_mode(const Ps2Game *g) { return g->game_mode; }
void    ps2_set_game_mode(Ps2Game *g, int32_t m) { g->game_mode = (uint8_t)m; }
void ps2_get_position(const Ps2Game *g, int32_t *map, int32_t *y, int32_t *x)
{
    if (map) *map = g->map;
    if (y) *y = g->map_y;
    if (x) *x = g->map_x;
}
void ps2_set_position(Ps2Game *g, int32_t map, int32_t y, int32_t x)
{
    g->map = (uint16_t)map; g->map_y = (uint16_t)y; g->map_x = (uint16_t)x;
}
int32_t ps2_take_screen_changed(Ps2Game *g) { int32_t v = g->screen_changed; g->screen_changed = 0; return v != 0; }
int32_t ps2_take_cutscene(Ps2Game *g) { int32_t v = g->cutscene_started; g->cutscene_started = -1; return v; }
int32_t ps2_get_scene(const Ps2Game *g, int32_t *portrait, int32_t *p0, int32_t *p1)
{
    if (portrait) *portrait = g->portrait;
    if (p0) *p0 = g->scene_param[0];
    if (p1) *p1 = g->scene_param[1];
    return g->scene;
}
int32_t ps2_get_flag(const Ps2Game *g, int32_t i) { return g->flags[i & 0xFF]; }
void    ps2_set_flag(Ps2Game *g, int32_t i, int32_t v) { g->flags[i & 0xFF] = (uint8_t)v; }
int32_t ps2_get_jet_scooter(const Ps2Game *g, int32_t *y, int32_t *x)
{
    if (y) *y = g->scooter_y;
    if (x) *x = g->scooter_x;
    return g->jet_scooter;
}
void ps2_set_jet_scooter(Ps2Game *g, int32_t on) { g->jet_scooter = (uint16_t)(on != 0); }

void ps2_get_text_context(const Ps2Game *g, Ps2TextContext *o)
{
    o->character = g->character_index;
    o->character2 = g->character_index_2;
    o->enemy = g->battle.enemy_index;
    o->item = g->item_index;
    o->technique = g->battle.technique;
    o->value = (int32_t)g->meseta_value;
}

int32_t ps2_battle_formation(const Ps2Game *g) { return g->battle.formation; }
int32_t ps2_battle_enemy_present(const Ps2Game *g, int32_t s) { return g->battle.fighter[8 + (s & 7)].obj_id != 0; }
int32_t ps2_battle_enemy_group(const Ps2Game *g, int32_t s) { return g->battle.fighter[8 + (s & 7)].fighter_id; }
void ps2_battle_group_info(const Ps2Game *g, int32_t grp, int32_t *id, int32_t *alive)
{
    if (id) *id = g->battle.enemy_id[grp & 1];
    if (alive) *alive = g->battle.enemy_num[grp & 1] + 1;
}
int32_t ps2_battle_group2_start(const Ps2Game *g) { return g->battle.group2_start; }
int32_t ps2_battle_shown_damage(const Ps2Game *g, int32_t grp) { return g->battle.enemy_damage[grp & 1]; }
void ps2_battle_get_command(const Ps2Game *g, int32_t ch, int32_t *cmd, int32_t *arg, int32_t *target)
{
    const Ps2BattleCmd *c = &g->battle.cmd[ch & 7];
    if (cmd) *cmd = c->command;
    if (arg) *arg = c->arg;
    if (target) *target = c->target;
}

int32_t ps2_get_map_object(const Ps2Game *g, int32_t s, int32_t *id, int32_t *type,
                           int32_t *sub, int32_t *x, int32_t *y)
{
    const Ps2MapObj *o = &g->objects[s & 31];
    if (id) *id = o->id;
    if (type) *type = o->type;
    if (sub) *sub = o->subtype;
    if (x) *x = o->x;
    if (y) *y = o->y;
    return o->id != 0;
}
void ps2_set_map_object_pos(Ps2Game *g, int32_t s, int32_t x, int32_t y)
{
    g->objects[s & 31].x = (uint16_t)x; g->objects[s & 31].y = (uint16_t)y;
}

const char *ps2_item_name(int32_t i)  { return ps2_items[i & 0x7F].name; }
const char *ps2_tech_name(int32_t t)  { return ps2_techs[t & 63].name; }
const char *ps2_enemy_name(int32_t e) { return (e > 0 && e < PS2_ENEMY_COUNT) ? ps2_enemies[e].name : ""; }
int32_t     ps2_item_price(int32_t i) { return ps2_items[i & 0x7F].price; }

void    ps2_save_to(const Ps2Game *g, uint8_t *buf) { ps2_save_image(g, buf); }
int32_t ps2_load_from(Ps2Game *g, const uint8_t *buf) { return ps2_load_image(g, buf); }

void ps2_map_facing_get(const Ps2Game *g, int32_t y, int32_t x, int32_t dir, Ps2Facing *out)
{
    *out = ps2_map_facing(g, (uint16_t)y, (uint16_t)x, (unsigned)dir);
}

/* ------------------------------------------------------------------------ */
/* The map, frame by frame                                                  */
/* ------------------------------------------------------------------------ */

int32_t ps2_get_actor(const Ps2Game *g, int32_t slot, Ps2ActorInfo *out)
{
    memset(out, 0, sizeof *out);
    const Ps2MapObj *o = ps2_actor((Ps2Game *)g, (unsigned)slot);
    if (!o || !o->id) return 0;
    out->id = o->id;
    out->x = o->x; out->y = o->y;
    out->screen_x = o->sprite_x; out->screen_y = o->sprite_y;
    out->frame = o->frame; out->facing = o->facing;
    out->flags = ((o->render & 2) ? PS2_ACTOR_HIDDEN : 0) | ((o->render & 0x80) ? PS2_ACTOR_ON_SCREEN : 0) |
                 ((o->x_step || o->y_step) ? PS2_ACTOR_MOVING : 0) | (o->frozen ? PS2_ACTOR_FROZEN : 0);
    out->type = o->type; out->subtype = o->subtype;
    return 1;
}

void ps2_get_camera(const Ps2Game *g, int32_t *x, int32_t *y, int32_t *w, int32_t *h)
{
    if (x) *x = g->camera_x;
    if (y) *y = g->camera_y;
    if (w) *w = g->camera_max_x;
    if (h) *h = g->camera_max_y;
}

void ps2_get_screen_shake(const Ps2Game *g, int32_t *out4)
{
    for (int i = 0; i < 4; i++) out4[i] = g->shake[i];
}

void ps2_get_leader_facing(Ps2Game *g, Ps2Facing *out)
{
    memset(out, 0, sizeof *out);
    const Ps2MapObj *L = &g->party_objs[0];
    uint16_t saved = g->d6;
    Ps2MapObj *t = ps2_motion_target(g, 0, L->facing ? (uint16_t)(L->facing / 3) : 0);
    g->d6 = saved;
    if (t) { out->present = true; out->type = t->type; out->subtype = t->subtype; }
    out->obj_x = g->objects[0].x;                       /* see Ps2Facing */
    out->obj_y = g->objects[0].y;
}

int32_t ps2_get_tile_flags(const Ps2Game *g, int32_t y, int32_t x)
{
    uint8_t block;
    unsigned bit;
    uint8_t c = ps2_map_collision_at(g, y, x, g->collide_bg, &block, &bit);
    int32_t f = (int32_t)(((c >> bit) & 1) | (((c >> (bit + 4)) & 1) << 1) | ((unsigned)block << 8));
    if (g->map_type == 2 && !g->collide_bg) {          /* towns: exits are in the BG layout (loc_6F56) */
        uint8_t b2;
        c = ps2_map_collision_at(g, y, x, true, &b2, &bit);
        f |= (int32_t)(((c >> (bit + 4)) & 1) << 1);
    }
    return f;
}
