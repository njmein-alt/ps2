/* inventory.c - items and money */
#include "ps2.h"

/* asm: RemoveItemFromInventory2. Removes the item at `offset` and shifts the
 * rest up. An offset of 16 (item not found) behaves like the original, which
 * wrote the zero into the first byte of the character's name. */
void ps2_remove_item(Ps2Game *g, unsigned ch, unsigned offset)
{
    Ps2Stats *c = ps2_char(g, ch);
    c->item_count--;
    if (offset >= PS2_MAX_ITEMS) {
        if (offset == PS2_MAX_ITEMS)
            c->name[0] = 0;
        return;
    }
    for (unsigned i = offset; i + 1 < PS2_MAX_ITEMS; i++)
        c->items[i] = c->items[i + 1];
    c->items[PS2_MAX_ITEMS - 1] = 0;
}

/* asm: AddItemToInventory2. Like the original, it writes at items[count-1]
 * after incrementing and does not check for a full inventory. */
void ps2_add_item(Ps2Game *g, unsigned ch, uint8_t item)
{
    Ps2Stats *c = ps2_char(g, ch);
    c->item_count++;
    if (c->item_count >= 1 && c->item_count <= PS2_MAX_ITEMS)
        c->items[c->item_count - 1] = item;
    else if (c->item_count == PS2_MAX_ITEMS + 1)
        c->name[0] = (char)item;          /* overflow lands in the name, as in the ROM */
}

/* asm: FindInventoryItem. Searches the party in order. On success sets
 * character_index and inventory_offset and returns 0; returns -1 if no one
 * carries the item. */
int ps2_find_party_item(Ps2Game *g, uint8_t item)
{
    for (unsigned p = 0; p <= g->party_count_m1; p++) {
        unsigned ch = g->party[p];
        g->character_index = (uint16_t)ch;
        Ps2Stats *c = ps2_char(g, ch);
        g->inventory_offset = 0;
        for (unsigned i = 0; i < PS2_MAX_ITEMS; i++) {
            if ((c->items[i] & 0x7F) == item)
                return 0;
            g->inventory_offset++;
        }
    }
    return -1;
}

/* asm: AddToCurrentMoney. The original compared the amount added, not the
 * new total, against the cap. */
void ps2_add_money(Ps2Game *g, uint32_t amount)
{
    g->money += amount;
#if PS2_BUGFIXES
    if (g->money >= 99999999u)
        g->money = 99999999u;
#else
    if (amount >= 99999999u)
        g->money = 99999999u;
#endif
}

/* asm: CheckSubtractMoney */
bool ps2_take_money(Ps2Game *g, uint32_t amount)
{
    if (g->money < amount)
        return false;
    g->money -= amount;
    return true;
}

/* asm: CheckIfDoublePrice - prices double on Dezolis when Rolf wears a Magic Cap */
uint32_t ps2_dezolis_price(const Ps2Game *g, uint32_t price)
{
    if (g->planet != 0 && g->chars[CHAR_ROLF].equip[EQ_HEAD] == ITEM_MAGIC_CAP)
        price += price;
    return price;
}

/* asm: CheckPlanetAndCaps - true when on Dezolis and the townspeople can't
 * understand you (no Magic/Mogic Cap on Rolf, or Rolf is dead). */
bool ps2_dezolis_without_cap(const Ps2Game *g)
{
    if (g->planet == 0)
        return false;
    if (g->chars[CHAR_ROLF].hp == 0)
        return true;
    uint8_t cap = g->chars[CHAR_ROLF].equip[EQ_HEAD];
    return !(cap == ITEM_MAGIC_CAP || cap == ITEM_MOGIC_CAP);
}
