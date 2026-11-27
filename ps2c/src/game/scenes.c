/*
 * scenes.c - the remaining story scenes.
 *
 * asm: Scene_CentralTowerOutside, Scene_CentralTowerRoom (item storage),
 * Scene_Library, Scene_Roof, Scene_UstvestiaHouse, Scene_InventorHouse,
 * Scene_CentralTowerGovernor, Scene_GairaControlPanel, Scene_TylerSpaceship,
 * Scene_EsperMansion.
 *
 * Like services.c: dialogue choices come in as arguments or through
 * ps2_hook_yes_no(); the original script ids go out through
 * ps2_hook_message(). Picture changes and fades are left to the platform.
 */
#include "ps2.h"
#include "ps2_scenes.h"
#include "ps2_services.h"

static void msg(Ps2Game *g, uint16_t s) { ps2_hook_message(g, s); }

/* `cmpi.w #1,(Event_flag_Nei_dead)` reads $C736-$C737 as a word: true when
 * the Nei-dead byte is 0 and the Climatrol byte is 1. */
static bool word_c736_is_1(const Ps2Game *g)
{
    return ((g->flags[0x36] << 8) | g->flags[0x37]) == 1;
}
#define F_CONTROL_TOWER 0x12
#define F_RECORDER      0x22
#define F_NEI_DEAD      0x36
#define F_CLIMATROL     0x37
#define F_SPACESHIP     0x3F
#define F_LUTZ          0x43
#define F_NEI_WEAPONS   0x44

static bool rolf_has(Ps2Game *g, uint8_t item)
{
    return g->chars[CHAR_ROLF].hp != 0 && ps2_find_party_item(g, item) == 0;
}

static void to_scene(Ps2Game *g, uint16_t scene, uint16_t portrait)
{
    g->scene = scene;
    g->portrait = portrait;
    g->screen_changed = 1;
}

/* ------------------------------------------------------------------------ */
/* Central Tower                                                            */
/* ------------------------------------------------------------------------ */

/* Outside the tower. Returns the scene to go to (CentralTowerRoom, Library,
 * Roof or Governor), or 0xFFFF to leave. `choice` is the option picked
 * (0 room, 1 library, 2 roof) when the option window is shown. */
uint16_t ps2_central_tower_outside(Ps2Game *g, unsigned choice)
{
    if (rolf_has(g, ITEM_RECORDER)) {
        msg(g, 0x0D04);
        to_scene(g, SCENE_CENTRAL_TOWER_GOVERNOR, 0x17);
        return g->scene;
    }
    if (word_c736_is_1(g)) {
        msg(g, 0x0D02); msg(g, 0x0D03);
        to_scene(g, SCENE_CENTRAL_TOWER_GOVERNOR, 0x17);
        return g->scene;
    }
    msg(g, 0x0D01);
    static const uint8_t portrait[3] = { 0x14, 0x08, 0x18 };
    if (choice > 2) return 0xFFFF;
    if (choice == 2 && !g->flags[F_SPACESHIP]) return 0xFFFF;   /* roof locked */
    to_scene(g, (uint16_t)(SCENE_CENTRAL_TOWER_ROOM + choice), portrait[choice]);
    return g->scene;
}

/* The item keeper in the tower room stores up to 16 items (at $C627). */
Ps2ShopResult ps2_storage_deposit(Ps2Game *g, unsigned ch, unsigned offset)
{
    Ps2Stats *c = ps2_char(g, ch);
    g->character_index = (uint16_t)ch;
    g->inventory_offset = (uint16_t)offset;
    if (c->item_count == 0) { msg(g, 0x0E0C); return PS2_SHOP_DECLINED; }
    msg(g, 0x0E03);
    uint8_t item = c->items[offset & 15] & 0x7F;
    g->item_index = item;
    Ps2ShopResult r = PS2_SHOP_DECLINED;
    if (g->storage_count == 16) {
        msg(g, 0x0E05);                                  /* storage full */
        r = PS2_SHOP_FULL;
    } else if (!(ps2_items[item].flags & ITEMF_STORABLE)) {
        msg(g, 0x0E06);                                  /* can't keep that */
    } else {
        msg(g, 0x0E04);
        if (c->items[offset] & 0x80) {                   /* loc_AE2E: unequip first */
            ps2_remove_equipment(g, ch);
            c->items[offset] &= 0x7F;
            unsigned kind = ps2_items[item].flags & ITEMF_SLOT_MASK;
            if (kind == SLOT_ONE_HAND) c->equip[c->equip[EQ_RIGHT] == item ? EQ_RIGHT : EQ_LEFT] = 0;
            else if (kind == SLOT_TWO_HAND) { c->equip[EQ_RIGHT] = 0; c->equip[EQ_LEFT] = 0; }
            else if (kind >= 1) c->equip[kind - 1] = 0;
            ps2_apply_equipment(g, ch);
        }
        ps2_remove_item(g, ch, offset);
        g->storage_count++;                              /* AddItemToInventory2 with id $18 */
        if (g->storage_count <= 16) g->storage[g->storage_count - 1] = item;
        r = PS2_SHOP_OK;
    }
    msg(g, 0x0E07);                                      /* anything else? */
    return r;
}

Ps2ShopResult ps2_storage_withdraw(Ps2Game *g, unsigned offset, unsigned ch)
{
    if (g->storage_count == 0) { msg(g, 0x0E0A); return PS2_SHOP_DECLINED; }
    msg(g, 0x0E09);
    Ps2Stats *c = ps2_char(g, ch);
    g->character_index_2 = (uint16_t)ch;
    if (c->item_count == 16) { msg(g, 0x0E0E); return PS2_SHOP_FULL; }
    if (offset >= g->storage_count) return PS2_SHOP_DECLINED;
    uint8_t item = g->storage[offset];
    g->item_index = item;
    msg(g, 0x0E0B);
    for (unsigned i = offset; i + 1 < 16; i++) g->storage[i] = g->storage[i + 1];
    g->storage[15] = 0;
    g->storage_count--;
    ps2_add_item(g, ch, item);
    msg(g, 0x0E07);
    return PS2_SHOP_OK;
}

/* Leaving the room: Shir may steal a Visiphone (level 10+) */
void ps2_storage_leave(Ps2Game *g)
{
    msg(g, 0x0E08);
    ps2_process_steal(g, PS2_STEAL_ROOM);
}

/* ------------------------------------------------------------------------ */
/* Library                                                                  */
/* ------------------------------------------------------------------------ */

/* asm: LibraryTextIndArray (US) */
static const uint8_t library_topics[5] = { 0x04, 0x05, 0x08, 0x0A, 0x0D };

/* Entering: with the Recorder the librarian analyses it and hands over the
 * Key Tube. Returns true in that case. */
bool ps2_library_enter(Ps2Game *g)
{
    if (rolf_has(g, ITEM_RECORDER)) {
        msg(g, 0x1010); msg(g, 0x1012); msg(g, 0x1013);
        ps2_remove_item(g, g->character_index, g->inventory_offset);
        g->item_index = ITEM_KEY_TUBE;
        ps2_add_item(g, g->character_index, ITEM_KEY_TUBE);
        ps2_hook_sound(g, SFX_ITEM_RECEIVED);
        return true;
    }
    g->character_index = 0;
    msg(g, 0x1001);
    uint16_t hint = 0x1016;                              /* advice for where you are in the story */
    if (g->flags[F_RECORDER]) {
        hint = 0x1017;
        if (g->flags[F_CLIMATROL]) {
            hint = 0x1018;
            if (g->flags[F_SPACESHIP]) hint = 0x1019;
        }
    }
    msg(g, hint);
    msg(g, 0x1015);
    return false;
}

void ps2_library_read(Ps2Game *g, unsigned topic)
{
    msg(g, (uint16_t)(0x1000 | library_topics[topic % 5]));
    msg(g, 0x1003);                                      /* read anything else? */
}

/* ------------------------------------------------------------------------ */
/* Roof: the spaceship to Dezolis                                           */
/* ------------------------------------------------------------------------ */

bool ps2_roof(Ps2Game *g)
{
    msg(g, 0x0F01);
    if (!ps2_hook_yes_no(g)) { msg(g, 0x0F03); return false; }
    msg(g, 0x0F02);
    g->map = MAP_DEZOLIS_SKURE; g->map_y = 0x4F0; g->map_x = 0x3C0;
    ps2_hook_sound(g, SFX_SPACESHIP_DEPARTED);
    ps2_hook_sound(g, SFX_SPACESHIP_LANDED);
    g->game_mode = GAMEMODE_MAP;
    return true;
}

/* ------------------------------------------------------------------------ */
/* Ustvestia: piano lessons teach Musik                                     */
/* ------------------------------------------------------------------------ */

/* asm: Ustvestia_MusicPointers - songs he plays, with the event flag that
 * unlocks each (0 = always) */
const uint8_t ps2_ustvestia_songs[22][2] = {
    { MUSIC_PHANTASY, 0 }, { MUSIC_RESTORATION, 0 }, { MUSIC_PLEASURE, 0 }, { MUSIC_ADVANCED, 0 },
    { MUSIC_STEP_UP, 0 }, { MUSIC_BRACKY_NEWS, 0 }, { MUSIC_MY_HOME, 0 }, { MUSIC_PRESSURE, 0 },
    { MUSIC_DREAM, 0 }, { MUSIC_RISE_OR_FALL, 0 }, { MUSIC_MOVEMENT, 0 }, { MUSIC_OVER, 0 },
    { MUSIC_SECRET_WAYS, 0x06 }, { MUSIC_MYSTERY, 0x06 }, { MUSIC_THE_PLACE_OF_DEATH, 0x2F },
    { MUSIC_SILENT_ZONE, 0x2F }, { MUSIC_EXCITING_TOWN, 0x2F }, { MUSIC_VIOLATION, 0x2F },
    { MUSIC_POWER, 0x2F }, { MUSIC_UNDER, 0x34 }, { MUSIC_EXCLAIM, 0x34 }, { MUSIC_NEVER_DREAM, 0x34 },
};

bool ps2_ustvestia_song_available(const Ps2Game *g, unsigned song)
{
    uint8_t f = ps2_ustvestia_songs[song % 22][1];
    return f == 0 || g->flags[FLAGS_EVENT + f] != 0;
}

/* Lesson fee: 2000 for men, 5000 for women (odd character ids) */
uint32_t ps2_ustvestia_fee(unsigned ch) { return (ch & 1) ? 5000 : 2000; }

/* Take a lesson. Returns PS2_SHOP_OK when `ch` learned (or already knew)
 * Musik. */
Ps2ShopResult ps2_ustvestia_lesson(Ps2Game *g, unsigned ch)
{
    g->character_index = (uint16_t)ch;
    uint32_t fee = ps2_ustvestia_fee(ch);
    g->meseta_value = fee;
    msg(g, (ch & 1) ? 0x0A09 : 0x0A08);
    if (!ps2_hook_yes_no(g)) { msg(g, 0x0A04); return PS2_SHOP_DECLINED; }
    if (!ps2_take_money(g, fee)) { msg(g, 0x0A0A); return PS2_SHOP_NO_MONEY; }
    msg(g, 0x0A0B);
    ps2_hook_sound(g, SFX_MUSIK);
    msg(g, 0x0A0C);
    Ps2Stats *c = ps2_char(g, ch);
    if (!(c->map_techs & 0x80)) {                        /* bit 7 = knows Musik */
        c->map_techs |= 0x80;
        c->map_techs++;                                  /* one more map technique */
        msg(g, 0x0A0D);
    }
    return PS2_SHOP_OK;
}

/* The conversation leading to the lesson: "hear me play?" then "learn?".
 * Returns true if the player wants a lesson (then call
 * ps2_ustvestia_lesson), false if they listened to songs or left. */
bool ps2_ustvestia_talk(Ps2Game *g)
{
    msg(g, 0x0A01);
    if (ps2_hook_yes_no(g)) { msg(g, 0x0A02); return false; }  /* pick a song */
    msg(g, 0x0A03);
    if (!ps2_hook_yes_no(g)) { msg(g, 0x0A04); return false; }
    msg(g, 0x0A05);
    if (!ps2_hook_yes_no(g)) { msg(g, 0x0A06); return false; }
    msg(g, 0x0A07);
    return true;
}

/* ------------------------------------------------------------------------ */
/* The inventor in Kueri: Maruera Leaf -> Maruera Gum                       */
/* ------------------------------------------------------------------------ */

void ps2_inventor(Ps2Game *g)
{
#if PS2_BUGFIXES
    if (g->flags[FLAGS_EVENT + 0x10] == 2) { msg(g, 0x0B08); return; }
#endif
    msg(g, 0x0B01);
    if (ps2_find_party_item(g, ITEM_MRURA_LEAF) != 0) {
        msg(g, 0x0B02);
        if (ps2_hook_yes_no(g)) msg(g, 0x0B03);
        else { msg(g, 0x0B04); msg(g, 0x0B03); }
        return;
    }
    msg(g, 0x0B05);
    if (!ps2_hook_yes_no(g)) { msg(g, 0x0B07); return; }
    ps2_remove_item(g, g->character_index, g->inventory_offset);
    g->item_index = ITEM_MRURA_GUM;
    ps2_add_item(g, g->character_index, ITEM_MRURA_GUM);
#if PS2_BUGFIXES
    g->flags[FLAGS_EVENT + 0x10]++;
#endif
    ps2_hook_sound(g, SFX_ITEM_RECEIVED);
    msg(g, 0x0B06);
}

/* ------------------------------------------------------------------------ */
/* The Governor                                                             */
/* ------------------------------------------------------------------------ */

Ps2GovernorResult ps2_governor(Ps2Game *g)
{
    if (g->flags[F_NEI_DEAD]) {
        msg(g, 0x1111);
        g->map = MAP_PASEO; g->map_y = 0x100; g->map_x = 0x1F0;
        g->jet_scooter = 0;
        return PS2_GOV_LEAVE;
    }
    if (ps2_find_party_item(g, ITEM_RECORDER) == 0) {
        g->character_index = 0;
        msg(g, 0x1107);
        to_scene(g, SCENE_LIBRARY, 8);                   /* take it to the library */
        return PS2_GOV_LIBRARY;
    }
    g->character_index = 0;
    if (!word_c736_is_1(g)) {
        msg(g, 0x1101); msg(g, 0x1105);                  /* the first mission */
        g->scene = SCENE_ROLF_HOUSE_START;
        g->portrait = 0x37;
        ps2_start_cutscene(g, 1);
        return PS2_GOV_FIRST_MISSION;
    }
    msg(g, 0x110A);
    msg(g, 0x110C); msg(g, 0x110D); msg(g, 0x110F); msg(g, 0x1110);
    g->flags[F_NEI_DEAD] = 1;
    g->flags[F_CONTROL_TOWER] = 1;                       /* Piata's control tower opens */
    return PS2_GOV_LEAVE;
}

/* ------------------------------------------------------------------------ */
/* Gaira's control panel and Tyler's spaceship                              */
/* ------------------------------------------------------------------------ */

void ps2_gaira_control_panel(Ps2Game *g)
{
    msg(g, 0x1901);
    ps2_hook_sound(g, SFX_EXPLOSION);
    ps2_hook_sound(g, 0xE0);
    g->scene = SCENE_TYLER_SPACESHIP;
    g->portrait = 0x1C;
    g->screen_changed = 1;
}

/* Tyler rescues the party: equipment and items come back, HP/TP refilled */
void ps2_tyler_spaceship(Ps2Game *g)
{
    msg(g, 0x1902); msg(g, 0x1903); msg(g, 0x1904); msg(g, 0x1905);
    msg(g, 0x1907); msg(g, 0x1908);
    for (unsigned ch = 0; ch < 8; ch++) ps2_remove_equipment(g, ch);
    for (unsigned ch = 0; ch < 8; ch++) {
        Ps2Stats *c = &g->chars[ch];
        const Ps2Stats *s = &g->gaira_saved_chars[ch];
        c->hp = c->max_hp;
        c->tp = c->max_tp;
        for (unsigned i = 0; i < EQ_COUNT; i++) c->equip[i] = s->equip[i];
        c->item_count = s->item_count;
        for (unsigned i = 0; i < PS2_MAX_ITEMS; i++) c->items[i] = s->items[i];
    }
    ps2_apply_all_equipment(g);
    g->map = MAP_PASEO; g->map_y = 0x170; g->map_x = 0x3D0;
    g->game_mode = GAMEMODE_MAP;
    g->jet_scooter = 0;
    g->scene = SCENE_CENTRAL_TOWER_GOVERNOR;
    g->portrait = 0x17;
    ps2_start_cutscene(g, 8);
}

/* ------------------------------------------------------------------------ */
/* Lutz in the Esper Mansion                                                */
/* ------------------------------------------------------------------------ */

static const uint8_t nei_equipment[8] = {
    ITEM_NEIMET, ITEM_NEI_CROWN, ITEM_NEI_ARMOR, ITEM_NEI_CAPE,
    ITEM_NEI_SHIELD, ITEM_NEI_EMEL, ITEM_NEI_SLASHER, ITEM_NEI_SHOT,
};

Ps2LutzResult ps2_esper_mansion(Ps2Game *g)
{
    g->character_index = 0;
    if (g->flags[F_LUTZ] == 2) {
        msg(g, 0x190B); msg(g, 0x190E);
        ps2_set_map_event(g, 0);
        g->flags[FLAGS_CHESTS + CHEST_PRISM] = 0;        /* the Prism chest can be opened */
        g->flags[F_LUTZ] = 3;
        g->map = MAP_ESPER_MANSION_F1; g->map_y = 0x100; g->map_x = 0x100;
        return PS2_LUTZ_PRISM;
    }
    if (!g->flags[F_NEI_WEAPONS]) {
        msg(g, 0x168F);
        unsigned have = 0;
        for (unsigned i = 0; i < 8; i++)
            if (ps2_find_party_item(g, nei_equipment[i]) == 0) have++;
        if (have == 8) {
            g->flags[F_NEI_WEAPONS] = 1;
#if PS2_BUGFIXES
            msg(g, 0x1690); msg(g, 0x1693);
#else
            msg(g, 0x1690);
#endif
            g->flags[FLAGS_CHESTS + CHEST_NEI_SWORD] = 0; /* the Nei Sword chest */
            return PS2_LUTZ_NEI_SWORD;
        }
        return PS2_LUTZ_NOTHING;
    }
    msg(g, 0x1913);
    if (ps2_find_party_item(g, ITEM_NEI_SWORD) != 0) return PS2_LUTZ_NOTHING;
    msg(g, 0x1911);
    if (g->chars[CHAR_ROLF].hp) g->character_index = CHAR_ROLF; else ps2_leading_character(g);
    if (ps2_hook_yes_no(g)) {
        msg(g, 0x1695);
        g->map = MAP_NOAH_GROUND_F; g->map_y = 0x6B0; g->map_x = 0x200;  /* off to Noah */
        return PS2_LUTZ_TO_NOAH;
    }
    msg(g, 0x1912);
    for (unsigned p = 0; p <= g->party_count_m1; p++) {   /* loc_B9D8: rest */
        Ps2Stats *c = ps2_char(g, g->party[p]);
        if (c->hp == 0) continue;
        c->hp = c->max_hp; c->tp = c->max_tp;
    }
    ps2_hook_sound(g, SFX_HEALED);
    return PS2_LUTZ_REST;
}
