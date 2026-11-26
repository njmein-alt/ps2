/*
 * motion.c - the map frame by frame: party, townspeople, Jet Scooter,
 * doors, camera, cutscene scripts and the per-frame map events.
 *
 * asm: GameMode_Map, GameMode_MapLoop, RunObjects/RunObject (logic part),
 * Obj_MapCharacter, Obj_FollowingCharacter, Obj_MotaMan & co., Obj_Dezolian,
 * Obj_Motavian, Obj_MuskCat, Obj_JetScooter, Obj_Door, Obj_BreakableDoor,
 * the treasure chests, Obj_Move, Map_ChkTargetInteract, loc_8BBA (camera),
 * Map_CheckInteractions / Map_Interact, Map_EventLoad, Map_EventRun.
 *
 * Fidelity notes
 * - The RNG is called exactly where the townspeople call UpdateRNGSeed, in
 *   object slot order, so a frame-by-frame replay stays in step with the ROM.
 * - Map_ChkTargetInteract compares screen positions (sprite_x/y, which
 *   include the camera) and only sees objects that were drawn last frame,
 *   so the camera is simulated too. Sprite-table overflow is not.
 * - Dezolians probe diagonally with whatever register d6 holds. d6 is
 *   carried between the routines here; at the start of a frame (after
 *   BuildSprites and the window code, which are not emulated) it is taken
 *   to be 4.
 * - Interactions run synchronously (ps2_interact). An NPC that is talked to
 *   stays frozen until a frame arrives with ui_busy == 0. Cutscene walking
 *   that the original interleaves with an event's text plays after it.
 */
#include <string.h>
#include "ps2.h"
#include "ps2_motion.h"
#include "ps2_map.h"
#include "ps2_interact.h"

bool ps2_map_step_tile_flag(Ps2Game *g, uint16_t y, uint16_t x, uint16_t *step_flag);

static const uint8_t walk_frames[4]  = { 0, 1, 0, 2 };   /* Map_SpriteMappingsArray  */
static const uint8_t walk_frames2[4] = { 0, 1, 0, 1 };   /* Map_SpriteMappingsArray2 */
static const uint8_t walk_frames3[4] = { 0, 1, 2, 0 };   /* Map_SpriteMappingsArray3 */

/* initial facing_dir of the townspeople: "move.w mappings(a0),facing_dir(a0)"
 * reads the high word of their sprite mappings address ($0005xxxx) */
#if PS2_BUGFIXES
#define NPC_START_FACING 3
#else
#define NPC_START_FACING 5
#endif

Ps2MapObj *ps2_actor(Ps2Game *g, unsigned slot)
{
    if (slot < 16) return &g->party_objs[slot];
    if (slot < PS2_ACTORS) return &g->objects[slot - 16];
    return NULL;
}

static unsigned slot_of(Ps2Game *g, const Ps2MapObj *o)
{
    if (o >= g->party_objs && o < g->party_objs + 16) return (unsigned)(o - g->party_objs);
    return 16u + (unsigned)(o - g->objects);
}

static const uint8_t *box_row(uint16_t n)
{
    int k = (int16_t)n + 1;                     /* row -1 is index 0 */
    if (k < 0 || k >= PS2_INTERACT_BOX_ROWS) k = 1;
    return ps2_interact_boxes[k];
}

/* ------------------------------------------------------------------------ */
/* Collision                                                                */
/* ------------------------------------------------------------------------ */

/* asm: Map_ChkTargetInteract. The probe box row is d6; party objects test
 * the 32 map objects, map objects test all 48 slots. */
Ps2MapObj *ps2_motion_target(Ps2Game *g, unsigned self, uint16_t d6)
{
    Ps2MapObj *me = ps2_actor(g, self);
    const uint8_t *t = box_row(d6);
    uint16_t x0 = (uint16_t)((int8_t)t[0] + me->sprite_x), x1 = (uint16_t)(x0 + t[1]);
    uint16_t y0 = (uint16_t)((int8_t)t[2] + me->sprite_y), y1 = (uint16_t)(y0 + t[3]);
    unsigned first = self >= 16 ? 0 : 16, n = self >= 16 ? 48 : 32;
    for (unsigned k = 0; k < n; k++) {
        Ps2MapObj *o = ps2_actor(g, first + k);
        if (!o->id || !(o->render & 0x80) || !o->hitbox) continue;
        const uint8_t *h = box_row(o->hitbox);
        uint16_t a = (uint16_t)((int8_t)h[0] + o->sprite_x);
        if (a > x1) continue;
        if ((uint16_t)(a + h[1]) < x0) continue;
        uint16_t b = (uint16_t)((int8_t)h[2] + o->sprite_y);
        if (b > y1) continue;
        if ((uint16_t)(b + h[3]) < y0) continue;
        g->d6 = (uint16_t)(n - 1 - k);          /* dbf counter where it stopped */
        return o;
    }
    g->d6 = 0xFFFF;
    return NULL;
}

static bool solid(Ps2Game *g, const Ps2MapObj *o, int dy, int dx)
{
    unsigned bit;
    uint8_t c = ps2_map_collision_at(g, (int16_t)o->y + dy, (int16_t)o->x + dx, g->collide_bg, NULL, &bit);
    return (c >> bit) & 1;
}

/* asm: Obj_Move. Returns true when blocked; *hit = object in the way. */
static bool obj_move(Ps2Game *g, Ps2MapObj *o, int dy, int dx, uint16_t d6, Ps2MapObj **hit)
{
    if (hit) *hit = NULL;
    g->d6 = d6;
    unsigned self = slot_of(g, o);
    if (self < 16) {
        Ps2MoveResult r = ps2_map_try_move(g, o->y, o->x, dy, dx, d6 == 0);
        if (r != PS2_MOVE_OK) return true;
    } else if (solid(g, o, dy, dx)) {
        return true;
    }
    Ps2MapObj *t = ps2_motion_target(g, self, d6);
    if (hit) *hit = t;
    return t != NULL;
}

/* asm: JetScooter_ChkCanMove */
static bool scooter_blocked(Ps2Game *g, const Ps2MapObj *o, int dy, int dx)
{
    unsigned bit;
    int py = (int16_t)o->y + dy, px = (int16_t)o->x + dx;
    uint8_t c = ps2_map_collision_at(g, py, px, g->collide_bg, NULL, &bit);
    if (!((c >> bit) & 1)) return false;
    if ((c >> (bit + 4)) & 1) {
        int my = g->camera_max_y, mx = g->camera_max_x;
        if (py < 0) py += my; else if (my && py >= my) py -= my;
        if (px < 0) px += mx; else if (mx && px >= mx) px -= mx;
        ps2_map_transition(g, (uint16_t)py, (uint16_t)px);
    }
    return true;
}

/* ------------------------------------------------------------------------ */
/* Camera (asm: loc_8BBA, BG plane - the FG plane is only drawn)            */
/* ------------------------------------------------------------------------ */

static uint16_t cam_step(uint16_t cam, int16_t step, uint16_t max, uint16_t view, bool clamp)
{
    uint16_t v = (uint16_t)(cam + step);
    if (step < 0) {
        if (cam + (uint16_t)step > 0xFFFF) return v;         /* carry: no underflow */
        return clamp ? 0 : (uint16_t)(v + max);
    }
    uint16_t lim = clamp ? (uint16_t)(max - view) : max;
    if (v < lim) return v;
    return clamp ? lim : (uint16_t)(v - lim);
}

static void camera_update(Ps2Game *g)
{
    if (g->screen_changed) return;
    bool clamp = g->scroll_mode != 0;
    if (g->camera_step_y)
        g->camera_y = cam_step(g->camera_y, g->camera_step_y, g->camera_max_y, 0xE0, clamp);
    if (g->camera_step_x)
        g->camera_x = cam_step(g->camera_x, g->camera_step_x, g->camera_max_x, 0x140, clamp);
}

/* asm: Map_LoadData, the camera part */
static void camera_init(Ps2Game *g)
{
    bool clamp = g->scroll_mode != 0;
    uint16_t d0 = (uint16_t)(g->map_x - 0xA0), d1 = (uint16_t)(g->camera_max_x - 0x140);
    if (g->map_x < 0xA0) d0 = clamp ? 0 : (uint16_t)(d0 + g->camera_max_x);
    if (d0 >= d1 && clamp) d0 = d1;
    g->camera_x = d0;
    d0 = (uint16_t)(g->map_y - 0x80); d1 = (uint16_t)(g->camera_max_y - 0xE0);
    if (g->map_y < 0x80) d0 = clamp ? 0 : (uint16_t)(d0 + g->camera_max_y);
    if (d0 >= d1 && clamp) d0 = d1;
    g->camera_y = d0;
    g->camera_step_x = g->camera_step_y = 0;
}

/* ------------------------------------------------------------------------ */
/* RunObject: after the routine                                             */
/* ------------------------------------------------------------------------ */

static void post_object(Ps2Game *g, Ps2MapObj *o)
{
    if (o->render & 1) { memset(o, 0, sizeof *o); return; }   /* Obj_Delete */
    o->render &= 0x7F;
    uint16_t v = (uint16_t)(o->x + o->x_step);
    if (v & 0x8000) v = (uint16_t)(v + g->camera_max_x);
    else if (!(o->render & 0x10) && v >= g->camera_max_x) v = (uint16_t)(v - g->camera_max_x);
    o->x = v;
    v = (uint16_t)(o->y + o->y_step);
    if (v & 0x8000) v = (uint16_t)(v + g->camera_max_y);
    else if (!(o->render & 0x10) && v >= g->camera_max_y) v = (uint16_t)(v - g->camera_max_y);
    o->y = v;

    /* screen position (the original's non-bugfix version for both builds) */
    uint16_t s = o->x;
    if (!(o->render & 0x10)) {
        if (s < g->camera_x) s = (uint16_t)(s - g->camera_x + g->camera_max_x);
        else s = (uint16_t)(s - g->camera_x);
        s = (uint16_t)(s + 0x80);
    }
    if (s <= 0x40 || s >= 0x1E0) return;
    o->sprite_x = s;
    s = o->y;
    if (!(o->render & 0x10)) {
        if (s < g->camera_y) s = (uint16_t)(s - g->camera_y + g->camera_max_y);
        else s = (uint16_t)(s - g->camera_y);
        s = (uint16_t)(s + 0x80);
    }
    if (s <= 0x40 || (s & 0x8000) || s >= 0x180) return;
    o->sprite_y = s;
    if (!(o->render & 2)) o->render |= 0x80;             /* in the sprite table */
}

static void walk_anim(Ps2MapObj *o, const uint8_t *frames, int16_t delay)
{
    if (--o->anim_timer >= 0) return;
    o->anim_timer = delay;
    unsigned d0 = o->anim;
    o->anim = (uint16_t)((o->anim + 1) & 3);
    o->frame = (uint16_t)(frames[d0 & 3] + o->facing);
}

/* ------------------------------------------------------------------------ */
/* The party                                                                */
/* ------------------------------------------------------------------------ */

static bool riding(const Ps2Game *g) { return g->map == MAP_MOTA_OVERWORLD && g->jet_scooter; }

/* asm: MapCharacter_Main, from loc_390E on */
static int leader_moving(Ps2Game *g, Ps2MapObj *o)
{
    g->pos_table[(g->pos_index >> 2) & 63][0] = o->x;
    g->pos_table[(g->pos_index >> 2) & 63][1] = o->y;
    g->pos_index = (uint16_t)((g->pos_index + 4) & 0xFF);
    if (--o->anim_timer < 0) {
        o->anim_timer = 7;
        unsigned d0 = o->anim;
        o->anim = (uint16_t)((o->anim + 1) & 3);
        o->frame = (uint16_t)(walk_frames[d0 & 3] + o->facing);
    }
    g->camera_step_x = g->camera_step_y = 0;
    uint8_t cj = g->cutscene_joypad;
    if ((cj & 0x10) || (o->sprite_y <= 0xC8 && o->facing == 0)) g->camera_step_y = -1;
    if (o->sprite_y >= 0x118 && o->facing == 3) g->camera_step_y = 1;
    if ((cj & 0x40) || (o->sprite_x <= 0xD8 && o->facing == 6)) g->camera_step_x = -1;
    if (o->sprite_x >= 0x168 && o->facing == 9) g->camera_step_x = 1;
    camera_update(g);
    return 0;
}

static int leader(Ps2Game *g, bool ui_busy)
{
    Ps2MapObj *o = &g->party_objs[0];
    if (riding(g)) { o->render = 2; return 0; }
    if (o->routine == 0) {                                 /* MapCharacter_Init */
        o->x = (uint16_t)(o->x + 8);
        o->y = (uint16_t)(o->y + 8);
        o->facing = o->frame;
        o->hitbox = 4;
        o->routine = 1;
        for (unsigned k = 0; k < 64; k++) { g->pos_table[k][0] = o->x; g->pos_table[k][1] = o->y; }
        return 0;
    }
    if (o->timer) { o->timer--; return leader_moving(g, o); }

    if (ps2_map_event_load(g) || ui_busy) {               /* loc_39D0 */
        o->frame = o->facing;
        o->x_step = o->y_step = 0;
        return 0;
    }
    uint8_t cj = 0;
    if (g->cutscene_flag) {
        const uint8_t *s = ps2_cutscene_data + ps2_cutscene_offsets[g->cutscene_index % PS2_CUTSCENE_COUNT];
        uint8_t b = s[g->cutscene_frame];
        if (b & 0x80) {
            if (b == 0xFF) {                               /* into a scene */
                g->game_mode = GAMEMODE_SCENE;
                g->map_y = o->y & 0xFFF0;
                g->map_x = o->x & 0xFFF0;
                g->joy_held = g->joy_pressed = 0;
                g->cutscene_flag = 0;   /* the scene loader clears it in the ROM */
                return PS2_FRAME_MODE | PS2_FRAME_CUTSCENE_END;
            }
            if (b == 0xFE) { g->cutscene_flag = 0; return PS2_FRAME_CUTSCENE_END; }
            if (b == 0xFD) {                               /* a door opens */
                ps2_hook_sound(g, SFX_DOOR_OPEN);
                g->objects[0].routine = 2;
                g->cutscene_flag = 0;
                return PS2_FRAME_CUTSCENE_END;
            }
            return 0;
        }
#if PS2_BUGFIXES
        g->joy_held = (uint8_t)((g->joy_held & 0x80) | (b & 0x0F));
#else
        g->joy_held = (uint8_t)(b & 0x0F);
#endif
        g->joy_pressed = 0;
        g->cutscene_frame++;
        cj = b;
    }
    g->cutscene_joypad = cj;
    ps2_map_step_tile_flag(g, o->y, o->x, &o->step_flag);  /* loc_6F56 */
    o->x_step = o->y_step = 0;
    uint8_t held = g->joy_held;
    Ps2MapObj *hit;
    if (held & PS2_BTN_UP) {
        o->facing = 0;
        if (!obj_move(g, o, -16, 0, 0, NULL)) { o->y_step = -1; goto start; }
    }
    if (held & PS2_BTN_DOWN) {
        o->facing = 3;
        if (!obj_move(g, o, 16, 0, 1, NULL)) { o->y_step = 1; goto start; }
    }
    if (held & PS2_BTN_LEFT) {
        o->facing = 6;
        if (!obj_move(g, o, 0, -16, 2, &hit)) { o->x_step = -1; goto start; }
        if (hit && hit->type == 3) {                       /* Teim / Darum: talk */
            g->joy_held = 0;
            g->joy_pressed = PS2_BTN_A;
            o->frame = o->facing;
            return 0;
        }
    }
    if (held & PS2_BTN_RIGHT) {
        o->facing = 9;
        if (!obj_move(g, o, 0, 16, 3, NULL)) { o->x_step = 1; goto start; }
    }
    o->frame = o->facing;
    return 0;
start:
    o->timer = 15;
    g->encounter_step_flag = 1;
    o->step_flag = 1;
    leader_moving(g, o);
    return PS2_FRAME_STEP;
}

static void follower(Ps2Game *g, unsigned k)
{
    Ps2MapObj *o = &g->party_objs[k];
    if (riding(g)) { o->render = 2; return; }
    if (o->routine == 0) { o->hitbox = 4; o->routine = 1; }
    if (o->routine != 1) return;
    const Ps2MapObj *L = &g->party_objs[0];
    unsigned idx = (unsigned)(g->pos_index + L->frozen - 0x40u * k) & 0xFF;
    uint16_t nx = g->pos_table[idx >> 2][0], ny = g->pos_table[idx >> 2][1];
    uint16_t d2 = 3;
    bool moved = true;
    if (ny == o->y) {
        d2 = 9;
        if (nx == o->x) moved = false;
        else if (!(nx > o->x)) d2 = 6;
    } else if (!(ny > o->y)) {
        d2 = 0;
    }
    if (moved) o->facing = d2;
    o->x = nx; o->y = ny;
    if (L->x_step || L->y_step) {
        if (!L->timer) return;
#if PS2_BUGFIXES
        if (!moved) return;
#endif
        walk_anim(o, walk_frames, 7);
        return;
    }
    o->frame = o->facing;
}

/* ------------------------------------------------------------------------ */
/* Townspeople                                                              */
/* ------------------------------------------------------------------------ */

typedef enum { AI_VERTICAL, AI_HORIZONTAL, AI_DEZOLIAN, AI_MOTAVIAN, AI_MUSKCAT, AI_NONE } Ai;

static Ai ai_of(uint16_t id)
{
    switch (id) {
    case OBJ_MOTA_MAN: case OBJ_MOTA_CHILD: case OBJ_MOTA_MAN2: case OBJ_MOTA_MAN3:
    case OBJ_MOTA_CHILD2:
        return AI_VERTICAL;
    case OBJ_MOTA_WOMAN: case OBJ_MOTA_OLD_MAN: case OBJ_MOTA_WOMAN2: case OBJ_MOTA_OLD_MAN2:
        return AI_HORIZONTAL;
    case OBJ_DEZOLIAN: return AI_DEZOLIAN;
    case OBJ_MOTAVIAN: return AI_MOTAVIAN;
    case OBJ_MUSK_CAT: return AI_MUSKCAT;
    default: return AI_NONE;
    }
}

static void npc_init(Ps2Game *g, Ps2MapObj *o, Ai ai)
{
    o->facing = NPC_START_FACING;
    o->hitbox = 4;
    o->routine = 1;
    switch (ai) {
    case AI_VERTICAL:
        o->timer = (o->id == OBJ_MOTA_CHILD || o->id == OBJ_MOTA_CHILD2) ? 8 : 0x20;
        o->range_y = 0;
        break;
    case AI_HORIZONTAL:
        o->timer = (o->id == OBJ_MOTA_OLD_MAN || o->id == OBJ_MOTA_OLD_MAN2) ? 0x28 : 0x20;
        o->range_x = 0;
        break;
    case AI_DEZOLIAN: o->timer = 0x28; o->range_x = o->range_y = 0; break;
    case AI_MOTAVIAN:
        o->timer = 0x30; o->range_x = o->range_y = 0;
        if ((((unsigned)o->type << 8 | o->subtype) == 0x186 || ((unsigned)o->type << 8 | o->subtype) == 0x187)
            && g->flags[FLAGS_EVENT + 0x06] == 2)
            o->render = 1;                                 /* gone once the scooter is fixed */
        break;
    case AI_MUSKCAT: o->timer = 0x30; o->range_x = o->range_y = 0; break;
    default: break;
    }
}

/* start a 16-frame step */
static void npc_go(Ps2MapObj *o, int dy, int dx, int16_t anim_delay)
{
    o->timer = 15;
    if (dy) o->y_step = (int16_t)dy; else o->x_step = (int16_t)dx;
    o->anim_timer = anim_delay;
    o->frame = o->facing;
    o->routine = 2;
}

static void npc_wait(Ps2MapObj *o, int16_t t) { o->frame = o->facing; o->timer = t; }

/* MotaMan_Main (up and down) */
static void ai_vertical(Ps2Game *g, Ps2MapObj *o)
{
    if (--o->timer >= 0) return;
    unsigned d5 = ps2_rng(g) & 0xF, f = o->facing;
    if (f != 3 && d5 == 0)   { o->facing = 0; goto wait; }
    if (f != 0 && d5 == 4)   { o->facing = 3; goto wait; }
    if (f != 9 && d5 == 8)   { o->facing = 6; goto wait; }
    if (f != 6 && d5 == 0xF) { o->facing = 9; goto wait; }
    if ((d5 == 1 || d5 == 5) && f != 3) {
        o->facing = 0;
        if (o->range_y == -5 || obj_move(g, o, -16, 0, 0, NULL)) goto wait;
        npc_go(o, -1, 0, 4); o->range_y--; return;
    }
    if ((d5 == 9 || d5 == 0xA) && f != 0) {
        o->facing = 3;
        if (o->range_y == 5 || obj_move(g, o, 16, 0, 1, NULL)) goto wait;
        npc_go(o, 1, 0, 4); o->range_y++; return;
    }
wait:
    npc_wait(o, 0x20);
}

/* loc_3DCA (left and right) */
static void ai_horizontal(Ps2Game *g, Ps2MapObj *o)
{
    if (--o->timer >= 0) return;
    unsigned d5 = ps2_rng(g) & 0xF, f = o->facing;
    if (f != 3 && d5 == 0)   { o->facing = 0; goto wait; }
    if (f != 0 && d5 == 4)   { o->facing = 3; goto wait; }
    if (f != 9 && d5 == 8)   { o->facing = 6; goto wait; }
    if (f != 6 && d5 == 0xF) { o->facing = 9; goto wait; }
    if ((d5 == 1 || d5 == 5) && f != 9) {
        o->facing = 6;
        if (o->range_x == -5 || obj_move(g, o, 0, -16, 2, NULL)) goto wait;
        npc_go(o, 0, -1, 4); o->range_x--; return;
    }
    if ((d5 == 9 || d5 == 0xA) && f != 6) {
        o->facing = 9;
        if (o->range_x == 5 || obj_move(g, o, 0, 16, 3, NULL)) goto wait;
        npc_go(o, 0, 1, 4); o->range_x++; return;
    }
wait:
    npc_wait(o, 0x20);
}

/* loc_402C */
static void ai_dezolian(Ps2Game *g, Ps2MapObj *o)
{
    if (--o->timer >= 0) return;
    unsigned d5 = ps2_rng(g) & 0xF, f = o->facing;
    if (f != 3 && d5 == 1) { o->facing = 0; goto wait; }
    if (f != 0 && d5 == 2) { o->facing = 3; goto wait; }
    if (f != 9 && d5 == 3) { o->facing = 6; goto wait; }
    if (f != 6 && d5 == 4) { o->facing = 9; goto wait; }
    if (d5 == 8 || d5 == 9) {
        if (f == 3) goto wait;
        o->facing = 0;
        if (o->range_y == -5 || solid(g, o, -32, 0) || obj_move(g, o, -16, 0, 0, NULL)) goto wait;
        npc_go(o, -1, 0, 4); o->range_y--; return;
    }
    if (d5 == 0xA || d5 == 0xB) {
        if (f == 0) goto wait;
        o->facing = 3;
        if (o->range_y == 5 || obj_move(g, o, 16, 0, 1, NULL)) goto wait;
        npc_go(o, 1, 0, 4); o->range_y++; return;
    }
    if (d5 == 0xC || d5 == 0xD) {
        if (f == 9) goto wait;
        if (obj_move(g, o, -16, -16, g->d6, NULL) || obj_move(g, o, 0, -16, 2, NULL)) goto wait;
        o->facing = 6;
        if (o->range_x == -5) goto wait;
        npc_go(o, 0, -1, 4); o->range_x--; return;
    }
    if (d5 == 0xE || d5 == 0) {
        if (f == 6) goto wait;
        if (obj_move(g, o, -16, 16, g->d6, NULL) || obj_move(g, o, 0, 16, 3, NULL)) goto wait;
        o->facing = 9;
        if (o->range_x == 5) goto wait;
        npc_go(o, 0, 1, 4); o->range_x++; return;
    }
wait:
    npc_wait(o, 0x28);
}

/* loc_42F8 */
static void ai_motavian(Ps2Game *g, Ps2MapObj *o)
{
    if (--o->timer >= 0) return;
    unsigned d5 = ps2_rng(g) & 0xF, f = o->facing;
    if (f != 0 && f != 1 && d5 == 1) { o->facing = 3; goto wait; }
    if (f != 3 && f != 4 && d5 == 3) { o->facing = 0; goto wait; }
    if (f != 9 && d5 == 5) { o->facing = 6; goto wait; }
    if (f != 6 && d5 == 7) { o->facing = 9; goto wait; }
    if (d5 == 0xA || d5 == 0xB) {
        if (f == 3 || f == 4) goto wait;
        o->facing = 1;
        if (o->range_y == -3 || obj_move(g, o, -16, 0, 0, NULL)) goto wait;
        npc_go(o, -1, 0, 3); o->range_y--; return;
    }
    if (d5 == 0xC || d5 == 0xD) {
        if (f == 0 || f == 1) goto wait;
        o->facing = 4;
        if (o->range_y == 3 || obj_move(g, o, 16, 0, 1, NULL)) goto wait;
        npc_go(o, 1, 0, 3); o->range_y++; return;
    }
    if (d5 == 8 || d5 == 9) {
        if (f == 9) goto wait;
        o->facing = 6;
        if (o->range_x == -5 || obj_move(g, o, 0, -16, 2, NULL)) goto wait;
        npc_go(o, 0, -1, 3); o->range_x--; return;
    }
    if (d5 == 0xE || d5 == 0xF) {
        if (f == 6) goto wait;
        o->facing = 9;
        if (o->range_x == 5 || obj_move(g, o, 0, 16, 3, NULL)) goto wait;
        npc_go(o, 0, 1, 3); o->range_x++; return;
    }
wait:
    npc_wait(o, 0x30);
}

/* loc_45A0 */
static void ai_muskcat(Ps2Game *g, Ps2MapObj *o)
{
    if (--o->timer >= 0) return;
    unsigned d5 = ps2_rng(g) & 0xF, f = o->facing;
    if (f != 0 && d5 == 3)      { o->facing = 3; goto wait; }
    if (f != 3 && d5 == 1)      { o->facing = 0; goto wait; }
    if (f != 0x10 && d5 == 5)   { o->facing = 0xC; goto wait; }
    if (f != 0xC && d5 == 7)    { o->facing = 0x10; goto wait; }
    if (f != 3 && d5 == 0xB) {
        if (o->range_y == -4 || obj_move(g, o, -16, 0, 0, NULL)) goto wait;
        o->facing = 0; npc_go(o, -1, 0, 5); o->range_y--; return;
    }
    if (f != 0 && d5 == 0xD) {
        if (o->range_y == 4 || obj_move(g, o, 16, 0, 1, NULL)) goto wait;
        o->facing = 3; npc_go(o, 1, 0, 5); o->range_y++; return;
    }
    if (f != 9 && d5 == 9) {
        if (o->range_x == -5 || obj_move(g, o, 0, -16, 2, NULL)) goto wait;
        o->facing = 0xD; npc_go(o, 0, -1, 5); o->range_x--; return;
    }
    if (f != 6 && d5 == 0xF) {
        if (o->range_x == 5 || obj_move(g, o, 0, 16, 3, NULL)) goto wait;
        o->facing = 0x11; npc_go(o, 0, 1, 5); o->range_x++; return;
    }
wait:
    npc_wait(o, 0x30);
}

/* the walking routine (MotaMan_Animate, loc_3EF4, loc_4234, loc_44F6, loc_475C) */
static void npc_walk(Ps2MapObj *o, Ai ai)
{
    static const int16_t wait[] = { 0x20, 0x20, 0x28, 0x30, 0x30 };
    if (--o->timer < 0) {
        switch (ai) {
        case AI_VERTICAL:   o->y_step = 0; break;      /* each kind clears only its axis */
        case AI_HORIZONTAL: o->x_step = 0; break;
        default:            o->x_step = o->y_step = 0; break;
        }
        o->timer = wait[ai];
        if (ai == AI_MUSKCAT && (o->facing == 0xD || o->facing == 0x11)) o->facing--;
        o->frame = o->facing;
        o->routine = 1;
        return;
    }
    switch (ai) {
    case AI_MOTAVIAN: walk_anim(o, walk_frames2, 3); break;
    case AI_MUSKCAT:  walk_anim(o, walk_frames3, 5); break;
    default:          walk_anim(o, walk_frames, 4); break;
    }
}

/* ------------------------------------------------------------------------ */
/* Jet Scooter, doors, chests, the rest                                     */
/* ------------------------------------------------------------------------ */

static void scooter_anim(Ps2MapObj *o)                   /* loc_4AF4 */
{
    unsigned d0 = o->anim;
    if (--o->anim_timer < 0) { o->anim_timer = 3; o->anim++; }
    o->frame = (uint16_t)((d0 & 1) + o->facing);
}

static int jet_scooter(Ps2Game *g, Ps2MapObj *o, bool ui_busy)
{
    if (o->frozen) return 0;
    if (o->routine == 0) {                                 /* ObjJetSctr_Init */
        o->render = 0;
        o->hitbox = 5;
        o->type = 0; o->subtype = 6;                       /* Event_JetScooter */
        o->timer = 0;
        if (!g->flags[FLAGS_EVENT + 0x06]) o->render = 1;
        if (g->jet_scooter) {
            g->collision_table = ps2_collision_scooter;
            o->routine = 1;
            o->hitbox = 0;
            ps2_hook_sound(g, 0xD8);
        }
        return 0;
    }
    int res = 0;
    if (o->timer) { o->timer--; goto camera; }
    if (ui_busy) { scooter_anim(o); o->x_step = o->y_step = 0; return 0; }
    o->x_step = o->y_step = 0;
    uint8_t held = g->joy_held;
    if (held & PS2_BTN_UP) {
        o->facing = 0;
        if (!scooter_blocked(g, o, -32, 0) && !scooter_blocked(g, o, -32, -16)) { o->y_step = -2; goto start; }
    }
    if (held & PS2_BTN_DOWN) {
        o->facing = 3;
        if (!scooter_blocked(g, o, 16, 0) && !scooter_blocked(g, o, 16, -16)) { o->y_step = 2; goto start; }
    }
    if (held & PS2_BTN_LEFT) {
        o->facing = 6;
        if (!scooter_blocked(g, o, 0, -32) && !scooter_blocked(g, o, -16, -32)) { o->x_step = -2; goto start; }
    }
    if (held & PS2_BTN_RIGHT) {
        o->facing = 9;
        if (!scooter_blocked(g, o, 0, 16) && !scooter_blocked(g, o, -16, 16)) { o->x_step = 2; goto start; }
    }
    o->frame = o->facing;
    goto copy;
start:
    o->timer = 7;
    g->encounter_step_flag = 1;
    res = PS2_FRAME_STEP;
camera:
    g->camera_step_x = g->camera_step_y = 0;
    if (o->sprite_y <= 0xE0 && o->facing == 0) g->camera_step_y = -2;
    if (o->sprite_y >= 0x100 && o->facing == 3) g->camera_step_y = 2;
    if (o->sprite_x <= 0x100 && o->facing == 6) g->camera_step_x = -2;
    if (o->sprite_x >= 0x140 && o->facing == 9) g->camera_step_x = 2;
    camera_update(g);
copy:
    g->party_objs[0].y = o->y;
    g->party_objs[0].x = o->x;
    g->party_objs[0].facing = o->facing;
    scooter_anim(o);
    return res;
}

bool ps2_motion_scooter_off(Ps2Game *g)
{
    static const int8_t off[4][2] = { { -32, 0 }, { 16, 0 }, { 0, -32 }, { 0, 16 } };  /* JetScooter_CharOffPosOffsets */
    Ps2MapObj *s = &g->objects[0], *L = &g->party_objs[0];
#if PS2_BUGFIXES
    L->y = s->y; L->x = s->x; L->facing = s->facing;
#endif
    unsigned d = (s->facing ? s->facing / 3u : 0u) & 3;
    L->y = (uint16_t)(L->y + off[d][0]);
    L->x = (uint16_t)(L->x + off[d][1]);
    g->collision_table = ps2_collision_walk_overworld;
    if (solid(g, s, off[d][0], off[d][1])) {
        g->collision_table = ps2_collision_scooter;
        return false;
    }
    /* loc_DA26 */
    g->scooter_y = s->y & 0xFFF0;
    g->scooter_x = s->x & 0xFFF0;
    g->jet_scooter = 0;
    for (unsigned k = 0; k <= g->party_count_m1 && k < 16; k++) {
        g->party_objs[k].routine = 0;
        g->party_objs[k].facing = L->facing;
        g->party_objs[k].render &= (uint8_t)~2;           /* (visible again) */
    }
    s->routine = 0;
    return true;
}

static void door(Ps2Game *g, Ps2MapObj *o, bool breakable)
{
    if (o->frozen) return;
    switch (o->routine) {
    case 0:
        o->render = 0;
        o->hitbox = 6;
        o->frame = 0;
        if (!breakable) o->anim_timer = 0xF;
        if (g->flags[FLAGS_EVENT + o->subtype]) { o->frame = breakable ? 3 : 2; o->routine = 3; }
        else o->routine = 1;
        break;
    case 2:
        if (breakable) {                                   /* loc_57C6: blow it open */
            for (unsigned k = 0; k < 16; k++) {
                if (g->objects[k].id) continue;
                memset(&g->objects[k], 0, sizeof g->objects[k]);
                g->objects[k].id = OBJ_DARUM_TEIM_EXPLOSION;
                g->objects[k].x = o->x;
                g->objects[k].y = o->y;
                o->frame = 3;
                o->routine = 3;
                break;
            }
            break;
        }
        if (--o->anim_timer >= 0) break;
        o->anim_timer = 0xF;
        if (++o->frame == 2) o->routine = 3;
        break;
    case 3:
        o->hitbox = 0;
        o->type = o->subtype = 0;
        break;
    default: break;
    }
}

static void chest(Ps2Game *g, Ps2MapObj *o)
{
    if (o->routine == 0) {
        o->render = 0;
        o->frame = 0;
        o->hitbox = o->id == OBJ_MOTA_TREASURE_CHEST ? 0xD : 4;
        o->routine = 1;
    }
    const uint8_t *f = g->flags + (o->type ? FLAGS_CHESTS : FLAGS_EVENT);
    if (f[o->subtype] & 0x7F) o->frame = 1;              /* open */
}

static void map_object(Ps2Game *g, Ps2MapObj *o, bool ui_busy, int *res)
{
    Ai ai = ai_of(o->id);
    if (ai != AI_NONE) {
        if (o->frozen) return;
        if (o->routine == 0) { npc_init(g, o, ai); return; }
        if (o->routine == 2) { npc_walk(o, ai); return; }
        switch (ai) {
        case AI_VERTICAL:   ai_vertical(g, o); break;
        case AI_HORIZONTAL: ai_horizontal(g, o); break;
        case AI_DEZOLIAN:   ai_dezolian(g, o); break;
        case AI_MOTAVIAN:   ai_motavian(g, o); break;
        case AI_MUSKCAT:    ai_muskcat(g, o); break;
        default: break;
        }
        return;
    }
    switch (o->id) {
    case OBJ_JET_SCOOTER: *res |= jet_scooter(g, o, ui_busy); return;
    case OBJ_DOOR: door(g, o, false); return;
    case OBJ_BREAKABLE_DOOR: door(g, o, true); return;
    case OBJ_DEZO_TREASURE_CHEST: case OBJ_MOTA_TREASURE_CHEST: chest(g, o); return;
    default:
        /* other objects stand still here: only their interaction box */
        if (o->routine == 0) {
            o->hitbox = (o->id - 1u) < 69 ? ps2_object_hitbox[o->id - 1] : 4;
            o->routine = 1;
        }
        return;
    }
}

/* asm: RunObjects, the $E400-$EFFF slots */
static int run_objects(Ps2Game *g, bool ui_busy)
{
    int res = 0;
    g->d6 = 4;
    for (unsigned s = 0; s < PS2_ACTORS; s++) {
        Ps2MapObj *o = ps2_actor(g, s);
        if (!o->id) continue;
        if (o->id == OBJ_MAP_CHARACTER) res |= leader(g, ui_busy);
        else if (o->id == OBJ_FOLLOWING_CHARACTER) follower(g, s);
        else map_object(g, o, ui_busy, &res);
        post_object(g, o);
    }
    return res;
}

/* ------------------------------------------------------------------------ */
/* Map_EventLoad / Map_EventRun                                             */
/* ------------------------------------------------------------------------ */

static void pend(Ps2Game *g, uint16_t type)
{
    g->interaction_pending = true;
    g->interaction_type = type;
}

static void event_load(Ps2Game *g)
{
    Ps2MapObj *L = &g->party_objs[0];
    switch (ps2_map_event_load(g)) {
    case 0: return;
    case 0x01:                                             /* Nei dies */
        L->id = 0;
        pend(g, 0x26); ps2_set_map_event(g, 0x8200);
        ps2_hook_sound(g, MUSIC_POWER);
        g->current_sound = MUSIC_ADVANCED;
        return;
    case 0x02:                                             /* after Neifirst */
        L->id = 0;
        pend(g, 0x27); ps2_set_map_event(g, 0x8300);
        if (g->chars[CHAR_NEI].hp == 0) ps2_hook_sound(g, MUSIC_POWER);
        g->current_sound = MUSIC_ADVANCED;
        return;
    case 0x03:                                             /* Climatrol overflows */
        pend(g, 0x28); ps2_set_map_event(g, 0x0403);
        g->map = MAP_MOTA_OVERWORLD; g->map_y = 0x4A0; g->map_x = 0x490;
        g->current_sound = MUSIC_RESTORATION;
        return;
    case 0x04:
        L->id = 0;
        g->general_timer = 0x12C; ps2_set_map_event(g, 0x0501);
        g->map = MAP_CLIMATROL_F7; g->map_y = 0x1A0; g->map_x = 0x300;
        g->current_sound = MUSIC_ADVANCED;
        return;
    case 0x05:
        pend(g, 0x29); g->general_timer = 0x12C; ps2_set_map_event(g, 0x0602);
        g->map = MAP_MOTA_OVERWORLD; g->map_y = 0x4A0; g->map_x = 0x490;
        g->flags[FLAGS_EVENT + 0x25] = 1;                  /* Event_flag_Neifirst $C735 */
        g->current_sound = MUSIC_RESTORATION;
        return;
    case 0x06:
        L->id = 0;
        g->general_timer = 0x12C; ps2_set_map_event(g, 0x0704);
        g->event_map = MAP_CLIMATROL_F7; g->event_y = 0x1A0; g->event_x = 0x300;
        g->current_sound = MUSIC_ADVANCED;
        return;
    case 0x07:
        pend(g, 0x2A); ps2_set_map_event(g, 0);
        g->current_sound = MUSIC_PLEASURE;
        return;
    case 0x08: case 0x09: case 0x0D: return;
    case 0x0A: pend(g, 0x2D); ps2_set_map_event(g, 0); return;     /* Gaira */
    case 0x0B: L->id = 0; pend(g, 0x36); ps2_set_map_event(g, 0x8000); return;
    case 0x0C: pend(g, 0x31); return;
    case 0x0E:                                             /* Mother Brain */
        L->frame = 0;
        L->y = (uint16_t)(L->y + 0x10);
        memset(&g->objects[16], 0, 3 * sizeof g->objects[0]);
        g->objects[16].id = OBJ_MOTHER_BRAIN;
        g->objects[17].id = OBJ_EYE_BEAM; g->objects[17].x = 0x20C; g->objects[17].y = 0x1B1;
        g->objects[18].id = OBJ_EYE_BEAM; g->objects[18].x = 0x214; g->objects[18].y = 0x1B1;
        pend(g, 0x37);
        return;
    case 0x0F: pend(g, 0x38); return;
    case 0x10: pend(g, 0x3B); return;                      /* opening demo text */
    default: ps2_set_map_event(g, 0); return;
    }
}

static int timer_done(Ps2Game *g)                         /* loc_8240 / loc_824C */
{
    if (g->general_timer) { g->general_timer--; return 0; }
    g->flags[FLAGS_EVENT + 1] = 0;
    g->screen_changed = -1;
    return PS2_FRAME_MAP_CHANGED;
}

static int event_run(Ps2Game *g, bool ui_busy)
{
    bool busy = ui_busy || g->interaction_pending;
    uint32_t r;
    int res = 0;
    switch (ps2_map_event_run(g)) {
    case 0: return 0;
    case 1: return timer_done(g);
    case 2:                                                /* the ground shakes (loc_8226) */
        r = ps2_rng(g);
        g->shake[0] = (int16_t)(r & 7); g->shake[1] = (int16_t)((r >> 8) & 3);
        r = ps2_rng(g);
        g->shake[2] = (int16_t)(r & 7); g->shake[3] = (int16_t)((r >> 8) & 3);
        return timer_done(g);
    case 3:                                                /* shaking for good */
        r = ps2_rng(g);
        g->shake[0] = (int16_t)((r >> 16) & 1); g->shake[1] = (int16_t)(r & 1);
        r = ps2_rng(g);
        g->shake[2] = (int16_t)((r >> 16) & 1); g->shake[3] = (int16_t)(r & 1);
        return 0;
    case 4:
        res = timer_done(g);
        if (g->screen_changed) { g->map = g->event_map; g->map_y = g->event_y; g->map_x = g->event_x; }
        return res;
    case 5:                                                /* back to the dungeon entrance */
        if (ui_busy) return 0;
        g->map = g->dungeon_map; g->map_y = g->dungeon_y; g->map_x = g->dungeon_x;
        g->flags[FLAGS_EVENT + 1] = 0;
        g->screen_changed = -1;
        return PS2_FRAME_MAP_CHANGED;
    case 6:                                                /* Gaira falls */
        if (busy) return 0;
        if (g->general_timer) { g->general_timer--; return 0; }
        pend(g, 0x2E); ps2_set_map_event(g, 0);
        return 0;
    case 7: {                                              /* opening demo: pan the camera */
        if (g->interaction_pending) return 0;
        int16_t dy = 0, dx = 0;
        if (g->save_y != g->camera_y) dy = g->save_y > g->camera_y ? 1 : -1;
        if (g->save_x != g->camera_x) dx = g->save_x > g->camera_x ? 1 : -1;
        g->camera_step_y = dy; g->camera_step_x = dx;
        if (dy || dx) { camera_update(g); return 0; }
        pend(g, g->opening_text++);
        return 0;
    }
    case 8:                                                /* the four cards */
        if (ui_busy) return 0;
        if (g->flags[FLAGS_EVENT + 0x1C] == 1 && g->flags[FLAGS_EVENT + 0x1D] == 1 &&
            g->flags[FLAGS_EVENT + 0x1E] == 1 && g->flags[FLAGS_EVENT + 0x1F] == 1 &&
            g->flags[FLAGS_EVENT + 0x20] == 1 && g->flags[FLAGS_EVENT + 0x21] == 1 &&
            g->flags[FLAGS_EVENT + 0x22] == 1 && g->flags[FLAGS_EVENT + 0x23] == 1) {
            g->battle.formation = 0x101;                   /* Army Eye */
            g->game_mode = GAMEMODE_BATTLE;
            res = PS2_FRAME_BATTLE;
        }
        ps2_set_map_event(g, 0);
        return res;
    default: return 0;
    }
}

/* ------------------------------------------------------------------------ */
/* Map_CheckInteractions                                                    */
/* ------------------------------------------------------------------------ */

static int interact_result(Ps2Game *g, Ps2InteractResult r)
{
    int res = PS2_FRAME_INTERACTED;
    if (r == PS2_INTERACT_BATTLE || g->game_mode == GAMEMODE_BATTLE) res |= PS2_FRAME_BATTLE;
    else if (g->game_mode != GAMEMODE_MAP) res |= PS2_FRAME_MODE;
    if (g->screen_changed) res |= PS2_FRAME_MAP_CHANGED;
    return res;
}

static int check_interactions(Ps2Game *g, bool ui_busy)
{
    if (ui_busy) return 0;
    if (g->talking) {                                      /* loc_E53A */
        for (unsigned k = 0; k < 16; k++) g->objects[k].frozen = 0;
        g->talking = false;
    }
    if (g->interaction_pending) {
        if (g->cutscene_flag) return 0;  /* (the ROM runs both at once) */
        g->interaction_pending = false;
        return interact_result(g, ps2_run_interaction(g, g->interaction_type));
    }
    if (g->cutscene_flag || ps2_map_event_load(g)) return 0;
    if (!(g->joy_pressed & PS2_BTN_A)) return 0;

    /* Map_Interact */
    Ps2MapObj *L = &g->party_objs[0];
    uint16_t d6 = L->facing ? (uint16_t)(L->facing / 3) : 0;
    Ps2MapObj *t = ps2_motion_target(g, 0, d6);
    Ps2Facing f = { 0 };
    if (t) {
        if (t->y_step || t->x_step) { ps2_hook_sound(g, SFX_SELECTION); return 0; }
        if (t->type == 1) {                                /* a person turns to face you */
            static const uint8_t dirs[4] = { 3, 0, 9, 6 };
            t->frame = t->facing = dirs[d6 & 3];
            t->frozen = 0xFF;
            g->talking = true;
        }
        f.present = true;
        f.type = t->type;
        f.subtype = t->subtype;
    }
    return interact_result(g, ps2_interact(g, &f));
}

/* ------------------------------------------------------------------------ */
/* Entry points                                                             */
/* ------------------------------------------------------------------------ */

void ps2_map_begin(Ps2Game *g)
{
    g->screen_changed = 0;
#if PS2_BUGFIXES
    g->encounter_step_flag = 0;
#endif
    g->encounter_step_counter = 0;
    if (riding(g)) { g->scooter_y = g->map_y; g->scooter_x = g->map_x; }
    memset(g->party_objs, 0, sizeof g->party_objs);
    memset(g->objects, 0, sizeof g->objects);
    memset(g->shake, 0, sizeof g->shake);
    g->pos_index = 0;
    g->talking = false;
    Ps2MapObj *L = &g->party_objs[0];
    L->id = OBJ_MAP_CHARACTER;
    L->frame = 3;
    L->x = g->map_x;
    L->y = g->map_y;
    ps2_map_enter(g);
    camera_init(g);
    ps2_map_load_objects(g);
    event_load(g);
    if (L->id) {
        for (unsigned k = 1; k <= g->party_count_m1 && k < 16; k++)
            g->party_objs[k].id = OBJ_FOLLOWING_CHARACTER;
    }
    g->flags[FLAGS_EVENT] &= 0x7F;                          /* bclr #7,(Map_event_load) */
    g->joy_held = g->joy_pressed = 0;
    run_objects(g, false);
}

int32_t ps2_map_frame(Ps2Game *g, int32_t held, int32_t pressed, int32_t ui_busy_)
{
    bool ui_busy = ui_busy_ != 0;
    int res = 0;
    if (g->screen_changed) return PS2_FRAME_MAP_CHANGED;
    g->joy_held = (uint8_t)held;
    g->joy_pressed = (uint8_t)pressed;
    res |= run_objects(g, ui_busy);
    res |= check_interactions(g, ui_busy);
    if (g->game_mode == GAMEMODE_MAP && !g->screen_changed) res |= event_run(g, ui_busy);
    if (g->game_mode == GAMEMODE_MAP && !g->screen_changed && !ui_busy && !g->interaction_pending &&
        !g->cutscene_flag) {
        const Ps2MapObj *L = &g->party_objs[0];
        if (ps2_random_encounter(g, L->y, L->x)) res |= PS2_FRAME_BATTLE;
    }
    if (g->screen_changed) res |= PS2_FRAME_MAP_CHANGED;
    if (g->game_mode == GAMEMODE_BATTLE) res |= PS2_FRAME_BATTLE;
    else if (g->game_mode != GAMEMODE_MAP) res |= PS2_FRAME_MODE;
    return res;
}
