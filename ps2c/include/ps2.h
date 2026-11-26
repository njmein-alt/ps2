/*
 * ps2.h - Phantasy Star II game logic, translated from the Mega Drive
 * disassembly (innocenthedgehog/ps2disasm, ps2.asm).
 *
 * This is the engine half of a port: game rules and state, with no graphics,
 * sound or input code. Everything that the original drew, played or read from
 * the joypad goes through the hook functions in ps2_hooks.h.
 *
 * Conventions
 *   - Function comments name the original routine (e.g. "asm: Character_CalcAttackDamage").
 *   - PS2_BUGFIXES=1 selects the fixes guarded by `bugfixes = 1` in the
 *     disassembly. With 0 (the default) the original behaviour, bugs included,
 *     is reproduced.
 *   - Integer widths follow the original (16-bit words, 8-bit bytes) wherever
 *     wrap-around or truncation can change a result.
 */
#ifndef PS2_H
#define PS2_H

#include <stdint.h>
#include <stdbool.h>
#include "ps2_ids.h"
#include "ps2_data.h"
#include "ps2_hooks.h"

#ifndef PS2_BUGFIXES
#define PS2_BUGFIXES 0
#endif
#ifndef PS2_DEZO_STEAL_FIX       /* asm: dezo_steal_fix - Shir won't steal on Dezolis */
#define PS2_DEZO_STEAL_FIX 0
#endif
#ifndef PS2_EXP_GAIN             /* asm: exp_gain: 0 normal, 1 double, 2 quadruple */
#define PS2_EXP_GAIN 0
#endif
#ifndef PS2_MESETA_GAIN          /* asm: meseta_gain */
#define PS2_MESETA_GAIN 0
#endif

/* ------------------------------------------------------------------------ */
/* Character / enemy statistics (Character_stats: 64 bytes per entry)       */
/* ------------------------------------------------------------------------ */

/* status byte (offset 0) */
#define ST_DEFEND      0x01   /* defending this turn                       */
#define ST_DEBAN       0x02   /* Deban barrier                              */
#define ST_TECH_SEAL   0x04   /* can't use techniques (Dark Force curse)     */
#define ST_CONTE       0x08   /* tech success halved (Conte on enemies)      */
#define ST_DAZED       0x10   /* attack accuracy halved / enemy: 50% misses  */
#define ST_ASLEEP      0x40
#define ST_POISON      0x80

/* paralyze byte (offset 1). For enemies the same byte also holds the enemy
   type bits (ENEMY_TYPE_BIO / ENEMY_TYPE_ROBOT). */
#define PAR_TIMER_MASK 0x07   /* turns left; or curse type if PAR_CURSE   */
#define PAR_FRESH      0x08   /* enemy: paralysed this round               */
#define PAR_CURSE      0x10   /* Dark Force curse active                   */

#define PS2_MAX_ITEMS  16
#define PS2_NAME_LEN   4

enum { EQ_HEAD, EQ_RIGHT, EQ_LEFT, EQ_BODY, EQ_LEGS, EQ_COUNT };

typedef struct {
    uint8_t  status;          /* ST_*                                   (0)  */
    uint8_t  paralyze;        /* PAR_*; enemies: also type bits          (1)  */
    uint16_t hp, max_hp;      /*                                       (2,4) */
    uint16_t tp, max_tp;      /*                                       (6,8) */
    uint16_t level;           /* enemies: meseta                         ($A) */
    uint32_t exp;             /* enemies: EXP is the high word           ($C) */
    uint16_t strength;        /* $10 */
    uint16_t mental;          /* $12 */
    uint16_t agility;         /* $14 */
    uint16_t luck;            /* $16 */
    uint16_t dexterity;       /* $18 */
    uint16_t attack;          /* $1A  base attack */
    uint16_t attack_mod;      /* $1C  attack with equipment; enemies: attack */
    uint16_t defense;         /* $1E  includes equipment */
    uint8_t  equip[EQ_COUNT]; /* $20  head, right hand, left hand, body, legs */
    uint8_t  battle_techs;    /* $25  enemies: technique */
    uint8_t  map_techs;       /* $26  enemies: technique use rate */
    uint8_t  item_count;      /* $27  enemies: technique success index */
    uint8_t  items[PS2_MAX_ITEMS]; /* $28 */
    char     name[8];         /* $38  4 spaces + 4-letter name */
} Ps2Stats;

/* Enemy views of the shared fields */
#define ENEMY_MESETA(s)          ((s)->level)
#define ENEMY_EXP(s)             ((uint16_t)((s)->exp >> 16))
#define ENEMY_TYPE(s)            ((s)->paralyze)
#define ENEMY_TECH(s)            ((s)->battle_techs)
#define ENEMY_TECH_RATE(s)       ((s)->map_techs)
#define ENEMY_TECH_SUCCESS(s)    ((s)->item_count)

/* ------------------------------------------------------------------------ */
/* Battle state                                                             */
/* ------------------------------------------------------------------------ */

enum { CMD_ATTACK = 0, CMD_TECH = 1, CMD_ITEM = 2, CMD_DEFEND = 3 };

/* Char_battle_commands: 16 bytes per character (only 3 words used) */
typedef struct {
    uint16_t command;         /* CMD_*                                        */
    uint16_t arg;             /* tech/item id; for attacks: weapon toggle      */
    uint16_t target;          /* enemy group start index or character id       */
} Ps2BattleCmd;

/* Battle object status (battle_status, offset 3 of the battle object) */
#define BS_ACTING      0x01
#define BS_ALT_ANIM    0x02
#define BS_NO_DEATH_MSG 0x08
#define BS_NO_DAMAGE   0x10
#define BS_KILLED      0x20
#define BS_HIT         0x40
#define BS_TARGET      0x80

/* Fighter slots: 0..7 = characters by character id, 8..15 = enemy slots 0..7.
 * The original keeps one 128-byte object per slot; only the fields that
 * affect game logic are kept here. */
#define PS2_FIGHTERS   16
enum { FROUT_INIT, FROUT_WAIT, FROUT_ACT, FROUT_SKILL_OR_DEAD, FROUT_ENEMY_DEAD };
typedef struct {
    uint16_t obj_id;          /* 0 = no object (absent / removed)               */
    uint16_t routine;         /* characters: 3 = dead; enemies: 4 = dead        */
    uint8_t  bstat;           /* BS_*                                          */
    uint16_t target;          /* battle_target                                 */
    uint16_t fighter_id;      /* characters: char id; enemies: group start     */
    uint16_t hits;            /* $32: multi-hit counter                        */
    uint8_t  attack_sound;    /* enemies */
    uint8_t  tech_sound;
    uint16_t anim;            /* battle_anim (animation request for the UI)    */
} Ps2Fighter;

typedef struct {
    uint16_t formation;        /* Enemy_formation                              */
    uint16_t enemy_id[2];      /* Enemy_1 / Enemy_2                            */
    int16_t  enemy_num[2];     /* Enemy_num_1/2: alive count - 1 (-1 = none)   */
    uint16_t group2_start;     /* Enemy_group_2_start_num                      */
    uint16_t escape_rate;      /* 0..$100; 0 = can't run (bosses)              */
    uint16_t enemy_damage[2];  /* damage shown for each group this action      */
    uint32_t total_exp;
    uint32_t total_meseta;
    Ps2Stats enemies[16];      /* Enemy_stats (12 are scanned for turn order)  */
    Ps2Fighter fighter[PS2_FIGHTERS];
    Ps2BattleCmd cmd[PS2_CHAR_COUNT];
    uint16_t turn_order[16][2]; /* Battle_turn_order: { fighter, agility }     */
    uint16_t turn_index;
    uint16_t plasma_ring_countup;
    uint16_t command_used;     /* Battle_command_used (-1 after the hit)       */
    uint16_t script_id;        /* Battle_script_ID: message after the action   */
    uint8_t  tech_type;        /* $FFFFF73A: type bits of the technique        */
    uint8_t  tech_tp;          /* Tech_TP_consumption                          */
    uint8_t  technique;        /* Technique_index                              */
    uint8_t  item;             /* Item_index                                   */
    uint16_t enemies_first;    /* $FFFFCC0A: enemies act first (ambush / run)  */
    uint16_t curse_cured;      /* $FFFFCC98 */
    uint16_t enemy_index;      /* Enemy_index: enemy name for messages         */
    uint16_t d0_high;          /* high word of d0 (read by a luck-check bug)    */
    bool     escaped;          /* Shinb worked: leave the battle               */
    bool     plasma_ring;      /* Army Eye's Plasma Ring: taken to Gaira       */
    Ps2Stats saved_chars[PS2_CHAR_COUNT]; /* Battle_character_stats           */
} Ps2Battle;

/* ------------------------------------------------------------------------ */
/* Global game state (the parts of the Mega Drive RAM the logic uses)        */
/* ------------------------------------------------------------------------ */

#define PS2_FLAG_BYTES 256     /* Flag_mem_block $C700-$C7FF                  */
#define FLAGS_TOWN      0x00   /* Town_flags                                  */
#define FLAGS_EVENT     0x10   /* Event_flags                                 */
#define FLAGS_CHESTS    0x80   /* Treasure_chest_flags                        */

/* An object in the map: a party sprite ($E400) or a map object ($E800, a
 * person, chest, door, event spot). The fields after x, y mirror the 64-byte
 * object record the movement code uses - see ps2_motion.h. */
typedef struct {
    uint16_t id;                 /* OBJ_* (0 = free slot)                     */
    uint8_t  type, subtype;      /* $2E/$2F: interaction type and argument     */
    uint16_t x, y;               /* $0A/$0E: position in pixels                */
    uint8_t  render;             /* $02: bit0 delete, bit1 hidden, bit7 drawn  */
    uint8_t  frozen;             /* $03: nonzero while talking (stands still)  */
    uint16_t routine;            /* $22                                       */
    int16_t  x_step, y_step;     /* $14/$18: pixels added each frame           */
    uint16_t sprite_y, sprite_x; /* $1E/$20: screen position + $80             */
    uint16_t frame;              /* $24: mapping frame (facing + walk frame)   */
    int16_t  anim_timer;         /* $26                                       */
    int16_t  timer;              /* $28: step duration / wait timer           */
    uint16_t facing;             /* $2A: 0 up, 3 down, 6 left, 9 right         */
    uint16_t hitbox;             /* $2C: row of the interaction box table      */
    uint16_t step_flag;          /* $30: damage floor hurts once per step      */
    uint16_t anim;               /* $32: walk animation counter                */
    int8_t   range_x, range_y;   /* $34/$35: how far an NPC has wandered       */
} Ps2MapObj;

typedef struct Ps2Game {
    Ps2Stats chars[PS2_CHAR_COUNT];     /* Character_stats                     */
    uint16_t party_count_m1;            /* Party_members_num (count - 1)       */
    uint16_t party_joined;              /* Party_members_joined                */
    uint16_t party_join_next;           /* Party_member_join_next              */
    uint16_t party[8];                  /* Party_member_ID $C608; [4..7] ($C610)
                                           is scratch space for reordering     */
    uint16_t party_backup[4];           /* $C618 (Neifirst battle, reorder)    */
    uint32_t money;                     /* Current_money $C620                 */
    uint16_t party_count_backup;        /* $C624                               */
    uint8_t  storage_count;             /* $C627: the Central Tower item keeper */
    uint8_t  storage[PS2_MAX_ITEMS];    /* $C628  (stored as "character" $18)   */
    uint16_t scratch_c602;              /* $C602: loop counter used by menus   */
    uint16_t map;                       /* Map_index                           */
    uint16_t map_y, map_x;              /* Map_Y_pos / Map_X_pos               */
    uint16_t jet_scooter;               /* Jet_Scooter_flag                    */
    uint16_t scooter_y, scooter_x;
    uint16_t planet;                    /* 0 Motavia, 1 Dezolis                */
    uint16_t save_map, save_y, save_x;  /* $C646: where the last Data Memory save was */
    uint16_t dungeon_map, dungeon_y, dungeon_x; /* $C64C: last dungeon entrance (Escapipe) */
    uint16_t save_planet;               /* $C65A: planet of the last save      */
    uint16_t save_town;                 /* $C65C: which Data Memory (town)     */
    char     names[8][PS2_NAME_LEN];    /* Character_names $C660 (ASCII here)  */
    uint8_t  flags[PS2_FLAG_BYTES];     /* town/event/chest flags              */

    /* encounters */
    uint16_t formations_index[2];       /* Formations_index_1/2                */
    uint16_t encounter_step_flag;
    uint16_t encounter_step_counter;
    uint16_t encounter_rate_decreased;  /* Hidapipe                            */

    uint32_t rng_seed;                  /* RNG_seed                            */
    uint32_t rng_last;                  /* d0 returned by the last ps2_rng()   */
    uint8_t  game_mode;                 /* Game_mode_index (GAMEMODE_*)        */
    int16_t  screen_changed;            /* Screen_changed_flag: -1 = reload map */
    uint16_t scene;                     /* Scene_index (SCENE_*)               */
    uint16_t portrait;                  /* Portrait_index                      */
    uint16_t scene_param[2];            /* $FFFFF764/$F766: price rate, shop id... */
    uint16_t map_type;                  /* $FFFFF710: tileset type of the map  */
    uint16_t camera_max_y, camera_max_x;/* map size in pixels                  */
    uint8_t  collision_table;           /* index into ps2_map_collision        */
    bool     collide_bg;                /* collision uses the BG layout        */
    Ps2MapObj objects[32];              /* map objects ($E800)                 */
    Ps2MapObj party_objs[16];           /* party sprites ($E400, 4 used)       */

    /* per-frame map state (motion.c) */
    uint16_t pos_table[64][2];          /* Character_pos_table: leader x, y    */
    uint16_t pos_index;                 /* Character_pos_table_index (bytes)   */
    uint16_t camera_y, camera_x;        /* Camera_Y/X_pos_BG                   */
    int16_t  camera_step_y, camera_step_x; /* Camera_*_step_counter            */
    uint16_t scroll_mode;               /* $FFFFF712: 0 = the map wraps        */
    uint16_t cutscene_flag;             /* Cutscene_flag                       */
    uint16_t cutscene_index;            /* Cutscene_index                      */
    uint16_t cutscene_frame;            /* Cutscene_input_frame                */
    uint8_t  cutscene_joypad;           /* high byte of Cutscene_joypad        */
    uint8_t  joy_held, joy_pressed;     /* Joypad_held / Joypad_pressed        */
    uint16_t general_timer;             /* General_timer                       */
    uint16_t event_map, event_y, event_x; /* $FFFFF748: map after a timed event */
    uint16_t opening_text;              /* $FFFFF780: next opening-demo text   */
    bool     interaction_pending;       /* Interaction_routine set by a map event */
    uint16_t interaction_type;          /* Interaction_type to run             */
    bool     talking;                   /* an NPC was frozen by Map_Interact   */
    uint16_t d6;                        /* register d6 between object routines */
    int16_t  shake[4];                  /* screen shake offsets (event run 2/3) */
    uint8_t  layout_bg[0x1800];         /* Map_layout_BG: one byte per 32x32   */
    uint8_t  layout_fg[0x1800];         /* Map_layout_FG                       */
    int16_t  cutscene_started;          /* last cutscene started, for the host (-1 none) */

    /* scratch variables the original keeps in RAM between routines */
    uint16_t character_index;           /* Character_index                     */
    uint16_t character_index_2;         /* Character_index_2                   */
    uint16_t inventory_offset;          /* Inventory_offset                    */
    uint8_t  item_index;                /* Item_index                          */
    uint32_t meseta_value;              /* Meseta_value / EXP_points_buffer    */
    uint8_t  current_sound;             /* Current_sound (map music)           */

    Ps2Battle battle;
    Ps2Stats gaira_saved_chars[PS2_CHAR_COUNT]; /* $FFFFDA00: kit taken at Gaira */

    Ps2Callbacks cb;                    /* host callbacks (ps2_set_callbacks)  */

    /* bytes of $C600-$C6FF the port doesn't interpret, kept so a loaded
       save is written back unchanged */
    uint8_t  raw_c600[256];
} Ps2Game;

/* Map_event_load ($C710, byte) / Map_event_run ($C711): written together as
   a word by the original ("move.w #$0A00,(Map_event_load)") */
static inline void ps2_set_map_event(Ps2Game *g, uint16_t w)
{
    g->flags[FLAGS_EVENT] = (uint8_t)(w >> 8);
    g->flags[FLAGS_EVENT + 1] = (uint8_t)w;
}
static inline uint8_t ps2_map_event_load(const Ps2Game *g) { return g->flags[FLAGS_EVENT]; }
static inline uint8_t ps2_map_event_run(const Ps2Game *g)  { return g->flags[FLAGS_EVENT + 1]; }

/* Cutscene_flag / Cutscene_index / Cutscene_input_frame: the leader walks
   by the joypad script ps2_cutscene_data (played by ps2_map_frame) */
static inline void ps2_start_cutscene(Ps2Game *g, uint16_t n)
{
    g->cutscene_flag = 1;
    g->cutscene_index = n;
    g->cutscene_frame = 0;
    g->cutscene_started = (int16_t)n;
}

/* ------------------------------------------------------------------------ */
/* Core API                                                                 */
/* ------------------------------------------------------------------------ */

/* rng.c  (asm: UpdateRNGSeed). Returns the full d0 value the original leaves:
   low word = random, high word = high word of the previous seed. */
PS2_API uint32_t ps2_rng(Ps2Game *g);

/* party.c */
static inline Ps2Stats *ps2_char(Ps2Game *g, unsigned id) { return &g->chars[id & 7]; }
static inline unsigned ps2_party_size(const Ps2Game *g) { return g->party_count_m1 + 1u; }
PS2_API void ps2_set_initial_stats(Ps2Game *g);               /* SetCharInitialStats */
PS2_API void ps2_apply_equipment(Ps2Game *g, unsigned ch);    /* loc_AD4C            */
PS2_API void ps2_remove_equipment(Ps2Game *g, unsigned ch);   /* loc_ADBE            */
PS2_API void ps2_apply_all_equipment(Ps2Game *g);             /* SetCharEquipment    */
PS2_API unsigned ps2_leading_character(Ps2Game *g);           /* DetectLeadingCharacter */

/* inventory.c */
PS2_API void ps2_remove_item(Ps2Game *g, unsigned ch, unsigned offset); /* RemoveItemFromInventory2 */
PS2_API void ps2_add_item(Ps2Game *g, unsigned ch, uint8_t item);      /* AddItemToInventory2 */
PS2_API int  ps2_find_party_item(Ps2Game *g, uint8_t item);            /* FindInventoryItem */
PS2_API void ps2_add_money(Ps2Game *g, uint32_t amount);               /* AddToCurrentMoney */
PS2_API bool ps2_take_money(Ps2Game *g, uint32_t amount);              /* CheckSubtractMoney */
PS2_API uint32_t ps2_dezolis_price(const Ps2Game *g, uint32_t price);  /* CheckIfDoublePrice */
PS2_API bool ps2_dezolis_without_cap(const Ps2Game *g);                /* CheckPlanetAndCaps */

/* newgame.c */
PS2_API void ps2_new_game(Ps2Game *g);
PS2_API void ps2_set_char_names(Ps2Game *g);                  /* SetCharNames */

#endif
