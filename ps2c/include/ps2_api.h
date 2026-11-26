/*
 * ps2_api.h - the host-facing API (what a Unity native plugin binds to).
 *
 * The host owns a Ps2Game through an opaque handle and only talks to it
 * through functions with plain integer / POD-struct arguments, so nothing
 * depends on the C struct layout on the C# side. bindings/unity/Ps2Native.cs
 * declares all of these for [DllImport].
 *
 * Rules functions (battle, field, services, scenes, map, save) are declared
 * in their own headers and are exported the same way.
 */
#ifndef PS2_API_H
#define PS2_API_H
#include "ps2.h"
#include "ps2_field.h"
#include "ps2_motion.h"

#define PS2_API_VERSION 2
PS2_API int32_t  ps2_api_version(void);

/* lifecycle */
PS2_API Ps2Game *ps2_create(uint32_t rng_seed);   /* allocated, new game started */
PS2_API void     ps2_destroy(Ps2Game *g);

/* Character record, a copy (the host never sees Ps2Game's layout) */
typedef struct {
    int32_t status, paralyze;
    int32_t hp, max_hp, tp, max_tp, level;
    int32_t exp;
    int32_t strength, mental, agility, luck, dexterity, attack, attack_mod, defense;
    int32_t equip[5];                 /* head, right, left, body, legs (item ids) */
    int32_t battle_techs, map_techs, item_count;
    int32_t items[16];                /* bit 7 = equipped */
    char    name[8];                  /* ASCII, NUL padded */
} Ps2CharInfo;
PS2_API void ps2_get_char(const Ps2Game *g, int32_t id, Ps2CharInfo *out);   /* id 0..7 */
PS2_API void ps2_get_enemy(const Ps2Game *g, int32_t slot, Ps2CharInfo *out); /* battle slot 0..15 */
PS2_API void ps2_set_char_hp_tp(Ps2Game *g, int32_t id, int32_t hp, int32_t tp);

/* Party and world */
PS2_API int32_t ps2_get_party_count(const Ps2Game *g);
PS2_API int32_t ps2_get_party_member(const Ps2Game *g, int32_t index);
PS2_API int32_t ps2_get_money(const Ps2Game *g);
PS2_API void    ps2_set_money(Ps2Game *g, int32_t money);
PS2_API int32_t ps2_get_game_mode(const Ps2Game *g);          /* GAMEMODE_* */
PS2_API void    ps2_set_game_mode(Ps2Game *g, int32_t mode);
PS2_API void    ps2_get_position(const Ps2Game *g, int32_t *map, int32_t *y, int32_t *x);
PS2_API void    ps2_set_position(Ps2Game *g, int32_t map, int32_t y, int32_t x);
PS2_API int32_t ps2_take_screen_changed(Ps2Game *g);          /* returns and clears the reload request */
PS2_API int32_t ps2_take_cutscene(Ps2Game *g);                /* returns and clears g->cutscene */
PS2_API int32_t ps2_get_scene(const Ps2Game *g, int32_t *portrait, int32_t *param0, int32_t *param1);
PS2_API int32_t ps2_get_flag(const Ps2Game *g, int32_t index);  /* $C700 + index */
PS2_API void    ps2_set_flag(Ps2Game *g, int32_t index, int32_t value);
PS2_API int32_t ps2_get_jet_scooter(const Ps2Game *g, int32_t *y, int32_t *x);
PS2_API void    ps2_set_jet_scooter(Ps2Game *g, int32_t on);

/* What a message's placeholders refer to (asm: LoadScript) */
typedef struct {
    int32_t character, character2;   /* character ids                      */
    int32_t enemy;                   /* enemy id (battle)                  */
    int32_t item, technique;
    int32_t value;                   /* meseta or EXP                      */
} Ps2TextContext;
PS2_API void ps2_get_text_context(const Ps2Game *g, Ps2TextContext *out);

/* Battle state for the battle UI */
PS2_API int32_t ps2_battle_formation(const Ps2Game *g);
PS2_API int32_t ps2_battle_enemy_present(const Ps2Game *g, int32_t slot);   /* 0..7 */
PS2_API int32_t ps2_battle_enemy_group(const Ps2Game *g, int32_t slot);     /* group start index */
PS2_API void    ps2_battle_group_info(const Ps2Game *g, int32_t group, int32_t *enemy_id, int32_t *alive);
PS2_API int32_t ps2_battle_group2_start(const Ps2Game *g);
PS2_API int32_t ps2_battle_shown_damage(const Ps2Game *g, int32_t group);
PS2_API void    ps2_battle_get_command(const Ps2Game *g, int32_t ch, int32_t *cmd, int32_t *arg, int32_t *target);

/* Map objects */
PS2_API int32_t ps2_get_map_object(const Ps2Game *g, int32_t slot, int32_t *id, int32_t *type,
                                   int32_t *subtype, int32_t *x, int32_t *y);
PS2_API void    ps2_set_map_object_pos(Ps2Game *g, int32_t slot, int32_t x, int32_t y);

/* What the leader faces, as an out-parameter (safer than a struct return
 * across P/Invoke); then pass it to ps2_interact(). */
PS2_API void    ps2_map_facing_get(const Ps2Game *g, int32_t y, int32_t x, int32_t dir, Ps2Facing *out);

/* The map, frame by frame (ps2_motion.h): ps2_map_begin() on entering the
 * map, ps2_map_frame() every 60 Hz frame, then draw the actors. */
typedef struct {
    int32_t id;                      /* OBJ_*; 0 = empty slot              */
    int32_t x, y;                    /* map position in pixels             */
    int32_t screen_x, screen_y;      /* sprite position: screen + 128      */
    int32_t frame;                   /* mapping frame (facing + walk frame) */
    int32_t facing;                  /* 0 up, 3 down, 6 left, 9 right      */
    int32_t flags;                   /* PS2_ACTOR_*                        */
    int32_t type, subtype;           /* interaction type and argument      */
} Ps2ActorInfo;
enum { PS2_ACTOR_HIDDEN = 1, PS2_ACTOR_ON_SCREEN = 2, PS2_ACTOR_MOVING = 4, PS2_ACTOR_FROZEN = 8 };

/* slot 0-15: party (0 = leader), 16-47: map objects. Returns 0 if empty. */
PS2_API int32_t ps2_get_actor(const Ps2Game *g, int32_t slot, Ps2ActorInfo *out);
PS2_API void    ps2_get_camera(const Ps2Game *g, int32_t *x, int32_t *y, int32_t *map_w, int32_t *map_h);
PS2_API void    ps2_get_screen_shake(const Ps2Game *g, int32_t *out4);  /* 4 small offsets */
/* Collision of the 16x16 tile at pixel (y, x), wrapping like the map:
 * bit 0 solid, bit 1 something happens there (exit, door, hole...),
 * bits 8-15 the 32x32 block number. For drawing debug maps. */
PS2_API int32_t ps2_get_tile_flags(const Ps2Game *g, int32_t y, int32_t x);
/* What the leader faces, using the on-screen boxes as the A button does */
PS2_API void    ps2_get_leader_facing(Ps2Game *g, Ps2Facing *out);

/* Static data the UI needs */
PS2_API const char *ps2_item_name(int32_t item);
PS2_API const char *ps2_tech_name(int32_t tech);
PS2_API const char *ps2_enemy_name(int32_t enemy);
PS2_API int32_t     ps2_item_price(int32_t item);

/* Save data: `buf` must hold PS2_SAVE_SIZE (1024) bytes */
PS2_API void    ps2_save_to(const Ps2Game *g, uint8_t *buf);
PS2_API int32_t ps2_load_from(Ps2Game *g, const uint8_t *buf);

#endif
