/*
 * save.c - save games in the original battery RAM format.
 *
 * asm: SaveData, LoadSavedData, loc_D676 (checksum), loc_D6AA (signature).
 *
 * A save is 1024 bytes: the RAM blocks $C000-$C1FF (characters),
 * $C700-$C7FF (flags) and $C600-$C6FF (party, money, positions, names).
 * Bytes 926-927 hold a checksum of the first 926 bytes and 928-1023 the
 * copyright string used as a signature. On the cartridge each byte sits on an
 * odd address and each save is written twice (slots n and n+4).
 */
#include <string.h>
#include "ps2.h"
#include "ps2_save.h"
#include "ps2_text.h"

static const char copyright[96 + 1] =
    "SEGA MEGA DRIVE "
    "(C)SEGA 1988.NOV"
    "PHANTASY STAR 2       "
    "BACKUP RAM"
    "PROGRAMMED BY          "
    "NAKA YUJI";

static void put16(uint8_t *p, uint16_t v) { p[0] = (uint8_t)(v >> 8); p[1] = (uint8_t)v; }
static void put32(uint8_t *p, uint32_t v) { put16(p, (uint16_t)(v >> 16)); put16(p + 2, (uint16_t)v); }
static uint16_t get16(const uint8_t *p) { return (uint16_t)(p[0] << 8 | p[1]); }
static uint32_t get32(const uint8_t *p) { return (uint32_t)get16(p) << 16 | get16(p + 2); }

/* ASCII name <-> the game's character codes ($C4 pads short names) */
static uint8_t encode_char(char c)
{
    if (c == 0) return 0xC4;
    uint8_t v = ps2_charset1[(unsigned char)c & 0x7F];
    return v == 0xFF ? 0x00 : v;
}
static char decode_char(uint8_t v)
{
    if (v == 0xC4 || v == 0) return v == 0 ? ' ' : 0;
    for (unsigned i = 0; i < 128; i++)
        if (ps2_charset1[i] == v) return (char)i;
    return '?';
}

static void stats_to_bytes(const Ps2Stats *c, const char name[PS2_NAME_LEN], uint8_t *p)
{
    p[0] = c->status; p[1] = c->paralyze;
    put16(p + 0x02, c->hp);       put16(p + 0x04, c->max_hp);
    put16(p + 0x06, c->tp);       put16(p + 0x08, c->max_tp);
    put16(p + 0x0A, c->level);    put32(p + 0x0C, c->exp);
    put16(p + 0x10, c->strength); put16(p + 0x12, c->mental);
    put16(p + 0x14, c->agility);  put16(p + 0x16, c->luck);
    put16(p + 0x18, c->dexterity); put16(p + 0x1A, c->attack);
    put16(p + 0x1C, c->attack_mod); put16(p + 0x1E, c->defense);
    memcpy(p + 0x20, c->equip, EQ_COUNT);
    p[0x25] = c->battle_techs; p[0x26] = c->map_techs; p[0x27] = c->item_count;
    memcpy(p + 0x28, c->items, PS2_MAX_ITEMS);
    /* SetCharNames: top tiles in the first four bytes, bottom tiles after */
    for (unsigned i = 0; i < PS2_NAME_LEN; i++) {
        uint8_t code = encode_char(name[i]);
        if (code < ps2_vdp_char_map_count) {
            p[0x38 + i] = ps2_vdp_char_maps[code][0];
            p[0x3C + i] = ps2_vdp_char_maps[code][1];
        } else {
            p[0x38 + i] = p[0x3C + i] = 0;
        }
    }
}

static void stats_from_bytes(Ps2Stats *c, const uint8_t *p)
{
    c->status = p[0]; c->paralyze = p[1];
    c->hp = get16(p + 0x02); c->max_hp = get16(p + 0x04);
    c->tp = get16(p + 0x06); c->max_tp = get16(p + 0x08);
    c->level = get16(p + 0x0A); c->exp = get32(p + 0x0C);
    c->strength = get16(p + 0x10); c->mental = get16(p + 0x12);
    c->agility = get16(p + 0x14); c->luck = get16(p + 0x16);
    c->dexterity = get16(p + 0x18); c->attack = get16(p + 0x1A);
    c->attack_mod = get16(p + 0x1C); c->defense = get16(p + 0x1E);
    memcpy(c->equip, p + 0x20, EQ_COUNT);
    c->battle_techs = p[0x25]; c->map_techs = p[0x26]; c->item_count = p[0x27];
    memcpy(c->items, p + 0x28, PS2_MAX_ITEMS);
}

/* The $C600 block */
static void c600_to_bytes(const Ps2Game *g, uint8_t *p)
{
    memcpy(p, g->raw_c600, 256);
    put16(p + 0x00, g->party_count_m1);
    put16(p + 0x02, g->scratch_c602);
    put16(p + 0x04, g->party_joined);
    put16(p + 0x06, g->party_join_next);
    for (unsigned i = 0; i < 8; i++) put16(p + 0x08 + 2 * i, g->party[i]);
    for (unsigned i = 0; i < 4; i++) put16(p + 0x18 + 2 * i, g->party_backup[i]);
    put32(p + 0x20, g->money);
    put16(p + 0x24, g->party_count_backup);
    p[0x27] = g->storage_count;
    memcpy(p + 0x28, g->storage, PS2_MAX_ITEMS);
    put16(p + 0x40, g->map);         put16(p + 0x42, g->map_y);      put16(p + 0x44, g->map_x);
    put16(p + 0x46, g->save_map);    put16(p + 0x48, g->save_y);     put16(p + 0x4A, g->save_x);
    put16(p + 0x4C, g->dungeon_map); put16(p + 0x4E, g->dungeon_y);  put16(p + 0x50, g->dungeon_x);
    put16(p + 0x52, g->jet_scooter); put16(p + 0x54, g->scooter_y);  put16(p + 0x56, g->scooter_x);
    put16(p + 0x58, g->planet);
    put16(p + 0x5A, g->save_planet);
    put16(p + 0x5C, g->save_town);
    for (unsigned ch = 0; ch < 8; ch++)
        for (unsigned i = 0; i < PS2_NAME_LEN; i++)
            p[0x60 + ch * 4 + i] = encode_char(g->names[ch][i]);
    memcpy(p + 0xA0, copyright, 96);
}

static void c600_from_bytes(Ps2Game *g, const uint8_t *p)
{
    memcpy(g->raw_c600, p, 256);
    g->party_count_m1 = get16(p + 0x00);
    g->scratch_c602 = get16(p + 0x02);
    g->party_joined = get16(p + 0x04);
    g->party_join_next = get16(p + 0x06);
    for (unsigned i = 0; i < 8; i++) g->party[i] = get16(p + 0x08 + 2 * i);
    for (unsigned i = 0; i < 4; i++) g->party_backup[i] = get16(p + 0x18 + 2 * i);
    g->money = get32(p + 0x20);
    g->party_count_backup = get16(p + 0x24);
    g->storage_count = p[0x27];
    memcpy(g->storage, p + 0x28, PS2_MAX_ITEMS);
    g->map = get16(p + 0x40); g->map_y = get16(p + 0x42); g->map_x = get16(p + 0x44);
    g->save_map = get16(p + 0x46); g->save_y = get16(p + 0x48); g->save_x = get16(p + 0x4A);
    g->dungeon_map = get16(p + 0x4C); g->dungeon_y = get16(p + 0x4E); g->dungeon_x = get16(p + 0x50);
    g->jet_scooter = get16(p + 0x52); g->scooter_y = get16(p + 0x54); g->scooter_x = get16(p + 0x56);
    g->planet = get16(p + 0x58);
    g->save_planet = get16(p + 0x5A);
    g->save_town = get16(p + 0x5C);
    for (unsigned ch = 0; ch < 8; ch++)
        for (unsigned i = 0; i < PS2_NAME_LEN; i++)
            g->names[ch][i] = decode_char(p[0x60 + ch * 4 + i]);
}

/* Build the 1024-byte save image (asm: SaveData without the SRAM layout) */
void ps2_save_image(const Ps2Game *g, uint8_t img[PS2_SAVE_SIZE])
{
    for (unsigned ch = 0; ch < 8; ch++)
        stats_to_bytes(&g->chars[ch], g->names[ch], img + ch * 64);
    memcpy(img + 512, g->flags, 256);
    c600_to_bytes(g, img + 768);
    put16(img + 768 + 0x9C, 0xFFFF);                      /* $C69C set when saving */
    uint16_t sum = 0;
    for (unsigned i = 0; i < 926; i++) sum = (uint16_t)(sum + img[i]);
    put16(img + 926, sum);                                /* $C69E */
}

/* asm: loc_D676 + loc_D6AA */
bool ps2_save_image_valid(const uint8_t img[PS2_SAVE_SIZE])
{
    uint16_t sum = 0;
    for (unsigned i = 0; i < 926; i++) sum = (uint16_t)(sum + img[i]);
    if (sum != get16(img + 926)) return false;
    return memcmp(img + 928, copyright, 96) == 0;
}

/* asm: LoadSavedData. Returns false (and leaves g alone) if the image fails
 * the checksum or signature. */
bool ps2_load_image(Ps2Game *g, const uint8_t img[PS2_SAVE_SIZE])
{
    if (!ps2_save_image_valid(img)) return false;
    for (unsigned ch = 0; ch < 8; ch++)
        stats_from_bytes(&g->chars[ch], img + ch * 64);
    memcpy(g->flags, img + 512, 256);
    c600_from_bytes(g, img + 768);
    ps2_set_char_names(g);
    return true;
}

/* Battery RAM: 8 slots of 2048 bytes, data on odd addresses. Saves go to
 * slot n and the backup slot n+4. `sram` is the whole 16 KB as the cartridge
 * maps it from $200000. */
void ps2_sram_write(uint8_t sram[PS2_SRAM_SIZE], unsigned slot, const uint8_t img[PS2_SAVE_SIZE])
{
    for (unsigned copy = 0; copy < 2; copy++) {
        unsigned base = ((slot + copy * 4) & 7) * 2048;
        for (unsigned i = 0; i < PS2_SAVE_SIZE; i++)
            sram[base + 1 + 2 * i] = img[i];
    }
}

/* Read slot n, falling back to the backup copy like the game does. */
bool ps2_sram_read(const uint8_t sram[PS2_SRAM_SIZE], unsigned slot, uint8_t img[PS2_SAVE_SIZE])
{
    for (unsigned copy = 0; copy < 2; copy++) {
        unsigned base = ((slot + copy * 4) & 7) * 2048;
        for (unsigned i = 0; i < PS2_SAVE_SIZE; i++)
            img[i] = sram[base + 1 + 2 * i];
        if (ps2_save_image_valid(img)) return true;
    }
    return false;
}

/* Is a slot in use? (asm: loc_B53C tests the byte at $200739) */
bool ps2_sram_slot_used(const uint8_t sram[PS2_SRAM_SIZE], unsigned slot)
{
    return sram[(slot & 7) * 2048 + 0x739] != 0;
}
