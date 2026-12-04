// Ps2.Warp.cs - not in the original: the map menu's WARP (Ps2MapMenu), which takes the party to
// any town, dungeon floor or part of the open land.
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        /// <summary>Moves the party to `map` at (y, x) px, as the Telepipe does (the host then loads
        /// the map). Off the jet scooter first.</summary>
        public static int ps2_warp(Ps2Game g, int map, int y, int x)
        {
            g.jet_scooter = 0;
            g.gen2_pos_map = -1;                                 // (the original's px: gen2's map takes them over)
            warp(g, (ushort)map, (ushort)(y & 0xFFF0), (ushort)(x & 0xFFF0));
            ps2_hook_sound(g, SFX_TELEPORT);
            return PS2_FIELD_MAP_CHANGED;
        }

        /// <summary>Where a way into `map` puts the party: from the open land or a town if one leads
        /// there, else from anywhere. False if nothing leads there.</summary>
        public static bool ps2_map_entrance(int map, out int y, out int x)
        {
            y = x = 0;
            int best = -1;
            byte[] t = ps2_map_transitions;
            for (int from = 0; from < PS2_MAP_COUNT; from++)
                for (int k = ps2_maps[from].transitions; k + 5 < t.Length && t[k] != 0xFF; k += 6)
                {
                    if (t[k + 2] != 0 || t[k + 3] != map || from == map) continue;
                    int rank = from == MAP_MOTA_OVERWORLD || from == MAP_DEZOLIS_SKURE ? 2 : from < MAP_TUBE_NEAR_PASEO ? 1 : 0;
                    if (rank <= best) continue;
                    best = rank; y = t[k + 4] << 4; x = t[k + 5] << 4;
                }
            return best >= 0;
        }

        static Ps2Game warpScratch;

        /// <summary>The square nearest (cy, cx) px on `map` (with the original's layout) the party can
        /// stand on, with room to walk from it: its four neighbours free too. False if none is near.</summary>
        public static bool ps2_map_free_spot(int map, int cy, int cx, out int y, out int x)
        {
            var s = warpScratch ?? (warpScratch = new Ps2Game());
            Ps2MapInfo m = ps2_maps[map % PS2_MAP_COUNT];
            Ps2MapLayout l = ps2_map_layouts[map % PS2_MAP_COUNT];
            s.gen2 = null;
            s.camera_max_y = (ushort)((m.camera_max << 4) & 0xF00);
            s.camera_max_x = (ushort)((m.camera_max << 8) & 0xF00);
            ps2_decompress(ps2_map_layout_data, (int)l.bg, s.layout_bg, s.layout_bg.Length);
            ps2_decompress(ps2_map_layout_data, (int)l.fg, s.layout_fg, s.layout_fg.Length);
            s.collide_bg = (m.collision_flags & 0x70) != 0;
            s.collision_table = l.collision;
            int h = s.camera_max_y, w = s.camera_max_x;
            bool Free(int py, int px)
            {
                if (py < 16 || px < 16 || py >= h - 32 || px >= w - 32) return false;
                byte c = ps2_map_collision_at(s, py, px, s.collide_bg, out _, out uint bit);
                return ((c >> (int)bit) & 1) == 0;
            }
            cy &= 0xFFF0; cx &= 0xFFF0;
            for (int r = 0; r < 128; r++)                       // squares of 16 px, ring by ring
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (System.Math.Max(System.Math.Abs(dy), System.Math.Abs(dx)) != r) continue;
                        int py = cy + dy * 16, px = cx + dx * 16;
                        if (Free(py, px) && Free(py - 16, px) && Free(py + 16, px) && Free(py, px - 16) && Free(py, px + 16))
                        { y = py; x = px; return true; }
                    }
            y = x = 0;
            return false;
        }

        /// <summary>The map's size in px (the original's layout).</summary>
        public static void ps2_map_size(int map, out int h, out int w)
        {
            Ps2MapInfo m = ps2_maps[map % PS2_MAP_COUNT];
            h = (m.camera_max << 4) & 0xF00; w = (m.camera_max << 8) & 0xF00;
        }
    }
}
