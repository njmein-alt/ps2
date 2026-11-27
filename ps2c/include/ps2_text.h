/* ps2_text.h - character encoding tables (src/data/charset.c) */
#ifndef PS2_TEXT_H
#define PS2_TEXT_H
#include <stdint.h>
#include "ps2_config.h"
extern PS2_API const uint8_t ps2_charset1[128];          /* ASCII -> game code, 0xFF = none */
extern PS2_API const uint8_t ps2_vdp_char_maps[][2];     /* game code -> two name tiles      */
extern PS2_API const unsigned ps2_vdp_char_map_count;
#endif
