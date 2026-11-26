/* run_tests.c - checks of the translated logic against values read from the
 * disassembly. Build: make test (and make bugfixes && make test). */
#include <stdio.h>
#include <string.h>
#include "ps2.h"
#include "ps2_motion.h"
#include "ps2_battle.h"
#include "ps2_field.h"
#include "ps2_services.h"
#include "ps2_save.h"
#include "ps2_interact.h"
#include "ps2_map.h"
#include "ps2_scenes.h"
#include "ps2_api.h"

static int failures, checks;
#define CHECK(c) do { checks++; if (!(c)) { printf("FAIL %s:%d: %s\n", __FILE__, __LINE__, #c); failures++; } } while (0)

static Ps2Game g;

static void fresh(void) { g.rng_seed = 12345; ps2_new_game(&g); }

static void test_data(void)
{
    CHECK(strcmp(ps2_items[ITEM_KNIFE].name, "KNIFE") == 0);
    CHECK(ps2_items[ITEM_KNIFE].price == 100 && ps2_items[ITEM_KNIFE].attack == 5);
    CHECK(ps2_items[ITEM_MONOMATE].price == 20);
    CHECK(strcmp(ps2_enemies[ENEMY_FIRE_ANT].name, "FIRE ANT") == 0);
    CHECK(ps2_enemies[ENEMY_FIRE_ANT].hp == 9 && ps2_enemies[ENEMY_FIRE_ANT].exp == 3);
    CHECK(ps2_enemies[ENEMY_PINCH_ANT].tech == -30);
    CHECK(strcmp(ps2_techs[TECH_FOI].name, "FOI") == 0 && ps2_techs[TECH_FOI].tp == 2);
    CHECK(ps2_formations[0].enemy1 == ENEMY_FIRE_ANT && ps2_formations[0].count1 == 3);
    CHECK(ps2_level_table[CHAR_ROLF][1].exp == 29);
    CHECK(ps2_chest_contents[1] == 15000);
    CHECK(ps2_maps[MAP_MOTA_OVERWORLD].music == MUSIC_RESTORATION);
}

static void test_rng(void)
{
    Ps2Game r; memset(&r, 0, sizeof r);
    uint32_t a = ps2_rng(&r);
    uint32_t s = 0x2A6D365Au * 41u;
    CHECK((a & 0xFFFF) == (uint16_t)((uint16_t)s + (uint16_t)(s >> 16)));
    CHECK((a >> 16) == 0x2A6D);
}

static void test_new_game(void)
{
    fresh();
    Ps2Stats *rolf = &g.chars[CHAR_ROLF];
    CHECK(g.money == 200 && g.map == MAP_PASEO && g.party_count_m1 == 0);
    CHECK(rolf->level == 1 && rolf->hp == 19 && rolf->max_hp == 19);
    CHECK(rolf->equip[EQ_RIGHT] == ITEM_KNIFE);
    CHECK(rolf->attack_mod == 12 + 5);                          /* knife +5 */
    CHECK(rolf->defense == 10 + ps2_items[ITEM_CARBON_SUIT].defense + ps2_items[ITEM_SHOES].defense);
    CHECK(rolf->agility == 15 + 2);                             /* Shoes +2 */
    CHECK(rolf->item_count == 3 && rolf->items[0] == (0x80 | ITEM_KNIFE));
    CHECK(g.flags[FLAGS_CHESTS + 0x10] == 0x80);                /* Shure chests locked */
}

static void test_battle(void)
{
    int won = 0, lost = 0;
    for (int seed = 1; seed <= 200; seed++) {
        fresh();
        g.rng_seed = (uint32_t)seed * 7919u;
        bool ambush = ps2_battle_start(&g, 1);                  /* 3 fire ants */
        CHECK(g.battle.enemy_num[0] == 2 && g.battle.enemies[2].hp == 9);
        Ps2BattleResult r = ambush ? ps2_battle_enemies_round(&g) : PS2_BATTLE_CONTINUE;
        for (int i = 0; i < 100 && r == PS2_BATTLE_CONTINUE; i++)
            r = ps2_battle_round(&g);
        if (r == PS2_BATTLE_WON) {
            won++;
            uint32_t m0 = g.money;
            ps2_battle_victory(&g);
            CHECK(g.money == m0 + 15);                          /* 3 x 5 meseta */
            CHECK(g.chars[CHAR_ROLF].exp == 9 / 1 + 1);         /* 3x3 EXP, +1 rounding */
        } else if (r == PS2_BATTLE_LOST) {
            lost++;
            CHECK(ps2_battle_defeat(&g));
        }
    }
    printf("  fire ants x3 vs new-game Rolf: won %d, lost %d\n", won, lost);
    CHECK(won > 0 && won + lost == 200);
}

/* The damage truncation bug: a strong hit wraps around */
static void test_damage_bug(void)
{
    fresh();
    ps2_battle_start(&g, 1);
    Ps2Stats *rolf = &g.chars[CHAR_ROLF];
    rolf->attack = 400; rolf->dexterity = 999;
    rolf->equip[EQ_RIGHT] = ITEM_LASR_SWORD;
    g.battle.enemies[0].hp = 60000; g.battle.enemies[0].defense = 0;
    g.battle.enemies[1].hp = 0; g.battle.enemies[2].hp = 0;
    uint16_t before = g.battle.enemies[0].hp;
    g.battle.cmd[CHAR_ROLF].command = CMD_ATTACK;
    g.battle.enemies_first = 0;                                /* no ambush */
    ps2_battle_round(&g);
    uint16_t dmg = (uint16_t)(before - g.battle.enemies[0].hp);
    printf("  Rolf (attack 400, Laser Sword) hits for %u\n", dmg);
#if PS2_BUGFIXES
    CHECK(dmg > 255);
#else
    CHECK(dmg < 256);                                          /* low 16 bits >> 8 */
#endif
}

static void test_level_up(void)
{
    fresh();
    g.chars[CHAR_ROLF].exp = 100;                              /* past levels 2 and 3 */
    ps2_battle_start(&g, 1);
    g.battle.total_exp = 0;
    ps2_battle_victory(&g);
    CHECK(g.chars[CHAR_ROLF].level >= 3);
    CHECK(g.chars[CHAR_ROLF].max_hp > 19);
}

static void test_field(void)
{
    fresh();
    Ps2Stats *rolf = &g.chars[CHAR_ROLF];
    ps2_add_item(&g, CHAR_ROLF, ITEM_MONOMATE);
    rolf->hp = 5;
    CHECK(ps2_field_use_item(&g, CHAR_ROLF, 3, CHAR_ROLF, NULL) == PS2_FIELD_USED);
    CHECK(rolf->hp == 19 && rolf->item_count == 3);            /* capped at max */

    /* poisoned characters can't be healed, but the item is used up */
    ps2_add_item(&g, CHAR_ROLF, ITEM_MONOMATE);
    rolf->hp = 5; rolf->status |= ST_POISON;
    ps2_field_use_item(&g, CHAR_ROLF, 3, CHAR_ROLF, NULL);
    CHECK(rolf->hp == 5 && rolf->item_count == 3);

    /* unequip the knife */
    CHECK(ps2_field_equip(&g, CHAR_ROLF, 0, EQ_RIGHT) == PS2_FIELD_USED);
    CHECK(rolf->equip[EQ_RIGHT] == 0 && rolf->attack_mod == 12 && rolf->items[0] == ITEM_KNIFE);
    /* Nei can't hold Rolf's suit */
    g.party_count_m1 = 1; g.party[1] = CHAR_NEI;
    CHECK(ps2_field_give_item(&g, CHAR_ROLF, 0, CHAR_NEI) == PS2_FIELD_USED);
    CHECK(g.chars[CHAR_NEI].items[g.chars[CHAR_NEI].item_count - 1] == ITEM_KNIFE);
}

static void test_shops(void)
{
    fresh();
    g.money = 1000;
    CHECK(ps2_shop_buy(&g, PS2_SHOP_ITEMS, ITEM_MONOMATE, CHAR_ROLF, false) == PS2_SHOP_OK);
    CHECK(g.money == 980 && g.chars[CHAR_ROLF].item_count == 4);
    CHECK(ps2_shop_sell(&g, CHAR_ROLF, 3, true) == 10 && g.money == 990);
    g.money = 10;
    CHECK(ps2_shop_buy(&g, PS2_SHOP_WEAPONS, ITEM_KNIFE, CHAR_ROLF, false) == PS2_SHOP_NO_MONEY);

    g.money = 1000; g.chars[CHAR_ROLF].hp = 3;
    CHECK(ps2_hospital_heal_price(&g, 50) == 50);
    CHECK(ps2_hospital_heal(&g, 50) == PS2_SHOP_OK && g.chars[CHAR_ROLF].hp == 19 && g.money == 950);
    g.chars[CHAR_ROLF].hp = 0; g.chars[CHAR_ROLF].level = 7;
    CHECK(ps2_clone_lab_price(&g, CHAR_ROLF) == 140);
    CHECK(ps2_clone_lab_revive(&g, CHAR_ROLF) == PS2_SHOP_OK && g.chars[CHAR_ROLF].hp == 19);

    /* Dezolis without a cap: nobody understands you */
    g.planet = 1;
    CHECK(ps2_shop_enter(&g, PS2_SHOP_ITEMS) == 0x0810);
}

static void test_save(void)
{
    fresh();
    g.money = 123456; g.chars[CHAR_NEI].exp = 777; g.flags[0x40] = 9;
    static uint8_t img[PS2_SAVE_SIZE], sram[PS2_SRAM_SIZE];
    ps2_save_image(&g, img);
    CHECK(ps2_save_image_valid(img));
    ps2_sram_write(sram, 2, img);
    CHECK(ps2_sram_slot_used(sram, 2) && ps2_sram_slot_used(sram, 6) && !ps2_sram_slot_used(sram, 1));
    static Ps2Game h; memset(&h, 0, sizeof h);
    static uint8_t back[PS2_SAVE_SIZE];
    CHECK(ps2_sram_read(sram, 2, back));
    CHECK(ps2_load_image(&h, back));
    CHECK(h.money == 123456 && h.chars[CHAR_NEI].exp == 777 && h.flags[0x40] == 9);
    CHECK(memcmp(h.names[CHAR_ROLF], "ROLF", 4) == 0);
    CHECK(h.chars[CHAR_ROLF].attack_mod == g.chars[CHAR_ROLF].attack_mod);
    img[5] ^= 1;
    CHECK(!ps2_save_image_valid(img));                          /* checksum catches it */
}

static void test_interact(void)
{
    fresh();
    uint32_t m = g.money;
    CHECK(ps2_open_chest(&g, 1) == PS2_INTERACT_DONE && g.money == m + 15000);
    CHECK(g.flags[FLAGS_CHESTS + 1] == 1);
    ps2_open_chest(&g, 1);
    CHECK(g.money == m + 15000);                                /* empty now */
    unsigned n = g.chars[CHAR_ROLF].item_count;
    ps2_open_chest(&g, 2);                                      /* Mogic Cap */
    CHECK(g.chars[CHAR_ROLF].item_count == n + 1);
    ps2_open_chest(&g, 0x10);                                   /* locked */
    CHECK(g.flags[FLAGS_CHESTS + 0x10] == 0x80);
}

static void test_map(void)
{
    fresh();
    g.map = MAP_MOTA_OVERWORLD;
    ps2_map_enter(&g);
    /* the Paseo gate on the overworld is at tile ($39,$49) */
    CHECK(ps2_map_transition(&g, 0x39 << 4, 0x48 << 4) == PS2_TRANS_MAP);
    CHECK(g.map == MAP_PASEO && g.map_y == 0x90 && g.map_x == 0x20);

    /* encounters eventually happen while walking the overworld */
    g.map = MAP_MOTA_OVERWORLD;
    int steps = 0;
    for (; steps < 2000; steps++) {
        g.encounter_step_flag = 1;
        if (ps2_random_encounter(&g, 0x388, 0x478)) break;
    }
    printf("  first encounter after %d steps, formation %u\n", steps, g.battle.formation);
    CHECK(steps < 2000 && g.battle.formation != 0);
}

static void test_scenes(void)
{
    fresh();
    /* storage: deposit the Carbon Suit (equipped), take it back */
    unsigned n = g.chars[CHAR_ROLF].item_count;
    uint16_t def = g.chars[CHAR_ROLF].defense;
    CHECK(ps2_storage_deposit(&g, CHAR_ROLF, 1) == PS2_SHOP_OK);
    CHECK(g.storage_count == 1 && g.storage[0] == ITEM_CARBON_SUIT);
    CHECK(g.chars[CHAR_ROLF].item_count == n - 1 && g.chars[CHAR_ROLF].defense < def);
    CHECK(g.chars[CHAR_ROLF].equip[EQ_BODY] == 0);
    static uint8_t img[PS2_SAVE_SIZE]; static Ps2Game h;
    ps2_save_image(&g, img); CHECK(ps2_load_image(&h, img) && h.storage[0] == ITEM_CARBON_SUIT);
    CHECK(ps2_storage_withdraw(&g, 0, CHAR_ROLF) == PS2_SHOP_OK && g.storage_count == 0);
    CHECK(g.chars[CHAR_ROLF].item_count == n);

    /* Ustvestia teaches Rolf Musik for 2000 */
    g.money = 2500;
    unsigned techs = g.chars[CHAR_ROLF].map_techs;
    CHECK(ps2_ustvestia_lesson(&g, CHAR_ROLF) == PS2_SHOP_OK && g.money == 500);
    CHECK(g.chars[CHAR_ROLF].map_techs == ((techs | 0x80) + 1));
    CHECK(ps2_ustvestia_fee(CHAR_NEI) == 5000);

    /* the library trades the Recorder for the Key Tube */
    ps2_add_item(&g, CHAR_ROLF, ITEM_RECORDER);
    CHECK(ps2_library_enter(&g));
    CHECK(ps2_find_party_item(&g, ITEM_RECORDER) != 0 && ps2_find_party_item(&g, ITEM_KEY_TUBE) == 0);

    /* first visit to the Governor */
    fresh();
    CHECK(ps2_governor(&g) == PS2_GOV_FIRST_MISSION && g.scene == SCENE_ROLF_HOUSE_START);
}

static void test_collision(void)
{
    fresh();
    g.map = MAP_MOTA_OVERWORLD;
    ps2_map_enter(&g);
    CHECK(g.camera_max_y == 0x800 && g.camera_max_x == 0xC00);
    CHECK(ps2_map_try_move(&g, 0x370, 0x470, 0, 0, false) == PS2_MOVE_OK);
    /* walking into Paseo's gate from below */
    CHECK(ps2_map_try_move(&g, 0x3A0, 0x480, -0x10, 0, true) == PS2_MOVE_EXIT);
    CHECK(g.map == MAP_PASEO);
    ps2_map_enter(&g);
    CHECK(g.map_type == 2 && g.camera_max_y == 0x200 && g.camera_max_x == 0x400);
    CHECK(ps2_map_try_move(&g, 0x10, 0x10, 0, 0, true) == PS2_MOVE_BLOCKED);   /* town wall */
    /* decompressor: the overworld layout fills the whole 6 KB buffer */
    static uint8_t buf[0x1800];
    CHECK(ps2_decompress(ps2_map_layout_data + ps2_map_layouts[0].bg, buf, sizeof buf) == sizeof buf);
}

static void test_objects(void)
{
    fresh();
    g.map = MAP_PASEO;
    ps2_map_enter(&g);
    ps2_map_load_objects(&g);
    CHECK(g.objects[0].id == OBJ_MOTA_MAN && g.objects[0].type == PS2_OBJ_NPC && g.objects[0].subtype == 1);
    CHECK(g.objects[0].x == 0x178 && g.objects[0].y == 0xD8);
    CHECK(g.flags[FLAGS_TOWN + MAP_PASEO] == MAP_PASEO);
    /* standing below the first villager, facing up */
    Ps2Facing f = ps2_map_facing(&g, 0xD8 + 0x10, 0x178, 0);
    CHECK(f.present && f.type == PS2_OBJ_NPC && f.subtype == 1);
    CHECK(!ps2_map_facing(&g, 0xD8 + 0x10, 0x178, 1).present);   /* facing away */
    /* reaching Arima moves the story on */
    g.party_join_next = 1;
    g.map = MAP_ARIMA; ps2_map_load_objects(&g);
    CHECK(g.party_join_next == 2);
}

static int32_t PS2_CALL say_yes(void *u) { (void)u; return 1; }
static int32_t PS2_CALL can_land(void *u) { (void)u; return 1; }
static int messages;
static void PS2_CALL on_message(void *u, int32_t s) { (void)u; (void)s; messages++; }

static void test_api(void)
{
    Ps2Game *h = ps2_create(99);
    CHECK(h && ps2_api_version() == PS2_API_VERSION);
    Ps2CharInfo ci; ps2_get_char(h, CHAR_ROLF, &ci);
    CHECK(ci.hp == 19 && ci.equip[1] == ITEM_KNIFE && memcmp(ci.name, "ROLF", 4) == 0);
    CHECK(ps2_get_party_count(h) == 1 && ps2_get_money(h) == 200);
    Ps2Callbacks cb = { .message = on_message };
    ps2_set_callbacks(h, &cb);
    messages = 0;
    ps2_open_chest(h, 1);
    CHECK(messages == 1 && ps2_get_money(h) == 15200);
    Ps2TextContext tc; ps2_get_text_context(h, &tc);
    CHECK(tc.value == 15000);
    CHECK(strcmp(ps2_item_name(ITEM_KNIFE), "KNIFE") == 0);
    ps2_destroy(h);
}

/* ------------------------------------------------------------------------ */
static int motion_msgs;
static void PS2_CALL motion_msg(void *u, int32_t s) { (void)u; (void)s; motion_msgs++; }

static void test_motion(void)
{
    Ps2Game *m = ps2_create(0x12345678);
    Ps2Callbacks cb = { .message = motion_msg };
    ps2_set_callbacks(m, &cb);
    m->party_count_m1 = 1; m->party[1] = CHAR_NEI;
    ps2_map_begin(m);
    Ps2MapObj *L = &m->party_objs[0], *N = &m->party_objs[1];
    CHECK(L->id == OBJ_MAP_CHARACTER && N->id == OBJ_FOLLOWING_CHARACTER);
    CHECK(L->x == 0x2D8 && L->y == 0x128 && L->facing == 3);   /* map pos + 8 */
    CHECK(m->camera_x == 0x230 && m->camera_y == 0xA0);        /* Map_LoadData */
    CHECK(L->sprite_x == 0x128 && (L->render & 0x80));          /* centred, drawn */
    CHECK(m->objects[0].routine == 1 && m->objects[0].hitbox == 4); /* NPC init ran */

    /* one step = 16 frames of 1 pixel; the follower trails 16 frames behind */
    int r = ps2_map_frame(m, PS2_BTN_DOWN, PS2_BTN_DOWN, 0);
    CHECK(r & PS2_FRAME_STEP);
    for (int f = 1; f < 16; f++) ps2_map_frame(m, 0, 0, 0);
    CHECK(L->y == 0x138 && L->timer == 0 && L->y_step == 1);
    ps2_map_frame(m, 0, 0, 0);
    CHECK(L->y == 0x138 && L->y_step == 0 && L->frame == 3);
    CHECK(N->x == 0x2D8 && N->y == 0x128);                     /* only moves when the leader does */
    ps2_map_frame(m, PS2_BTN_DOWN, 0, 0);
    for (int f = 1; f < 17; f++) ps2_map_frame(m, 0, 0, 0);
    CHECK(L->y == 0x148 && N->y == 0x138 && N->facing == 3);   /* one tile behind on the path */

    /* walls: holding down eventually stops on a solid tile, idle frame 3 */
    for (int f = 0; f < 200; f++) ps2_map_frame(m, PS2_BTN_DOWN, 0, 0);
    uint16_t y = L->y;
    CHECK(ps2_map_try_move(m, L->y, L->x, 16, 0, false) != PS2_MOVE_OK ||
          ps2_motion_target(m, 0, 1) != NULL);
    ps2_map_frame(m, PS2_BTN_DOWN, 0, 0);
    CHECK(L->y == y && L->timer == 0);

    /* townspeople wander: in whole tiles, at most 5 tiles from home */
    uint16_t hx[32], hy[32];
    ps2_map_begin(m);
    for (int i = 0; i < 32; i++) { hx[i] = m->objects[i].x; hy[i] = m->objects[i].y; }
    uint32_t seed = m->rng_seed;
    int moved = 0, aligned = 1, ranged = 1;
    for (int f = 0; f < 3000; f++) {
        ps2_map_frame(m, 0, 0, 0);
        for (int i = 0; i < 16; i++) {
            Ps2MapObj *o = &m->objects[i];
            if (o->routine != 1) continue;
            if ((uint16_t)(o->x - hx[i]) & 15 || (uint16_t)(o->y - hy[i]) & 15) aligned = 0;
            if (o->range_x < -5 || o->range_x > 5 || o->range_y < -5 || o->range_y > 5) ranged = 0;
        }
    }
    for (int i = 0; i < 16; i++) moved += m->objects[i].x != hx[i] || m->objects[i].y != hy[i];
    CHECK(moved >= 8 && aligned && ranged && m->rng_seed != seed);

    /* same seed, same input: same frames (the RNG is called in slot order) */
    Ps2Game *a = ps2_create(77), *b = ps2_create(77);
    ps2_map_begin(a); ps2_map_begin(b);
    for (int f = 0; f < 500; f++) {
        int k = (f / 40) % 4, held = 1 << k;
        ps2_map_frame(a, held, 0, 0); ps2_map_frame(b, held, 0, 0);
    }
    CHECK(a->rng_seed == b->rng_seed && memcmp(a->objects, b->objects, sizeof a->objects) == 0 &&
          a->party_objs[0].x == b->party_objs[0].x && a->party_objs[0].y == b->party_objs[0].y);
    ps2_destroy(a); ps2_destroy(b);

    /* talk: face the man, press A; he turns and stays put while the text shows */
    m->map = MAP_PASEO; m->map_x = 0x330; m->map_y = 0x140;
    ps2_map_begin(m);
    Ps2MapObj *man = &m->objects[3];
    CHECK(man->x == 0x338 && man->y == 0x138);
    ps2_map_frame(m, PS2_BTN_UP, PS2_BTN_UP, 0);
    CHECK(L->facing == 0 && L->y == 0x148);                    /* blocked by him */
    motion_msgs = 0;
    r = ps2_map_frame(m, 0, PS2_BTN_A, 0);
    CHECK((r & PS2_FRAME_INTERACTED) && motion_msgs == 1 && man->frozen && man->facing == 3);
    for (int f = 0; f < 200; f++) ps2_map_frame(m, 0, 0, 1);
    CHECK(man->x == 0x338 && man->y == 0x138 && man->frozen);
    ps2_map_frame(m, 0, 0, 0);
    CHECK(!man->frozen);

    /* walking out of Paseo's west gate */
    m->map_x = 0x30; m->map_y = 0x80;
    ps2_map_begin(m);
    CHECK(ps2_get_tile_flags(m, 0x88, 0x08) & 2);                   /* the gate is an exit */
    CHECK((ps2_get_tile_flags(m, 0x88, 0x08 - 16) >> 8) == ps2_get_tile_flags(m, 0x88, 0x3F8) >> 8);  /* wraps */
    r = 0;
    for (int f = 0; f < 80 && !(r & PS2_FRAME_MAP_CHANGED); f++) r = ps2_map_frame(m, PS2_BTN_LEFT, 0, 0);
    CHECK((r & PS2_FRAME_MAP_CHANGED) && m->map == MAP_MOTA_OVERWORLD);
    ps2_map_begin(m);
    CHECK(m->scroll_mode == 0 && L->x == m->map_x + 8);        /* the overworld wraps */

    /* Jet Scooter: 2 pixels a frame, the party rides along hidden */
    m->flags[FLAGS_EVENT + 6] = 2; m->jet_scooter = 1;
    m->map_x = m->scooter_x = 0x400; m->map_y = m->scooter_y = 0x400;
    ps2_map_begin(m);
    Ps2MapObj *s = &m->objects[0];
    CHECK(s->id == OBJ_JET_SCOOTER && s->routine == 1 && m->collision_table == ps2_collision_scooter);
    for (int f = 0; f < 8; f++) ps2_map_frame(m, PS2_BTN_RIGHT, 0, 0);
    CHECK(s->x == 0x410 && L->x == 0x40E && (L->render & 2) && !(L->render & 0x80));

    /* a cutscene walks the leader by its joypad script and ends in a scene */
    m->map = MAP_PASEO; m->map_x = 0x2D0; m->map_y = 0x120; m->jet_scooter = 0;
    ps2_map_begin(m);
    ps2_start_cutscene(m, 0);
    CHECK(ps2_take_cutscene(m) == 0 && ps2_take_cutscene(m) == -1);
    r = 0;
    int f = 0;
    for (; f < 1000 && !(r & PS2_FRAME_MODE); f++) r = ps2_map_frame(m, PS2_BTN_RIGHT, 0, 0);
    CHECK((r & PS2_FRAME_CUTSCENE_END) && m->game_mode == GAMEMODE_SCENE && !m->cutscene_flag);
    CHECK(m->map_x == (uint16_t)((0x2D8 - 13 * 16) & 0xFFF0) && m->map_y == (uint16_t)((0x128 + 16 - 48) & 0xFFF0));
    m->game_mode = GAMEMODE_MAP;

    /* Map_EventRun 1: count General_timer down, then reload the map */
    ps2_map_begin(m);
    m->general_timer = 3;
    ps2_set_map_event(m, 0x0001);
    for (f = 0; f < 3; f++) CHECK(!(ps2_map_frame(m, 0, 0, 0) & PS2_FRAME_MAP_CHANGED));
    CHECK(ps2_map_frame(m, 0, 0, 0) & PS2_FRAME_MAP_CHANGED);
    CHECK(ps2_map_event_run(m) == 0);

    /* Map_EventLoad: a map loaded with event 7 runs its interaction at once */
    ps2_set_map_event(m, 0x0700);
    ps2_map_begin(m);
    CHECK(m->interaction_pending && m->interaction_type == 0x2A && ps2_map_event_load(m) == 0);
    ps2_destroy(m);
}

int main(void)
{
    Ps2Callbacks cb = { .yes_no = say_yes, .can_land = can_land };
    ps2_set_callbacks(&g, &cb);
    printf("PS2_BUGFIXES=%d\n", PS2_BUGFIXES);
    test_data(); test_rng(); test_new_game(); test_battle(); test_damage_bug();
    test_level_up(); test_field(); test_shops(); test_save(); test_interact(); test_map(); test_scenes(); test_collision(); test_objects(); test_api(); test_motion();
    printf("%d checks, %d failures\n", checks, failures);
    return failures != 0;
}
