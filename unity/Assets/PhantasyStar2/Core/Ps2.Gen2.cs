/* Ps2.Gen2.cs - playing a map on Phantasy Star generation:2's own version of it (the "Gen 2"
 * graphics mode). Not in the original.
 *
 * Gen 2 redrew the towns on its own layouts, so a gen2 map does not lie over the original's.
 * When the host supplies a Ps2Gen2Field for the map being entered (ps2_gen2_field), the party
 * walks on gen2's ground instead:
 *   - the engine's coordinates on that map are gen2's pixels halved (one gen2 32 px tile is
 *     one of the original's 16 px steps), and the map is gen2's size;
 *   - collision is gen2's (assets/gen2/maps/collision, per pixel; a step is blocked when much
 *     of the 16 x 16 cell it goes to is solid);
 *   - gen2's door triggers run the original's door entries (the same buildings and scenes),
 *     and its edge triggers lead out as the original's town edges do;
 *   - people and objects stand where gen2 puts them;
 *   - a position the original's code sets on the map (arriving, teleporting, the story) goes
 *     to the gen2 place of the nearest known point (anchors), and back again for saving.
 * Everything else - who is where in the story, what they say, the scenes - is the original's.
 *
 * The dungeons gen2 rebuilt (other floors, other stairs) are played on gen2's floors as gen2
 * joins them: one of the original's maps stands for several gen2 floors (g.gen2_sub says which;
 * the field's key is map + 256 * sub), its stairs are gen2's own (links), and each floor lists
 * the original's chests and characters it holds (things), wherever the original had them.
 */
using System;
using System.Collections.Generic;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public sealed class Ps2Gen2Field
    {
        public int map;                       // the original's map it stands for
        public int key;                       // map + 256 * (which of the map's gen2 floors)
        public int floors = 1;                // how many gen2 floors the map stands for (on the first's field)
        // gen2's own stairs: trigger -> (map, floor of it, where one arrives)
        public Dictionary<int, (int map, int sub, ushort y, ushort x)> links = new Dictionary<int, (int, int, ushort, ushort)>();
        public int belowMap = -1, belowSub;   // where this floor's pits drop to (else the map before)
        // stepping on the trigger starts a map event until the flag is set (Noah: Mother Brain)
        public Dictionary<int, (int flag, ushort code)> events = new Dictionary<int, (int, ushort)>();
        // boxes that are solid until a flag is set (Noah: the way on, open after Mother Brain)
        public List<(int flag, Box box)> shuts = new List<(int, Box)>();
        // the original's things on this floor, in place of the map's own list:
        // (slot here, the original's map and slot there, place)
        public List<(int slot, int map, int from, ushort y, ushort x)> things;
        public int gen2;                      // gen2's map number (MAPDATA entry)
        public int w, h;                      // size in engine pixels (gen2's halved)
        public bool[] solid;                  // w * h, per engine pixel
        public bool[] sea;                    // where the jet scooter may go (Motavia: MAPDATA entry 309), or null
        public struct Box { public int id, y, x, h, w; }
        public Box[] triggers = Array.Empty<Box>();       // engine pixels
        public Dictionary<int, (ushort y, ushort x)> doors = new Dictionary<int, (ushort, ushort)>();  // trigger -> the original's door tile
        public HashSet<int> exits = new HashSet<int>();   // triggers that lead out of the map
        // a door's gap in gen2's walls: solid while the door in that object slot is shut
        public List<(int slot, Box box)> gates = new List<(int, Box)>();
        public Dictionary<int, (ushort y, ushort x)> holes = new Dictionary<int, (ushort, ushort)>();  // trigger -> where one lands below
        public HashSet<int> falls = new HashSet<int>();   // triggers that are a pit: down a floor, same place
        public Dictionary<int, (ushort y, ushort x)> steps = new Dictionary<int, (ushort, ushort)>();  // trigger stepped on -> the original's exit tile
        public int mdh, mdw;                  // the original map's size (for what depends on where on it)
        public HashSet<(ushort, ushort)> prism = new HashSet<(ushort, ushort)>();  // exits only the Prism shows (Dezolis)
        public List<(ushort my, ushort mx, ushort gy, ushort gx)> anchors = new List<(ushort, ushort, ushort, ushort)>();
        public Dictionary<int, (ushort y, ushort x)> objects = new Dictionary<int, (ushort, ushort)>();  // slot -> place
        // pictures the host draws on the map that are no object of the original's (Dezolis's
        // spaceship, Motavia's lake filled): shown while every flag listed is set
        public List<(string name, int y, int x, int h, int w, int[] flags)> decor = new List<(string, int, int, int, int, int[])>();

        public bool Solid(int y, int x) => y < 0 || x < 0 || y >= h || x >= w || solid[y * w + x];

        // gen2's three Dezolis towers (its maps 68-93: Menobe, Naval, Guaron; asm of gen2:
        // 0x112a78, 0x1167e8): inside a box numbered 50 the solid void can be walked into - and
        // one falls - while the floor under the same boxes is plain floor. Elsewhere the boxes
        // lie exactly on pits drawn in the floor.
        public bool voidPits;

        /// <summary>The middle of the 16 x 16 cell holding (y, x) is in one of the pit boxes.</summary>
        bool InFall(int y, int x)
        {
            int cy = (y & ~15) + 8, cx = (x & ~15) + 8;
            foreach (var t in triggers)
                if (falls.Contains(t.id) && t.x <= cx && cx < t.x + t.w && t.y <= cy && cy < t.y + t.h) return true;
            return false;
        }

        /// <summary>The 16 x 16 cell holding (y, x) cannot be walked into.</summary>
        public bool CellSolid(int y, int x) => MaskSolid(y, x) && !(voidPits && falls.Count > 0 && InFall(y, x));

        /// <summary>The 16 x 16 cell holding (y, x) is mostly solid in gen2's collision.</summary>
        public bool MaskSolid(int y, int x)
        {
            int y0 = y & ~15, x0 = x & ~15, n = 0;
            if (y0 < 0 || x0 < 0 || y0 + 16 > h || x0 + 16 > w) return true;
            for (int dy = 1; dy < 16; dy += 2)
                for (int dx = 1; dx < 16; dx += 2)
                    if (solid[(y0 + dy) * w + x0 + dx]) n++;
            return n * 10 > 64 * 4;                       /* more than 40% */
        }

        /// <summary>The 16 x 16 cell holding (y, x) is a pit: its middle is in one of the pit's boxes
        /// (a box merely touching a ledge's edge does not drop anyone).</summary>
        public bool CellPit(int y, int x) => falls.Count > 0 && InFall(y, x) && (!voidPits || MaskSolid(y, x));

        /// <summary>The nearest cell to (y, x) that can be stood on, out of any pit or stair (landing).</summary>
        public (ushort y, ushort x) NearestFree(int y, int x)
        {
            for (int r = 0; r < 20; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dy), Math.Abs(dx)) != r) continue;
                        int cy = ((y >> 4) + dy) << 4, cx = ((x >> 4) + dx) << 4;
                        if (!CellSolid(cy, cx) && !CellPit(cy, cx) &&
                            TriggerAt(cy, cx, id => steps.ContainsKey(id) || holes.ContainsKey(id) || links.ContainsKey(id)) < 0)
                            return ((ushort)cy, (ushort)cx);
                    }
            return ((ushort)y, (ushort)x);
        }

        /// <summary>The 16 x 16 cell holding (y, x) is mostly sea.</summary>
        public bool CellSea(int y, int x)
        {
            int y0 = y & ~15, x0 = x & ~15, n = 0;
            if (sea == null || y0 < 0 || x0 < 0 || y0 + 16 > h || x0 + 16 > w) return false;
            for (int dy = 1; dy < 16; dy += 2)
                for (int dx = 1; dx < 16; dx += 2)
                    if (sea[(y0 + dy) * w + x0 + dx]) n++;
            return n * 10 > 64 * 6;                       /* more than 60% */
        }

        /// <summary>The nearest place to (y, x) where the scooter fits (a 32 x 32 block of sea).</summary>
        public (ushort y, ushort x) NearestSea(int y, int x)
        {
            for (int r = 0; r < 40; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dy), Math.Abs(dx)) != r) continue;
                        int cy = ((y >> 4) + dy) << 4, cx = ((x >> 4) + dx) << 4;
                        if (CellSea(cy, cx) && CellSea(cy - 16, cx) && CellSea(cy, cx - 16) && CellSea(cy - 16, cx - 16))
                            return ((ushort)cy, (ushort)cx);
                    }
            return ((ushort)y, (ushort)x);
        }

        /// <summary>The trigger whose box meets the 16 x 16 cell holding (y, x), among `ids`, or -1.</summary>
        public int TriggerAt(int y, int x, Func<int, bool> ids)
        {
            int y0 = y & ~15, x0 = x & ~15;
            foreach (var t in triggers)
                if (ids(t.id) && t.x < x0 + 16 && t.x + t.w > x0 && t.y < y0 + 16 && t.y + t.h > y0) return t.id;
            return -1;
        }

        /// <summary>A position on this map, scaled to the original's map (encounter regions).</summary>
        public (int y, int x) Scaled(int y, int x) => (mdh > 0 ? y * mdh / h : y, mdw > 0 ? x * mdw / w : x);

        /// <summary>The original's position (y, x) on this map, moved to gen2's.</summary>
        public (ushort y, ushort x) ToGen2(int y, int x)
        {
            int best = int.MaxValue; (ushort, ushort) at = ((ushort)(h / 2 & ~15), (ushort)(w / 2 & ~15));
            foreach (var a in anchors)
            {
                int d = (a.my - y) * (a.my - y) + (a.mx - x) * (a.mx - x);
                if (d < best) { best = d; at = (a.gy, a.gx); }
            }
            return at;
        }

        /// <summary>A gen2 position, back to the original's (the nearest anchor), for saving.</summary>
        public (ushort y, ushort x) ToOriginal(int y, int x)
        {
            int best = int.MaxValue; (ushort, ushort) at = ((ushort)y, (ushort)x);
            foreach (var a in anchors)
            {
                int d = (a.gy - y) * (a.gy - y) + (a.gx - x) * (a.gx - x);
                if (d < best) { best = d; at = (a.my, a.mx); }
            }
            return at;
        }
    }

    public static partial class Ps2
    {
        /// <summary>Set by the host: the gen2 field to play a map on, or null for the original's.</summary>
        public static Func<Ps2Game, int, Ps2Gen2Field> ps2_gen2_field;

        /// <summary>ps2_map_begin: whether this map is played on gen2's, and the position on it.</summary>
        static void gen2_begin(Ps2Game g)
        {
            if (!g.gen2_falling && g.gen2_pos_map != g.map)
            {   /* come by the original's ways (or a save): the floor whose known point is nearest */
                g.gen2_sub = 0;
                var first = ps2_gen2_field?.Invoke(g, g.map);
                int best = int.MaxValue;
                for (int k = 0; first != null && first.floors > 1 && k < first.floors; k++)
                {
                    var c = k == 0 ? first : ps2_gen2_field(g, g.map | k << 8);
                    if (c == null) continue;
                    foreach (var a in c.anchors)
                    {
                        int d = (a.my - g.map_y) * (a.my - g.map_y) + (a.mx - g.map_x) * (a.mx - g.map_x);
                        if (d < best) { best = d; g.gen2_sub = k; }
                    }
                }
            }
            var f = ps2_gen2_field?.Invoke(g, g.map | g.gen2_sub << 8);
            if (f == null) g.gen2_sub = 0;
            bool ours = g.gen2_pos_map == g.map && g.gen2 == f && f != null;   /* already gen2 coordinates */
            g.gen2 = f;
            bool fell = g.gen2_falling;
            g.gen2_pos_map = -1;
            g.gen2_falling = false;
            /* land clear of walls; onto another pit: left there, to fall on */
            if (f != null && fell && !f.CellPit(g.map_y, g.map_x)) (g.map_y, g.map_x) = f.NearestFree(g.map_y, g.map_x);
            if (f == null || ours || fell) return;
            var (y, x) = f.ToGen2(g.map_y, g.map_x);
            g.map_y = y; g.map_x = x;
        }

        /// <summary>The door in an object slot is there and not open (asm: Obj_Door's last routine).</summary>
        static bool gen2_door_shut(Ps2Game g, int slot)
        {
            if (slot < 0 || slot >= PS2_MAP_OBJECTS) return false;
            Ps2MapObj o = g.objects[slot];
            return (o.id == OBJ_DOOR || o.id == OBJ_BREAKABLE_DOOR) && o.routine != 3;
        }

        /// <summary>An object put at its place on gen2's map, how far it moved kept with it.</summary>
        static void gen2_place(Ps2MapObj o, ushort y, ushort x)
        {
            o.gen2_dy = (short)(y - o.y); o.gen2_dx = (short)(x - o.x);
            o.y = y; o.x = x;
        }

        /// <summary>The dungeon entrance just remembered (Escapipe, the piano) is on gen2's map.</summary>
        static void gen2_mark_dungeon(Ps2Game g)
        {
            g.dungeon_gen2 = g.gen2 != null && g.gen2.map == g.map;
        }

        /// <summary>Going back to the remembered dungeon entrance: its position is gen2's if it was taken there.</summary>
        static void gen2_back_to_entrance(Ps2Game g)
        {
            if (g.dungeon_gen2) g.gen2_pos_map = g.map;
        }

        /// <summary>The position just taken from the party is on gen2's map.</summary>
        static void gen2_mark(Ps2Game g)
        {
            g.gen2_pos_map = g.gen2 != null && g.gen2.map == g.map ? g.map : -1;
        }

        static byte gen2_collision(Ps2Game g, int y, int x, out byte block, out uint bit)
        {
            block = 0;
            bit = (unchecked((uint)(y >> 3)) & 2) | (unchecked((uint)(x >> 4)) & 1);
            if (g.collision_table == ps2_collision_scooter && g.gen2.sea != null)     /* the jet scooter: sea only */
                return g.gen2.CellSea(y, x) ? (byte)0 : (byte)0x0F;
            if (g.gen2.gates.Count > 0)
            {
                int y0 = y & ~15, x0 = x & ~15;
                foreach (var (slot, b) in g.gen2.gates)
                    if (b.x < x0 + 16 && b.x + b.w > x0 && b.y < y0 + 16 && b.y + b.h > y0 && gen2_door_shut(g, slot))
                        return 0x0F;
            }
            if (g.gen2.shuts.Count > 0)
            {
                int y0 = y & ~15, x0 = x & ~15;
                foreach (var (flag, b) in g.gen2.shuts)
                    if (b.x < x0 + 16 && b.x + b.w > x0 && b.y < y0 + 16 && b.y + b.h > y0 && g.flags[flag] == 0)
                        return 0x0F;
            }
            return g.gen2.CellSolid(y, x) ? (byte)0x0F : (byte)0;
        }

        /// <summary>The jet scooter running into an entrance (an island's): through it.</summary>
        static bool gen2_scooter_entrance(Ps2Game g, int py, int px)
        {
            var f = g.gen2;
            int e = f.TriggerAt(py, px, id => f.steps.ContainsKey(id) && gen2_open(g, f.steps[id]));
            if (e < 0) return false;
            var (ey, ex) = f.steps[e];
            return ps2_map_transition(g, ey, ex) != PS2_TRANS_NONE;
        }

        /// <summary>Where the parked jet scooter stands on gen2's map: the original's place moved
        /// over, on the nearest sea.</summary>
        static void gen2_scooter_place(Ps2Game g)
        {
            if (g.gen2 == null || g.scooter_gen2 || g.gen2.sea == null) return;
            var (y, x) = g.gen2.ToGen2(g.scooter_y, g.scooter_x);
            (g.scooter_y, g.scooter_x) = g.gen2.NearestSea(y, x);
            g.scooter_gen2 = true;
        }

        static bool gen2_exit_trigger(int id) => id >= 100 && id < 200;

        /// <summary>An exit is there to use: Dezolis's hidden ones only with the Prism (as
        /// ps2_map_patch_layout opens them).</summary>
        static bool gen2_open(Ps2Game g, (ushort y, ushort x) exit) =>
            !g.gen2.prism.Contains(exit) || gen2_carried(g, ITEM_PRISM);

        /// <summary>Someone in the party carries the item (ps2_find_party_item without its side
        /// effects on the selected character and item).</summary>
        static bool gen2_carried(Ps2Game g, byte item)
        {
            for (uint p = 0; p <= g.party_count_m1; p++)
            {
                Ps2Stats c = ps2_char(g, g.party[p]);
                for (uint i = 0; i < PS2_MAX_ITEMS; i++)
                    if ((c.items[i] & 0x7F) == item) return true;
            }
            return false;
        }

        /// <summary>A step into a door trigger goes through the original's door.</summary>
        static int gen2_try_door(Ps2Game g, int py, int px, bool facing_up)
        {
            var f = g.gen2;
            if (gen2_link(g, py, px)) return PS2_MOVE_EXIT;
            /* an overworld entrance on something solid (a town's emblem): walking into it, any way */
            int e = f.TriggerAt(py, px, id => f.steps.ContainsKey(id) && gen2_open(g, f.steps[id]));
            if (e >= 0)
            {
                var (ey, ex) = f.steps[e];
                if (ps2_map_transition(g, ey, ex) != PS2_TRANS_NONE) return PS2_MOVE_EXIT;
            }
            int t = f.TriggerAt(py, px, id => f.doors.ContainsKey(id));
            if (t < 0 || !facing_up) return -1;
            var (dy, dx) = f.doors[t];
            return ps2_map_transition(g, dy, dx) != PS2_TRANS_NONE ? PS2_MOVE_EXIT : -1;
        }

        /// <summary>One of gen2's own stairs at (y, x): to the floor it leads to.</summary>
        static bool gen2_link(Ps2Game g, int y, int x)
        {
            var f = g.gen2;
            if (f.links.Count == 0) return false;
            int id = f.TriggerAt(y, x, k => f.links.ContainsKey(k));
            if (id < 0) return false;
            var to = f.links[id];
            g.map = (ushort)to.map; g.gen2_sub = to.sub;
            g.map_y = to.y; g.map_x = to.x;
            g.gen2_falling = true;                      /* the place is gen2's already */
            g.screen_changed = 1;
            ps2_hook_sound(g, SFX_MAP_CHANGED);
            return true;
        }

        /// <summary>Down a pit or hole: the floor below.</summary>
        static void gen2_down(Ps2Game g)
        {
            if (g.gen2.belowMap >= 0) { g.map = (ushort)g.gen2.belowMap; g.gen2_sub = g.gen2.belowSub; }
            else g.map--;
        }

        /// <summary>Standing on an edge trigger: out of the town, as at the original's edges; on an
        /// entrance trigger (the overworlds): the original's exit there.</summary>
        static bool gen2_step(Ps2Game g, ushort y, ushort x)
        {
            var f = g.gen2;
            if (f.CellPit(y, x))
            {   /* a pit: the floor below, at the same place (asm: the ladder tiles, ladder_table[0]) */
                gen2_down(g);
                g.map_y = (ushort)(y & 0xFFF0); g.map_x = (ushort)(x & 0xFFF0);
                g.gen2_falling = true;
                g.screen_changed = 1;
                ps2_hook_sound(g, SFX_FELL_IN_HOLE);
                return true;
            }
            int hole = f.holes.Count > 0 ? f.TriggerAt(y, x, id => f.holes.ContainsKey(id)) : -1;
            if (hole >= 0)
            {   /* a hole: the floor below, where gen2 lands one (asm: the Crevice's hole tiles) */
                gen2_down(g);
                (g.map_y, g.map_x) = f.holes[hole];
                g.gen2_falling = true;
                g.screen_changed = 1;
                ps2_hook_sound(g, SFX_FELL_IN_HOLE);
                return true;
            }
            if (gen2_link(g, y, x)) return true;
            int ev = f.events.Count > 0 ? f.TriggerAt(y, x, id => f.events.ContainsKey(id) && g.flags[f.events[id].flag] == 0) : -1;
            if (ev >= 0)
            {   /* as the original's event tiles (asm: loc_70D6, towards Mother Brain): the map again, the event on */
                g.map_y = (ushort)(y & 0xFFF0); g.map_x = (ushort)(x & 0xFFF0);
                g.gen2_falling = true;                  /* the place is gen2's already */
                g.screen_changed = 1;
                ps2_set_map_event(g, f.events[ev].code);
                return true;
            }
            int s = f.TriggerAt(y, x, id => f.steps.ContainsKey(id) && gen2_open(g, f.steps[id]));
            if (s >= 0)
            {
                var (ty, tx) = f.steps[s];
                return ps2_map_transition(g, ty, tx) != PS2_TRANS_NONE;
            }
            if (f.TriggerAt(y, x, id => f.exits.Contains(id)) < 0) return false;
            if (g.map >= 4 && g.map - 4 < ps2_overworld_exits.Length)
            {
                ps2_hook_sound(g, SFX_MAP_CHANGED);
                go(g, ps2_overworld_exits[g.map - 4], 0);
                return true;
            }
            return false;
        }
    }
}
