/* ps2_services.h - towns: shops, hospital, clone lab, data memory, teleport,
 * Rolf's house (src/game/services.c) */
#ifndef PS2_SERVICES_H
#define PS2_SERVICES_H
#include "ps2.h"
#include "ps2_battle.h"

#define PS2_STORE_COUNT 25
extern PS2_API const uint8_t ps2_store_items[PS2_STORE_COUNT][6];   /* 0 = empty slot */

typedef enum { PS2_SHOP_WEAPONS, PS2_SHOP_ARMOR, PS2_SHOP_ITEMS } Ps2ShopKind;
typedef enum { PS2_SHOP_OK, PS2_SHOP_FULL, PS2_SHOP_DECLINED, PS2_SHOP_NO_MONEY } Ps2ShopResult;
typedef enum { PS2_STEAL_WEAPON, PS2_STEAL_ARMOR, PS2_STEAL_ITEM, PS2_STEAL_ROOM } Ps2StealTable;
typedef enum { PS2_HOUSE_NOTHING_NEW, PS2_HOUSE_NEW_MEMBER, PS2_HOUSE_SHIR_RETURNS } Ps2HouseEvent;

/* Shops. ps2_shop_enter returns 0, or 0x0810 if the shopkeeper can't
 * understand you (Dezolis without a Magic Cap). */
PS2_API uint16_t      ps2_shop_enter(Ps2Game *g, Ps2ShopKind kind);
PS2_API uint32_t      ps2_shop_price(const Ps2Game *g, uint8_t item);
PS2_API Ps2ShopResult ps2_shop_buy(Ps2Game *g, Ps2ShopKind kind, uint8_t item, unsigned ch, bool buy_anyway);
PS2_API uint32_t      ps2_shop_sell(Ps2Game *g, unsigned ch, unsigned offset, bool confirm);
PS2_API void          ps2_shop_leave(Ps2Game *g, Ps2ShopKind kind);    /* may trigger Shir */
PS2_API bool          ps2_process_steal(Ps2Game *g, Ps2StealTable table);

/* Hospital: `town_rate` is the per-member price the building sets. */
PS2_API uint32_t      ps2_hospital_heal_price(Ps2Game *g, uint16_t town_rate);
PS2_API Ps2ShopResult ps2_hospital_heal(Ps2Game *g, uint16_t town_rate);
PS2_API Ps2ShopResult ps2_hospital_cure(Ps2Game *g, unsigned ch);

/* Clone lab */
PS2_API uint32_t      ps2_clone_lab_price(Ps2Game *g, unsigned ch);
PS2_API Ps2ShopResult ps2_clone_lab_revive(Ps2Game *g, unsigned ch);
PS2_API void          ps2_clone_lab_after_nei(Ps2Game *g);

/* Data memory */
PS2_API bool ps2_exp_to_next_level(Ps2Game *g, unsigned ch, uint32_t *need);
PS2_API void ps2_data_memory_mark(Ps2Game *g, uint16_t town);

/* Teleport station */
PS2_API bool          ps2_teleport_available(Ps2Game *g);
PS2_API Ps2ShopResult ps2_teleport(Ps2Game *g, uint8_t town_map);

/* Rolf's house */
PS2_API void          ps2_rolf_house_start(Ps2Game *g);
PS2_API Ps2HouseEvent ps2_rolf_house_visit(Ps2Game *g);
PS2_API void          ps2_rolf_house_reorganize(Ps2Game *g, const uint16_t *chosen, unsigned n);

#endif
