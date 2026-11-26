/* ps2_save.h - save data in the cartridge's battery RAM format (src/game/save.c) */
#ifndef PS2_SAVE_H
#define PS2_SAVE_H
#include "ps2.h"

#define PS2_SAVE_SIZE 1024        /* one save image                        */
#define PS2_SRAM_SIZE 0x4000      /* 8 slots x 2048 bytes (odd bytes used)  */

PS2_API void ps2_save_image(const Ps2Game *g, uint8_t img[PS2_SAVE_SIZE]);
PS2_API bool ps2_save_image_valid(const uint8_t img[PS2_SAVE_SIZE]);
PS2_API bool ps2_load_image(Ps2Game *g, const uint8_t img[PS2_SAVE_SIZE]);

PS2_API void ps2_sram_write(uint8_t sram[PS2_SRAM_SIZE], unsigned slot, const uint8_t img[PS2_SAVE_SIZE]);
PS2_API bool ps2_sram_read(const uint8_t sram[PS2_SRAM_SIZE], unsigned slot, uint8_t img[PS2_SAVE_SIZE]);
PS2_API bool ps2_sram_slot_used(const uint8_t sram[PS2_SRAM_SIZE], unsigned slot);
#endif
