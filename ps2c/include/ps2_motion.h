/* ps2_motion.h - the map, frame by frame (src/game/motion.c)
 *
 * asm: GameMode_Map / GameMode_MapLoop with RunObjects and the object
 * routines that move: the leader (Obj_MapCharacter), the party behind him
 * (Obj_FollowingCharacter), the wandering townspeople, the Jet Scooter,
 * doors and chests, the camera, cutscene joypad scripts, Map_EventLoad and
 * Map_EventRun.
 *
 * The host calls ps2_map_begin() whenever the game enters the map (new game,
 * after a battle, after g->screen_changed), then ps2_map_frame() once per
 * 60 Hz frame with the joypad. Positions, facing and animation frames are
 * read back from g->party_objs / g->objects (or ps2_get_actor in
 * ps2_api.h) and drawn; nothing in here depends on how they are drawn.
 */
#ifndef PS2_MOTION_H
#define PS2_MOTION_H
#include "ps2.h"

/* Joypad bits, as in Joypad_held / Joypad_pressed */
enum {
    PS2_BTN_UP = 0x01, PS2_BTN_DOWN = 0x02, PS2_BTN_LEFT = 0x04, PS2_BTN_RIGHT = 0x08,
    PS2_BTN_B = 0x10, PS2_BTN_C = 0x20, PS2_BTN_A = 0x40, PS2_BTN_START = 0x80
};

/* What happened during a frame (bit mask returned by ps2_map_frame) */
enum {
    PS2_FRAME_MAP_CHANGED = 0x01,  /* g->screen_changed: call ps2_map_begin   */
    PS2_FRAME_BATTLE      = 0x02,  /* g->game_mode == GAMEMODE_BATTLE         */
    PS2_FRAME_MODE        = 0x04,  /* another game mode (scene, game over...) */
    PS2_FRAME_INTERACTED  = 0x08,  /* an interaction ran (messages were sent) */
    PS2_FRAME_STEP        = 0x10,  /* the leader started a step               */
    PS2_FRAME_CUTSCENE_END = 0x20  /* a cutscene script finished              */
};

#define PS2_ACTORS 48                /* slots 0-15 party ($E400), 16-47 map objects ($E800) */
#define PS2_CUTSCENE_COUNT 11
#define PS2_INTERACT_BOX_ROWS 49

extern PS2_API const uint8_t  ps2_cutscene_data[];
extern PS2_API const uint16_t ps2_cutscene_offsets[PS2_CUTSCENE_COUNT];
extern PS2_API const uint8_t  ps2_interact_boxes[PS2_INTERACT_BOX_ROWS][4];

/* asm: GameMode_Map up to the first RunObjects: loads the map
 * (ps2_map_enter, ps2_map_load_objects), places the party, sets the camera
 * and runs Map_EventLoad (the story events that start when a map loads). */
PS2_API void ps2_map_begin(Ps2Game *g);

/* asm: one pass of GameMode_MapLoop. `held` / `pressed` are PS2_BTN_* bits
 * (pressed = newly pressed this frame). `ui_busy` is nonzero while the host
 * still shows a message, menu or yes/no window: the original freezes the
 * leader, interactions, encounters and some events while windows are open.
 * The Start menu is the host's (it opens it when the frame returns 0 and
 * Start was pressed). Returns PS2_FRAME_* bits. */
PS2_API int32_t ps2_map_frame(Ps2Game *g, int32_t held, int32_t pressed, int32_t ui_busy);

/* Slot 0-47 as above; NULL if out of range. */
PS2_API Ps2MapObj *ps2_actor(Ps2Game *g, unsigned slot);

/* Event_Talk on the Jet Scooter (asm: loc_D9C6 / loc_DA26): try to step off
 * in front of the scooter. Returns false if the ground there is solid. */
PS2_API bool ps2_motion_scooter_off(Ps2Game *g);

/* The leader's interaction box test (asm: Map_ChkTargetInteract) using the
 * objects' on-screen positions, as the A button does. */
PS2_API Ps2MapObj *ps2_motion_target(Ps2Game *g, unsigned slot, uint16_t d6);

#endif
