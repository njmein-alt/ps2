// Ps2StoryRun.cs - plays the story by script to find out whether it can be finished.
//
// It explores: from where the party stands it works out everywhere it can walk (with
// the engine's own movement, exit and ladder rules), walks to the nearest person,
// chest, event spot or building not tried yet - pressing buttons frame by frame - and
// deals with what happens through the same menus a player uses. Where something is
// locked it tries the items and the music that open things. When the story changes it
// goes back over what it could not use before. It stops at the ending, or when there
// is nothing new left to try.
//
// CHEATS, so that this tests the story and not the battles: before every battle the
// party is made unbeatable, and it never runs short of money.
//
//   Unity -batchmode -quit -projectPath unity
//         -executeMethod PhantasyStar2.EditorTools.Ps2StoryRun.Batch -ps2out <folder>
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using static PhantasyStar2.Ps2;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2.EditorTools
{
    public static partial class Ps2StoryRun
    {
        // ---- where the party can walk ------------------------------------------------------

        struct Node
        {
            public int map, ty, tx;             // the leader's tile, or the Jet Scooter's while riding
            public bool ride;
            public int Key => (ride ? 1 << 24 : 0) | map << 16 | ty << 8 | tx;
        }

        struct Step
        {
            public int from;                    // key of the tile before
            public int dir;                     // button direction 0 up, 1 down, 2 left, 3 right; -1 forced
            public bool press;                  // turn to dir and press A: get on or off the Jet Scooter
            public Node to;
            public int length;
        }

        sealed class Building
        {
            public int fromKey, dir, scene, map;
            public string Id => $"building {scene} on map {map} at {fromKey & 0xFF},{(fromKey >> 8) & 0xFF}";
        }

        sealed class Reach
        {
            public readonly StepTable steps = new StepTable();
            public readonly Dictionary<string, Building> buildings = new Dictionary<string, Building>();
            public readonly HashSet<int> maps = new HashSet<int>();
        }

        /// <summary>A route search's steps, in arrays by the run's tile numbers (Index) rather than
        /// a dictionary: a fair run makes about a billion of these steps.</summary>
        sealed class StepTable : IEnumerable<KeyValuePair<int, Step>>
        {
            internal int[] from, length;                // from: tile number before, +1 (0: the start); length + 1 (0: not reached)
            internal sbyte[] dir;
            internal bool[] press;
            internal int[] order = new int[64];         // the tiles in the order reached
            public int Count;
            internal void Size(int n) { from = new int[n]; length = new int[n]; dir = new sbyte[n]; press = new bool[n]; }
            internal Step At(int i) => new Step { from = from[i] == 0 ? -1 : nodes[from[i] - 1].Key, dir = dir[i], press = press[i], to = nodes[i], length = length[i] - 1 };
            int Find(int key) => nodeIndex.TryGetValue(key, out int i) && i < length.Length && length[i] != 0 ? i : -1;
            public bool ContainsKey(int key) => Find(key) >= 0;
            public bool TryGetValue(int key, out Step st)
            {
                int i = Find(key);
                st = i >= 0 ? At(i) : default;
                return i >= 0;
            }
            public Step this[int key] { get { int i = Find(key); if (i < 0) throw new KeyNotFoundException(); return At(i); } }
            public IEnumerable<Step> Values { get { for (int k = 0; k < Count; k++) yield return At(order[k]); } }
            public IEnumerator<KeyValuePair<int, Step>> GetEnumerator()
            {
                for (int k = 0; k < Count; k++) { var st = At(order[k]); yield return new KeyValuePair<int, Step>(st.to.Key, st); }
            }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        // every tile the run has met, numbered (kept for the whole run; Reach tables use the numbers)
        static readonly Dictionary<int, int> nodeIndex = new Dictionary<int, int>();
        static readonly List<Node> nodes = new List<Node>();
        static int Index(Node n)
        {
            if (nodeIndex.TryGetValue(n.Key, out int i)) return i;
            i = nodes.Count; nodes.Add(n); nodeIndex[n.Key] = i;
            return i;
        }

        sealed class Thing
        {
            public int map, slot, id, type, subtype, x, y;
            public string Id => $"{(type == 1 ? "person" : type == 2 ? "chest" : type == 3 ? "pet" : "spot")} {subtype:X2} on map {map} at {x >> 4},{y >> 4}";
        }

        static readonly int[] dy = { -1, 1, 0, 0 }, dx = { 0, 0, -1, 1 };
        static readonly Buttons[] button = { Buttons.Up, Buttons.Down, Buttons.Left, Buttons.Right };
        static readonly ushort[] facing_of = { 0, 3, 6, 9 };

        static Ps2Session game;
        static Ps2Game g;
        static readonly Ps2Game probe = new Ps2Game();
        static readonly Dictionary<int, Ps2Game> loaded = new Dictionary<int, Ps2Game>();
        static StreamWriter log;
        static readonly HashSet<int> blockedNow = new HashSet<int>();      // tiles found blocked while walking
        static long frames;
        static readonly Dictionary<string, int> missed = new Dictionary<string, int>();
        static readonly Dictionary<string, int> walkStops = new Dictionary<string, int>();

        static string lastStop = "";

        static void Stopped(string why)
        {
            lastStop = why;
            walkStops.TryGetValue(why, out int n);
            walkStops[why] = n + 1;
        }
        static int battles;

        static int lastSea = -1;

        static void Note(string s)
        {
            log.WriteLine(s);
            log.Flush();
        }

        /// <summary>A scratch copy of the game standing on a map, with the story as it is now.</summary>
        static readonly Dictionary<int, byte> walkTable = new Dictionary<int, byte>();

        static readonly Dictionary<int, int> synced = new Dictionary<int, int>();
        static int exploring, explorations;             // which route search is running (0: none)

        static Ps2Game Scratch(int map)
        {
            if (!loaded.TryGetValue(map, out var s))
            {
                s = new Ps2Game();
                s.map = (ushort)map;
                ps2_map_enter(s);
                loaded[map] = s;
                walkTable[map] = s.collision_table;
            }
            s.collision_table = walkTable[map];         // the riding search switches it to the scooter's
            // the story so far: once per route search is enough (it does not change during one),
            // and copying it for every tile was most of the explorer's time
            if (exploring == 0 || !synced.TryGetValue(map, out int at) || at != exploring)
            {
                Array.Copy(g.flags, s.flags, g.flags.Length);
                for (int i = 0; i < 8; i++) s.chars[i].CopyFrom(g.chars[i]);
                Array.Copy(g.party, s.party, g.party.Length);
                s.party_count_m1 = g.party_count_m1;
                s.map = (ushort)map; ps2_map_patch_layout(s);   // the story's changes to the layout (dams, Prism)
                synced[map] = exploring;
            }
            s.jet_scooter = 0;
            s.map = (ushort)map;
            return s;
        }

        /// <summary>Objects whose own setup removes them as the map loads (see Ps2.Motion.cs map_object).</summary>
        static bool GoneOnLoad(Ps2MapObj o, int map)
        {
            if (o.id == OBJ_DARUM) return g.flags[FLAGS_EVENT + 0x05] != 0;
            if (o.id == OBJ_TEIM) return map == MAP_DARUM_TUBE ? o.frame == 0 : g.flags[FLAGS_EVENT + 0x17] != 0;
            return false;
        }

        static readonly Dictionary<int, List<Thing>> standing = new Dictionary<int, List<Thing>>();

        /// <summary>The objects that stay put on a map: shut doors, chests, event spots. People
        /// wander, so they are found out while walking.</summary>
        static List<Thing> Standing(int map)
        {
            if (standing.TryGetValue(map, out var list)) return list;
            list = new List<Thing>();
            var s = Scratch(map);
            ps2_map_load_objects(s);
            s.interaction_pending = false; s.cutscene_flag = 0;
            foreach (var o in s.objects)
            {
                if (o.id == 0 || o.id == OBJ_JET_SCOOTER || (o.id >= OBJ_MOTA_MAN && o.id <= OBJ_MOTA_CHILD2)) continue;
                if (GoneOnLoad(o, map)) continue;
                bool door = o.id == OBJ_DOOR || o.id == OBJ_BREAKABLE_DOOR;
                if (door && g.flags[(FLAGS_EVENT + o.subtype) & 0xFF] != 0) continue;
                var t = new Thing { map = map, id = o.id, type = o.type, subtype = o.subtype, x = o.x, y = o.y };
                // the mansion's door Espers step aside once spoken to (Obj_MovingEsper)
                if (o.id == OBJ_MOVING_ESPER && g.flags[FLAGS_EVENT + 0x32] != 0) t.x = o.x == 0x110 ? 0x118 : 0xE8;
                if (BoxOf(t) != 0) list.Add(t);
            }
            standing[map] = list;
            return list;
        }

        static void Reset(Ps2Game s, int map, Node n)
        {
            s.map = (ushort)map;
            s.screen_changed = 0;
            s.game_mode = (byte)GAMEMODE_MAP;
            s.map_y = (ushort)(n.ty * 16); s.map_x = (ushort)(n.tx * 16);
            s.interaction_pending = false;
            s.cutscene_flag = 0;
            s.flags[FLAGS_EVENT] = 0; s.flags[FLAGS_EVENT + 1] = 0;
        }

        static Node Arrived(Ps2Game s)
        {
            var n = new Node { map = s.map, ty = s.map_y >> 4, tx = s.map_x >> 4 };
            // back on Mota where no one can walk (out of a dam, whose door faces the water): the
            // party came in riding and still is - the map's start puts the scooter there (ps2_map_begin)
            if (n.map == MAP_MOTA_OVERWORLD && g.flags[FLAGS_EVENT + 0x06] != 0)
            {
                var o = Scratch(MAP_MOTA_OVERWORLD);
                if (Solid(o, n.ty * 16 + 8, n.tx * 16 + 8, out _)) n.ride = true;
            }
            return n;
        }

        static readonly System.Diagnostics.Stopwatch exploreTime = new System.Diagnostics.Stopwatch(),
            fightTime = new System.Diagnostics.Stopwatch(), sceneTime = new System.Diagnostics.Stopwatch(),
            runTime = new System.Diagnostics.Stopwatch();
        static int explores;

        static Reach Explore(Node start)
        {
            exploreTime.Start(); explores++;
            exploring = ++explorations;
            try { return ExploreFrom(start); } finally { exploreTime.Stop(); exploring = 0; }
        }

        struct Edge { public Node to; public int dir; public bool press, walk; }

        /// <summary>Where one tile leads, worked out by the engine once and kept while the story,
        /// the bags, the party and the scooter stay as they were (route searches redo the same
        /// tiles thousands of times: this was nine tenths of a fair run's time).</summary>
        sealed class Expansion
        {
            public readonly List<Edge> edges = new List<Edge>();
            public int[] to; public sbyte[] dirs; public bool[] presses, walks;   // the edges by tile number
            public int standTo = -1;
            public readonly List<(string where, Building b)> scenes = new List<(string, Building)>();
            public int eventId;
            public Node? stand;
        }

        static readonly Dictionary<int, Expansion> expansions = new Dictionary<int, Expansion>();
        static long expansionsFor = long.MinValue;
        static int expandMisses, worldChanges; static long visits;
        static readonly System.Diagnostics.Stopwatch missTime = new System.Diagnostics.Stopwatch();

        static long WorldHash()
        {
            unchecked
            {
                long h = 1469598103934665603;
                void M(int v) { h = (h ^ v) * 1099511628211; }
                foreach (var f in g.flags) M(f);
                foreach (var p in g.party) M(p);
                M(g.party_count_m1); M(g.scooter_x); M(g.scooter_y);
                for (int i = 0; i < 8; i++)
                {
                    var c = g.chars[i];
                    M(c.item_count);
                    for (int j = 0; j < c.item_count && j < c.items.Length; j++) M(c.items[j]);
                }
                return h;
            }
        }

        static Expansion Expand(Node n)
        {
            if (expansions.TryGetValue(n.Key, out var e)) return e;   // (searches use ExpandAt)
            expandMisses++;
            e = new Expansion();
            expansions[n.Key] = e;
            missTime.Start();
            try {
                var s = Scratch(n.map);
                int mapW = s.camera_max_x >> 4, mapH = s.camera_max_y >> 4;
                if (mapW == 0 || mapH == 0) return e;
                ushort y = (ushort)(n.ty * 16 + 8), x = (ushort)(n.tx * 16 + 8);

                void Add(Node to, int dir, bool press = false) => e.edges.Add(new Edge { to = to, dir = dir, press = press });

                if (n.ride)
                {
                    // riding: the scooter's own collision table and probes; its position is a tile corner
                    int sy = n.ty * 16, sx = n.tx * 16;
                    for (int d = 0; d < 4; d++)
                    {
                        s = Scratch(n.map);
                        s.collision_table = ps2_collision_scooter;
                        int[] pr = scooter_probes[d];
                        bool exit1, exit2;
                        bool blocked = Solid(s, sy + pr[0], sx + pr[1], out exit1) | Solid(s, sy + pr[2], sx + pr[3], out exit2);
                        if (!blocked)
                        {
                            Add(new Node { map = n.map, ty = (n.ty + dy[d] + mapH) % mapH, tx = (n.tx + dx[d] + mapW) % mapW, ride = true }, d);
                            continue;
                        }
                        // blocked by an exit (the dams' doors face the water): the scooter goes through
                        // it, as JetScooter_ChkCanMove does - the first probe that is solid decides
                        bool firstSolid = Solid(s, sy + pr[0], sx + pr[1], out _);
                        int ey = firstSolid ? sy + pr[0] : sy + pr[2], ex = firstSolid ? sx + pr[1] : sx + pr[3];
                        if (firstSolid ? exit1 : exit2)
                        {
                            Reset(s, n.map, n);
                            int my = s.camera_max_y, mx = s.camera_max_x;
                            if (ey < 0) ey += my; else if (my != 0 && ey >= my) ey -= my;
                            if (ex < 0) ex += mx; else if (mx != 0 && ex >= mx) ex -= mx;
                            ps2_map_transition(s, (ushort)ey, (ushort)ex);
                            if (s.screen_changed != 0) { Add(Arrived(s), d); continue; }
                            s = Scratch(n.map);
                        }
                        // blocked: pressing d only turns the scooter, then A gets the party off on foot
                        int[] off = scooter_off[d];
                        s.collision_table = ps2_collision_walk_overworld;
                        if (!Solid(s, sy + off[0], sx + off[1], out _))
                            Add(new Node { map = n.map, ty = ((sy + off[0] + 8) & 0xFFFF) % (mapH * 16) >> 4,
                                           tx = ((sx + off[1] + 8) & 0xFFFF) % (mapW * 16) >> 4 }, d, true);
                    }
                    return e;
                }

                // on foot next to the parked scooter: A gets on
                if (n.map == MAP_MOTA_OVERWORLD && g.flags[FLAGS_EVENT + 0x06] != 0)
                {
                    var scooter = new Thing { map = 0, id = OBJ_JET_SCOOTER, type = 0, subtype = 6, x = g.scooter_x, y = g.scooter_y };
                    for (int d = 0; d < 4; d++)
                        if (Reaches(n.tx * 16 + 8, n.ty * 16 + 8, d, scooter))
                        {
                            Add(new Node { map = 0, ty = g.scooter_y >> 4, tx = g.scooter_x >> 4, ride = true }, d, true);
                            break;
                        }
                }

                // standing here may already take the party somewhere (town edges, holes, ladders)
                Reset(s, n.map, n);
                ushort flag = 0;
                ps2_map_step_tile_flag(s, y, x, ref flag);
                // a tile that starts a story event (the way to Mother Brain): somewhere to go, by
                // stepping onto it from the tile before
                e.eventId = ps2_map_event_load(s);
                if (s.screen_changed != 0)
                {
                    var to = Arrived(s);
                    if (to.Key != n.Key) e.stand = to;
                }

                var solid = Standing(n.map);
                for (int d = 0; d < 4; d++)
                {
                    s = Scratch(n.map);
                    Reset(s, n.map, n);
                    int result = ps2_map_try_move(s, y, x, dy[d] * 16, dx[d] * 16, d == 0);
                    if (s.game_mode == GAMEMODE_SCENE)
                    {
                        var b = new Building { fromKey = n.Key, dir = d, scene = s.scene, map = n.map };
                        e.scenes.Add(($"{b.scene} on map {b.map} portrait {s.portrait} {s.scene_param[1]}", b));
                        continue;
                    }
                    if (s.screen_changed != 0) { Add(Arrived(s), d); continue; }
                    if (result != PS2_MOVE_OK) continue;
                    var next = new Node { map = n.map, ty = (n.ty + dy[d] + mapH) % mapH, tx = (n.tx + dx[d] + mapW) % mapW };
                    bool inTheWay = false;
                    foreach (var o in solid)
                        if (Reaches(x, y, d, o)) { inTheWay = true; break; }
                    if (inTheWay) continue;
                    e.edges.Add(new Edge { to = next, dir = d, walk = true });
                }
            } finally { missTime.Stop(); Number(e); }
            return e;
        }

        // (also after the early returns above)
        static void Number(Expansion e)
        {
            int c = e.edges.Count;
            e.to = new int[c]; e.dirs = new sbyte[c]; e.presses = new bool[c]; e.walks = new bool[c];
            for (int k = 0; k < c; k++)
            {
                var ed = e.edges[k];
                e.to[k] = Index(ed.to); e.dirs[k] = (sbyte)ed.dir; e.presses[k] = ed.press; e.walks[k] = ed.walk;
            }
            if (e.stand is Node sn) e.standTo = Index(sn);
        }

        static Expansion[] byIndex = new Expansion[0];
        static Expansion ExpandAt(int i, Node n)
        {
            if (i < byIndex.Length && byIndex[i] != null) return byIndex[i];
            var e = Expand(n);
            if (i >= byIndex.Length) Array.Resize(ref byIndex, Math.Max(i + 1, byIndex.Length * 2 + 1024));
            byIndex[i] = e;
            return e;
        }

        static Reach ExploreFrom(Node start)
        {
            var reach = new Reach();
            long world = WorldHash();
            if (world != expansionsFor) { worldChanges++; expansions.Clear(); Array.Clear(byIndex, 0, byIndex.Length); standing.Clear(); expansionsFor = world; }
            var steps = reach.steps;
            int startAt = Index(start);
            int size = nodes.Count + 4096;
            steps.Size(size);
            var blocked = new bool[size];
            foreach (int k in blockedNow) if (nodeIndex.TryGetValue(k, out int bi) && bi < size) blocked[bi] = true;
            void Grow(int need)
            {
                int n2 = Math.Max(need + 1, size * 2);
                Array.Resize(ref steps.from, n2); Array.Resize(ref steps.length, n2); Array.Resize(ref steps.dir, n2);
                Array.Resize(ref steps.press, n2); Array.Resize(ref blocked, n2);
                size = n2;
            }
            var order = steps.order;
            int head = 0, count = 0;
            void Add(int from, int to, int dir, bool press, int length)
            {
                if (to >= size) Grow(to);
                if (steps.length[to] != 0) return;
                steps.from[to] = from + 1; steps.dir[to] = (sbyte)dir; steps.press[to] = press; steps.length[to] = length + 1;
                if (count == order.Length) Array.Resize(ref order, count * 2);
                order[count++] = to;
            }
            Add(-1, startAt, -1, false, 0);
            int lastMap = -1;
            while (head < count && count < 600000)
            {
                int ni = order[head++];
                Node n = nodes[ni];
                visits++;
                int length = steps.length[ni] - 1;
                if (n.map != lastMap) { reach.maps.Add(n.map); lastMap = n.map; }
                var e = ExpandAt(ni, n);
                // a tile that starts a story event (the way to Mother Brain): somewhere to go, by
                // stepping onto it from the tile before
                if (e.eventId != 0 && steps.from[ni] != 0 && steps.dir[ni] >= 0)
                {
                    string where = $"event {e.eventId:X2} on map {n.map} at {n.tx},{n.ty}";
                    if (!reach.buildings.ContainsKey(where))
                        reach.buildings[where] = new Building { fromKey = nodes[steps.from[ni] - 1].Key, dir = steps.dir[ni], scene = -1, map = n.map };
                }
                if (e.standTo >= 0) { Add(ni, e.standTo, -1, false, length + 1); if (length > 0) continue; }
                foreach (var (where, bd) in e.scenes)
                    if (!reach.buildings.ContainsKey(where)) reach.buildings[where] = bd;
                var to = e.to;
                for (int k = 0; k < to.Length; k++)
                {
                    int t = to[k];
                    if (e.walks[k] && t < size && blocked[t]) continue;
                    Add(ni, t, e.dirs[k], e.presses[k], length + 1);
                }
            }
            steps.order = order; steps.Count = count;
            int sea = 0;
            foreach (var st in reach.steps.Values) if (st.to.ride) sea++;
            if (sea != lastSea) { Note($"  riding the scooter reaches {sea} tiles"); lastSea = sea; }
            return reach;
        }

        static List<Step> Path(Reach reach, int key)
        {
            var path = new List<Step>();
            while (reach.steps.TryGetValue(key, out var s) && s.from >= 0)
            {
                path.Add(s);
                key = s.from;
            }
            path.Reverse();
            return path;
        }

        static Node Here()
        {
            var sc = g.objects[0];
            if (g.map == MAP_MOTA_OVERWORLD && g.jet_scooter != 0 && sc.id == OBJ_JET_SCOOTER)
                return new Node { map = g.map, ty = sc.y >> 4, tx = sc.x >> 4, ride = true };
            var L = g.party_objs[0];
            return new Node { map = g.map, ty = L.y >> 4, tx = L.x >> 4 };
        }

        static bool Moving()
        {
            var o = Here().ride ? g.objects[0] : g.party_objs[0];
            return o.x_step != 0 || o.y_step != 0 || o.timer != 0;
        }

        // the scooter's probes (asm: JetScooter_ChkCanMove), two per direction
        static readonly int[][] scooter_probes =
        {
            new[] { -32, 0, -32, -16 }, new[] { 16, 0, 16, -16 }, new[] { 0, -32, -16, -32 }, new[] { 0, 16, -16, 16 },
        };
        static readonly int[][] scooter_off = { new[] { -32, 0 }, new[] { 16, 0 }, new[] { 0, -32 }, new[] { 0, 16 } };

        static bool Solid(Ps2Game s, int y, int x, out bool exit)
        {
            byte c = ps2_map_collision_at(s, y, x, s.collide_bg, out _, out uint bit);
            exit = ((c >> (int)(bit + 4)) & 1) != 0;
            return ((c >> (int)bit) & 1) != 0;
        }

        // ---- the things to visit -----------------------------------------------------------

        static List<Thing> ThingsOn(int map)
        {
            Ps2Game s;
            if (map == g.map) s = g;
            else
            {
                s = Scratch(map);
                ps2_map_load_objects(s);
                s.interaction_pending = false; s.cutscene_flag = 0;
            }
            var list = new List<Thing>();
            for (int i = 0; i < PS2_MAP_OBJECTS; i++)
            {
                var o = s.objects[i];
                if (o.id == 0 || o.id == OBJ_JET_SCOOTER) continue;
                if (GoneOnLoad(o, map)) continue;
                if ((o.id == OBJ_INVISIBLE_BLOCK || o.id == OBJ_INVISIBLE_BLOCK2) && o.type == 0 && o.subtype == 0) continue;
                bool door = o.id == OBJ_DOOR || o.id == OBJ_BREAKABLE_DOOR;
                if (door && g.flags[(FLAGS_EVENT + o.subtype) & 0xFF] != 0) continue;
                list.Add(new Thing { map = map, slot = i, id = o.id, type = door ? 0 : o.type, subtype = o.subtype, x = o.x, y = o.y });
            }
            return list;
        }

        /// <summary>The nearest reachable tile and direction from which the A button finds the
        /// thing, by the engine's own facing rule.</summary>
        static bool Beside(Reach reach, Thing t, Ps2Game onMap, out int key, out int dir)
        {
            key = -1; dir = 0;
            int best = int.MaxValue;
            int cx = t.x >> 4, cy = t.y >> 4;
            return BesideByRule(reach, t, onMap, out key, out dir);
        }

        /// <summary>The interaction box the engine gives an object once it is running.</summary>
        static int BoxOf(Thing t)
        {
            if (t.id == OBJ_DOOR || t.id == OBJ_BREAKABLE_DOOR) return 6;
            if (t.id == OBJ_INVISIBLE_BLOCK || t.id == OBJ_INVISIBLE_BLOCK2) return 7;
            if (t.id == OBJ_MOTA_TREASURE_CHEST) return 0xD;
            if (t.id == OBJ_JET_SCOOTER) return 5;
            if (t.id == OBJ_DEZO_TREASURE_CHEST) return 4;
            if (t.id >= OBJ_MOTA_MAN && t.id <= OBJ_MOTA_CHILD2) return 4;
            return t.id - 1 < ps2_object_hitbox.Length ? ps2_object_hitbox[t.id - 1] : 4;
        }

        /// <summary>asm: Map_ChkTargetInteract, in map coordinates.</summary>
        static bool Reaches(int x, int y, int dir, Thing t)
        {
            byte[] probe = ps2_interact_boxes[dir + 1], box = ps2_interact_boxes[(BoxOf(t) + 1) % PS2_INTERACT_BOX_ROWS];
            int x0 = x + (sbyte)probe[0], x1 = x0 + probe[1], y0 = y + (sbyte)probe[2], y1 = y0 + probe[3];
            int ax = t.x + (sbyte)box[0], ay = t.y + (sbyte)box[2];
            return ax <= x1 && ax + box[1] >= x0 && ay <= y1 && ay + box[3] >= y0;
        }

        static bool BesideByRule(Reach reach, Thing t, Ps2Game onMap, out int key, out int dir)
        {
            key = -1; dir = 0;
            int best = int.MaxValue;
            int cx = t.x >> 4, cy = t.y >> 4;
            for (int oy = -6; oy <= 6; oy++)
                for (int ox = -6; ox <= 6; ox++)
                {
                    for (int r = 0; r < 2; r++)
                    {
                        // on foot the leader stands mid-tile; on the Jet Scooter, at the scooter's corner
                        var n = new Node { map = t.map, ty = (cy + oy) & 0xFF, tx = (cx + ox) & 0xFF, ride = r == 1 };
                        if (!reach.steps.TryGetValue(n.Key, out var step) || step.length >= best) continue;
                        int c = n.ride ? 0 : 8;
                        for (int d = 0; d < 4; d++)
                        {
                            if (!Reaches(n.tx * 16 + c, n.ty * 16 + c, d, t)) continue;
                            best = step.length; key = n.Key; dir = d;
                            break;
                        }
                    }
                }
            return key >= 0;
        }

        /// <summary>Turns to whichever side has the thing, as the A button will see it.</summary>
        static bool Turn(Thing t, ref int dir)
        {
            for (int k = 0; k < 4; k++)
            {
                int d = (dir + k) & 3;
                var L = g.party_objs[0];
                L.facing = L.frame = facing_of[d];
                if (Here().ride) g.objects[0].facing = facing_of[d];   // the scooter sets the leader's facing each frame
                After(game.MapFrame(Buttons.None, Buttons.None, false));
                frames++;
                var f = new Ps2Facing();
                ps2_get_leader_facing(g, f);
                if (f.present && f.type == t.type && f.subtype == t.subtype) { dir = d; return true; }
            }
            missed.TryGetValue(t.Id, out int n);
            missed[t.Id] = n + 1;
            if (n == 3)
            {
                var seen = new StringBuilder();
                foreach (var o in g.objects)
                    if (o.id != 0 && o.subtype == t.subtype) seen.Append($" [{o.id:X2} at {o.x},{o.y} hitbox {o.hitbox} render {o.render:X2}]");
                Note($"  cannot face {t.Id} from {g.party_objs[0].x},{g.party_objs[0].y}:{seen}");
            }
            return false;
        }

        // ---- playing -----------------------------------------------------------------------

        static int lostFights, problems;
        // how often a walk may be cut short (by fights, mostly) before that way is given up;
        // without cheats every trip has fights, and the party goes back to heal in between
        static int CutLimit => fair ? 400 : 40;

        /// <summary>Uses an Escapipe (given to the leader first, like the money the explorer
        /// gives itself for shops). True if it took the party out.</summary>
        static bool Escape()
        {
            int p = 0;
            while (p <= Math.Min((int)g.party_count_m1, 3) && g.chars[g.party[p]].item_count >= 16) p++;
            if (p > Math.Min((int)g.party_count_m1, 3)) { Note("  no room in anyone's bag for an Escapipe"); return false; }
            uint who = g.party[p];
            var c = g.chars[who];
            int slot = -1;
            if (fair)
            {
                // only an Escapipe the party bought
                for (p = 0; p <= Math.Min((int)g.party_count_m1, 3) && slot < 0; p++)
                {
                    who = g.party[p]; c = g.chars[who];
                    for (int i = 0; i < c.item_count && i < 16 && slot < 0; i++)
                        if ((c.items[i] & 0x7F) == ITEM_ESCAPIPE) slot = i;
                }
                if (slot < 0) { Note("  no Escapipe to leave by"); return false; }
            }
            else
            {
                ps2_add_item(g, who, (byte)ITEM_ESCAPIPE);
                slot = c.item_count - 1;
            }
            int before = g.map;
            g.inventory_offset = (ushort)slot;
            int result = ps2_field_use_item(g, who, (uint)slot, who, new Ps2Facing());
            Note($"  used ESCAPIPE on map {before}: {(result == PS2_FIELD_MAP_CHANGED ? "out to map " + g.map : "no effect")}");
            if (result != PS2_FIELD_MAP_CHANGED) return false;
            if (!Settle("after the Escapipe")) return false; // the map frame loads the new map, as after the Gum
            if (g.map == MAP_MOTA_OVERWORLD) DamDoors();
            return true;
        }

        /// <summary>How near the explorer gets to each dam's door on Mota (from the transition table).</summary>
        static void DamDoors()
        {
            var reach = Explore(Here());
            foreach (var (name, tx, ty) in new[] { ("Yellow", 45, 65), ("Red", 81, 81), ("Blue", 91, 65), ("Green", 65, 47) })
            {
                int bestWalk = int.MaxValue, bestRide = int.MaxValue; Node wn = default, rn = default;
                foreach (var st in reach.steps.Values)
                {
                    if (st.to.map != MAP_MOTA_OVERWORLD) continue;
                    int d = Math.Abs(st.to.tx - tx) + Math.Abs(st.to.ty - ty);
                    if (st.to.ride) { if (d < bestRide) { bestRide = d; rn = st.to; } }
                    else if (d < bestWalk) { bestWalk = d; wn = st.to; }
                }
                Note($"  {name} dam door {tx},{ty}: nearest on foot {wn.tx},{wn.ty} ({bestWalk}), riding {rn.tx},{rn.ty} ({bestRide})");
            }
        }

        static void MakeUnbeatable()
        {
            for (int i = 0; i < 8 && !fair; i++)
            {
                var c = g.chars[i];
                c.max_hp = 999; c.max_tp = 500; c.tp = 500;
                if (c.hp != 0) c.hp = 999;
                c.attack = c.attack_mod = 900; c.defense = 900; c.agility = 200; c.dexterity = 200;
                c.strength = 200; c.mental = 200; c.luck = 200;
                c.status = 0;
            }
            // orders, as a player gives them with STGY/ORDR: everyone fights (Amy and Anna start
            // out defending, and a party that only defends never ends a boss fight)
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var cmd = g.battle.cmd[g.party[p] & 7];
                if (cmd.command == CMD_DEFEND) { cmd.command = CMD_ATTACK; cmd.arg = 0; }
            }
        }

        static void Fight()
        {
            fightTime.Start();
            try { FightNow(); } finally { fightTime.Stop(); }
        }

        static void FightNow()
        {
            battles++;
            int formation = ps2_battle_formation(g);
            // Nei's fight with Neifirst is the story: she goes in alone, as she is, and loses
            bool asIs = formation == FORMATION_NEIFIRST && g.party_count_m1 == 0;
            if (!asIs) MakeUnbeatable();
            var before = new Ps2Game();
            before.CopyFrom(g);
            // Nei's fight with Neifirst is the story: she goes in alone, as she is
            if (fair) hpBeforeFight = PartyHp();
            var menu = new Ps2BattleMenu(game, formation);
            int presses = 0;
            while (!menu.Done && presses++ < 20000)
            {
                if (menu.Message != null)
                {
                    if (fair && (battles <= 4 || (formation >= 0x100 && bossLogs < 3))) Note($"    [{formation}] {menu.Message.Replace("\n", " ")}");
                    menu.Press(Buttons.A);
                    continue;
                }
                if (fair && (battles <= 4 || (formation >= 0x100 && bossLogs < 3)))
                    Note($"    [{formation}] menu: [{string.Join(", ", menu.Options)}] round {menu.Rounds}; {Levels()}; enemies {EnemiesLeft(menu)}");
                // a long fight: run, but never from a story fight (the original lets even a boss be fled
                // 1 time in 256; fleeing Nei's lone fight with Neifirst leaves her the whole party)
                // (STGY, then RUN, picked by their labels: Down twice wrapped back to FGHT)
                if (formation < 0x100 && (menu.Rounds > 60 || (fair && Losing())))
                {
                    int at = -1;
                    for (int i = 0; i < menu.Options.Count && at < 0; i++)
                        if (menu.Options[i] == "STGY" || menu.Options[i] == "RUN") at = i;
                    if (at < 0) { menu.Press(Buttons.B); continue; }
                    while (menu.Cursor != at) menu.Press(Buttons.Down);
                    menu.Press(Buttons.A);
                    continue;
                }
                if (!asIs) MakeUnbeatable();
                if (fair && !asIs) BattleOrders(formation >= 0x100);          // heal the hurt with techniques
                menu.Press(Buttons.A);                      // FIGHT is the first choice
            }
            if (fair && formation >= 0x100) bossLogs++;
            if (fair && menu.Outcome == BattleOutcome.Fled) Fled();
            if (fair) FightCost(menu.Outcome);
            if (formation >= 0x100 || menu.Outcome != BattleOutcome.Won)
                Note($"  battle {formation}: {menu.Outcome} after {menu.Rounds} rounds");
            if (!menu.Done)
            {
                Note($"  PROBLEM: battle {formation} did not end");
                if (problems == 0)
                {
                    Note($"    menu: title '{menu.Title}' options [{string.Join(", ", menu.Options)}] cursor {menu.Cursor} over {menu.Over}");
                    for (int p = 0; p <= g.party_count_m1; p++)
                    {
                        var c = g.chars[g.party[p]];
                        Note($"    party {p}: char {g.party[p]} hp {c.hp}/{c.max_hp} status {c.status} paralyze {c.paralyze:X2} attack {c.attack} command {g.battle.cmd[g.party[p] & 7].command}/{g.battle.cmd[g.party[p] & 7].arg} weapons {ps2_item_name(c.equip[EQ_RIGHT] & 0x7F)}/{ps2_item_name(c.equip[EQ_LEFT] & 0x7F)} items {c.item_count}");
                    }
                    for (int e = 0; e < 8; e++)
                        if (menu.EnemyUsed(e)) Note($"    enemy {e}: {menu.EnemyName(e)} hp {g.battle.enemies[e].hp} alive {menu.EnemyAlive(e)}");
                    for (int i = 0; i < 40; i++)
                    {
                        var sh = menu.Shot;
                        Note($"    press A: message '{menu.Message}' rounds {menu.Rounds} shot action {sh.hasAction} damage {(sh.damage == null ? "-" : string.Join("/", sh.damage))} enemy hp {g.battle.enemies[0].hp}");
                        menu.Press(Buttons.A);
                    }
                }
                problems++;
            }
            menu.Dispose();
            if (fair && game.Mode != GameMode.Map && menu.Outcome == BattleOutcome.GameOver && !asIs)
            {
                lostFights++;
                Note($"  battle {formation} lost on map {g.map} (levels {Levels()})");
                LoadSave("lost");
                return;
            }
            if (game.Mode != GameMode.Map && g.map < 0x100 && menu.Outcome == BattleOutcome.GameOver)
            {
                // a lost fight says nothing about the story: go back and leave it, as if the party ran
                g.CopyFrom(before);
                g.game_mode = GAMEMODE_MAP;
                lostFights++;
                Note($"  battle {formation} lost: went back to before it");
            }
            if (game.Mode == GameMode.Map) game.BeginMap();
        }

        static readonly Dictionary<string, int> sceneVisits = new Dictionary<string, int>();
        static readonly List<string> said = new List<string>();

        static void PlayScene(bool fromCutscene)
        {
            sceneTime.Start();
            try { PlaySceneNow(fromCutscene); } finally { sceneTime.Stop(); }
        }

        static void PlaySceneNow(bool fromCutscene)
        {
            int scene = g.scene;
            string place = $"{scene}/{g.map}/{g.scene_param[1]}";
            sceneVisits.TryGetValue(place, out int visit);
            sceneVisits[place] = visit + 1;
            if (!fair) g.money = Math.Max(g.money, 500000u);
            else FairScene(scene);
            said.Clear();
            var menu = new Ps2SceneMenu(game, new Ps2MemorySaves(), fromCutscene);
            int presses = 0, choices = 0;
            var bought = new HashSet<string>();
            while (!menu.Done && presses++ < 3000)
            {
                if (!menu.Choosing) { menu.Press(Buttons.A); continue; }
                choices++;
                Choose(menu, menu.Scene, visit, choices, bought);
            }
            if (!menu.Done) Note($"  PROBLEM: scene {scene} on map {g.map} did not end");
            menu.Dispose();
            if (game.Mode == GameMode.Map) game.BeginMap();
        }

        static bool Select(Ps2DialogueMenu menu, Func<string, bool> wanted)
        {
            for (int i = 0; i < menu.Options.Count; i++)
            {
                if (wanted(menu.Options[i])) { menu.Press(Buttons.A); return true; }
                menu.Press(Buttons.Down);
            }
            return false;
        }

        static readonly string[] buy = { "DYNAMITE" };

        static readonly int[] companions = { CHAR_RUDO, CHAR_AMY, CHAR_ANNA, CHAR_HUGH, CHAR_KAIN, CHAR_SHIR };

        /// <summary>True when the party could be better: a seat is free that someone could take,
        /// or a preferred companion has joined but is not along.</summary>
        static bool WantRegroup()
        {
            if (g.party_joined <= 1) return false;
            bool neiStays = g.flags[FLAGS_EVENT + 0x27] == 0;      // Nei is along until Climatrol
            int room = neiStays ? 2 : 3, along = 0, wanted = 0;
            for (int p = 1; p <= g.party_count_m1; p++) if (g.party[p] != CHAR_NEI) along++;
            int available = 0;
            for (int id = 2; id <= g.party_joined && id < PS2_CHAR_COUNT; id++) available++;
            if (along < Math.Min(room, available)) return true;
            foreach (int id in companions)
            {
                if (wanted >= room) break;
                if (id > g.party_joined) continue;
                wanted++;
                bool inParty = false;
                for (int p = 1; p <= g.party_count_m1; p++) if (g.party[p] == id) inParty = true;
                if (!inParty) return true;
            }
            return false;
        }

        static bool Carried(string item)
        {
            for (int p = 0; p <= g.party_count_m1; p++)
            {
                var c = g.chars[g.party[p]];
                for (int i = 0; i < c.item_count && i < 16; i++)
                    if (ps2_item_name(c.items[i] & 0x7F) == item) return true;
            }
            return false;
        }

        static void Choose(Ps2SceneMenu menu, int scene, int visit, int choices, HashSet<string> bought)
        {
            bool yesNo = menu.Options.Count == 2 && menu.Options[0] == "YES" && menu.Options[1] == "NO";
            if (choices > 60) { menu.Press(Buttons.B); return; }
            if (yesNo)
            {
                // do not save, and do not accept things that only send the party elsewhere
                if (scene == SCENE_DATA_MEMORY) { menu.Press(Buttons.B); return; }
                // Ustvestia: "Do you want to hear me play?" No - and then he offers the lesson (Musik)
                if (scene == SCENE_USTVESTIA_HOUSE && choices == 1) { menu.Press(Buttons.Down); menu.Press(Buttons.A); return; }
                menu.Press(Buttons.A);
                return;
            }
            switch (scene)
            {
                case SCENE_WEAPON_STORE: case SCENE_ARMOR_STORE: case SCENE_ITEM_STORE:
                    foreach (string wanted in buy)
                        if (!Carried(wanted) && !bought.Contains(wanted))
                        {
                            if (Select(menu, o => o.StartsWith(wanted))) { bought.Add(wanted); return; }
                            if (Select(menu, o => o == "BUY")) return;
                        }
                    if (bought.Count > 0 && Select(menu, o => o.StartsWith("ROLF"))) return;
                    menu.Press(Buttons.B);
                    return;
                case SCENE_CENTRAL_TOWER_OUTSIDE:
                {
                    // the roof when there is one, else the library
                    if (visit % 2 == 0 && Select(menu, o => o == "ROOF")) return;
                    if (Select(menu, o => o == "LIBRARY")) return;
                    menu.Press(Buttons.B);
                    return;
                }
                case SCENE_ROLF_HOUSE:
                {
                    // take a full party, as a player would: the reference play-through goes on
                    // with Rudo, Amy and Anna; anyone else fills a gap
                    if (System.Linq.Enumerable.Contains(menu.Options, "REGROUP"))
                    {
                        if (!WantRegroup() || !Select(menu, o => o == "REGROUP")) menu.Press(Buttons.B);
                        return;
                    }
                    if (menu.Title.StartsWith("chosen"))
                    {
                        foreach (int id in companions)
                            if (Select(menu, o => o == game.GetChar(id).Name)) return;
                        if (Select(menu, o => o != "DONE")) return;
                        menu.Press(Buttons.B);
                        return;
                    }
                    menu.Press(Buttons.B);
                    return;
                }
                case SCENE_USTVESTIA_HOUSE:
                    if (Select(menu, o => o.StartsWith("ROLF") || o == "SONG 1")) return;
                    menu.Press(Buttons.B);
                    return;
                default:
                    menu.Press(Buttons.B);
                    return;
            }
        }

        // questions asked on the map: yes, except where yes only wastes the trip
        static readonly int[] answer_no = { 0x1711, 0x1681 };      // leave by the piano; the "healer"
        static int lastLine, motherBrainAnswers;

        static bool Answer()
        {
            if (lastLine == 0x1813) return true;                   // Mother Brain: yes...
            if (lastLine == 0x1814) return false;                  // ...then no, and fight
            return Array.IndexOf(answer_no, lastLine) < 0;
        }

        /// <summary>Deals with whatever is going on until the party is free to walk again.
        /// False once the game is over or finished.</summary>
        static bool Settle(string why)
        {
            int quiet = 0;
            for (int n = 0; n < 20000; n++)
            {
                if (game.Mode == GameMode.Ending || game.Mode == GameMode.Sega || problems >= 20) return false;
                if (game.WaitingForAnswer)
                {
                    if (game.Answer(Answer())) After((FrameFlags)game.Result);
                    quiet = 0;
                    continue;
                }
                if (game.Mode == GameMode.Battle) { Fight(); quiet = 0; continue; }
                if (game.Mode == GameMode.Scene) { PlayScene(cameByCutscene); cameByCutscene = false; quiet = 0; continue; }
                var flags = game.MapFrame(Buttons.None, Buttons.None, false);
                frames++;
                if (game.WaitingForAnswer) continue;
                After(flags);
                var L = g.party_objs[0];
                bool busy = g.cutscene_flag != 0 || g.interaction_pending || ps2_map_event_load(g) != 0 || g.screen_changed != 0 ||
                            L.x_step != 0 || L.y_step != 0 || L.routine == 0;
                quiet = busy || flags != FrameFlags.None ? 0 : quiet + 1;
                if (quiet >= 20) return true;
            }
            // timed events keep a counter running without the party being busy
            if (ps2_map_event_load(g) != 0)
            {
                Note($"  PROBLEM: {why}: map {g.map} stays in event {ps2_map_event_load(g):X2}/{ps2_map_event_run(g):X2}");
                ps2_set_map_event(g, 0);
            }
            return true;
        }

        static bool cameByCutscene;

        static void After(FrameFlags flags)
        {
            if ((flags & FrameFlags.CutsceneEnd) != 0) cameByCutscene = true;
            if (game.Mode == GameMode.Map && (flags & FrameFlags.MapChanged) != 0)
            {
                game.BeginMap();
                Checkpoint();
            }
        }

        // -ps2checkpoints: a save the first time the party stands on each map (the play test loads
        // them in every graphics mode: -ps2load FILE)
        static string checkpointDir;
        static readonly HashSet<int> checkpointMaps = new HashSet<int>();

        static void Checkpoint()
        {
            if (checkpointDir == null || !checkpointMaps.Add(g.map)) return;
            ps2_save_here(g, out var image);
            File.WriteAllBytes(System.IO.Path.Combine(checkpointDir, $"cp_{checkpointMaps.Count:D3}_map{g.map:D3}.bin"), image);
            Note($"  checkpoint {checkpointMaps.Count}: map {g.map}");
        }

        /// <summary>Walks a path with the buttons, one tile at a time. Returns false if something
        /// stopped the party before the end.</summary>
        static bool Walk(List<Step> path, out bool interrupted)
        {
            interrupted = false;
            for (int at = 0; at < path.Count; at++)
            {
                var step = path[at];
                bool forcedNext = at + 1 < path.Count && path[at + 1].dir < 0;
                Node before = Here();
                if (step.press)
                {
                    // turn (the way is blocked, so the button only turns), then A
                    for (int f = 0; f < 12; f++) { After(game.MapFrame(f < 2 ? button[step.dir] : Buttons.None, Buttons.None, false)); frames++; }
                    if (!before.ride)
                    {
                        var L = g.party_objs[0];
                        L.facing = L.frame = facing_of[step.dir];
                    }
                    After(game.MapFrame(Buttons.A, Buttons.A, false));
                    frames++;
                    if (!Settle("getting on or off the scooter")) { interrupted = true; return false; }
                    for (int f = 0; f < 4; f++) { After(game.MapFrame(Buttons.None, Buttons.None, false)); frames++; }
                    if (Here().Key != step.to.Key)
                    {
                        Stopped($"{(before.ride ? "getting off" : "getting on")} the scooter at {before.tx},{before.ty} dir {step.dir}: now {(Here().ride ? "riding" : "walking")} at {Here().tx},{Here().ty}, expected {step.to.tx},{step.to.ty}");
                        blockedNow.Add(step.to.Key);
                        return false;
                    }
                    Note($"  {(before.ride ? "got off" : "got on")} the scooter at {before.tx},{before.ty} dir {step.dir}: leader {g.party_objs[0].x:X},{g.party_objs[0].y:X}, scooter {g.objects[0].x:X},{g.objects[0].y:X} facing {g.objects[0].facing}, next {(at + 1 < path.Count ? $"{path[at + 1].to.tx},{path[at + 1].to.ty}{(path[at + 1].to.ride ? " riding" : "")} map {path[at + 1].to.map}" : "end")}");
                    continue;
                }
                if (step.dir < 0)
                {
                    // the tile itself moves the party: a step in any free direction sets it off
                    for (int f = 0; f < 40 && Here().map == before.map && Here().Key != step.to.Key; f++)
                    {
                        var fl = game.MapFrame(button[(f / 4) % 4], Buttons.None, false);
                        frames++;
                        After(fl);
                        if (game.Mode != GameMode.Map || game.WaitingForAnswer) { interrupted = true; Stopped("forced step: " + game.Mode); return false; }
                    }
                    if (Here().Key != step.to.Key) { Stopped($"forced step on map {before.map} did not move to {step.to.map}"); return false; }
                    continue;
                }
                bool arrived = false;
                for (int f = 0; f < 90; f++)
                {
                    var fl = game.MapFrame(Moving() ? Buttons.None : button[step.dir], Buttons.None, false);
                    frames++;
                    After(fl);
                    if (game.Mode != GameMode.Map || game.WaitingForAnswer || g.cutscene_flag != 0 || g.interaction_pending ||
                        ps2_map_event_load(g) != 0)
                    {
                        interrupted = true;
                        Stopped($"interrupted: mode {game.Mode}, cutscene {g.cutscene_flag}, pending {g.interaction_pending}, event {ps2_map_event_load(g):X2}");
                        return false;
                    }
                    var L = g.party_objs[0];
                    if (forcedNext && Here().Key == path[at + 1].to.Key && Here().Key != before.Key)
                    {
                        arrived = true;
                        at++;                                   // the forced step has happened too
                        break;
                    }
                    if (Here().Key == step.to.Key && (Here().ride || L.routine != 0) && (!Moving() || Here().map != before.map))
                    {
                        arrived = true;
                        break;
                    }
                    if (Here().map != before.map && Here().map != step.to.map)
                    {
                        interrupted = true;
                        Stopped($"changed to map {Here().map} walking {before.map}:{before.tx},{before.ty} dir {step.dir}, expected {step.to.map}");
                        return false;
                    }
                }
                if (!arrived)
                {
                    Stopped($"blocked on map {before.map} at {before.tx},{before.ty} dir {step.dir} (now {Here().map}:{Here().tx},{Here().ty}, expected {step.to.map}:{step.to.tx},{step.to.ty})");
                    blockedNow.Add(step.to.Key);
                    return false;
                }
                if (Here().map != before.map) { for (int f = 0; f < 3; f++) { After(game.MapFrame(Buttons.None, Buttons.None, false)); frames++; } }
            }
            return true;
        }

        // ---- using things on what is in front ---------------------------------------------

        static readonly int[] tools =
        {
            ITEM_SMALL_KEY, ITEM_DYNAMITE, ITEM_KEY_TUBE, ITEM_GREEN_CARD, ITEM_BLUE_CARD, ITEM_YELLOW_CARD, ITEM_RED_CARD,
            ITEM_MRURA_GUM,
        };

        static void UseTools()
        {
            var f = new Ps2Facing();
            ps2_get_leader_facing(g, f);
            if (!f.present) return;
            foreach (int tool in tools)
                for (int p = 0; p <= g.party_count_m1; p++)
                {
                    int who = g.party[p];
                    var c = g.chars[who];
                    if (c.hp == 0) continue;
                    for (int slot = 0; slot < c.item_count && slot < 16; slot++)
                    {
                        if ((c.items[slot] & 0x7F) != tool) continue;
                        bool worked = (f.type == 2) == (tool == ITEM_SMALL_KEY);
                        if (!worked) break;
                        int result = ps2_field_use_item(g, (uint)who, (uint)slot, (uint)who, f);
                        if (result != PS2_FIELD_NO_EFFECT) Note($"  used {ps2_item_name(tool)}");
                        if (result == PS2_FIELD_MAP_CHANGED || result == PS2_FIELD_CUTSCENE) return;
                        break;
                    }
                }
            // the music, for the door that opens to it
            if (f.type == 0 && f.subtype == 7)
                for (int p = 0; p <= g.party_count_m1; p++)
                {
                    int who = g.party[p];
                    if (!ps2_known_techs(g, (uint)who, false).Contains((byte)TECH_MUSIK)) continue;
                    if (!fair) g.chars[who].tp = 500;
                    if (ps2_field_use_tech(g, (uint)who, TECH_MUSIK, (uint)who, f) != PS2_FIELD_NO_EFFECT) Note("  played MUSIK");
                    break;
                }
        }

        /// <summary>Keeps room for what chests hold: throws away what can be bought again.</summary>
        static void MakeRoom()
        {
            if (fair) { MakeRoomFair(); return; }
            for (int p = 0; p <= g.party_count_m1; p++)
            {
                int who = g.party[p];
                var c = g.chars[who];
                for (int slot = c.item_count - 1; slot >= 0 && c.item_count > 8; slot--)
                {
                    int item = c.items[slot] & 0x7F;
                    bool worn = (c.items[slot] & 0x80) != 0;
                    bool story = (ps2_items[item].flags & ITEMF_SELLABLE) == 0 || Array.IndexOf(tools, item) >= 0 ||
                                 item == ITEM_LETTER || item == ITEM_MRURA_LEAF ||
                                 ps2_item_name(item).StartsWith("NEI");   // the Nei gear is spread over the table
                    if (!worn && !story) ps2_remove_item(g, (uint)who, (uint)slot);
                }
            }
        }

        // ---- the story ---------------------------------------------------------------------

        static string StoryState()
        {
            var b = new StringBuilder();
            for (int i = FLAGS_EVENT + 2; i < FLAGS_EVENT + 0x70; i++) b.Append((char)('0' + Math.Min(9, (int)g.flags[i])));
            var items = new List<int>();
            for (int ch = 0; ch < 8; ch++)
                for (int i = 0; i < g.chars[ch].item_count && i < 16; i++)
                {
                    int item = g.chars[ch].items[i] & 0x7F;
                    if ((ps2_items[item].flags & ITEMF_SELLABLE) == 0 || Array.IndexOf(tools, item) >= 0) items.Add(item);
                }
            items.Sort();
            foreach (int i in items) b.Append(',').Append(i);
            b.Append('|').Append(g.party_joined).Append(':');
            for (int p = 0; p <= g.party_count_m1; p++) b.Append(g.party[p]);
            b.Append('|').Append(g.planet);
            return b.ToString();
        }

        static byte[] flagsBefore = new byte[256];
        static readonly HashSet<string> itemsSeen = new HashSet<string>();

        static void Report()
        {
            var changes = new StringBuilder();
            for (int i = FLAGS_EVENT + 2; i < FLAGS_EVENT + 0x70; i++)
                if (g.flags[i] != flagsBefore[i]) changes.Append($" event[{i - FLAGS_EVENT:X2}]={g.flags[i]}");
            Array.Copy(g.flags, flagsBefore, 256);
            if (changes.Length > 0) Note("  story:" + changes);
            for (int ch = 0; ch < 8; ch++)
                for (int i = 0; i < g.chars[ch].item_count && i < 16; i++)
                {
                    int item = g.chars[ch].items[i] & 0x7F;
                    if ((ps2_items[item].flags & ITEMF_SELLABLE) == 0 && itemsSeen.Add(ps2_item_name(item)))
                        Note("  got " + ps2_item_name(item));
                }
        }

        public static void Play(string outDir)
        {
            using (log = new StreamWriter(System.IO.Path.Combine(outDir, "story.txt"), false, new UTF8Encoding(false)))
            {
                game = new Ps2Session(0x2A6D365A);
                g = game.Game;
                game.Message += id => { lastLine = id; said.Add(id.ToString("X4")); };
                game.BeginMap();
                Array.Copy(g.flags, flagsBefore, 256);
                var tried = new Dictionary<string, string>();       // thing -> story state when last tried
                var count = new Dictionary<string, int>();
                string countedFor = null, escapedFor = null, retriedFor = null;
                var everTried = new HashSet<string>();
                var visited = new HashSet<int>();
                int rounds = 0, stuck = 0;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                runTime.Restart();
                if (!Settle("start")) return;
                if (fair)
                {
                    Note("fair play: no cheats");
                    fairOut = outDir;
                    Resume();
                    Save();
                }
                while (rounds++ < 100000 && clock.Elapsed.TotalMinutes < (fair ? 170 : 40) && problems < 20)
                {
                    if (File.Exists(System.IO.Path.Combine(outDir, "stop"))) { Note($"[{rounds}] stopped (the stop file)"); break; }
                    if (!Settle("between visits"))
                    {
                        if (fair && game.Mode == GameMode.Sega && saved != null) { LoadSave("everyone died"); continue; }
                        break;
                    }
                    if (rounds % 40 == 0) blockedNow.Clear();
                    Report();
                    MakeRoom();
                    if (!fair)
                    {
                        g.money = Math.Max(g.money, 500000u);
                        for (int p = 0; p <= g.party_count_m1; p++)
                            if (g.chars[g.party[p]].hp == 0) g.chars[g.party[p]].hp = 999;
                    }
                    // after a lost fight the party is stronger when it comes back: try everything again
                    if (forgetTries) { forgetTries = false; count.Clear(); tried.Clear(); }
                    string state = StoryState();
                    if (state != countedFor) { count.Clear(); countedFor = state; }   // the limits start again when the story moves on
                    var reach = Explore(Here());
                    foreach (int m in reach.maps)
                        if (visited.Add(m))
                        {
                            Note($"[{rounds}] new area within reach: map {m}");
                            if (m >= MAP_ESPER_MANSION_B1)                    // what is there, and can it be reached
                                foreach (var t in ThingsOn(m))
                                    Note($"    {t.Id} at {t.x >> 4},{t.y >> 4}: beside {(Beside(reach, t, Scratch(m), out _, out _) ? "yes" : "no")}");
                        }

                    if (fair)
                    {
                        townInReach = false;
                        foreach (int m in reach.maps) if (InTown(m)) townInReach = true;
                    }
                    // without cheats: heal, revive and train first, as a player would
                    if (fair && FairTurn(reach)) continue;

                    // the nearest thing or building not tried since the story last changed
                    string bestId = null; int bestKey = 0, bestDir = 0, bestLength = int.MaxValue;
                    Thing bestThing = null; Building bestBuilding = null;
                    // never tried at all comes first: something the story has just opened, however far
                    int Known(string id) => everTried.Contains(id) ? 5000 : 0;
                    // a way given up on stays given up until the story moves on (count is cleared then)
                    bool GaveUp(string id) => (count.TryGetValue("cut " + id, out var cut) && cut > CutLimit) ||
                                              (count.TryGetValue("walk " + id, out var walk) && walk > 12);
                    bool Fresh(string id) => (!tried.TryGetValue(id, out var when) || when != state) && !GaveUp(id) &&
                                             (!count.TryGetValue(id, out var c) || c < (id.StartsWith("person") ? 3 : 8));
                    foreach (int m in reach.maps)
                        foreach (var t in ThingsOn(m))              // leaves that map's objects in Scratch(m)
                        {
                            if (TownOnly() && !InTown(m)) continue;
                            if (!Fresh(t.Id) || !Beside(reach, t, Scratch(m), out int key, out int dir)) continue;
                            int length = reach.steps[key].length + (t.type == 1 && count.ContainsKey(t.Id) ? 300 : 0) + Known(t.Id);
                            if (length < bestLength) { bestLength = length; bestId = t.Id; bestKey = key; bestDir = dir; bestThing = t; bestBuilding = null; }
                        }
                    foreach (var kv in reach.buildings)
                    {
                        var b = kv.Value;
                        string id = "building " + kv.Key;
                        if (!Fresh(id) || (TownOnly() && !InTown(b.map))) continue;
                        int length = reach.steps[b.fromKey].length + (count.ContainsKey(id) ? 200 : 0) + Known(id);
                        if (length < bestLength) { bestLength = length; bestId = id; bestKey = b.fromKey; bestDir = b.dir; bestBuilding = b; bestThing = null; }
                    }
                    if (bestId == null && TownOnly() && Grind(reach)) continue;   // nothing left in town: train
                    if (bestId == null)
                    {
                        if (blockedNow.Count > 0 && stuck++ < 3) { blockedNow.Clear(); tried.Clear(); continue; }
                        // once per story step, try everything again: a chest opened with the key
                        // gives its item on the next visit
                        if (retriedFor != state) { retriedFor = state; tried.Clear(); continue; }
                        // some ways in are one way (the Maruera Gum's dive): leave the dungeon as a player
                        // would, with an Escapipe, and look again from outside
                        if (g.map >= MAP_ESPER_MANSION_B1 && escapedFor != state)
                        {
                            escapedFor = state;
                            if (Escape()) continue;                  // keep what was tried, or the same dive looks new again
                        }
                        Note($"[{rounds}] nothing new left to try");
                        break;
                    }

                    if (rounds % 2000 == 0)
                        Note($"[{rounds}] now going for {bestId}, {bestLength} steps away, from map {g.map} {Here().tx},{Here().ty}{(Here().ride ? " riding" : "")}");
                    // without cheats: the last bosses wait at story spots in Noah; go in ready
                    if (fair && ((bestThing != null && bestThing.type == 0 && bestThing.map >= MAP_NOAH_GROUND_F) ||
                                 (bestBuilding != null && bestBuilding.scene < 0 && bestBuilding.map >= MAP_NOAH_GROUND_F)) && NotReadyForBoss()) continue;
                    if (!Walk(Path(reach, bestKey), out bool interrupted))
                    {
                        // a walk cut short (a battle, a step that changed the map) is tried again,
                        // but not for ever: the same way can be cut every time
                        string key = (interrupted ? "cut " : "walk ") + bestId;
                        count.TryGetValue(key, out int w);
                        count[key] = w + 1;
                        if (w == (interrupted ? CutLimit : 12))
                        {
                            tried[bestId] = state;
                            everTried.Add(bestId);
                            Note($"[{rounds}] could not walk to {bestId} (map {g.map} {Here().tx},{Here().ty}){(interrupted ? ": always cut short, last time " + lastStop : "")}");
                        }
                        continue;                                  // something happened, or a way was blocked: replan
                    }
                    tried[bestId] = state;
                    everTried.Add(bestId);
                    count.TryGetValue(bestId, out int times);
                    count[bestId] = times + 1;
                    if (bestBuilding != null)
                    {
                        for (int f = 0; f < 40 && game.Mode == GameMode.Map; f++)
                        {
                            After(game.MapFrame(button[bestDir], Buttons.None, false));
                            frames++;
                            if (game.WaitingForAnswer || g.screen_changed != 0) break;
                        }
                        if (game.Mode == GameMode.Scene) Note($"[{rounds}] entered {bestId}");
                    }
                    else
                    {
                        said.Clear();
                        if (!Turn(bestThing, ref bestDir))
                        {
                            if (count[bestId] < 6) tried.Remove(bestId);      // it may have walked off: try again
                            continue;
                        }
                        After(game.MapFrame(Buttons.A, Buttons.A, false));
                        frames++;
                        if (!Settle("after talking")) break;
                        if (g.map == bestThing.map)
                        {
                            Turn(bestThing, ref bestDir);
                            UseTools();
                        }
                        if (bestThing.type != 1) Note($"[{rounds}] {bestId}{(said.Count > 0 ? ": " + string.Join(" ", said) : "")}");
                    }
                }
                Report();
                Note("");
                Note($"ended in mode {game.Mode} after {rounds} visits, {frames} frames, {battles} battles, {clock.Elapsed.TotalSeconds:F0} s");
                var all = new List<int>(visited);
                all.Sort();
                Note($"maps reached: {all.Count} of {PS2_MAP_COUNT}: {string.Join(" ", all)}");
                var missing = new List<int>();
                for (int m = 0; m < PS2_MAP_COUNT; m++)
                    if (!visited.Contains(m)) missing.Add(m);
                Note("maps never reached: " + string.Join(" ", missing));
                if (fair) FairReport();
                Note("story flags: " + string.Join(" ", SetFlags()));
                Note("story items: " + string.Join(", ", itemsSeen));
                Note($"party joined {g.party_joined}, next {g.party_join_next}; map {g.map}");
                for (int p = 0; p <= Math.Min((int)g.party_count_m1, 3); p++)
                {
                    var c = g.chars[g.party[p]];
                    var bag = new List<string>();
                    for (int i = 0; i < PS2_MAX_ITEMS; i++)
                        if (c.items[i] != 0) bag.Add(ps2_item_name(c.items[i] & 0x7F) + ((c.items[i] & 0x80) != 0 ? "*" : ""));
                    Note($"  bag of character {g.party[p]} ({c.item_count}): {string.Join(", ", bag)}");
                }
                {
                    var L = g.party_objs[0]; var o0 = g.objects[0];
                    Note($"leader at {L.x:X},{L.y:X} facing {L.facing}; scooter {g.scooter_x:X},{g.scooter_y:X} riding {g.jet_scooter}; object 0 id {o0.id:X} at {o0.x:X},{o0.y:X} hitbox {o0.hitbox} render {o0.render}");
                    {
                        var uzoReach = Explore(Here());
                        int on18 = 0;
                        foreach (var st in uzoReach.steps.Values) if (st.to.map == MAP_UZO) on18++;
                        Note($"lost fights {lostFights}; Uzo tiles within reach {on18}");
                        Note($"time: route planning {exploreTime.Elapsed.TotalSeconds:F0} s in {explores} searches ({visits} tiles visited, {expandMisses} worked out in {missTime.Elapsed.TotalSeconds:F0} s, {worldChanges} story/bag changes), fights {fightTime.Elapsed.TotalSeconds:F0} s, buildings and scenes {sceneTime.Elapsed.TotalSeconds:F0} s, the rest (walking frames) {runTime.Elapsed.TotalSeconds - exploreTime.Elapsed.TotalSeconds - fightTime.Elapsed.TotalSeconds - sceneTime.Elapsed.TotalSeconds:F0} s");
                        foreach (int m in new[] { MAP_CONTROL_TOWER_GROUND_F, MAP_CONTROL_TOWER_F1 })
                        {
                            int tiles = 0;
                            foreach (var st in uzoReach.steps.Values) if (st.to.map == m) tiles++;
                            Note($"  map {m}: {tiles} tiles within reach");
                            foreach (var t in ThingsOn(m))
                                Note($"  map {m} thing {t.Id} at {t.x >> 4},{t.y >> 4} box {BoxOf(t)}: beside {(Beside(uzoReach, t, Scratch(m), out _, out _) ? "yes" : "no")}");
                        }
                    }
                    if (g.map == MAP_MOTA_OVERWORLD)
                    {
                        var reach = Explore(Here());
                        Note($"walking reaches {reach.steps.Count} tiles from {Here().tx},{Here().ty}");
                        var sc = new Thing { map = 0, id = OBJ_JET_SCOOTER, type = 0, subtype = 6, x = g.scooter_x, y = g.scooter_y };
                        for (int ty = Here().ty - 3; ty <= Here().ty + 3; ty++)
                        {
                            string row = "";
                            for (int tx = Here().tx - 3; tx <= Here().tx + 3; tx++)
                            {
                                var nd = new Node { map = 0, ty = ty, tx = tx };
                                var s0 = Scratch(0);
                                bool walk = !Solid(s0, ty * 16 + 8, tx * 16 + 8, out bool ex);
                                bool can = false;
                                for (int d = 0; d < 4; d++) can |= Reaches(tx * 16 + 8, ty * 16 + 8, d, sc);
                                row += (reach.steps.ContainsKey(nd.Key) ? "R" : walk ? "." : "#") + (can ? "s" : ex ? "x" : " ") + " ";
                            }
                            Note($"    {ty,3}: {row}");
                        }
                        Note($"    blockedNow has {blockedNow.Count}; collision table now {g.collision_table}");
                        foreach (var t in ThingsOn(0))
                            Note($"  map 0 thing {t.Id} at {t.x >> 4},{t.y >> 4}: beside {(Beside(reach, t, Scratch(0), out _, out _) ? "yes" : "no")}");
                    }
                }
                var stops = new List<KeyValuePair<string, int>>(walkStops);
                stops.Sort((x, y) => y.Value.CompareTo(x.Value));
                Note("walks stopped:");
                for (int i = 0; i < stops.Count && i < 25; i++) Note($"  {stops[i].Value} x {stops[i].Key}");
            }
        }

        static IEnumerable<string> SetFlags()
        {
            for (int i = FLAGS_EVENT + 2; i < FLAGS_EVENT + 0x70; i++)
                if (g.flags[i] != 0) yield return $"{i - FLAGS_EVENT:X2}={g.flags[i]}";
        }

        public static void Batch()
        {
            string[] args = Environment.GetCommandLineArgs();
            string outDir = "PlayStory";
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-ps2out") outDir = args[i + 1];
            fair = Array.IndexOf(args, "-ps2fair") >= 0;
            resume = Array.IndexOf(args, "-ps2resume") >= 0;
            if (Array.IndexOf(args, "-ps2checkpoints") >= 0)
            {
                checkpointDir = System.IO.Path.Combine(outDir, "checkpoints");
                Directory.CreateDirectory(checkpointDir);
            }
            Directory.CreateDirectory(outDir);
            try { Play(outDir); }
            catch (Exception e)
            {
                File.AppendAllText(System.IO.Path.Combine(outDir, "story.txt"), "\nEXCEPTION " + e + "\n");
            }
            Debug.Log("[ps2] story run done");
        }
    }
}
