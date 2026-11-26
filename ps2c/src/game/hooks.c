/* hooks.c - dispatch hook calls to the host's callbacks */
#include "ps2.h"

void ps2_set_callbacks(Ps2Game *g, const Ps2Callbacks *cb)
{
    if (cb) g->cb = *cb;
    else { Ps2Callbacks none = {0}; g->cb = none; }
}

void ps2_hook_sound(Ps2Game *g, uint8_t id)          { if (g->cb.sound) g->cb.sound(g->cb.user, id); }
void ps2_hook_message(Ps2Game *g, uint16_t s)        { if (g->cb.message) g->cb.message(g->cb.user, s); }
bool ps2_hook_yes_no(Ps2Game *g)                     { return g->cb.yes_no ? g->cb.yes_no(g->cb.user) != 0 : false; }
bool ps2_hook_can_land(Ps2Game *g)                   { return g->cb.can_land ? g->cb.can_land(g->cb.user) != 0 : false; }
void ps2_hook_battle_action(Ps2Game *g, const Ps2BattleAction *a)
{
    if (!g->cb.battle_action) return;
    Ps2BattleAction act = *a;
    act.targets = 0;
    for (unsigned f = 0; f < PS2_FIGHTERS; f++)
        if (g->battle.fighter[f].bstat & BS_TARGET) act.targets |= 1 << f;
    g->cb.battle_action(g->cb.user, &act);
}
void ps2_hook_battle_hit(Ps2Game *g, unsigned f, bool nd) { if (g->cb.battle_hit) g->cb.battle_hit(g->cb.user, (int32_t)f, nd); }
void ps2_hook_battle_death(Ps2Game *g, unsigned f)   { if (g->cb.battle_death) g->cb.battle_death(g->cb.user, (int32_t)f); }
