/*
 * Ps2.Map.cs - map rules: entering a map, exits, random encounters, damage floors.
 *
 * asm: Map_LoadData (logic part), RunMapTransition, ProcessRandomBattle,
 * loc_7108.
 *
 * Tile collision, map objects and the interaction boxes are here too; the
 * frame-by-frame movement that uses them is in Ps2.Motion.cs.
 */
using System;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        public static void ps2_map_enter(Ps2Game g)
        {
            Ps2MapInfo m = ps2_maps[g.map % PS2_MAP_COUNT];
            Ps2MapLayout l = ps2_map_layouts[g.map % PS2_MAP_COUNT];
            g.planet = m.planet;
            g.map_type = (ushort)(m.tileset & 0x0F);
            g.camera_max_y = (ushort)((m.camera_max << 4) & 0xF00);
            g.camera_max_x = (ushort)((m.camera_max << 8) & 0xF00);
            g.formations_index[0] = m.formations[0];
            g.formations_index[1] = m.formations[1];
            ps2_decompress(ps2_map_layout_data, (int)l.bg, g.layout_bg, g.layout_bg.Length);
            ps2_decompress(ps2_map_layout_data, (int)l.fg, g.layout_fg, g.layout_fg.Length);
            g.collide_bg = (m.collision_flags & 0x70) != 0;
            {   /* $FFFFF712: bit 3 -> bit 15, bit 2 -> bit 14; nonzero = the camera stops at the edges */
                uint f = (uint)(m.collision_flags & 0x0F);
                g.scroll_mode = (ushort)((f & 3) | ((f & 8) != 0 ? 0x8000u : 0u) | ((f & 4) != 0 ? 0x4000u : 0u));
            }
            g.collision_table = l.collision;
            ps2_map_patch_layout(g);
            if (g.gen2 != null)
            {
                g.camera_max_y = (ushort)g.gen2.h; g.camera_max_x = (ushort)g.gen2.w;
                if (g.scroll_mode == 0) g.scroll_mode = 3;      /* gen2's maps do not wrap: the camera stops at the edges */
            }
            ps2_hook_sound(g, m.music);
        }

        /* asm: loc_9258 (end of the map loading). The story changes some maps' layouts:
         * on Motavia after Climatrol (Event_flag_Neifirst $C735) the dry lake bed fills with water and each
         * opened dam floods its valleys; on Dezolis the Prism shows four hidden dungeon
         * entrances; in Noah the way on opens once Mother Brain is beaten. */
        static readonly byte[] mota_dam_c72f = {
            0x0F,0x21,0x0C,0x0B,0x2C,0x44,0x0A,0x2C,0xA6,0x0A,0x2D,0x03,0x0A,0x30,0xA9,0x07,0x30,0x43,0x06,0x30,0x95,0x0F,0x2D,0x02,
            0x0F,0x2F,0xA7,0x10,0x2F,0x47,0x17,0x2F,0xA8,0x17,0x30,0x08,0x17,0x38,0xA7,0x18,0x38,0x43,0x20,0x2D,0x1C,0x20,0x49,0x92,
            0x1A,0x38,0x46,0x1A,0x39,0x06,0x1A,0x3F,0xA9,0x15,0x3F,0x45,0x14,0x3F,0xA6,0x14,0x40,0x05,0x14,0x45,0x92,0xFF };   /* loc_17C94 */
        static readonly byte[] mota_dam_c733 = {
            0x21,0x31,0x46,0x27,0x31,0x09,0x28,0x39,0x43,0x2B,0x39,0xA8,0x2B,0x3A,0x03,0x2B,0x3D,0x92,0x21,0x3F,0x46,0x27,0x3F,0xA9,
            0x27,0x3A,0x05,0x2C,0x3C,0x45,0x28,0x28,0x4C,0x34,0x28,0x93,0x2B,0x29,0x07,0x2C,0x2F,0x43,0x2F,0x2F,0xA8,0x2F,0x30,0x03,
            0x30,0x32,0x43,0x33,0x32,0xA8,0x33,0x33,0x05,0x33,0x38,0xA7,0x34,0x38,0x44,0x38,0x38,0x93,0x2B,0x30,0x01,0x2B,0x31,0xA9,
            0x28,0x31,0x43,0x2F,0x33,0x0A,0x30,0x3C,0x41,0x31,0x3C,0xA8,0x31,0x3D,0x06,0x31,0x43,0xA9,0x30,0x43,0x95,0x35,0x39,0x08,
            0x36,0x40,0x42,0x38,0x40,0xA8,0x38,0x41,0x03,0x38,0x44,0x92,0x32,0x40,0x43,0xFF };                                   /* loc_17CDA */
        static readonly byte[] mota_dam_c731 = {
            0x30,0x1D,0x0B,0x30,0x1C,0x46,0x36,0x1C,0xA9,0x36,0x19,0x03,0x36,0x18,0xA6,0x37,0x18,0x41,0x38,0x18,0x93,0x2D,0x1C,0x43,
            0x2C,0x1C,0xA7,0x2C,0x16,0x06,0x29,0x16,0x43,0x28,0x16,0xA7,0x28,0x05,0x11,0x28,0x04,0x94,0x2D,0x16,0x42,0x2F,0x16,0xA9,
            0x2F,0x0D,0x09,0x2F,0x0C,0xA6,0x30,0x0C,0x42,0x32,0x0C,0xA9,0x32,0x0A,0x02,0x32,0x09,0x94,0x20,0x06,0x11,0x20,0x05,0x94,
            0x21,0x10,0x44,0x25,0x10,0xA9,0x25,0x0D,0x03,0x25,0x0C,0xA6,0x26,0x0C,0x43,0xFF };                                   /* loc_17D4A */
        static readonly byte[] mota_dam_c72d = {
            0x1A,0x0F,0x46,0x1A,0x10,0x04,0x1A,0x14,0xA9,0x16,0x14,0x44,0x16,0x11,0x03,0x16,0x10,0xA8,0x11,0x10,0x45,0x10,0x10,0x95,
            0x16,0x15,0x01,0x16,0x16,0xA9,0x10,0x16,0x46,0x0F,0x16,0xA6,0x0F,0x17,0x05,0x1A,0x0B,0x04,0x1A,0x0A,0xA8,0x18,0x0A,0x42,
            0x17,0x0A,0xA7,0x17,0x07,0x03,0x17,0x06,0x94,0x09,0x20,0x4E,0x08,0x20,0x95,0x12,0x1C,0x04,0x12,0x1B,0xA8,0x0C,0x1B,0x46,
            0x0B,0x1B,0xA7,0x0B,0x19,0x02,0x0B,0x18,0xA8,0x07,0x18,0x44,0x06,0x18,0x95,0xFF };                                   /* loc_17DA2 */

        static void patch_blocks(byte[] layout, byte[] p)          /* loc_9302 */
        {
            int i = 0;
            while (p[i] != 0xFF)
            {
                int at = p[i] * 0x60 + p[i + 1];
                byte d0 = p[i + 2];
                i += 3;
                if ((d0 & 0x80) != 0) { layout[at] = d0; continue; }   /* one block */
                for (int n = (d0 & 0x3F) - 1; n >= 0; n--)              /* a run of water ($87) */
                {
                    layout[at] = 0x87;
                    at += (d0 & 0x40) != 0 ? 0x60 : 1;                  /* down, or along */
                }
            }
        }

        public static void ps2_map_patch_layout(Ps2Game g)
        {
            byte[] bg = g.layout_bg;
            if (g.map == MAP_MOTA_OVERWORLD)
            {
                if (g.flags[FLAGS_EVENT + 0x25] == 0) return;            /* $C735 */
                for (int i = 0; i < 0x1800; i++) if (bg[i] == 0x8B) bg[i] = 0x89;
                bg[0x8C0] = 0x89; bg[0xC2C] = 0x89; bg[0xEC8] = 0x89; bg[0xC17] = 0x89;
                if (g.flags[FLAGS_EVENT + 0x1F] != 0) patch_blocks(bg, mota_dam_c72f);
                if (g.flags[FLAGS_EVENT + 0x23] != 0) patch_blocks(bg, mota_dam_c733);
                if (g.flags[FLAGS_EVENT + 0x21] != 0) patch_blocks(bg, mota_dam_c731);
                if (g.flags[FLAGS_EVENT + 0x1D] != 0) patch_blocks(bg, mota_dam_c72d);
                return;
            }
            if (g.map == MAP_DEZOLIS_SKURE)                                /* loc_92CC */
            {
                if (ps2_find_party_item(g, ITEM_PRISM) != 0) return;     /* no Prism: no entrances */
                bg[0x096] = 0x63; bg[0x0EC] = 0x63; bg[0x7B9] = 0x63; bg[0xED0] = 0x63;
                return;
            }
            if (g.map == MAP_NOAH_F1 && g.flags[0x47] != 0)               /* loc_92EE, $C747 */
                g.layout_fg[0x1B0] = 0x28;
        }

        /* C: const uint8_t *p; here the table and the index of p[0] */
        static void go(Ps2Game g, byte[] p, int i)
        {
            g.map = p[i + 0];
            g.map_y = (ushort)(p[i + 1] << 4);
            g.map_x = (ushort)(p[i + 2] << 4);
            g.screen_changed = 1;
        }

        public static int ps2_map_transition(Ps2Game g, ushort y, ushort x)
        {
            byte ty = (byte)(y >> 4), tx = (byte)(x >> 4);
            byte ty2 = (byte)(ty + 2), tx2 = (byte)(tx + 2);
            byte[] t = ps2_map_transitions;                      /* C: p points into this table */
            int p = ps2_maps[g.map % PS2_MAP_COUNT].transitions;
            for (; t[p] != 0xFF; p += 6)
            {
                /* the exit tile must be inside [y, y+2] x [x, x+2] (byte compares) */
                if (ty > t[p + 0] || ty2 < t[p + 0] || tx > t[p + 1] || tx2 < t[p + 1]) continue;
                byte type = t[p + 2];
                if (type == 0)                                       /* loc_6F1C: another map */
                {
                    if (g.map < MAP_ESPER_MANSION_B1 && t[p + 3] >= MAP_ESPER_MANSION_B1)
                    {
                        /* entering a dungeon: remember the way out (Escapipe), where the
                         * party stands (Characters_RAM), not the exit tile ahead of it */
                        g.dungeon_map = g.map;
                        g.dungeon_y = (ushort)(g.party_objs[0].y & 0xFFF0);
                        g.dungeon_x = (ushort)(g.party_objs[0].x & 0xFFF0);
                        gen2_mark_dungeon(g);
                        g.encounter_rate_decreased = 0;
                    }
                    ps2_hook_sound(g, SFX_MAP_CHANGED);
                    go(g, t, p + 3);
                    return PS2_TRANS_MAP;
                }
                if (type == SCENE_ROLF_HOUSE && t[p + 3] == 0x37 && g.chars[CHAR_ROLF].hp == 0)
                {
                    ps2_run_event(g, 0x03);                         /* Interaction_type $303 */
                    return PS2_TRANS_EVENT;
                }
                if (type == SCENE_ROLF_HOUSE && t[p + 3] == 0x3E && g.flags[FLAGS_EVENT + 0x02] == 0)
                    return PS2_TRANS_BLOCKED;                       /* control tower closed */
                if (type == SCENE_ROLF_HOUSE && t[p + 3] == 0x3E)
                {
                    ps2_hook_sound(g, SFX_MAP_CHANGED);
                    go(g, t, p + 3);
                    return PS2_TRANS_MAP;
                }
                g.scene = type;                                     /* a building */
                g.portrait = t[p + 3];
                g.scene_param[0] = t[p + 4];                        /* $FFFFF764 */
                g.scene_param[1] = t[p + 5];                        /* $FFFFF766 */
                g.game_mode = GAMEMODE_SCENE;
                /* loc_6EE6: back out where the party stood (Characters_RAM), in front of the
                 * door - not on the door tile, which would leave it inside the building */
                g.map_y = (ushort)(g.party_objs[0].y & 0xFFF0);
                g.map_x = (ushort)(g.party_objs[0].x & 0xFFF0);
                gen2_mark(g);
                return PS2_TRANS_SCENE;
            }
            /* walked off the edge of a town or dungeon floor */
            if (g.map < MAP_ESPER_MANSION_B1)
                return PS2_TRANS_NONE;
            ps2_hook_sound(g, SFX_MAP_CHANGED);
            go(g, ps2_overworld_exits[g.map - 4], 0);
            return PS2_TRANS_MAP;
        }

        /// <summary>Explore mode (not in the original; the EXPLORE option): no random battles. The
        /// story's own fights (bosses, guards) still happen. Off for the checks.</summary>
        public static bool explore_mode;

        public static bool ps2_random_encounter(Ps2Game g, ushort y, ushort x)
        {
            if (g.encounter_step_flag == 0 || explore_mode) return false;
            /* only on whole tiles (the overworld scooter uses another alignment) */
            if (g.map == MAP_MOTA_OVERWORLD && g.jet_scooter != 0)
            {
                if ((y & 0xF) != 0 || (x & 0xF) != 0) return false;
            }
            else
            {
                if (((y + 8) & 0xF) != 0 || ((x + 8) & 0xF) != 0) return false;
            }
            g.encounter_step_flag = 0;
            ushort group;
            if (g.gen2 != null && (g.map == MAP_MOTA_OVERWORLD || g.map == MAP_DEZOLIS_SKURE))
            {   /* the regions are the original map's: gen2's position scaled to it */
                var (sy, sx) = g.gen2.Scaled(y, x);
                y = (ushort)sy; x = (ushort)sx;
            }
            if (g.map == MAP_MOTA_OVERWORLD)
            {
                uint @base = ENC_MOTA;
                if (g.flags[FLAGS_EVENT + 0x27] != 0) @base += ENC_MOTA_AFTER;   /* after Climatrol */
                if (g.jet_scooter != 0) @base += ENC_MOTA_SCOOTER;
                uint idx = ((y & 0x700u) >> 6) * 3 + ((x & 0xF00u) >> 8);  /* 12 per row */
                group = ps2_encounter_maps[(@base + idx) % 448];
                g.encounter_step_counter++;
                if (g.jet_scooter == 0) g.encounter_step_counter++;
                if (g.encounter_rate_decreased == 0) g.encounter_step_counter += 2;
            }
            else if (g.map == MAP_DEZOLIS_SKURE)
            {
                uint idx = (uint)(((y & 0x700) >> 5) + ((x & 0x700) >> 8));
                group = ps2_encounter_maps[ENC_DEZO + idx % 64];
                g.encounter_step_counter += 2;
                if (g.encounter_rate_decreased == 0) g.encounter_step_counter += 2;
            }
            else
            {
                group = g.flags[FLAGS_EVENT + 0x27] != 0 ? g.formations_index[1] : g.formations_index[0];
                if (group == 0) return false;                       /* no enemies here */
                g.encounter_step_counter += 2;
            }
            g.encounter_step_counter &= 0xFF;
            uint r = ps2_rng(g);
            if ((r & 0xFF) >= (uint)(ushort)(g.encounter_step_counter >> 3))
                return false;
            g.encounter_step_counter = 0;
            uint pick = (r >> 16) & 7;                              /* swap d0: the high word */
            g.battle.formation = ps2_encounter_groups[group % PS2_ENCOUNTER_GROUPS][pick];
            g.game_mode = GAMEMODE_BATTLE;
            return true;
        }

        public static bool ps2_damage_floor_step(Ps2Game g)
        {
            ps2_hook_sound(g, SFX_DANGEROUS_FLOOR);
            bool down = false;
            for (uint p = 0; p <= g.party_count_m1; p++)
            {
                uint id = g.party[p];
                Ps2Stats c = ps2_char(g, id);
                if (c.hp == 0) continue;
                if (--c.hp == 0) { g.character_index = (ushort)id; down = true; }
            }
            return down;
        }

        /* ------------------------------------------------------------------------ */
        /* Layouts and collision                                                    */
        /* ------------------------------------------------------------------------ */

        /* C: (const uint8_t *src, uint8_t *dst, size_t max); src is src[src_off..],
           dst is written from index 0. Returns the bytes written. */
        public static int ps2_decompress(byte[] src, int src_off, byte[] dst, int max)
        {
            int n = 0;
            byte[] buf = new byte[32];
            for (;;)
            {
                byte reps = src[src_off++];
                if ((reps & 0x80) != 0) return n;                /* bmi: end */
                Array.Clear(buf, 0, 32);                         /* uint8_t buf[32] = {0}; */
                uint used = 0;
                for (uint r = 0; r < reps; r++)
                {
                    byte val = src[src_off++];
                    uint mask = (uint)src[src_off + 0] << 24 | (uint)src[src_off + 1] << 16 | (uint)src[src_off + 2] << 8 | src[src_off + 3];
                    src_off += 4;
                    used |= mask;
                    for (int i = 0; i < 32; i++)
                        if ((mask & (0x80000000u >> i)) != 0) buf[i] = val;
                }
                if (reps == 0 || used != 0xFFFFFFFFu)            /* the rest is stored as is */
                    for (int i = 0; i < 32; i++)
                        if ((used & (0x80000000u >> i)) == 0) buf[i] = src[src_off++];
                for (int i = 0; i < 32 && n < max; i++) dst[n++] = buf[i];
            }
        }

        static readonly byte[][] ladder_table = {                  /* asm: loc_718A */
            new byte[] {0xFF,0x00,0x00}, new byte[] {0xFF,0x0C,0x00}, new byte[] {0xFF,0x00,0x10}, new byte[] {0xFF,0x00,0x0B}, new byte[] {0xFF,0x02,0x00},
            new byte[] {0xFF,0x00,0x00}, new byte[] {0xFF,0x01,0xFE}, new byte[] {0xFF,0x03,0x0D}, new byte[] {0x02,0x00,0x00}, new byte[] {0x02,0x00,0x00},
            new byte[] {0xFD,0x00,0x00}, new byte[] {0xFD,0x00,0x00}, new byte[] {0xFD,0x00,0xF3}, new byte[] {0xFF,0xFE,0x10}, new byte[] {0xFF,0x03,0xFD},
            new byte[] {0x02,0x00,0x00}, new byte[] {0x02,0x00,0x00}, new byte[] {0xFD,0x00,0x00}, new byte[] {0xFD,0x00,0x00}, new byte[] {0xFD,0x00,0x00},
            new byte[] {0xFF,0x00,0x00}, new byte[] {0xFF,0x00,0x00}, new byte[] {0xFF,0xF0,0x00},
        };

        /* C: block and bit may be NULL; here they are always written */
        public static byte ps2_map_collision_at(Ps2Game g, int y, int x, bool use_bg,
                                                out byte block, out uint bit)
        {
            if (g.gen2 != null) return gen2_collision(g, y, x, out block, out bit);
            int my = g.camera_max_y, mx = g.camera_max_x;
            if (y < 0) y += my; else if (my != 0 && y >= my) y -= my;    /* the map wraps */
            if (x < 0) x += mx; else if (mx != 0 && x >= mx) x -= mx;
            uint idx = ((uint)(y & 0xFE0) >> 5) * ((uint)mx >> 5) + ((uint)(x & 0xFE0) >> 5);
            byte[] layout = use_bg ? g.layout_bg : g.layout_fg;
            byte b = idx < (uint)g.layout_bg.Length ? layout[idx] : (byte)0;
            block = b;
            bit = (unchecked((uint)(y >> 3)) & 2) | (unchecked((uint)(x >> 4)) & 1);
            return ps2_map_collision[g.collision_table][b];
        }

        public static int ps2_map_try_move(Ps2Game g, ushort y, ushort x, int dy, int dx, bool facing_up)
        {
            uint bit;
            byte block_unused;                                   /* C passes NULL */
            int py = (int)y + dy, px = (int)x + dx;
            if (g.gen2 != null)
            {
                int door = gen2_try_door(g, py, px, facing_up);
                if (door >= 0) return door;
            }
            byte c = ps2_map_collision_at(g, py, px, g.collide_bg, out block_unused, out bit);
            if ((c & (1u << (int)bit)) == 0) return PS2_MOVE_OK;
            if (g.map_type == 2 && !facing_up) return PS2_MOVE_BLOCKED;   /* town doors: walk up into them */
            if ((c & (1u << (int)(bit + 4))) != 0)
            {
                int my = g.camera_max_y, mx = g.camera_max_x;
                if (py < 0) py += my; else if (my != 0 && py >= my) py -= my;
                if (px < 0) px += mx; else if (mx != 0 && px >= mx) px -= mx;
                if (ps2_map_transition(g, unchecked((ushort)py), unchecked((ushort)px)) != PS2_TRANS_NONE)
                    return PS2_MOVE_EXIT;
            }
            return PS2_MOVE_BLOCKED;
        }

        public static bool ps2_map_step_tile(Ps2Game g, ushort y, ushort x)
        {
            ushort no_flag = 0;
            return ps2_map_step_tile_flag(g, y, x, false, ref no_flag);   /* C: step_flag = NULL */
        }

        /* step_flag: the leader's $30, set when a step starts; a damage floor only
         * hurts while it is set (loc_7108). NULL = always. */
        public static bool ps2_map_step_tile_flag(Ps2Game g, ushort y, ushort x, ref ushort step_flag)
        {
            return ps2_map_step_tile_flag(g, y, x, true, ref step_flag);
        }

        /* has_step_flag: false where the C passes step_flag = NULL */
        static bool ps2_map_step_tile_flag(Ps2Game g, ushort y, ushort x, bool has_step_flag, ref ushort step_flag)
        {
            if (g.gen2 != null) return gen2_step(g, y, x);
            byte block; uint bit;
            bool bg = g.map_type == 2 ? true : g.collide_bg;
            byte c = ps2_map_collision_at(g, y, x, bg, out block, out bit);
            if ((c & (1u << (int)(bit + 4))) == 0) return false;
            uint map = g.map, type = g.map_type;

            if (type == 2 && (block == 0x53 || block == 0x72))     /* the edge of a town */
            {
                ps2_hook_sound(g, SFX_MAP_CHANGED);
                go(g, ps2_overworld_exits[map - 4], 0);
                return true;
            }
            if (type == 3)
            {
                if (block == 0x63) goto damage;
                if (block >= 0x50 && block <= 0x62)
                {
                    if (map == MAP_CREVICE_B1)
                    {
                        g.map--; g.map_y = 0xC0; g.map_x = 0x60;
                        g.screen_changed = 1;
                        ps2_hook_sound(g, SFX_FELL_IN_HOLE);
                        return true;
                    }
                    if (map == MAP_CREVICE_GROUND_F)
                    {
                        g.map--;
                        g.map_y = 0x220; g.map_x = 0x2C0;
                        if (y < 0x100) { g.map_y = 0xA0; g.map_x = 0x340; }
                        g.screen_changed = 1;
                        ps2_hook_sound(g, SFX_FELL_IN_HOLE);
                        return true;
                    }
                }
            }
            if (type == 5)
            {
                if (block == 0x1A || block == 0x46 || block == 0x77 || block == 0x78) goto damage;
                if (block == 0x3A) goto ladder;
            }
            if (type == 6)
            {
                if (block == 0x33)                                 /* loc_70D6: towards Mother Brain */
                {
                    if (y > 0x218 || g.flags[0x47] != 0 /* Event_flag_Mother_Brain $C747 */) return false;
                    g.map_y = (ushort)(y & 0xFFF0);
                    g.map_x = 0x210;
                    g.screen_changed = 1;
                    ps2_set_map_event(g, 0x0E00);
                    return true;
                }
                if (block == 4) goto ladder;
            }
            return ps2_map_transition(g, y, x) != PS2_TRANS_NONE;

        damage:
            if (has_step_flag)
            {
                if (step_flag == 0) return false;
                step_flag = 0;
            }
            if (ps2_damage_floor_step(g)) ps2_run_event(g, 0x30);
            return true;

        ladder: {
                int k = (int)map - 0x4E;
                if (k < 0) k = 0;
                byte[] t = ladder_table[k % 23];
                g.map = (ushort)(g.map + (sbyte)t[0]);
                g.map_y = (ushort)((y & 0xFFF0) + (sbyte)t[1] * 32);
                g.map_x = (ushort)((x & 0xFFF0) + (sbyte)t[2] * 32);
                g.screen_changed = 1;
                ps2_hook_sound(g, SFX_FELL_IN_HOLE);
                return true;
            }
        }

        /* ------------------------------------------------------------------------ */
        /* Map objects                                                              */
        /* ------------------------------------------------------------------------ */

        static void put_object(Ps2Game g, uint slot, ushort id, ushort typesub, ushort x, ushort y)
        {
            if (slot >= PS2_MAP_OBJECTS) return;
            g.objects[slot].Clear();
            g.objects[slot].id = id;
            g.objects[slot].type = (byte)(typesub >> 8);
            g.objects[slot].subtype = (byte)typesub;
            g.objects[slot].x = x;
            g.objects[slot].y = y;
        }

        /* arriving in each town moves the story on (who waits at Rolf's house)
           (C: a static local of ps2_map_load_objects) */
        struct ps2_map_load_objects_town
        {
            public byte map, need; public ushort sy, sx;
            public ps2_map_load_objects_town(byte map, byte need, ushort sy, ushort sx)
            {
                this.map = map; this.need = need; this.sy = sy; this.sx = sx;
            }
        }
        static readonly ps2_map_load_objects_town[] ps2_map_load_objects_towns = {
            new ps2_map_load_objects_town(MAP_PASEO, 0xFF, 0xF0, 0x450), new ps2_map_load_objects_town(MAP_ARIMA, 1, 0xF0, 0x530),
            new ps2_map_load_objects_town(MAP_OPUTA, 2, 0x1F0, 0x250),
            new ps2_map_load_objects_town(MAP_ZEMA, 4, 0x6B0, 0x4B0), new ps2_map_load_objects_town(MAP_KUERI, 5, 0x5F0, 0xF0),
            new ps2_map_load_objects_town(MAP_PIATA, 6, 0x6B0, 0x8D0),
        };

        public static bool ps2_map_load_objects(Ps2Game g)
        {
            uint map = g.map;
            foreach (Ps2MapObj o in g.objects) o.Clear();         /* memset(g->objects, 0, sizeof g->objects) */
            byte[] d = ps2_map_object_data;                       /* C: p points into this table */
            int p = (int)(6u * ps2_map_object_lists[map % PS2_MAP_COUNT]);
            uint slot = 0, n = 32;
#if PS2_BUGFIXES
            if (map == 0)                                         /* keep slot 0 for the Jet Scooter */
            {
                slot = 1; n = 31;
                p += 6;      /* and the bug-fixed ObjectData_MotaWorldMap drops its scooter record */
            }
#endif
            if (g.gen2 != null && g.gen2.things != null)
            {   /* one of gen2's own floors: the things of the original's it holds */
                foreach (var t in g.gen2.things)
                {
                    int q = (int)(6u * ps2_map_object_lists[t.map % PS2_MAP_COUNT]) + 6 * t.from;
                    ushort tw = (ushort)(d[q + 0] << 8 | d[q + 1]);
                    put_object(g, (uint)t.slot, (ushort)(((d[q + 0] >> 2) & 0x3F) + 0x14), (ushort)(tw & 0x3FF),
                               (ushort)(d[q + 2] << 8 | d[q + 3]), (ushort)(d[q + 4] << 8 | d[q + 5]));
                    if (t.slot < PS2_MAP_OBJECTS) gen2_place(g.objects[t.slot], t.y, t.x);
                    if (t.slot >= slot) slot = (uint)t.slot + 1;
                }
                n = 0;
            }
            for (; n != 0 && (d[p + 0] | d[p + 1]) != 0; n--, p += 6, slot++)
            {
                ushort w = (ushort)(d[p + 0] << 8 | d[p + 1]);
                put_object(g, slot, (ushort)(((d[p + 0] >> 2) & 0x3F) + 0x14), (ushort)(w & 0x3FF),
                           (ushort)(d[p + 2] << 8 | d[p + 3]), (ushort)(d[p + 4] << 8 | d[p + 5]));
            }
            if (g.gen2 != null)                                   /* gen2's places for them */
                foreach (var kv in g.gen2.objects)
                    if (kv.Key < PS2_MAP_OBJECTS && g.objects[kv.Key].id != 0)
                        gen2_place(g.objects[kv.Key], kv.Value.y, kv.Value.x);
            if (map == 0 && g.flags[FLAGS_EVENT + 0x06] != 0 && ps2_map_event_load(g) == 0)
            {
                gen2_scooter_place(g);
                put_object(g, 0, OBJ_JET_SCOOTER, 0x0006, g.scooter_x, g.scooter_y);  /* event 6 */
            }

            if (map <= MAP_RYUON)
                g.flags[FLAGS_TOWN + map] = (byte)map;            /* the teleport station knows it */

            /* arriving in each town moves the story on (who waits at Rolf's house) */
            ps2_map_load_objects_town[] towns = ps2_map_load_objects_towns;
            int park = -1;
            for (uint i = 0; i < 6; i++)
            {
                if (map != towns[i].map) continue;
                park = (int)i;
                if (g.party_join_next == towns[i].need) g.party_join_next++;
            }
            if (g.flags[FLAGS_EVENT + 0x06] == 2 && park >= 0)     /* scooter waits outside town */
            {
                g.scooter_y = towns[park].sy;
                g.scooter_x = towns[park].sx;
                g.scooter_gen2 = false;
            }

            if (map == MAP_DARUM_TUBE && ps2_find_party_item(g, ITEM_TEIM) == 0)
            {
                ps2_remove_item(g, g.character_index, g.inventory_offset);
                ps2_start_cutscene(g, 2);                         /* Teim meets Darum */
                g.interaction_pending = true;                     /* then Interact_TeimDarum 2 */
                g.interaction_type = 0x302;
                ps2_hook_sound(g, 0x8F);
                return true;
            }
            if (map == MAP_ESPER_MANSION_F1)
            {
                if (g.flags[FLAGS_CHESTS + CHEST_PRISM] == 0)
                    put_object(g, slot, OBJ_DEZO_TREASURE_CHEST, 0x200 | CHEST_PRISM, 0xD8, 0xF8);
                if (g.flags[FLAGS_CHESTS + CHEST_NEI_SWORD] == 0)
                    put_object(g, slot, OBJ_DEZO_TREASURE_CHEST, 0x200 | CHEST_NEI_SWORD, 0xD8, 0xF8);
            }
            if (map == MAP_NOAH_GROUND_F && g.flags[0x45] == 0)   /* Event_flag_Dark_Force $C745 */
                put_object(g, slot, OBJ_DEZO_TREASURE_CHEST, 0x0035, 0x210, 0xD8);  /* the Dark Force event */
            if (g.gen2 != null && slot < PS2_MAP_OBJECTS && g.objects[slot].id != 0 &&
                g.gen2.objects.TryGetValue((int)slot, out var at))     /* that one's place on gen2's map */
                gen2_place(g.objects[slot], at.y, at.x);
            return false;
        }

        static readonly sbyte[][] hitboxes = {                  /* asm: loc_7278 (dx, w, dy, h) */
            new sbyte[] {-8,0x0F,-24,0x0F}, new sbyte[] {-8,0x0F,8,0x0F}, new sbyte[] {-24,0x0F,-8,0x0F}, new sbyte[] {8,0x0F,-8,0x0F},
            new sbyte[] {-8,0x0F,-8,0x0F}, new sbyte[] {-16,0x1F,-16,0x1F}, new sbyte[] {-16,0x1F,-8,8}, new sbyte[] {-16,0x1F,0,0x0F},
            new sbyte[] {-8,0x3F,-48,0x5F}, new sbyte[] {-32,0x3F,-64,0x3F}, new sbyte[] {-88,-80,-24,0x28}, new sbyte[] {-32,0x38,-8,0x10},
            new sbyte[] {-16,0x1F,-8,7}, new sbyte[] {-16,0x1F,-8,0x0F},
        };

        public static Ps2Facing ps2_map_facing(Ps2Game g, ushort y, ushort x, uint dir)
        {
            Ps2Facing f = new Ps2Facing();
            sbyte[] a = hitboxes[dir & 3];
            int x0 = (short)x + a[0], x1 = x0 + (byte)a[1];
            int y0 = (short)y + a[2], y1 = y0 + (byte)a[3];
            for (uint i = 0; i < PS2_MAP_OBJECTS; i++)
            {
                Ps2MapObj o = g.objects[i];
                if (o.id == 0) continue;
                uint hb = o.id - 1 < 69 ? ps2_object_hitbox[o.id - 1] : 4u;
                if (hb == 0 || hb >= 14) continue;
                sbyte[] t = hitboxes[hb];
                int ox = (short)o.x + t[0];
                if ((ushort)ox > (ushort)x1) continue;            /* unsigned compares, as in the ROM */
                if ((ushort)(ox + (byte)t[1]) < (ushort)x0) continue;
                int oy = (short)o.y + t[2];
                if ((ushort)oy > (ushort)y1) continue;
                if ((ushort)(oy + (byte)t[3]) < (ushort)y0) continue;
                f.present = true;
                f.type = o.type;
                f.subtype = o.subtype;
                break;
            }
            f.obj_x = g.objects[0].x;
            f.obj_y = g.objects[0].y;
            return f;
        }
    }
}
