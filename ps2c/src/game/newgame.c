/* newgame.c - starting a new game (asm: loc_89EE in GameMode_Intro) */
#include <string.h>
#include "ps2.h"

/* asm: CharInitialSetup - 16 bytes per character copied over the equipment
 * area: equipment[5], two technique bytes (overwritten by the level table),
 * item count, items. Equipped items carry bit 7. */
static const uint8_t char_initial_setup[8][16] = {
    {0x00,0x56,0x00,0x2B,0x3F,0x0C,0x86,0x03,0xD6,0xAB,0xBF},           /* Rolf */
    {0x18,0x00,0x00,0x2C,0x40,0x00,0x84,0x03,0x98,0xAC,0xC0},           /* Nei  */
    {0x17,0x6E,0x6E,0x2D,0x41,0x00,0x81,0x04,0x97,0xEE,0xAD,0xC1},      /* Rudo */
    {0x00,0x58,0x00,0x2B,0x3F,0x0C,0x8B,0x03,0xD8,0xAB,0xBF},           /* Amy  */
    {0x00,0x00,0x58,0x2B,0x3F,0x0F,0x83,0x03,0xD8,0xAB,0xBF},           /* Hugh */
    {0x17,0x5A,0x00,0x2E,0x41,0x04,0x81,0x04,0x97,0xDA,0xAE,0xC1},      /* Anna */
    {0x00,0x57,0x00,0x2D,0x3F,0x0F,0x81,0x03,0xD7,0xAD,0xBF},           /* Kain */
    {0x00,0x57,0x00,0x2B,0x3F,0x08,0x85,0x03,0xD7,0xAB,0xBF},           /* Shir */
};

/* asm: CharNames (US/PT versions) */
static const char char_names[8][PS2_NAME_LEN + 1] = {
    "ROLF", "NEI", "RUDO", "AMY", "HUGH", "ANNA", "KAIN", "SHIR"
};

/* asm: SetCharNames - copy Character_names into each character's record.
 * (The ROM stores the name as tile codes; the port keeps ASCII.) */
void ps2_set_char_names(Ps2Game *g)
{
    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++) {
        memset(g->chars[ch].name, ' ', sizeof g->chars[ch].name);
        for (unsigned i = 0; i < PS2_NAME_LEN && g->names[ch][i]; i++)
            g->chars[ch].name[4 + i] = g->names[ch][i];
    }
}

void ps2_new_game(Ps2Game *g)
{
    uint32_t seed = g->rng_seed;              /* RNG_seed lives outside the cleared area */
    Ps2Callbacks cb = g->cb;                  /* the host's callbacks survive too */
    memset(g, 0, sizeof *g);
    g->rng_seed = seed;
    g->cb = cb;
    g->cutscene_started = -1;

    g->map = MAP_PASEO;
    g->map_y = 0x120;
    g->map_x = 0x2D0;
    g->save_map = g->dungeon_map = g->map;
    g->save_y = g->dungeon_y = g->map_y;
    g->save_x = g->dungeon_x = g->map_x;
    g->party_count_m1 = 0;                    /* Rolf alone */
    g->party[0] = CHAR_ROLF;
    g->party_joined = 0;
    g->party_join_next = 1;
    g->money = 200;
    for (unsigned i = 0; i < 4; i++)          /* $C790: Shure's chests start locked */
        g->flags[FLAGS_CHESTS + 0x10 + i] = 0x80;
    g->flags[FLAGS_CHESTS + CHEST_PRISM] = 1;     /* move.w #$101: Prism and Nei Sword  */
    g->flags[FLAGS_CHESTS + CHEST_NEI_SWORD] = 1; /* chests start marked as opened      */

    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++) {
        Ps2Stats *c = &g->chars[ch];
        const uint8_t *s = char_initial_setup[ch];
        memcpy(c->equip, s, EQ_COUNT);
        c->battle_techs = s[5];
        c->map_techs = s[6];
        c->item_count = s[7];
        memcpy(c->items, s + 8, 8);
    }
    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++)
        memcpy(g->names[ch], char_names[ch], PS2_NAME_LEN);
    ps2_set_char_names(g);
    ps2_set_initial_stats(g);
    ps2_apply_all_equipment(g);
    g->game_mode = GAMEMODE_MAP;
}
