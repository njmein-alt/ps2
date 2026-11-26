/* ps2_battle.h - battle API (src/game/battle.c) */
#ifndef PS2_BATTLE_H
#define PS2_BATTLE_H
#include "ps2.h"

typedef enum {
    PS2_BATTLE_CONTINUE,   /* round finished, both sides still standing */
    PS2_BATTLE_WON,
    PS2_BATTLE_LOST,
    PS2_BATTLE_ESCAPED     /* Shinb, or Plasma Ring (party taken to Gaira) */
} Ps2BattleResult;

/* Set up a battle with formation `formation` (1-based; $100+ = bosses).
 * Returns true if the enemies ambush the party: call
 * ps2_battle_enemies_round() before showing the menus. */
PS2_API bool ps2_battle_start(Ps2Game *g, uint16_t formation);

/* Menus: validate and store a character's command. */
PS2_API uint16_t ps2_battle_check_command(Ps2Game *g, unsigned ch, uint16_t cmd, uint16_t arg);
PS2_API void ps2_battle_set_command(Ps2Game *g, unsigned ch, uint16_t cmd, uint16_t arg, uint16_t target);
PS2_API void ps2_battle_default_command(Ps2Game *g, unsigned ch);
PS2_API void ps2_battle_reset_command(Ps2Game *g, unsigned ch);

/* FIGHT: one round with the stored commands. */
PS2_API Ps2BattleResult ps2_battle_round(Ps2Game *g);
/* RUN: true on success (then call ps2_battle_escaped). On failure call
 * ps2_battle_enemies_round(). */
PS2_API bool ps2_battle_try_run(Ps2Game *g);
PS2_API Ps2BattleResult ps2_battle_enemies_round(Ps2Game *g);

/* Endings */
PS2_API void ps2_battle_victory(Ps2Game *g);   /* EXP, meseta, level ups            */
PS2_API bool ps2_battle_defeat(Ps2Game *g);    /* true = game over                   */
PS2_API void ps2_battle_escaped(Ps2Game *g);
PS2_API void ps2_battle_restore_stats(Ps2Game *g);

#endif
