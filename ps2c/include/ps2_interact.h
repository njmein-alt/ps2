/* ps2_interact.h - talking, chests and map events (src/game/interact.c) */
#ifndef PS2_INTERACT_H
#define PS2_INTERACT_H
#include "ps2.h"
#include "ps2_field.h"

extern PS2_API const uint8_t  ps2_npc_text[];
extern PS2_API const uint16_t ps2_chest_contents[PS2_CHEST_COUNT];

typedef enum {
    PS2_INTERACT_DONE,        /* only messages                          */
    PS2_INTERACT_MAP_CHANGED, /* reload the map (g->screen_changed)     */
    PS2_INTERACT_BATTLE,      /* g->game_mode = battle, g->battle.formation set */
    PS2_INTERACT_SCENE,       /* g->game_mode = scene, g->scene set     */
    PS2_INTERACT_CUTSCENE,    /* g->cutscene set                        */
    PS2_INTERACT_GAME_OVER,   /* g->game_mode = GAMEMODE_SEGA           */
    PS2_INTERACT_ENDING       /* g->game_mode = GAMEMODE_ENDING         */
} Ps2InteractResult;

/* Map object types (byte $2E of a map object) */
enum { PS2_OBJ_EVENT = 0, PS2_OBJ_NPC = 1, PS2_OBJ_CHEST = 2, PS2_OBJ_TEIM_DARUM = 3 };

/* The A button on the map (asm: Map_Interact). `facing` is what is in front
 * of the leader; NULL or !present means nothing. */
PS2_API Ps2InteractResult ps2_interact(Ps2Game *g, const Ps2Facing *facing);

/* Run a map event directly (the events Map_event_load triggers use the same
 * table). */
PS2_API Ps2InteractResult ps2_run_event(Ps2Game *g, uint8_t subtype);
/* Interaction_type word: (PS2_OBJ_* << 8) | subtype, without the selection sound */
PS2_API Ps2InteractResult ps2_run_interaction(Ps2Game *g, uint16_t type_word);

PS2_API Ps2InteractResult ps2_talk(Ps2Game *g, uint8_t npc);
PS2_API Ps2InteractResult ps2_open_chest(Ps2Game *g, uint8_t chest);
/* asm: Interact_AddItem. Returns false if nobody had room. */
PS2_API bool ps2_give_found_item(Ps2Game *g, uint8_t item, uint8_t *flag);

#endif
