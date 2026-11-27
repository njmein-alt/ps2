/*
 * ps2_hooks.h - Calls from the game logic out to the host (Unity or any
 * other front end).
 *
 * The original game did these things by writing to RAM queues that the
 * window, text, sound and sprite code read each frame (Sound_queue,
 * Script_queue, Window_queue, battle objects). The port replaces each queue
 * write with a callback the host registers at run time with
 * ps2_set_callbacks(). Every callback is optional: unset ones do nothing,
 * and unset questions answer NO / "can't".
 *
 * Callbacks only use plain integers and one POD struct so they marshal
 * directly to C# delegates. `user` is passed back unchanged (a GCHandle, an
 * instance id, ...).
 */
#ifndef PS2_HOOKS_H
#define PS2_HOOKS_H

#include <stdint.h>
#include <stdbool.h>
#include "ps2_config.h"

typedef struct Ps2Game Ps2Game;   /* defined in ps2.h */

typedef enum {
    PS2_ACT_ATTACK,        /* character weapon attack         */
    PS2_ACT_TECH,          /* character technique / item tech */
    PS2_ACT_ITEM_NO_EFFECT,
    PS2_ACT_DEFEND,
    PS2_ACT_LOSE_TURN,     /* paralysed / asleep / cursed     */
    PS2_ACT_ENEMY_ATTACK,
    PS2_ACT_ENEMY_TECH
} Ps2ActionKind;

/* One battle action, reported after the rules have been applied and before
 * hits and deaths. The host plays the animation here. (int32 fields so the
 * C# struct is a plain sequential layout.) */
typedef struct {
    int32_t  kind;         /* Ps2ActionKind                                  */
    int32_t  actor;        /* fighter slot: 0..7 character id, 8..15 enemy   */
    int32_t  anim;         /* battle_anim requested (weapon/tech animation)  */
    int32_t  sound;        /* sound played on impact                         */
    int32_t  targets;      /* bit n = fighter slot n was targeted            */
} Ps2BattleAction;

typedef struct {
    void *user;
    /* Sound_queue: SFX (0xA0..) or music (0x81..) */
    void (PS2_CALL *sound)(void *user, int32_t id);
    /* Script_queue: show text entry `script` (high byte = table, low = entry).
       Names and numbers to substitute: ps2_get_text_context(). */
    void (PS2_CALL *message)(void *user, int32_t script);
    /* YES/NO window: return nonzero for YES */
    int32_t (PS2_CALL *yes_no)(void *user);
    /* Getting off the Jet Scooter: can the party stand on the tile ahead? */
    int32_t (PS2_CALL *can_land)(void *user);
    /* Battle presentation */
    void (PS2_CALL *battle_action)(void *user, const Ps2BattleAction *action);
    void (PS2_CALL *battle_hit)(void *user, int32_t fighter, int32_t no_damage);
    void (PS2_CALL *battle_death)(void *user, int32_t fighter);
} Ps2Callbacks;

PS2_API void ps2_set_callbacks(Ps2Game *g, const Ps2Callbacks *cb);

/* Used by the game code (src/game/hooks.c) */
void ps2_hook_sound(Ps2Game *g, uint8_t id);
void ps2_hook_message(Ps2Game *g, uint16_t script);
bool ps2_hook_yes_no(Ps2Game *g);
bool ps2_hook_can_land(Ps2Game *g);
void ps2_hook_battle_action(Ps2Game *g, const Ps2BattleAction *act);
void ps2_hook_battle_hit(Ps2Game *g, unsigned fighter, bool no_damage);
void ps2_hook_battle_death(Ps2Game *g, unsigned fighter);

#endif
