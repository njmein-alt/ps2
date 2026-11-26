/*
 * battle.c - the battle system.
 *
 * asm: GameMode_Battle, loc_796 (battle setup), Battle_CheckRoutines and the
 * BattleMode_* routines, the Obj_BattleCharacter / Obj_BattleEnemy objects and
 * their helpers (Character_*, Enemy_*, TechAction_*, EnemyTech_*).
 *
 * How the original works
 *   Each character and enemy is a sprite object. When it is its turn the
 *   object's "attacking" flag is set; the object then works out the whole
 *   action at once (targets, hit checks, damage, HP changes) and plays an
 *   animation. At the animation's impact frame the targets get a "hit" flag,
 *   which shows the damage windows and the action message; after a short
 *   delay each hit object checks its "killed" flag and handles the death.
 *
 * How the port works
 *   ps2_battle_round() runs one round of the FIGHT loop. For each actor it
 *   applies the rules (same order and same random number calls as the ROM),
 *   reports the action through ps2_hook_battle_action(), then processes the
 *   hit and death of every flagged target. The only difference from the ROM is
 *   timing: hits are resolved right after the action instead of at the
 *   animation's impact frame.
 */
#include "ps2.h"
#include "ps2_battle.h"

/* ------------------------------------------------------------------------ */
/* Small helpers                                                            */
/* ------------------------------------------------------------------------ */

#define D0_FAIL 0xFFFFu   /* moveq #-1,d0 as seen by the word-sized adds */

static Ps2Stats *enemy_stats(Ps2Game *g, unsigned slot) { return &g->battle.enemies[slot & 15]; }
static Ps2Fighter *fighter(Ps2Game *g, unsigned f) { return &g->battle.fighter[f & 15]; }

/* Fighter slot numbers: the original addresses Characters_RAM + id*$80, so
 * enemies (Enemies_RAM) start at slot 8. */
static unsigned enemy_fighter_slot(unsigned enemy_slot) { return 8 + enemy_slot; }

/* A word-sized subtract with a floor of zero (subi / bcc / move #0) */
static uint16_t sub_floor(uint16_t v, uint16_t d) { return v >= d ? (uint16_t)(v - d) : 0; }

/* 68000 divu.w: 16-bit quotient; on overflow the register is unchanged */
static uint32_t divu_w(uint32_t dst, uint16_t src)
{
    if (src == 0) return dst;             /* would trap on hardware */
    uint32_t q = dst / src;
    if (q > 0xFFFF) return dst;
    return ((dst % src) << 16) | q;
}

/* ------------------------------------------------------------------------ */
/* Targeting                                                                */
/* ------------------------------------------------------------------------ */

/* asm: Battle_GetEnemyGroup. `target` is the command's target word (0 or the
 * second group's start). Returns the group start to attack (d5); if the chosen
 * group is wiped out it switches to the other one. Sets the enemy name used by
 * messages. */
static uint16_t get_enemy_group(Ps2Game *g, uint16_t target)
{
    Ps2Battle *b = &g->battle;
    int16_t num = b->enemy_num[0];
    uint16_t d5 = target;
    if (d5 != 0)
        num = b->enemy_num[1];
    if (num < 0) {
        d5 = 0;
        if (target == 0)
            d5 = b->group2_start;
    }
    b->enemy_index = (d5 == 0) ? b->enemy_id[0] : b->enemy_id[1];
    return d5;
}

/* asm: Character_TargetEnemy. Picks a random living enemy of group d5.
 * Returns the enemy slot (0..7). The ROM loops until it finds one; a cap is
 * added here so a broken state can't hang the port. */
static unsigned target_random_enemy(Ps2Game *g, uint16_t *d5, uint16_t target)
{
    *d5 = get_enemy_group(g, target);
    for (unsigned tries = 0; tries < 100000; tries++) {
        unsigned slot = ps2_rng(g) & 7;
        if (enemy_stats(g, slot)->hp == 0) continue;
        if (fighter(g, enemy_fighter_slot(slot))->fighter_id != *d5) continue;
        return slot;
    }
    return 0;
}

/* asm: Battle_SetTargetCharacter - flag a living character as a target */
static void target_character(Ps2Game *g, unsigned ch)
{
    if (ps2_char(g, ch)->hp != 0)
        fighter(g, ch)->bstat |= BS_TARGET;
}

/* asm: Battle_SetEnemyDamage - add to the damage shown for group d5 */
static void add_enemy_damage(Ps2Game *g, uint16_t d5, uint16_t d0)
{
    if (d5 == 0) g->battle.enemy_damage[0] += d0;
    else         g->battle.enemy_damage[1] += d0;
}

/* ------------------------------------------------------------------------ */
/* Hit checks                                                               */
/* ------------------------------------------------------------------------ */

/* asm: Character_CheckAttackSuccess2 - roll against `rate` (0..255).
 * Returns d0: the random byte on success, D0_FAIL (and sets no-damage on the
 * target object) on failure. */
static uint16_t roll_success(Ps2Game *g, uint16_t rate, Ps2Fighter *tgt)
{
    if (rate != 0) {
        uint16_t r = (uint16_t)(ps2_rng(g) & 0xFF);
        if (rate >= r)
            return r;
    }
    tgt->bstat |= BS_NO_DAMAGE;
    return D0_FAIL;
}

/* asm: Character_CheckAttackSuccess - dexterity vs. enemy agility */
static uint16_t char_attack_success(Ps2Game *g, const Ps2Stats *ch, const Ps2Stats *en, Ps2Fighter *tgt)
{
#if PS2_BUGFIXES
    uint32_t d0 = (uint32_t)ch->dexterity << 8;
#else
    uint32_t d0 = (uint16_t)(ch->dexterity << 8);   /* lsl.w drops the high byte */
#endif
    d0 = divu_w(d0, en->agility);
    uint16_t q = (uint16_t)d0;
    uint16_t rate = 0xCC;                           /* 80% */
    if (q >= 0x80) {
        rate = 0xE5;                                /* 90% */
        if (q >= 0x180)
            rate = 0xFF;                            /* 100% */
    }
    if (ch->status & ST_DAZED)
        rate >>= 1;
    return roll_success(g, rate, tgt);
}

/* asm: Character_CheckTechSuccess2 */
static uint16_t char_tech_success2(Ps2Game *g, const Ps2Stats *caster, uint16_t rate, Ps2Fighter *tgt)
{
    if (caster->status & ST_CONTE)
        rate >>= 1;
    return roll_success(g, rate, tgt);
}

/* asm: Character_CheckTechSuccess. `target_stats` is whatever a1 points to;
 * its byte 1 is read as the enemy type. `power` is d6. */
static uint16_t char_tech_success(Ps2Game *g, const Ps2Stats *caster, const Ps2Stats *target_stats,
                                  uint16_t rate, uint16_t power, Ps2Fighter *tgt)
{
    Ps2Battle *b = &g->battle;
    bool fail = false;
    if (b->escape_rate == 0 && power == 500)
        fail = true;                               /* Vol, Brose... never work on bosses */
    else if ((b->tech_type & ENEMY_TYPE(target_stats)) == 0)
        fail = true;
    if (fail) {
        b->script_id = 0x1204;                      /* "It didn't work" */
        rate = 0;
    }
    return char_tech_success2(g, caster, rate, tgt);
}

/* asm: EnemyTechSuccessRate ($FF = 100%, $19 = 10%); groups of four by luck */
static const uint8_t enemy_tech_success_rate[32] = {
    0xFF, 0xFF, 0xFF, 0xFF,  0xFF, 0xE5, 0xCC, 0xB2,
    0xCC, 0xB2, 0x99, 0x7F,  0xB2, 0x99, 0x7F, 0x66,
    0x7F, 0x7F, 0x7F, 0x7F,  0x4C, 0x3F, 0x33, 0x19,
    0x33, 0x26, 0x19, 0x7F,  0x66, 0x4C, 0x33, 0x19,
};

/* asm: Enemy_CheckTechSuccess. Returns true when the technique works.
 * `d0_high` is the high word left in d0 by the previous random call; without
 * the bug fix the luck division uses it. */
static bool enemy_tech_success(Ps2Game *g, const Ps2Stats *enemy, const Ps2Stats *target,
                               Ps2Fighter *tgt)
{
    Ps2Battle *b = &g->battle;
#if PS2_BUGFIXES
    uint32_t d0 = target->luck;
#else
    uint32_t d0 = ((uint32_t)b->d0_high << 16) | target->luck;
#endif
    if (target->luck != 0)
        d0 = divu_w(d0, 50);
    uint16_t idx = (uint16_t)d0;
    if (idx >= 3) idx = 3;                          /* luck >= 150 */
    idx = (uint16_t)(idx + ENEMY_TECH_SUCCESS(enemy));
    uint16_t chance = enemy_tech_success_rate[idx & 31];
    if (enemy->status & ST_CONTE)
        chance >>= 1;
    uint16_t r = (uint16_t)(ps2_rng(g) & 0xFF);
    b->d0_high = (uint16_t)(g->rng_last >> 16);
    if (chance > r)
        return true;
    tgt->bstat |= BS_NO_DAMAGE;
    b->d0_high = 0xFFFF;                            /* moveq #-1,d0 */
    return false;
}

/* ------------------------------------------------------------------------ */
/* Damage                                                                   */
/* ------------------------------------------------------------------------ */

/* asm: CheckEnemyAlive (+ Enemy_CheckMaxMoney) */
static void damage_enemy(Ps2Game *g, Ps2Stats *en, Ps2Fighter *tgt, uint16_t dmg)
{
    Ps2Battle *b = &g->battle;
    if (dmg < en->hp) {
        en->hp -= dmg;
        return;
    }
    en->hp = 0;
    tgt->bstat |= BS_KILLED;
    b->total_exp    += ENEMY_EXP(en);
    b->total_meseta += ENEMY_MESETA(en);
#if PS2_BUGFIXES
    if (b->total_exp    > 999999) b->total_exp    = 999999;
    if (b->total_meseta > 999999) b->total_meseta = 999999;
#endif
}

/* asm: Character_CalcAttackDamage. `weapon` is the item held (d3). */
static uint16_t char_attack_damage(Ps2Game *g, const Ps2Stats *ch, Ps2Stats *en, Ps2Fighter *tgt, uint8_t weapon)
{
    uint32_t d0 = (ps2_rng(g) & 0x1F) + 0x54;              /* 84..115 */
    d0 = (uint16_t)(d0 + ch->attack);
    d0 <<= 8;
    d0 = divu_w(d0, (uint16_t)(en->defense * 5 + 100));
    d0 = (uint32_t)(uint16_t)d0 * (uint16_t)(ps2_items[weapon & 0x7F].attack + 2);
#if PS2_BUGFIXES
    d0 >>= 8;
#else
    d0 = (d0 & 0xFFFF0000u) | ((d0 & 0xFFFF) >> 8);        /* lsr.w: high bits lost */
#endif
    uint16_t dmg = (uint16_t)d0;
    damage_enemy(g, en, tgt, dmg);
    return dmg;
}

/* asm: Character_CalcTechDamage - techniques ignore defense */
static uint16_t char_tech_damage(Ps2Game *g, Ps2Stats *en, Ps2Fighter *tgt, uint16_t power)
{
    uint32_t d0 = (ps2_rng(g) & 0x1F) + 0x54;
    d0 = (uint16_t)d0 * (uint32_t)power;
    d0 = divu_w(d0, 100);
    uint16_t dmg = (uint16_t)d0;
    damage_enemy(g, en, tgt, dmg);
    return dmg;
}

/* asm: loc_284C - gun damage */
static uint16_t gun_damage(Ps2Game *g, Ps2Stats *en, Ps2Fighter *tgt, uint16_t power)
{
    uint32_t d0 = (ps2_rng(g) & 0x0F) + 0x5C;              /* 92..107 */
    d0 = (uint16_t)d0 * (uint32_t)power;
    d0 = divu_w(d0, 100);
    uint16_t dmg = (uint16_t)d0;
    damage_enemy(g, en, tgt, dmg);
    return dmg;
}

/* Subtract damage from a character (sub.w / bhi) */
static void damage_character(Ps2Stats *c, Ps2Fighter *tgt, uint16_t dmg)
{
    if (dmg < c->hp) {
        c->hp -= dmg;
    } else {
        c->hp = 0;
        tgt->bstat |= BS_KILLED;
    }
}

/* asm: Enemy_CalcAttackDamage - enemy techniques. Returns d0. */
static uint16_t enemy_tech_damage(Ps2Game *g, Ps2Stats *c, Ps2Fighter *tgt, uint16_t rate)
{
    uint32_t d0 = (ps2_rng(g) & 0x1F) + 0x54;
    d0 = (uint16_t)d0 * (uint32_t)rate;
    d0 = divu_w(d0, 100);
    g->battle.d0_high = (uint16_t)(d0 >> 16);       /* remainder */
    uint16_t dmg = (uint16_t)d0;
    if (c->status & (ST_DEBAN | ST_DEFEND)) {
        dmg >>= 1;
        if (dmg == 0) {
            tgt->bstat |= BS_NO_DAMAGE;
            return 0;
        }
    }
    damage_character(c, tgt, dmg);
    return dmg;
}

/* asm: loc_2AA8 - an enemy's normal attack on character `c` */
static void enemy_attack_damage(Ps2Game *g, Ps2Stats *en, Ps2Stats *c, Ps2Fighter *tgt)
{
    uint32_t d0 = (ps2_rng(g) & 0x3F) + 0x44;              /* 68..131 */
    d0 = (uint16_t)(d0 + en->attack_mod);
    d0 <<= 8;
    d0 = divu_w(d0, (uint16_t)(c->defense * 5 + 100));
    d0 = (uint32_t)(uint16_t)d0 * en->attack_mod;
#if PS2_BUGFIXES
    d0 >>= 8;
#else
    d0 = (d0 & 0xFFFF0000u) | ((d0 & 0xFFFF) >> 8);
#endif
    uint16_t dmg = (uint16_t)d0;
    if (dmg != 0 && (c->status & (ST_DEBAN | ST_DEFEND)))
        dmg >>= 1;
    if (dmg == 0) {
        tgt->bstat |= BS_NO_DAMAGE;
        return;
    }
    if (en->status & ST_DAZED) {                           /* Forsa/Doran: 50% miss */
        uint16_t r = (uint16_t)(ps2_rng(g) & 0xFF);
        if (r >= 0x80) {
            tgt->bstat |= BS_NO_DAMAGE;
            return;
        }
    }
    damage_character(c, tgt, dmg);
}

/* asm: loc_2D64 - random paralysis length 1..3 */
static uint8_t paralysis_turns(Ps2Game *g)
{
    uint8_t r = (uint8_t)ps2_rng(g);
    uint8_t d1 = 1;
    if (r >= 0x4C) { d1++; if (r >= 0x99) d1++; }
    return d1;
}

/* Paralyse an enemy (shared by Rimit and the paralysis gun) */
static void paralyse_enemy(Ps2Game *g, Ps2Stats *en)
{
    uint8_t d1 = paralysis_turns(g);
    if ((en->paralyze & 7) == 0)
        d1 |= PAR_FRESH;
    en->paralyze |= d1;
    g->battle.script_id = 0x120C;                          /* enemy is paralysed */
}

/* ------------------------------------------------------------------------ */
/* Command defaults                                                         */
/* ------------------------------------------------------------------------ */

static const uint8_t char_start_commands[8] = {            /* asm: CharStartCommandsArray */
    CMD_ATTACK, CMD_ATTACK, CMD_ATTACK, CMD_DEFEND, CMD_DEFEND, CMD_ATTACK, CMD_ATTACK, CMD_DEFEND
};

static void store_command(Ps2Game *g, unsigned ch, uint16_t cmd)
{
    Ps2Stats *c = ps2_char(g, ch);
    if (c->equip[EQ_RIGHT] == 0 && c->equip[EQ_LEFT] == 0)
        cmd = CMD_DEFEND;                                  /* no weapon: shield icon */
    Ps2BattleCmd *bc = &g->battle.cmd[ch & 7];
    bc->command = cmd;
    bc->arg = 0;
    bc->target = 0;
}

/* asm: loc_F570 - the character's starting command */
void ps2_battle_default_command(Ps2Game *g, unsigned ch)
{
    store_command(g, ch, char_start_commands[ch & 7]);
}

/* asm: loc_F4F8 - after a technique or item is used. Techniques revert to
 * attack; an item command stays only if the character still carries the item
 * and it isn't flagged "revert after use". */
void ps2_battle_reset_command(Ps2Game *g, unsigned ch)
{
    Ps2BattleCmd *bc = &g->battle.cmd[ch & 7];
    uint16_t cmd = bc->command;
    if (cmd == CMD_TECH)
        cmd = CMD_ATTACK;
    if (cmd == CMD_ITEM) {
        Ps2Stats *c = ps2_char(g, ch);
        cmd = CMD_ATTACK;
        for (unsigned i = 0; i < c->item_count && i < PS2_MAX_ITEMS; i++) {
            if ((c->items[i] & 0x7F) == bc->arg) {
                if (!(ps2_items[bc->arg & 0x7F].flags & ITEMF_REVERT))
                    return;                                /* keep using the item */
                break;
            }
        }
    }
    store_command(g, ch, cmd);
}

/* ------------------------------------------------------------------------ */
/* Character actions                                                        */
/* ------------------------------------------------------------------------ */

typedef enum { ACT_DONE, ACT_REDISPATCH } ActResult;

typedef struct {
    Ps2Game  *g;
    unsigned  ch;          /* acting character id = fighter slot */
    Ps2Stats *c;           /* a3 */
    Ps2Fighter *self;      /* a0 */
    Ps2BattleCmd *cmd;     /* a5 */
    Ps2BattleAction act;   /* what to report */
    bool      acted;       /* false: turn lost without an animation */
} CharCtx;

static void finish_weapon(CharCtx *x, const Ps2WeaponProps *wp)  /* SetWeaponProperties */
{
    x->act.sound = wp->sound;
    x->self->routine = FROUT_ACT;
    x->acted = true;
}

static void finish_tech(CharCtx *x)  /* loc_2540 */
{
    x->act.sound = ps2_tech_props[x->g->battle.technique & 63].sound;
    x->self->routine = FROUT_ACT;
    x->acted = true;
}

/* asm: Character_SetupTechProperties */
static void setup_tech_properties(CharCtx *x)
{
    Ps2Battle *b = &x->g->battle;
    if (b->command_used == CMD_TECH) {
        x->c->tp -= b->tech_tp;
        if (x->c->tp < b->tech_tp)
            ps2_battle_reset_command(x->g, x->ch);  /* can't afford it next turn */
    }
    finish_tech(x);
}

/* asm: Character_UseTechItem - one-shot techniques and consumed items */
static void use_tech_item(CharCtx *x)
{
    Ps2Battle *b = &x->g->battle;
    if (b->command_used != CMD_TECH) {
        uint8_t item = b->item;
        if (item >= ITEM_HEADGEAR) {                 /* equipment isn't consumed */
            finish_tech(x);
            return;
        }
        /* loc_24FE: find the item (full byte compare) and remove it */
        unsigned off = 0;
        for (; off < PS2_MAX_ITEMS; off++)
            if (x->c->items[off] == item) break;
        x->g->inventory_offset = (uint16_t)off;
        ps2_remove_item(x->g, x->ch, off);
    }
    ps2_battle_reset_command(x->g, x->ch);
    setup_tech_properties(x);
}

/* Weapon attack (asm: Character_DoAttack, Character_AllEnemies,
 * BattleAttack_FixedDamage) */
static ActResult char_do_attack(CharCtx *x)
{
    Ps2Game *g = x->g;
    Ps2Battle *b = &g->battle;
    Ps2Stats *c = x->c;

    c->status &= ~ST_DEFEND;
    uint8_t weapon = c->equip[EQ_RIGHT];
    x->cmd->arg = (x->cmd->arg + 1) & 1;
    if (x->cmd->arg == 0) {                          /* second attack: left hand */
        weapon = c->equip[EQ_LEFT];
        if ((ps2_items[weapon & 0x7F].flags & ITEMF_SLOT_MASK) == SLOT_TWO_HAND)
            return ACT_DONE;                         /* two-handed: one swing only */
    }
    if (weapon < ITEM_KNIFE || weapon - ITEM_KNIFE >= PS2_WEAPON_COUNT)
        return ACT_DONE;                             /* nothing to attack with */

    const Ps2WeaponProps *wp = &ps2_weapon_props[weapon - ITEM_KNIFE];
    x->act.kind = PS2_ACT_ATTACK;
    x->act.anim = (uint16_t)x->ch;
    uint16_t d5;

    if (wp->fixed_damage == 0) {
        /* swords, slashers, ... */
        if (wp->range != 0) {
            x->act.anim = 9;                         /* slasher animation */
            if (wp->range == 1) {                    /* whole group */
                d5 = get_enemy_group(g, x->cmd->target);
                for (int s = 4; s >= 0; s--) {
                    Ps2Stats *en = enemy_stats(g, (unsigned)s);
                    if (en->hp == 0) continue;
                    Ps2Fighter *t = fighter(g, enemy_fighter_slot((unsigned)s));
                    if (t->fighter_id != d5) continue;
                    t->bstat |= BS_TARGET;
                    uint16_t d0 = char_attack_success(g, c, en, t);
                    if (d0 != D0_FAIL)
                        d0 = char_attack_damage(g, c, en, t, weapon);
                    add_enemy_damage(g, d5, d0);
                }
                finish_weapon(x, wp);
                return ACT_DONE;
            }
        }
        unsigned s = target_random_enemy(g, &d5, x->cmd->target);
        Ps2Stats *en = enemy_stats(g, s);
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        t->bstat |= BS_TARGET;
        uint16_t d0 = char_attack_success(g, c, en, t);
        if (d0 != D0_FAIL)
            d0 = char_attack_damage(g, c, en, t, weapon);
        add_enemy_damage(g, d5, d0);
        finish_weapon(x, wp);
        return ACT_DONE;
    }

    /* guns: fixed damage */
    x->act.anim = 8;
    uint16_t power = wp->fixed_damage;
    unsigned hits = wp->range;
    if (hits == 1) {
        unsigned s = target_random_enemy(g, &d5, x->cmd->target);
        Ps2Stats *en = enemy_stats(g, s);
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        t->bstat |= BS_TARGET;
        if (power == 1) {
            /* paralysis shot: 60% vs biomonsters, bosses immune */
            b->tech_type = ENEMY_TYPE_BIO;
            uint16_t d0 = char_tech_success(g, c, en, 0x99, power, t);
            if (d0 == D0_FAIL) {
                add_enemy_damage(g, d5, d0);
            } else {
                t->bstat |= BS_NO_DAMAGE;
                if (b->escape_rate == 0) {
                    add_enemy_damage(g, d5, d0);      /* d0 = the random byte */
                } else {
                    t->bstat &= ~BS_NO_DAMAGE;
                    paralyse_enemy(g, en);
                }
            }
        } else {
            uint16_t d0 = char_attack_success(g, c, en, t);
            if (d0 != D0_FAIL)
                d0 = gun_damage(g, en, t, power);
            if (weapon == ITEM_NEI_SHOT)
                t->hits++;
            add_enemy_damage(g, d5, d0);
        }
        finish_weapon(x, wp);
        return ACT_DONE;
    }

    /* multi-hit guns (Vulcan, ...) */
    x->act.anim = 0x0B;
    for (unsigned n = 0; n < (unsigned)(uint16_t)(hits - 1) + 1u; n++) {
        unsigned s = target_random_enemy(g, &d5, x->cmd->target);
        Ps2Stats *en = enemy_stats(g, s);
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        t->bstat |= BS_TARGET;
        uint16_t d0 = D0_FAIL;
        if (!(t->bstat & BS_NO_DAMAGE)) {
            if (t->hits != 0 || char_attack_success(g, c, en, t) != D0_FAIL)
                d0 = gun_damage(g, en, t, power);
        }
        t->hits++;
        add_enemy_damage(g, d5, d0);
        /* loc_2862: stop once group d5 has no living enemy left */
        bool any = false;
        for (unsigned k = 0; k < 5; k++)
            if (enemy_stats(g, k)->hp != 0 && fighter(g, enemy_fighter_slot(k))->fighter_id == d5)
                any = true;
        if (!any) break;
    }
    finish_weapon(x, wp);
    return ACT_DONE;
}

/* asm: loc_2148 - hit every living enemy (Gra and friends) */
static void tech_all_enemies(CharCtx *x, uint16_t rate, uint16_t power)
{
    Ps2Game *g = x->g;
    Ps2Battle *b = &g->battle;
    for (unsigned s = 0; s < 5; s++) {
        Ps2Stats *en = enemy_stats(g, s);
        if (en->hp == 0) continue;
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        t->bstat |= BS_TARGET;
        uint16_t d0 = char_tech_success(g, x->c, en, rate, power, t);
        if (d0 != D0_FAIL)
            d0 = char_tech_damage(g, en, t, power);
        add_enemy_damage(g, 0, d0);
    }
    if (b->enemy_num[1] >= 0)
        b->enemy_damage[1] = b->enemy_damage[0];
    if (b->enemy_num[0] < 0)
        b->enemy_damage[0] = 0;
}

/* Healing/support techniques work on one character (the command target) or
 * on the whole party. */
typedef struct { const uint16_t *list; unsigned count; } CharList;

static CharList one_target(CharCtx *x) { CharList l = { &x->cmd->target, 1 }; return l; }
static CharList whole_party(CharCtx *x) { CharList l = { x->g->party, x->g->party_count_m1 + 1u }; return l; }

/* asm: ProcessTechnique and the TechAction_* routines */
static ActResult process_technique(CharCtx *x, uint8_t tech)
{
    Ps2Game *g = x->g;
    Ps2Battle *b = &g->battle;
    Ps2Stats *c = x->c;
    const Ps2TechData *td = &ps2_techs[tech & 63];

    b->technique = tech;
    b->tech_tp = td->tp;
    b->tech_type = td->flags & 0x60;
    uint16_t power = td->power == 0xFF ? 500 : td->power;      /* d6 */
    x->act.kind = PS2_ACT_TECH;
    x->act.anim = 0x0A;
    if (b->command_used == CMD_TECH && c->tp < td->tp)
        return ACT_REDISPATCH;                                  /* not enough TP */
    uint16_t rate = ps2_tech_props[tech & 63].success;          /* d2 */
    uint16_t d5;

    switch (tech & 63) {
    case TECH_FOI: case TECH_GIFOI: case TECH_NAFOI:
    case TECH_TSU: case TECH_GITHU: case TECH_NATHU:
    case TECH_BROSE: case TECH_GAJ: case TECH_GIGAJ: case TECH_NAGAJ:
    case TECH_GEN: case TECH_VOL: {                             /* TechAction_Foi */
        unsigned s = target_random_enemy(g, &d5, x->cmd->target);
        Ps2Stats *en = enemy_stats(g, s);
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        t->bstat |= BS_TARGET;
        uint16_t d0 = char_tech_success(g, c, en, rate, power, t);
        if (d0 != D0_FAIL)
            d0 = char_tech_damage(g, en, t, power);
        add_enemy_damage(g, d5, d0);
        setup_tech_properties(x);
        return ACT_DONE;
    }

    case TECH_ZAN: case TECH_GIZAN: case TECH_NAZAN:
    case TECH_EIJIA: case TECH_SAVOL:                           /* TechAction_Zan */
        if (b->command_used == CMD_TECH) {
            d5 = get_enemy_group(g, x->cmd->target);
            for (unsigned s = 0; s < 5; s++) {
                Ps2Stats *en = enemy_stats(g, s);
                Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
                if (en->hp == 0 || t->fighter_id != d5) continue;
                t->bstat |= BS_TARGET;
                uint16_t d0 = char_tech_success(g, c, en, rate, power, t);
                if (d0 != D0_FAIL)
                    d0 = char_tech_damage(g, en, t, power);
                add_enemy_damage(g, d5, d0);
            }
            setup_tech_properties(x);
            return ACT_DONE;
        }
        /* used through an item: hits everything, like Gra */
        /* fall through */
    case TECH_GRA: case TECH_GIGRA: case TECH_NAGRA:
    case TECH_SAG: case TECH_GISAG: case TECH_NASAG: case TECH_SAGEN:
        tech_all_enemies(x, rate, power);
        setup_tech_properties(x);
        return ACT_DONE;

    case TECH_SHIFT:                                            /* raise own stats */
        x->cmd->target = (uint16_t)x->ch;
        target_character(g, x->ch);
        if (char_tech_success2(g, c, rate, x->self) != D0_FAIL) {
            x->self->bstat |= BS_NO_DAMAGE;
            b->script_id = 0x1209;
            c->agility += 20; c->dexterity += 20;
            c->attack_mod += 20; c->attack += 20;
        }
        use_tech_item(x);
        return ACT_DONE;

    case TECH_FANBI: {                                          /* damage + drain */
        unsigned s = target_random_enemy(g, &d5, x->cmd->target);
        Ps2Stats *en = enemy_stats(g, s);
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        t->bstat |= BS_TARGET;
        uint16_t d0 = char_tech_success(g, c, en, rate, power, t);
        if (d0 != D0_FAIL) {
            d0 = char_tech_damage(g, en, t, power);
            c->hp += d0;
            if (c->hp > c->max_hp) c->hp = c->max_hp;
        }
        add_enemy_damage(g, d5, d0);
        setup_tech_properties(x);
        return ACT_DONE;
    }

    case TECH_CONTE: case TECH_SHIZA:                           /* status bit 3 */
    case TECH_FORSA: case TECH_DORAN: {                         /* status bit 4 */
        uint16_t script = (tech == TECH_CONTE || tech == TECH_SHIZA) ? 0x120A : 0x120B;
        uint8_t bit = (tech == TECH_CONTE || tech == TECH_SHIZA) ? ST_CONTE : ST_DAZED;
        unsigned s = target_random_enemy(g, &d5, x->cmd->target);
        Ps2Stats *en = enemy_stats(g, s);
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        t->bstat |= BS_TARGET;
        if (char_tech_success(g, c, en, rate, power, t) != D0_FAIL) {
            t->bstat |= BS_NO_DAMAGE;
            if (b->escape_rate != 0) {
                t->bstat &= ~BS_NO_DAMAGE;
                en->status |= bit;
                b->script_id = script;
            }
        }
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_RIMIT: case TECH_RIMET: {                         /* paralysis */
        unsigned s = target_random_enemy(g, &d5, x->cmd->target);
        Ps2Stats *en = enemy_stats(g, s);
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        t->bstat |= BS_TARGET;
        if (char_tech_success(g, c, en, rate, power, t) != D0_FAIL) {
            t->bstat |= BS_NO_DAMAGE;
            if (b->escape_rate != 0) {
                t->bstat &= ~BS_NO_DAMAGE;
                paralyse_enemy(g, en);
            }
        }
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_SHINB: {                                          /* escape */
        x->cmd->target = (uint16_t)x->ch;
        target_character(g, x->ch);
        x->self->bstat |= BS_NO_DAMAGE;
        if (b->escape_rate != 0) {
#if PS2_BUGFIXES
            const Ps2Stats *type_src = enemy_stats(g, 0);
#else
            /* BUG: a1 still points at the caster, so the type check reads
               the caster's paralysis byte and Shinb nearly always fails. */
            const Ps2Stats *type_src = c;
#endif
            if (char_tech_success(g, c, type_src, rate, power, x->self) != D0_FAIL) {
                b->script_id = 0x1202;
                b->escaped = true;
            }
        }
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_SHU: case TECH_SASHU: {                           /* defense +20 */
        CharList l = tech == TECH_SHU ? one_target(x) : whole_party(x);
        for (unsigned i = 0; i < l.count; i++) {
            unsigned id = l.list[i];
            target_character(g, id);
            if (char_tech_success2(g, c, rate, fighter(g, id)) != D0_FAIL) {
                fighter(g, id)->bstat |= BS_NO_DAMAGE;
                b->script_id = 0x120D;
                ps2_char(g, id)->defense += 20;
            }
        }
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_DEBAN: {                                          /* barrier */
        CharList l = whole_party(x);
        for (unsigned i = 0; i < l.count; i++) {
            unsigned id = l.list[i];
            target_character(g, id);
            if (char_tech_success2(g, c, rate, fighter(g, id)) != D0_FAIL) {
                fighter(g, id)->bstat |= BS_NO_DAMAGE;
                ps2_char(g, id)->status |= ST_DEBAN;
            }
        }
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_NER: case TECH_SANER: {                           /* agility +10 */
        CharList l = tech == TECH_NER ? one_target(x) : whole_party(x);
        for (unsigned i = 0; i < l.count; i++) {
            unsigned id = l.list[i];
            target_character(g, id);
            if (char_tech_success2(g, c, rate, fighter(g, id)) != D0_FAIL) {
                fighter(g, id)->bstat |= BS_NO_DAMAGE;
                b->script_id = 0x120E;
                ps2_char(g, id)->agility += 10;
            }
        }
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_RES: case TECH_GIRES: case TECH_NARES:            /* heal */
    case TECH_SAR: case TECH_GISAR: case TECH_NASAR: {
        CharList l = (tech <= TECH_NARES) ? one_target(x) : whole_party(x);
        uint16_t heal = power == 500 ? 10000 : power;
        bool any = false;
        for (unsigned i = 0; i < l.count; i++) {
            unsigned id = l.list[i];
            Ps2Stats *t = ps2_char(g, id);
            target_character(g, id);
            if (char_tech_success2(g, c, rate, fighter(g, id)) == D0_FAIL) continue;
            if (t->hp == 0) continue;
            any = true;
            fighter(g, id)->bstat |= BS_NO_DAMAGE;
            if (t->status & ST_POISON) continue;            /* poisoned: no healing */
            t->hp += heal;
            if (t->hp > t->max_hp) t->hp = t->max_hp;
        }
        if (!any)
            return ACT_REDISPATCH;                          /* target was dead */
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_SAK: case TECH_NASAK: {                           /* full heal, caster dies */
        CharList l = tech == TECH_SAK ? one_target(x) : whole_party(x);
        bool any = false;
        for (unsigned i = 0; i < l.count; i++) {
            unsigned id = l.list[i];
            Ps2Stats *t = ps2_char(g, id);
            target_character(g, id);
            if (char_tech_success2(g, c, rate, fighter(g, id)) == D0_FAIL) continue;
            if (t->hp == 0) continue;
            any = true;
            fighter(g, id)->bstat |= BS_NO_DAMAGE;
            if (t->status & ST_POISON) continue;
            t->hp = t->max_hp;
        }
        if (!any)
            return ACT_REDISPATCH;
        b->script_id = 0x120F;
        c->hp = 0;
        x->self->bstat = (uint8_t)((x->self->bstat & 7) | BS_TARGET | BS_KILLED | BS_NO_DEATH_MSG);
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_ANTI: {                                           /* cure poison */
        unsigned id = x->cmd->target;
        target_character(g, id);
        if (ps2_char(g, id)->hp == 0)
            return ACT_REDISPATCH;
        fighter(g, id)->bstat |= BS_NO_DAMAGE;
        ps2_char(g, id)->status &= ~ST_POISON;
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_REVER: {                                          /* revive */
        unsigned id = x->cmd->target;
        target_character(g, id);
        Ps2Stats *t = ps2_char(g, id);
        if (t->hp != 0)
            return ACT_REDISPATCH;
        Ps2Fighter *f = fighter(g, id);
        f->bstat |= BS_TARGET | BS_NO_DAMAGE;
        t->hp = t->max_hp;
        f->routine = FROUT_WAIT;
        use_tech_item(x);
        return ACT_DONE;
    }

    case TECH_RYUKA: case TECH_HINAS: case TECH_MUSIK: case TECH_MEGID: {
        /* TechAction_Megid: only Megid is a battle technique; it hits all
           enemies at 400 and halves the HP of everyone but Rolf. */
        tech_all_enemies(x, rate, 400);
        for (unsigned i = 0; i <= g->party_count_m1; i++) {
            unsigned id = g->party[i];
            if (id == CHAR_ROLF) continue;
            target_character(g, id);
            Ps2Stats *t = ps2_char(g, id);
            if (t->hp == 0) continue;
            t->hp >>= 1;
            if (t->hp == 0) t->hp = 1;
        }
        setup_tech_properties(x);
        return ACT_DONE;
    }

    default:
        /* Ids past Megid jump outside the table in the ROM; they can't be
           learned, so treat them as doing nothing. */
        return ACT_DONE;
    }
}

/* asm: Character_DoItem */
static ActResult char_do_item(CharCtx *x)
{
    Ps2Game *g = x->g;
    uint8_t item = (uint8_t)x->cmd->arg;
    g->battle.item = item;
    g->item_index = item;
    int tech = -1;
    if (ps2_items[item & 0x7F].flags & ITEMF_BATTLE_USE) {
        switch (item) {
        case ITEM_MONOMATE:     tech = TECH_RES;   break;
        case ITEM_DIMATE:       tech = TECH_GIRES; break;
        case ITEM_TRIMATE:      tech = TECH_NARES; break;
        case ITEM_ANTIDOTE:     tech = TECH_ANTI;  break;
        case ITEM_STAR_MIST:    tech = TECH_NASAR; break;
        case ITEM_MOON_DEW:     tech = TECH_REVER; break;
        case ITEM_SNOW_CROWN:   tech = TECH_DEBAN; break;
        case ITEM_WIND_SCARF:   tech = TECH_ZAN;   break;
        case ITEM_COLOR_SCARF:  tech = TECH_SANER; break;
        case ITEM_STORM_GEAR:   tech = TECH_GIZAN; break;
        case ITEM_CRYSTANISH: case ITEM_CRYST_CAPE: case ITEM_CRYST_CHEST:
                                tech = TECH_GRA;   break;
        case ITEM_GR_SLEEVES:   tech = TECH_SHINB; break;
        case ITEM_FIRE_STAFF:   tech = TECH_FOI;   break;
        case ITEM_CRESCEGEAR: case ITEM_AMBER_ROBE: case ITEM_AEGIS: case ITEM_TRUTH_SLVS:
            x->cmd->target = (uint16_t)x->ch;                /* heals the user */
            tech = TECH_GIRES;
            break;
        default:                                             /* pipes: no effect in battle */
            break;
        }
    }
    if (tech < 0) {                                          /* ItemUsed_NoEffect */
        x->act.kind = PS2_ACT_ITEM_NO_EFFECT;
        x->act.anim = 0x0C;
        ps2_battle_default_command(g, x->ch);
        x->self->routine = FROUT_ACT;
        x->acted = true;
        return ACT_DONE;
    }
    return process_technique(x, (uint8_t)tech);
}

/* asm: Character_CheckAttack - a character's turn */
static void character_turn(Ps2Game *g, unsigned ch)
{
    Ps2Battle *b = &g->battle;
    CharCtx x = { .g = g, .ch = ch, .c = ps2_char(g, ch), .self = fighter(g, ch),
                  .cmd = &b->cmd[ch & 7] };
    x.act.actor = ch;
    g->character_index = (uint16_t)ch;
    Ps2Stats *c = x.c;

    if (c->paralyze != 0) {
        if (x.cmd->command == CMD_ATTACK) {
#if PS2_BUGFIXES
            x.cmd->arg = (x.cmd->arg + 1) & 1;
            if (x.cmd->arg) goto lose_turn;
#else
            /* BUG: toggles the target word instead of the weapon toggle */
            x.cmd->target = (x.cmd->target + 1) & 1;
            if (x.cmd->target) goto lose_turn;
#endif
        }
        if (!(c->paralyze & PAR_CURSE)) {
            if (--c->paralyze == 0)
                ps2_hook_message(g, 0x1222);       /* no longer paralysed */
            goto lose_turn;
        }
        /* Dark Force's curse */
        if ((ps2_rng(g) & 0x0F) == 0) {
            b->script_id = 0x122A;                 /* the curse is lifted */
            b->curse_cured = 1;
            for (unsigned i = 0; i < PS2_CHAR_COUNT; i++) {
                g->chars[i].status &= (uint8_t)~ST_TECH_SEAL;
                g->chars[i].paralyze &= 0xE0;
            }
            goto cursed_turn;
        }
        uint8_t type = c->paralyze & 7;
        if (type == 0)
            goto dispatch;
        b->script_id = (uint16_t)(0x1223 + type);
        if (type == 4) {
            c->paralyze &= 0xF0;
            c->attack = sub_floor(c->attack, 40);
        } else if (type == 5) {
            c->paralyze &= 0xF0;
            c->status |= ST_TECH_SEAL;
        } else if (type == 6) {
            c->paralyze &= 0xF0;
            c->agility = sub_floor(c->agility, 40);
        }
        goto cursed_turn;
    }
    if (c->status & ST_ASLEEP)
        goto lose_turn;

dispatch:
    for (int guard = 0; guard < 4; guard++) {
        uint16_t command = x.cmd->command;
        b->command_used = command;
        ActResult r = ACT_DONE;
        Ps2BattleCmd *cmd = x.cmd;
        switch (command & 3) {
        case CMD_ATTACK: r = char_do_attack(&x); break;
        case CMD_TECH:
            if (c->status & ST_TECH_SEAL) r = ACT_REDISPATCH;
            else r = process_technique(&x, (uint8_t)cmd->arg);
            break;
        case CMD_ITEM:   r = char_do_item(&x); break;
        case CMD_DEFEND:                            /* Character_DoDefense */
            c->status |= ST_DEFEND;
            x.act.kind = PS2_ACT_DEFEND;
            ps2_hook_battle_action(g, &x.act);
            return;
        }
        if (r == ACT_DONE) break;
        ps2_battle_reset_command(g, ch);            /* loc_1FEA, then retry */
    }
    if (x.acted) {
        ps2_hook_battle_action(g, &x.act);
    }
    return;

cursed_turn:                                         /* loc_1CF2 */
    x.self->target = (uint16_t)ch;
    x.self->bstat |= BS_TARGET | BS_NO_DAMAGE;
    x.self->routine = FROUT_ACT;
    b->command_used = CMD_ATTACK;
    x.act.kind = PS2_ACT_LOSE_TURN;
    x.act.anim = 0x0D;
    ps2_hook_battle_action(g, &x.act);
    return;

lose_turn:                                           /* loc_1F62 */
    x.act.kind = PS2_ACT_LOSE_TURN;
    ps2_hook_battle_action(g, &x.act);
}

/* ------------------------------------------------------------------------ */
/* Enemy actions                                                            */
/* ------------------------------------------------------------------------ */

static const uint8_t enemy_target_party_offsets[8] = { 0, 0, 0, 1, 1, 1, 2, 3 };

/* asm: Enemy_TargetCharacter - weighted towards the front of the party.
 * Returns the character id; flags its object and stores character_index. */
static unsigned enemy_target_character(Ps2Game *g)
{
    for (unsigned tries = 0; tries < 100000; tries++) {
        unsigned off = enemy_target_party_offsets[ps2_rng(g) & 7];
        if (off > g->party_count_m1) continue;
        unsigned id = g->party[off];
        if (ps2_char(g, id)->hp == 0) continue;
        Ps2Fighter *f = fighter(g, id);
        f->bstat |= BS_TARGET;
        f->bstat &= ~BS_HIT;
        g->character_index = (uint16_t)id;
        g->battle.d0_high = (uint16_t)(g->rng_last >> 16);
        return id;
    }
    return g->party[0];
}

/* asm: Enemy_GetEnemyAddress - a random living enemy of the actor's own group */
static unsigned enemy_target_ally(Ps2Game *g, Ps2Fighter *self)
{
    Ps2Battle *b = &g->battle;
    int16_t num = b->enemy_num[0];
    uint16_t d5 = self->fighter_id;
    if (d5 == 0) num = b->enemy_num[1];
    if (num < 0) {
        d5 = 0;
        if (self->fighter_id != 0) d5 = b->group2_start;
    }
    for (unsigned tries = 0; tries < 100000; tries++) {
        unsigned s = ps2_rng(g) & 7;
        if (enemy_stats(g, s)->hp == 0) continue;
        Ps2Fighter *t = fighter(g, enemy_fighter_slot(s));
        if (t->fighter_id != d5) continue;
        self->target = (uint16_t)(s + 8);
        t->bstat |= BS_TARGET;
        t->bstat &= ~BS_HIT;
        b->d0_high = (uint16_t)(g->rng_last >> 16);
        return s;
    }
    return 0;
}

typedef struct {
    Ps2Game *g;
    unsigned slot;          /* enemy slot 0..7 */
    Ps2Stats *e;            /* a3 */
    Ps2Fighter *self;       /* a0 */
    Ps2BattleAction act;
} EnemyCtx;

static uint32_t erng(EnemyCtx *x)
{
    uint32_t r = ps2_rng(x->g);
    x->g->battle.d0_high = (uint16_t)(r >> 16);
    return r;
}

/* Normal attack (loc_2A98) */
static void enemy_normal_attack(EnemyCtx *x)
{
    unsigned id = enemy_target_character(x->g);
    x->self->target = (uint16_t)id;
    x->self->routine = FROUT_ACT;
    x->act.kind = PS2_ACT_ENEMY_ATTACK;
    x->act.sound = x->self->attack_sound;
    enemy_attack_damage(x->g, x->e, ps2_char(x->g, id), fighter(x->g, id));
}

/* Damage technique on one character or the whole party */
static void enemy_tech_attack(EnemyCtx *x, uint16_t rate, bool all)
{
    Ps2Game *g = x->g;
    if (!all) {
        unsigned id = enemy_target_character(g);
        x->self->target = (uint16_t)id;
        if (enemy_tech_success(g, x->e, ps2_char(g, id), fighter(g, id)))
            enemy_tech_damage(g, ps2_char(g, id), fighter(g, id), rate);
    } else {                                             /* EnemyTech_TargetAll */
        x->self->target = 0;
        for (unsigned i = 0; i <= g->party_count_m1; i++) {
            unsigned id = g->party[i];
            target_character(g, id);
            if (ps2_char(g, id)->hp == 0) continue;
            if (enemy_tech_success(g, x->e, ps2_char(g, id), fighter(g, id)))
                enemy_tech_damage(g, ps2_char(g, id), fighter(g, id), rate);
        }
    }
    x->self->routine = FROUT_SKILL_OR_DEAD;
}

/* The shared "target one character and roll" opening of most enemy techs */
static unsigned enemy_tech_single(EnemyCtx *x, bool *ok)
{
    unsigned id = enemy_target_character(x->g);
    x->self->target = (uint16_t)id;
    *ok = enemy_tech_success(x->g, x->e, ps2_char(x->g, id), fighter(x->g, id));
    return id;
}

/* asm: loc_2FA4 - try to copy the splitting enemy into a free neighbour slot */
static bool split_into(EnemyCtx *x, int nslot)
{
    Ps2Game *g = x->g;
    if (nslot < 0 || nslot > 7) return false;
    Ps2Fighter *n = fighter(g, enemy_fighter_slot((unsigned)nslot));
    if (n->obj_id != 0 || n->routine != FROUT_ENEMY_DEAD) return false;
    x->self->target = (uint16_t)(nslot + 8);
    *n = *x->self;                                      /* copy the object... */
    n->bstat = BS_TARGET;
    n->routine = FROUT_ENEMY_DEAD;
    *enemy_stats(g, (unsigned)nslot) = *x->e;           /* ...and the stats (with current HP) */
    return true;
}

/* asm: Enemy_ProcessTechnique and EnemyTech_* */
static void enemy_use_tech(EnemyCtx *x, int8_t tech)
{
    Ps2Game *g = x->g;
    Ps2Battle *b = &g->battle;
    x->act.kind = PS2_ACT_ENEMY_TECH;
    x->act.sound = x->self->tech_sound;
    bool ok;

    int16_t d6 = tech;
    if (d6 < 0) {                                        /* EnemyTech_TargetSingle */
        d6 = (int16_t)-d6;
        bool all = (d6 & 1) != 0;
        d6 &= ~1;
        enemy_tech_attack(x, (uint16_t)d6, all);
        return;
    }
    uint16_t rate = (uint16_t)((d6 << 2) & 0x7C);        /* also used as a damage rate */
    switch (d6) {
    case 2:                                              /* TargetAll */
        enemy_tech_attack(x, rate, true);
        return;
    case 3: {                                            /* Paralyze */
        unsigned id = enemy_target_character(g);
        x->self->target = (uint16_t)id;
        Ps2Stats *c = ps2_char(g, id);
        if (c->paralyze != 0) {                          /* already: attack instead */
            x->self->routine = FROUT_ACT;
            x->act.kind = PS2_ACT_ENEMY_ATTACK;
            x->act.sound = x->self->attack_sound;
            enemy_attack_damage(g, x->e, c, fighter(g, id));
            return;
        }
        if (enemy_tech_success(g, x->e, c, fighter(g, id))) {
            c->paralyze = paralysis_turns(g);
            b->script_id = 0x1221;
        }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 4: case 5: {                                    /* Poison / Sleep */
        uint8_t bit = d6 == 4 ? ST_POISON : ST_ASLEEP;
        unsigned id = enemy_target_character(g);
        x->self->target = (uint16_t)id;
        Ps2Stats *c = ps2_char(g, id);
        if (c->status & bit) {
            x->self->routine = FROUT_ACT;
            x->act.kind = PS2_ACT_ENEMY_ATTACK;
            x->act.sound = x->self->attack_sound;
            enemy_attack_damage(g, x->e, c, fighter(g, id));
            return;
        }
        if (enemy_tech_success(g, x->e, c, fighter(g, id))) {
            c->status |= bit;
            b->script_id = d6 == 4 ? 0x121D : 0x1201;
        }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 6: {                                            /* DrainHP */
        unsigned id = enemy_tech_single(x, &ok);
        if (ok) {
            uint16_t eid = x->self->fighter_id == 0 ? b->enemy_id[0] : b->enemy_id[1];
            uint16_t r = 6;
            if (eid == ENEMY_MOSQUITO) r = 2;
            else if (eid == ENEMY_WASPY) r = 4;
            uint16_t d0 = enemy_tech_damage(g, ps2_char(g, id), fighter(g, id), r);
            if (d0 != 0) {
                x->e->hp += d0;
                if (x->e->hp > x->e->max_hp) x->e->hp = x->e->max_hp;
                add_enemy_damage(g, x->self->fighter_id, (uint16_t)(d0 | 0x4000));
            }
        }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 7:                                              /* PlasmaRing (Army Eye) */
        if (++b->plasma_ring_countup < 9) {
            enemy_normal_attack(x);
            return;
        }
        x->self->target = 0;
        for (unsigned i = 0; i <= g->party_count_m1; i++)
            target_character(g, g->party[i]);
        b->script_id = 0x1219;
        b->plasma_ring = true;                           /* battle ends, party taken to Gaira */
        x->self->routine = FROUT_SKILL_OR_DEAD;
        g->map = MAP_GAIRA;
        g->map_y = 0x2B0;
        g->map_x = 0x50;
        ps2_set_map_event(g, 0x0A00);
        return;
    case 8: {                                            /* TurnEvil (Dark Force curse) */
        uint16_t d5 = (uint16_t)erng(x);
        if ((d5 & 3) == 0) { enemy_tech_attack(x, 90, true); return; }
        uint16_t best = 0xFFFF; unsigned pick = 0;
        for (unsigned i = 0; i <= g->party_count_m1; i++) {
            unsigned id = g->party[i];
            target_character(g, id);
            Ps2Fighter *f = fighter(g, id);
            bool was = (f->bstat & BS_TARGET) != 0;
            f->bstat &= ~BS_TARGET;
            if (!was) continue;
            Ps2Stats *c = ps2_char(g, id);
            if (c->paralyze & PAR_CURSE) continue;
            if (best >= c->agility) { best = c->agility; pick = id; }
        }
        if (best & 0x8000) { enemy_tech_attack(x, 90, true); return; }
        unsigned type = (d5 >> 8) & 7;
        if (type == 0 || type == 7) { enemy_tech_attack(x, 90, true); return; }
        target_character(g, pick);
        ps2_char(g, pick)->paralyze = (uint8_t)(type | PAR_CURSE);
        fighter(g, pick)->bstat |= BS_TARGET;
        x->self->target = (uint16_t)pick;
        g->character_index = (uint16_t)pick;
        b->script_id = 0x1223;
        x->self->routine = FROUT_ACT;
        return;
    }
    case 9: case 10: {                                   /* Heal 20 / FullHeal */
        unsigned s = enemy_target_ally(g, x->self);
        Ps2Stats *t = enemy_stats(g, s);
        if (enemy_tech_success(g, x->e, t, fighter(g, enemy_fighter_slot(s)))) {
            if (d6 == 9) {
                uint16_t hp = (uint16_t)(t->hp + 20);
                t->hp = hp < t->max_hp ? hp : t->max_hp;
                add_enemy_damage(g, x->self->fighter_id, 20 | 0x4000);
            } else {
                t->hp = t->max_hp;
            }
        }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 11: case 13: {                                  /* special-looking normal attacks */
        unsigned id = enemy_target_character(g);
        x->self->target = (uint16_t)id;
        enemy_attack_damage(g, x->e, ps2_char(g, id), fighter(g, id));
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 12:                                             /* Split */
        x->self->bstat |= BS_ALT_ANIM;
        if (!split_into(x, (int)x->slot - 1)) {
            x->self->bstat &= ~BS_ALT_ANIM;
            if (!split_into(x, (int)x->slot + 1)) {
                enemy_normal_attack(x);                  /* no room: attack */
                return;
            }
        }
        {
            unsigned ns = x->self->target - 8;
            Ps2Stats *t = enemy_stats(g, ns);
            enemy_tech_success(g, x->e, t, fighter(g, enemy_fighter_slot(ns)));
        }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    case 14: {                                           /* EmptyTP */
        unsigned id = enemy_tech_single(x, &ok);
        if (ok) ps2_char(g, id)->tp = 0;
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 15: {                                           /* AttackDown */
        unsigned id = enemy_tech_single(x, &ok);
        if (ok) {
            Ps2Stats *c = ps2_char(g, id);
            b->script_id = 0x1220;
            c->attack = sub_floor(c->attack, 20);
            c->attack_mod = sub_floor(c->attack_mod, 20);
        }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 16: {                                           /* EmptyDefense */
        unsigned id = enemy_tech_single(x, &ok);
        if (ok) { ps2_char(g, id)->defense = 0; b->script_id = 0x121E; }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 17: case 18: {                                  /* DefenseDown / AgilityDown */
        unsigned id = enemy_tech_single(x, &ok);
        if (ok) {
            Ps2Stats *c = ps2_char(g, id);
            if (d6 == 17) {
                b->script_id = 0x121E;
                c->defense = sub_floor(c->defense, 20);
            } else {
                b->script_id = 0x121F;
#if PS2_BUGFIXES
                c->agility = sub_floor(c->agility, 20);
#else
                c->defense = sub_floor(c->defense, 20);  /* BUG: lowers defense */
#endif
            }
        }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    case 19: {                                           /* InstantKill */
        unsigned id = enemy_tech_single(x, &ok);
        if (ok) {
            ps2_char(g, id)->hp = 0;
            fighter(g, id)->bstat |= BS_KILLED;
        }
        x->self->routine = FROUT_SKILL_OR_DEAD;
        return;
    }
    default:
        /* 0/1 never reach here; larger values jump outside the table */
        enemy_normal_attack(x);
        return;
    }
}

/* asm: BattleEnemy_Wait (loc_2A58) - an enemy's turn */
static void enemy_turn(Ps2Game *g, unsigned slot)
{
    Ps2Battle *b = &g->battle;
    EnemyCtx x = { .g = g, .slot = slot, .e = enemy_stats(g, slot),
                   .self = fighter(g, enemy_fighter_slot(slot)) };
    x.act.actor = enemy_fighter_slot(slot);
    b->command_used = CMD_ATTACK;

    if (x.e->paralyze & 7) {                             /* paralysed: lose the turn */
        x.e->paralyze--;
        x.act.kind = PS2_ACT_LOSE_TURN;
        ps2_hook_battle_action(g, &x.act);
        return;
    }
    int8_t tech = (int8_t)ENEMY_TECH(x.e);
    if (tech != 0) {
        uint8_t rate = ENEMY_TECH_RATE(x.e);
        if (rate == 0xFF) {
            enemy_use_tech(&x, tech);
            ps2_hook_battle_action(g, &x.act);
            return;
        }
        if (rate > (uint8_t)erng(&x)) {
            enemy_use_tech(&x, tech);
            ps2_hook_battle_action(g, &x.act);
            return;
        }
    }
    enemy_normal_attack(&x);
    ps2_hook_battle_action(g, &x.act);
}

/* ------------------------------------------------------------------------ */
/* Hit and death processing                                                 */
/* ------------------------------------------------------------------------ */

/* After an action: what the animation's impact frame and the objects' wait
 * routines do (Battle_AnimateSprites $FD/$F8/$FB, Character_Fight,
 * BattleEnemy_Wait, BattleEnemy_Dead). */
static void resolve_hits(Ps2Game *g)
{
    Ps2Battle *b = &g->battle;
    bool shown = false;
    for (unsigned f = 0; f < PS2_FIGHTERS; f++) {
        Ps2Fighter *o = fighter(g, f);
        if (!(o->bstat & BS_TARGET)) continue;
        if (o->obj_id == 0) { o->bstat = 0; continue; }
        o->bstat |= BS_HIT;
        if (!shown) {
            /* first impact: status windows and the action's message */
            b->command_used = 0xFFFF;
            if (b->script_id)
                ps2_hook_message(g, b->script_id);
            b->script_id = 0;
            shown = true;
        }
        ps2_hook_battle_hit(g, f, (o->bstat & BS_NO_DAMAGE) != 0);

        if (f < 8) {                                     /* character */
            if (o->routine != FROUT_WAIT) { o->bstat = 0; continue; }
            if (o->bstat & BS_KILLED) {
                o->routine = FROUT_SKILL_OR_DEAD;        /* BattleCharacter_Dead */
                if (!(o->bstat & BS_NO_DEATH_MSG)) {
                    g->character_index = (uint16_t)f;
                    ps2_hook_message(g, 0x1206);         /* "X is dead!" */
                }
                ps2_hook_battle_death(g, f);
            }
            o->bstat = 0;
            continue;
        }
        Ps2Stats *e = enemy_stats(g, f - 8);
        if (o->routine != FROUT_WAIT && o->routine != FROUT_ENEMY_DEAD) { o->bstat = 0; continue; }
        if (o->routine == FROUT_ENEMY_DEAD) {            /* a Split copy appearing */
            if (o->bstat & BS_NO_DAMAGE) {
                o->obj_id = 0;
                o->bstat = 0;
            } else {
                if (o->fighter_id == 0) b->enemy_num[0]++; else b->enemy_num[1]++;
                o->routine = FROUT_WAIT;
                o->bstat = 0;
            }
            continue;
        }
        if (o->bstat & BS_KILLED) {
            if (o->fighter_id == 0) b->enemy_num[0]--; else b->enemy_num[1]--;
            o->obj_id = 0;
            o->routine = FROUT_ENEMY_DEAD;
            e->status = 0;
            e->paralyze &= 0xE0;
            ps2_hook_sound(g, SFX_ENEMY_KILLED);
            ps2_hook_battle_death(g, f);
        }
        e->paralyze &= 0xF3;
        o->bstat = 0;
    }
    if (!shown && b->script_id) {
        ps2_hook_message(g, b->script_id);
        b->script_id = 0;
    }
    for (unsigned f = 0; f < PS2_FIGHTERS; f++)
        fighter(g, f)->hits = 0;
}

/* ------------------------------------------------------------------------ */
/* Battle setup                                                             */
/* ------------------------------------------------------------------------ */

/* asm: loc_796 (objects and enemy stats) + the logic part of GameMode_Battle.
 * Returns true if the enemies ambush the party (they act first). */
bool ps2_battle_start(Ps2Game *g, uint16_t formation)
{
    Ps2Battle *b = &g->battle;
    for (unsigned i = 0; i < PS2_FIGHTERS; i++) b->fighter[i] = (Ps2Fighter){0};
    for (unsigned i = 0; i < 16; i++) b->enemies[i] = (Ps2Stats){0};
    b->formation = formation;
    b->total_exp = b->total_meseta = 0;
    b->enemy_damage[0] = b->enemy_damage[1] = 0;
    b->turn_index = 0;
    b->plasma_ring_countup = 0;
    b->curse_cured = 0;
    b->script_id = 0;
    b->escaped = false;
    b->plasma_ring = false;
    for (unsigned i = 0; i < 16; i++) b->turn_order[i][0] = b->turn_order[i][1] = 0;

    /* character objects */
    for (unsigned p = 0; p <= g->party_count_m1; p++) {
        unsigned id = g->party[p];
        Ps2Fighter *f = fighter(g, id);
        f->obj_id = OBJ_BATTLE_CHARACTER;
        f->fighter_id = (uint16_t)id;
        f->routine = ps2_char(g, id)->hp ? FROUT_WAIT : FROUT_SKILL_OR_DEAD;
    }

    /* enemies */
    const Ps2Formation *fm = &ps2_formations[(uint16_t)(formation - 1) % PS2_FORMATION_COUNT];
    b->enemy_id[0] = fm->enemy1;
    b->enemy_num[0] = (int16_t)(fm->count1 - 1);
    b->enemy_id[1] = fm->enemy2;
    b->enemy_num[1] = (int16_t)(fm->count2 - 1);
    b->escape_rate = 0x100;
    b->group2_start = 0;

    unsigned slot = 0;
    for (unsigned grp = 0; grp < 2; grp++) {
        int16_t n = b->enemy_num[grp];
        if (n < 0) break;
        uint16_t start = 0;
        if (grp == 1) {
            start = (uint16_t)(b->enemy_num[0] + 1);
            b->group2_start = start;
            for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++)
                if (b->cmd[ch].target != 0) b->cmd[ch].target = start;
        }
        const Ps2EnemyData *ed = &ps2_enemies[b->enemy_id[grp] % PS2_ENEMY_COUNT];
        for (int i = 0; i <= n; i++, slot++) {
            Ps2Stats *e = enemy_stats(g, slot);
            e->exp = (uint32_t)ed->exp << 16;
            e->level = ed->meseta;
            e->attack_mod = ed->attack;
            e->defense = ed->defense;
            e->paralyze = ed->type;
            e->agility = ed->agility;
            e->hp = e->max_hp = ed->hp;
            e->battle_techs = (uint8_t)ed->tech;
            e->map_techs = ed->tech_rate;
            e->item_count = ed->tech_success;
            Ps2Fighter *f = fighter(g, enemy_fighter_slot(slot));
            f->obj_id = ed->obj_id;
            f->routine = FROUT_WAIT;
            f->fighter_id = start;
            f->attack_sound = ed->attack_sound;
            f->tech_sound = ed->tech_sound;
        }
        if (ed->escape < b->escape_rate)
            b->escape_rate = ed->escape;
    }

    /* ambush: 1 in 8, never in the Mother Brain battle */
    uint16_t first = 0;
    if (formation != FORMATION_MOTHER_BRAIN) {
        uint16_t d0 = (uint16_t)(ps2_rng(g) & 7);
        d0 = d0 == 0 ? 0 : 1;
        first = d0 ^ 1;
    }
    b->enemies_first = first;

    /* loc_F4E8: normalise every character's stored command */
    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++)
        ps2_battle_reset_command(g, ch);

    /* save the characters' stats; they are restored after the battle */
    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++)
        b->saved_chars[ch] = g->chars[ch];

    ps2_hook_sound(g, (formation & 0xFF00) ? MUSIC_THE_PLACE_OF_DEATH : MUSIC_RISE_OR_FALL);
    return first != 0;
}

/* ------------------------------------------------------------------------ */
/* Commands chosen in the menus (CommandAction_*)                           */
/* ------------------------------------------------------------------------ */

/* Returns 0 if `ch` may use command `cmd`, else the message the menu shows. */
uint16_t ps2_battle_check_command(Ps2Game *g, unsigned ch, uint16_t cmd, uint16_t arg)
{
    Ps2Stats *c = ps2_char(g, ch);
    if (c->hp == 0) return 0x0006;
    switch (cmd) {
    case CMD_ATTACK:
        if (c->equip[EQ_RIGHT] == 0 && c->equip[EQ_LEFT] == 0) return 0x1205;
        break;
    case CMD_TECH:
        if (c->battle_techs == 0) return 0x1207;
        if (c->tp < ps2_techs[arg & 63].tp) return 0x0103;
        break;
    case CMD_ITEM:
        if (c->item_count == 0) return 0x0023;
        break;
    }
    return 0;
}

/* asm: CommandAction_Defense (the common store). `target` is the enemy group
 * start or the character id, as the menus produce it. */
void ps2_battle_set_command(Ps2Game *g, unsigned ch, uint16_t cmd, uint16_t arg, uint16_t target)
{
    Ps2BattleCmd *bc = &g->battle.cmd[ch & 7];
    bc->command = cmd;
    bc->arg = arg;
    bc->target = target;
}

/* ------------------------------------------------------------------------ */
/* The FIGHT loop                                                           */
/* ------------------------------------------------------------------------ */

/* asm: loc_F004 - build the turn order for one round */
static void build_turn_order(Ps2Game *g)
{
    Ps2Battle *b = &g->battle;
    for (unsigned i = 0; i < 16; i++) b->turn_order[i][0] = b->turn_order[i][1] = 0;
    unsigned n = 0;
    if (!b->enemies_first) {
        for (unsigned p = 0; p <= g->party_count_m1; p++) {
            unsigned id = g->party[p];
            Ps2Stats *c = ps2_char(g, id);
            if (c->hp == 0) continue;
            uint16_t agi = (uint16_t)((ps2_rng(g) & 0x0F) + c->agility);
            b->turn_order[n][0] = (uint16_t)id; b->turn_order[n][1] = agi; n++;
            if (b->cmd[id].command == CMD_ATTACK) {          /* attackers act twice */
                b->turn_order[n][0] = (uint16_t)id; b->turn_order[n][1] = agi; n++;
            }
        }
    }
    b->enemies_first = 0;
    for (unsigned s = 0; s < 12 && n < 16; s++) {
        Ps2Stats *e = enemy_stats(g, s);
        if (e->hp == 0) continue;
        uint16_t agi = (uint16_t)((ps2_rng(g) & 0x0F) + e->agility);
        b->turn_order[n][0] = (uint16_t)(8 + s); b->turn_order[n][1] = agi; n++;
    }
    /* the ROM's exchange sort: entries 0..14 (the 16th is never compared);
       equal agility swaps */
    for (unsigned i = 0; i < 14; i++) {
        for (unsigned j = i + 1; j <= 14; j++) {
            if (b->turn_order[j][1] >= b->turn_order[i][1]) {
                uint16_t t0 = b->turn_order[i][0], t1 = b->turn_order[i][1];
                b->turn_order[i][0] = b->turn_order[j][0]; b->turn_order[i][1] = b->turn_order[j][1];
                b->turn_order[j][0] = t0; b->turn_order[j][1] = t1;
            }
        }
    }
    b->turn_index = 0;
}

/* asm: loc_F0C0 - has the battle ended? */
static Ps2BattleResult check_end(Ps2Game *g)
{
    bool awake = false;
    for (unsigned p = 0; p <= g->party_count_m1; p++) {
        Ps2Stats *c = ps2_char(g, g->party[p]);
        if (!(c->status & ST_ASLEEP) && c->hp != 0) { awake = true; break; }
    }
    if (!awake)
        return PS2_BATTLE_LOST;
    for (unsigned s = 0; s < 8; s++)
        if (fighter(g, enemy_fighter_slot(s))->obj_id != 0)
            return PS2_BATTLE_CONTINUE;
    return PS2_BATTLE_WON;
}

/* One round of FIGHT with the stored commands (loc_F004..loc_F1D0).
 * Returns PS2_BATTLE_CONTINUE when the round ends with both sides standing;
 * the caller then either runs another round or goes back to the menus. */
Ps2BattleResult ps2_battle_round(Ps2Game *g)
{
    Ps2Battle *b = &g->battle;
    build_turn_order(g);
    for (;;) {
        Ps2BattleResult r = check_end(g);
        if (r != PS2_BATTLE_CONTINUE) {
            if (r == PS2_BATTLE_WON && b->formation == FORMATION_NEIFIRST)
                g->current_sound = MUSIC_ADVANCED;
            return r;
        }
        for (unsigned f = 0; f < PS2_FIGHTERS; f++)
            fighter(g, f)->bstat = 0;

        /* loc_F188: next actor (the index wraps at 16, as in the ROM) */
        uint16_t who = b->turn_order[b->turn_index][0];
        uint16_t agi = b->turn_order[b->turn_index][1];
        if (who == 0 && agi == 0)
            return PS2_BATTLE_CONTINUE;                  /* round over */
        b->turn_index = (b->turn_index + 1) & 15;
        Ps2Fighter *o = fighter(g, who);
        if (o->obj_id == 0 || o->routine == FROUT_SKILL_OR_DEAD)
            continue;
        o->bstat |= BS_ACTING;
        if (who < 8) character_turn(g, who);
        else         enemy_turn(g, who - 8);
        o->bstat &= ~BS_ACTING;
        /* end of the actor's animation: back to waiting */
        if (o->routine == FROUT_ACT || (who >= 8 && o->routine == FROUT_SKILL_OR_DEAD))
            o->routine = FROUT_WAIT;
        resolve_hits(g);
        if (b->escaped || b->plasma_ring)
            return PS2_BATTLE_ESCAPED;
    }
}

/* asm: BattleRun_Check. On failure the enemies get a free round: call
 * ps2_battle_enemies_round(). */
bool ps2_battle_try_run(Ps2Game *g)
{
    Ps2Battle *b = &g->battle;
    ps2_leading_character(g);
    ps2_hook_message(g, 0x1202);
#if PS2_BUGFIXES
    if (b->escape_rate == 0) {
        ps2_hook_message(g, 0x1203);
        return false;
    }
#endif
    uint16_t r = (uint16_t)(ps2_rng(g) & 0xFF);
    if (r <= b->escape_rate)
        return true;
    ps2_hook_message(g, 0x1203);
    return false;
}

/* asm: BattleRun_EnemyAttack - after a failed escape only the enemies act */
Ps2BattleResult ps2_battle_enemies_round(Ps2Game *g)
{
    g->battle.enemies_first = 1;
    return ps2_battle_round(g);
}

/* ------------------------------------------------------------------------ */
/* End of battle                                                            */
/* ------------------------------------------------------------------------ */

/* asm: RestoreCharDataAfterBattle. Stats changed by techniques come back;
 * HP, TP, items and equipment keep their battle values. Only the poison and
 * defend bits of the status survive. */
void ps2_battle_restore_stats(Ps2Game *g)
{
    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++) {
        Ps2Stats *c = &g->chars[ch];
        const Ps2Stats *s = &g->battle.saved_chars[ch];
        c->status &= (ST_POISON | ST_DEFEND);
        c->paralyze = 0;
        c->agility = s->agility; c->luck = s->luck; c->dexterity = s->dexterity;
        c->attack = s->attack; c->attack_mod = s->attack_mod; c->defense = s->defense;
    }
}

/* asm: GenerateRandStatIncrease - increase * (128..383) / 256 */
static uint16_t rand_stat_increase(Ps2Game *g, uint8_t base)
{
    uint16_t d2 = (uint16_t)(int16_t)(int8_t)base;          /* ext.w */
    uint16_t r = (uint16_t)((ps2_rng(g) & 0xFF) + 0x80);
    uint32_t prod = (uint32_t)d2 * r;                        /* mulu.w */
    return (uint16_t)((prod & 0xFFFF) >> 8);                 /* lsr.w #8: low word only */
}

/* asm: Character_ProcessLevelUp. Returns true if `ch` gained a level. Like
 * the ROM it is called repeatedly until it returns false. */
static bool level_up_once(Ps2Game *g, unsigned ch)
{
    Ps2Stats *c = &g->chars[ch];
    ps2_remove_equipment(g, ch);                             /* loc_ADBE */
    bool up = false;
    if (c->level != 50) {
        const Ps2LevelEntry *e = &ps2_level_table[ch][c->level % PS2_LEVELS];
        if (e->exp <= c->exp) {
            up = true;
            ps2_hook_sound(g, SFX_LEVEL_UP);
            g->character_index = (uint16_t)ch;
            ps2_hook_message(g, 0x1214);                     /* gains a level */
            c->level = e->level;
            uint16_t inc;
            inc = rand_stat_increase(g, e->stat[LVSTAT_HP]);
            if (inc) ps2_hook_message(g, 0x1215);
            c->max_hp += inc;
            inc = rand_stat_increase(g, e->stat[LVSTAT_TP]);
            if (inc) ps2_hook_message(g, 0x1216);
            c->max_tp += inc;
            c->strength  += rand_stat_increase(g, e->stat[LVSTAT_STRENGTH]);
            c->mental    += rand_stat_increase(g, e->stat[LVSTAT_MENTAL]);
            c->agility   += rand_stat_increase(g, e->stat[LVSTAT_AGILITY]);
            c->luck      += rand_stat_increase(g, e->stat[LVSTAT_LUCK]);
            c->dexterity += rand_stat_increase(g, e->stat[LVSTAT_DEXTERITY]);
            c->attack    += rand_stat_increase(g, e->stat[LVSTAT_ATTACK]);
            c->defense   += rand_stat_increase(g, e->stat[LVSTAT_DEFENSE]);
            if (e->techs) {
                ps2_hook_message(g, 0x1217);                 /* learned a technique */
                c->battle_techs += e->techs >> 4;
                c->map_techs    += e->techs & 0x0F;
            }
        }
    }
    ps2_apply_equipment(g, ch);                              /* loc_AD4C */
    return up;
}

/* asm: loc_F270 / loc_F308 / loc_F328 - EXP, meseta and level ups */
void ps2_battle_victory(Ps2Game *g)
{
    Ps2Battle *b = &g->battle;
    ps2_hook_sound(g, MUSIC_MOVEMENT);
    ps2_leading_character(g);
    ps2_hook_message(g, 0x1211);                             /* enemies defeated */
    ps2_hook_message(g, 0x1212);                             /* EXP gained */

    unsigned alive = 0;
    for (unsigned p = 0; p <= g->party_count_m1; p++)
        if (ps2_char(g, g->party[p])->hp) alive++;
    if (alive) {
        uint32_t d0 = divu_w(b->total_exp, (uint16_t)alive);
        d0 = (d0 & 0xFFFF) + 1;                              /* always rounds up */
#if PS2_EXP_GAIN == 1
        d0 += d0;
#elif PS2_EXP_GAIN == 2
        d0 <<= 2;
#endif
        g->meseta_value = d0;                                /* EXP_points_buffer */
        for (unsigned p = 0; p <= g->party_count_m1; p++) {
            Ps2Stats *c = ps2_char(g, g->party[p]);
            if (c->hp == 0) continue;
            c->exp += d0;
            if (c->exp >= 9999999) c->exp = 9999999;
        }
    }

    ps2_hook_message(g, 0x1213);                             /* meseta found */
    uint32_t m = b->total_meseta;
#if PS2_MESETA_GAIN == 1
    m += m;
#elif PS2_MESETA_GAIN == 2
    m <<= 2;
#endif
#if PS2_BUGFIXES
    ps2_add_money(g, m);
#else
    g->money += m;
#endif
    g->meseta_value = m;
    ps2_battle_restore_stats(g);

    for (unsigned ch = 0; ch < PS2_CHAR_COUNT; ch++)
        while (level_up_once(g, ch)) { }
    g->game_mode = GAMEMODE_MAP;
}

/* asm: loc_F1F6 - the party lost. Returns true for a real game over (the
 * Neifirst battle sends you back to the map if anyone is still alive). */
bool ps2_battle_defeat(Ps2Game *g)
{
    Ps2Battle *b = &g->battle;
    g->character_index = 0;
    if (b->formation == FORMATION_NEIFIRST) {            /* Nei fought alone */
        for (unsigned i = 0; i < 4; i++) g->party[i] = g->party_backup[i];
        g->party_count_m1 = g->party_count_backup;
    }
    ps2_hook_message(g, 0x121C);
    bool alive = false;
    for (unsigned p = 0; p <= g->party_count_m1; p++)
        if (ps2_char(g, g->party[p])->hp) alive = true;
    if (!alive) {
        ps2_hook_message(g, 0x1208);
    } else if (b->formation == FORMATION_NEIFIRST) {
        g->current_sound = MUSIC_ADVANCED;
        g->game_mode = GAMEMODE_MAP;
        ps2_battle_restore_stats(g);
        return false;
    }
    g->game_mode = GAMEMODE_SEGA;
    ps2_battle_restore_stats(g);
    return true;
}

/* asm: BattleRun_Successful */
void ps2_battle_escaped(Ps2Game *g)
{
    g->game_mode = GAMEMODE_MAP;
    ps2_battle_restore_stats(g);
}
