/* ps2_map.h - map data and map rules (src/game/map.c, src/data/maps.c) */
#ifndef PS2_MAP_H
#define PS2_MAP_H
#include <stddef.h>
#include "ps2.h"
#include "ps2_field.h"

#define PS2_MAP_COUNT 0x65

/* MapData (20 bytes per map in the ROM); graphics pointers dropped */
typedef struct {
    uint8_t  planet;          /* 0 Motavia, 1 Dezolis                  */
    uint8_t  tileset;         /* low nibble: tileset; $F710 type (2 = town, 3 = dungeon) */
    uint8_t  camera_max;      /* high nibble y, low nibble x (x 256 px) */
    uint8_t  formations[2];   /* encounter group before / after Climatrol */
    uint8_t  collision_flags;
    uint8_t  palette;
    uint16_t transitions;     /* offset into ps2_map_transitions        */
    uint8_t  flags;           /* bit 7: ($F73C)                         */
    uint8_t  music;
} Ps2MapInfo;

extern PS2_API const Ps2MapInfo ps2_maps[PS2_MAP_COUNT];
extern PS2_API const uint8_t ps2_map_transitions[];
extern PS2_API const uint8_t ps2_overworld_exits[][3];

/* Block layouts: offsets of the compressed BG/FG layouts in
 * ps2_map_layout_data, and which collision table the map uses. */
typedef struct { uint32_t bg, fg; uint8_t collision; } Ps2MapLayout;
extern PS2_API const uint8_t ps2_map_layout_data[];
extern PS2_API const uint8_t ps2_map_collision[][256];
extern PS2_API const Ps2MapLayout ps2_map_layouts[PS2_MAP_COUNT];
extern PS2_API const uint8_t ps2_collision_walk_overworld;  /* table index, loc_29B64 */
extern PS2_API const uint8_t ps2_collision_scooter;         /* table index, loc_29E16 */

/* asm: DecompressToRAM - the game's 32-byte-chunk compression. Returns the
 * number of bytes written (at most `max`). */
PS2_API size_t ps2_decompress(const uint8_t *src, uint8_t *dst, size_t max);

/* Load a map (the logic part of Map_LoadData): planet, encounter groups,
 * the BG/FG block layouts, camera limits and the collision table. */
PS2_API void ps2_map_enter(Ps2Game *g);

/* asm: loc_6DE8 - look up the 16x16 quarter-block at pixel (y, x) (wrapping
 * like the original). Returns the collision byte for its 32x32 block and
 * sets *block to the block number and *bit to the quarter (0..3). Bit `bit`
 * of the byte = solid, bit `bit+4` = something happens here. */
PS2_API uint8_t ps2_map_collision_at(const Ps2Game *g, int y, int x, bool use_bg,
                             uint8_t *block, unsigned *bit);

typedef enum { PS2_MOVE_OK, PS2_MOVE_BLOCKED, PS2_MOVE_EXIT } Ps2MoveResult;

/* asm: loc_6DA4 (Obj_Move) for the leader. (y, x) + (dy, dx) is the tile
 * the leader wants to enter; dy/dx are the probe offsets the movement code
 * uses. On PS2_MOVE_EXIT, ps2_map_transition() has already run. */
PS2_API Ps2MoveResult ps2_map_try_move(Ps2Game *g, uint16_t y, uint16_t x, int dy, int dx,
                               bool facing_up);

/* asm: loc_6F56 - after each completed step: holes, damage floors, town
 * edges, ladders. Returns true if something happened (map change, event). */
PS2_API bool ps2_map_step_tile(Ps2Game *g, uint16_t y, uint16_t x);

typedef enum {
    PS2_TRANS_NONE,           /* no exit here                             */
    PS2_TRANS_MAP,            /* g->map / map_y / map_x changed           */
    PS2_TRANS_SCENE,          /* a building: g->scene and scene params    */
    PS2_TRANS_EVENT,          /* an interaction was started instead       */
    PS2_TRANS_BLOCKED
} Ps2TransResult;

/* asm: RunMapTransition. (y, x) is the leader's pixel position. */
PS2_API Ps2TransResult ps2_map_transition(Ps2Game *g, uint16_t y, uint16_t x);

/* asm: ProcessRandomBattle. Call after each completed step with the
 * leader's pixel position. Returns true and sets g->battle.formation and
 * g->game_mode when a battle starts. */
PS2_API bool ps2_random_encounter(Ps2Game *g, uint16_t y, uint16_t x);

/* asm: loc_7108 - stepping on a damage floor (dungeon tile $63): every
 * living member loses 1 HP. Returns true if someone dropped to 0 (then run
 * event $30, ps2_run_event(g, 0x30)). */
PS2_API bool ps2_damage_floor_step(Ps2Game *g);

/* ---- Map objects (people, chests, event spots) ---------------------------- */

extern PS2_API const uint8_t  ps2_map_object_data[];
extern PS2_API const uint16_t ps2_map_object_lists[PS2_MAP_COUNT];  /* index in 6-byte records */
extern PS2_API const uint8_t  ps2_object_hitbox[];                  /* by object id - 1 */

#define PS2_MAP_OBJECTS 32
/* Ps2MapObj (ps2.h): id = OBJ_* (0 = free), type = PS2_OBJ_EVENT / NPC /
 * CHEST / TEIM_DARUM, subtype = NPC dialogue, chest id or event, x/y pixels */

/* asm: Map_LoadObjects. Fills g->objects for the current map and applies
 * its side effects: towns become known to the teleport station, story
 * progress for Rolf's house, the Jet Scooter's parking spot, the Teim/Darum
 * scene, and the extra chests in the Esper Mansion and on Noah. Returns true
 * if it started the Teim/Darum scene (cutscene 2, then interaction $302). */
PS2_API bool ps2_map_load_objects(Ps2Game *g);

/* asm: Map_ChkTargetInteract for the leader. (y, x) is the leader's position,
 * dir 0 up, 1 down, 2 left, 3 right. The original only tests objects that
 * are on screen and not walking; the platform can clear `present` for those. */
PS2_API Ps2Facing ps2_map_facing(const Ps2Game *g, uint16_t y, uint16_t x, unsigned dir);

#endif
