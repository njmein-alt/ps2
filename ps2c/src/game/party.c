/* party.c - character stats, equipment and party helpers */
#include "ps2.h"

/* Agility bonus for footwear (asm: AgilityIncreasesArray), Shoes..Garda Boots */
static const uint8_t agility_increases[8] = { 2, 3, 3, 5, 7, 7, 10, 8 };

/* asm: SetCharInitialStats - load level-1 stats from each level table */
void ps2_set_initial_stats(Ps2Game *g)
{
    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++) {
        const Ps2LevelEntry *e = &ps2_level_table[ch][0];
        Ps2Stats *c = &g->chars[ch];
        c->level      = e->level;
        c->hp = c->max_hp = e->stat[LVSTAT_HP];
        c->tp = c->max_tp = e->stat[LVSTAT_TP];
        c->strength   = e->stat[LVSTAT_STRENGTH];
        c->mental     = e->stat[LVSTAT_MENTAL];
        c->agility    = e->stat[LVSTAT_AGILITY];
        c->luck       = e->stat[LVSTAT_LUCK];
        c->dexterity  = e->stat[LVSTAT_DEXTERITY];
        c->attack     = e->stat[LVSTAT_ATTACK];
        c->attack_mod = e->stat[LVSTAT_ATTACK];
        c->defense    = e->stat[LVSTAT_DEFENSE];
        c->battle_techs = e->techs >> 4;
        c->map_techs    = e->techs & 0x0F;
    }
}

static int footwear_bonus(uint8_t legs)
{
    int d = (int)(legs & 0x7F) - ITEM_SHOES;
    if (d < 0 || d > ITEM_GARDA_BOOTS - ITEM_SHOES)
        return -1;
    return agility_increases[d];
}

/* asm: loc_AD4C. attack_mod = attack + equipment attack; equipment defense
 * and footwear agility are added on top of the current values. */
void ps2_apply_equipment(Ps2Game *g, unsigned ch)
{
    Ps2Stats *c = ps2_char(g, ch);
    c->attack_mod = c->attack;
    for (unsigned s = 0; s < EQ_COUNT; s++) {
        unsigned it = c->equip[s] & 0x7F;
        if (!it) continue;
        c->attack_mod += ps2_items[it].attack;
        c->defense    += ps2_items[it].defense;
    }
    int b = footwear_bonus(c->equip[EQ_LEGS]);
    if (b >= 0 && (c->equip[EQ_LEGS] & 0x7F))
        c->agility += (uint16_t)b;
}

/* asm: loc_ADBE - the reverse of ps2_apply_equipment */
void ps2_remove_equipment(Ps2Game *g, unsigned ch)
{
    Ps2Stats *c = ps2_char(g, ch);
    for (unsigned s = 0; s < EQ_COUNT; s++) {
        unsigned it = c->equip[s] & 0x7F;
        if (!it) continue;
        c->attack_mod -= ps2_items[it].attack;
        c->defense    -= ps2_items[it].defense;
    }
    int b = footwear_bonus(c->equip[EQ_LEGS]);
    if (b >= 0 && (c->equip[EQ_LEGS] & 0x7F))
        c->agility -= (uint16_t)b;
}

/* asm: SetCharEquipment */
void ps2_apply_all_equipment(Ps2Game *g)
{
    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++)
        ps2_apply_equipment(g, ch);
}

/* asm: DetectLeadingCharacter - first living party member (or the last
 * member if all are dead). Also stored in character_index. */
unsigned ps2_leading_character(Ps2Game *g)
{
    for (unsigned p = 0; p <= g->party_count_m1; p++) {
        g->character_index = g->party[p];
        if (ps2_char(g, g->party[p])->hp != 0)
            break;
    }
    return g->character_index;
}
