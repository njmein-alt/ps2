/* ps2_scenes.h - story scenes (src/game/scenes.c) */
#ifndef PS2_SCENES_H
#define PS2_SCENES_H
#include "ps2.h"
#include "ps2_services.h"

/* Central Tower */
PS2_API uint16_t      ps2_central_tower_outside(Ps2Game *g, unsigned choice);
PS2_API Ps2ShopResult ps2_storage_deposit(Ps2Game *g, unsigned ch, unsigned offset);
PS2_API Ps2ShopResult ps2_storage_withdraw(Ps2Game *g, unsigned offset, unsigned ch);
PS2_API void          ps2_storage_leave(Ps2Game *g);

/* Library: true if the Recorder was traded for the Key Tube */
PS2_API bool ps2_library_enter(Ps2Game *g);
PS2_API void ps2_library_read(Ps2Game *g, unsigned topic);   /* topic 0..4 */

/* Roof: the spaceship to Dezolis (true = flew) */
PS2_API bool ps2_roof(Ps2Game *g);

/* Ustvestia */
extern PS2_API const uint8_t ps2_ustvestia_songs[22][2];
PS2_API bool          ps2_ustvestia_song_available(const Ps2Game *g, unsigned song);
PS2_API uint32_t      ps2_ustvestia_fee(unsigned ch);
PS2_API bool          ps2_ustvestia_talk(Ps2Game *g);
PS2_API Ps2ShopResult ps2_ustvestia_lesson(Ps2Game *g, unsigned ch);

/* The inventor in Kueri */
PS2_API void ps2_inventor(Ps2Game *g);

/* The Governor */
typedef enum { PS2_GOV_FIRST_MISSION, PS2_GOV_LIBRARY, PS2_GOV_LEAVE } Ps2GovernorResult;
PS2_API Ps2GovernorResult ps2_governor(Ps2Game *g);

/* Gaira and Tyler */
PS2_API void ps2_gaira_control_panel(Ps2Game *g);
PS2_API void ps2_tyler_spaceship(Ps2Game *g);

/* Lutz */
typedef enum { PS2_LUTZ_NOTHING, PS2_LUTZ_NEI_SWORD, PS2_LUTZ_PRISM,
               PS2_LUTZ_TO_NOAH, PS2_LUTZ_REST } Ps2LutzResult;
PS2_API Ps2LutzResult ps2_esper_mansion(Ps2Game *g);
#endif
