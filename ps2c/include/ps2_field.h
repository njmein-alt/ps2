/* ps2_field.h - map menu actions (src/game/field.c) */
#ifndef PS2_FIELD_H
#define PS2_FIELD_H
#include "ps2.h"

typedef enum {
    PS2_FIELD_NO_EFFECT,     /* refused or nothing happened (messages were shown) */
    PS2_FIELD_USED,          /* the action took effect                             */
    PS2_FIELD_MAP_CHANGED,   /* g->map/map_y/map_x changed: reload the map         */
    PS2_FIELD_CUTSCENE,      /* g->cutscene set: play it                           */
    PS2_FIELD_SCENE          /* g->scene set and game_mode = GAMEMODE_SCENE        */
} Ps2FieldResult;

/* The map object the leader is facing (asm: Map_ChkTargetInteract).
 * type 0 = event spot (subtype = event flag), 2 = treasure chest (subtype =
 * chest id). obj_x/obj_y: position of the first map object, read by the
 * Maruera Gum warp. */
typedef struct {
    bool     present;
    uint8_t  type, subtype;
    uint16_t obj_x, obj_y;
} Ps2Facing;

PS2_API Ps2FieldResult ps2_field_use_item(Ps2Game *g, unsigned user, unsigned offset, unsigned target,
                                  const Ps2Facing *facing);
PS2_API Ps2FieldResult ps2_field_give_item(Ps2Game *g, unsigned from, unsigned offset, unsigned to);
PS2_API Ps2FieldResult ps2_field_drop_item(Ps2Game *g, unsigned ch, unsigned offset, bool confirm);
PS2_API Ps2FieldResult ps2_field_use_tech(Ps2Game *g, unsigned caster, uint8_t tech, unsigned target,
                                  const Ps2Facing *facing);
PS2_API uint16_t       ps2_field_can_equip(Ps2Game *g, unsigned ch, unsigned offset);
PS2_API Ps2FieldResult ps2_field_equip(Ps2Game *g, unsigned ch, unsigned offset, unsigned hand);
PS2_API Ps2FieldResult ps2_field_reorder_party(Ps2Game *g, const uint16_t *order);

#endif
