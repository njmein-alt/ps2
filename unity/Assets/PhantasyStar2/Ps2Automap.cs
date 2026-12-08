// Ps2Automap.cs - the automap (not in the original; owner 2026-12-08): every map - town, dungeon
// floor and open land - remembers which of its 32 px blocks the party has walked near, and shows
// them as a map (the map menu's MAP, or the M key).
//
//   Ps2Automap.Walk(game);              // once per map frame: marks the blocks round the leader
//   var tex = Ps2Automap.Picture(game); // the map so far (unvisited blocks clear)
//   Ps2Automap.Clear();                 // a new game
//
// Kept between plays in PlayerPrefs ("ps2.automap.KEY", a bit a block; KEY is the map's number,
// "g" and gen2's own map's number for those), shared by the save slots as the overworld's fog is.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public static class Ps2Automap
    {
        const int Radius = 3;                     // how far round the leader is marked (blocks)
        const int OpenRadius = 6;                 // on the open land, as far as its fog of war clears
        const string Prefix = "ps2.automap.";
        const string Index = "ps2.automap.keys";  // the maps that have anything kept, for Clear

        static string key;                        // the map being marked
        static int across, down;                  // its size in blocks
        static bool wraps;                        // the open land wraps round
        static byte[] bits;                       // a bit a block: visited
        static int lastX = int.MinValue, lastY;   // the leader's block when last marked
        static int epoch, epochHere;

        // the picture: one map's, kept while the party stays on it; blocks are drawn as they are visited
        static Texture2D tex;
        static string texKey;
        static bool[] drawn;
        static int per;                           // picture pixels a block
        static Color32[] block, small;

        /// <summary>A new game: nothing visited anywhere.</summary>
        public static void Clear()
        {
            foreach (var k in PlayerPrefs.GetString(Index, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                PlayerPrefs.DeleteKey(Prefix + k);
            PlayerPrefs.DeleteKey(Index);
            epoch++;
            key = null; texKey = null;
        }

        static string KeyOf(Ps2Game g) => g.gen2 != null ? "g" + g.gen2.key : g.map.ToString();

        /// <summary>The map's name for the picture's title.</summary>
        public static string Name(Ps2Game g)
        {
            int m = g.map;
            if (m == Ids.MAP_MOTA_OVERWORLD) return "MOTAVIA";
            if (m == Ids.MAP_DEZOLIS_SKURE) return "DEZOLIS";
            foreach (var (name, id) in Ps2MapMenu.Towns) if (id == m) return name.ToUpperInvariant();
            foreach (var (name, floors) in Ps2MapMenu.Dungeons)
                foreach (var (floor, id) in floors)
                    if (id == m) return floors.Length > 1 ? $"{name.ToUpperInvariant()} {floor.ToUpperInvariant()}" : name.ToUpperInvariant();
            return "MAP";
        }

        /// <summary>Gets the map the party is on ready to mark. False if it has no size.</summary>
        static bool Here(Ps2Game g)
        {
            int w = g.camera_max_x >> 5, h = g.camera_max_y >> 5;
            if (w <= 0 || h <= 0) return false;
            string k = KeyOf(g);
            if (k == key && w == across && h == down && epochHere == epoch) return true;
            key = k; across = w; down = h; epochHere = epoch;
            wraps = g.gen2 == null && (g.map == Ids.MAP_MOTA_OVERWORLD || g.map == Ids.MAP_DEZOLIS_SKURE);
            bits = new byte[(w * h + 7) / 8];
            lastX = int.MinValue;
            var s = PlayerPrefs.GetString(Prefix + k, "");
            if (s.Length > 0)
                try
                {
                    var b = Convert.FromBase64String(s);
                    if (b.Length == bits.Length) bits = b;    // (a map of another size: started afresh)
                }
                catch (FormatException) { }
            return true;
        }

        static bool Visited(int k) => (bits[k >> 3] >> (k & 7) & 1) != 0;

        /// <summary>Once per map frame: the blocks round the leader are visited.</summary>
        public static void Walk(Ps2Game g)
        {
            if (g == null || g.party_objs == null || g.party_objs.Length == 0 || !Here(g)) return;
            var lead = g.party_objs[0];
            int cx = lead.x >> 5, cy = lead.y >> 5;
            if (cx == lastX && cy == lastY) return;
            lastX = cx; lastY = cy;
            bool more = false;
            int radius = wraps ? OpenRadius : Radius;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > radius * radius + 1) continue;
                    int bx = cx + dx, by = cy + dy;
                    if (wraps) { bx = (bx % across + across) % across; by = (by % down + down) % down; }
                    else if (bx < 0 || by < 0 || bx >= across || by >= down) continue;
                    int k = by * across + bx;
                    if (Visited(k)) continue;
                    bits[k >> 3] |= (byte)(1 << (k & 7));
                    more = true;
                }
            if (!more) return;
            PlayerPrefs.SetString(Prefix + key, Convert.ToBase64String(bits));
            var keys = PlayerPrefs.GetString(Index, "");
            if (("," + keys + ",").IndexOf("," + key + ",", StringComparison.Ordinal) < 0)
                PlayerPrefs.SetString(Index, keys.Length > 0 ? keys + "," + key : key);
        }

        /// <summary>How much of the map is visited, 0 to 1.</summary>
        public static float Explored(Ps2Game g)
        {
            if (!Here(g)) return 0;
            int n = 0;
            for (int k = 0; k < across * down; k++) if (Visited(k)) n++;
            return (float)n / (across * down);
        }

        /// <summary>The map so far: every visited block in its art, the rest clear. Null without art.
        /// Row 0 of the texture is the map's bottom (Unity's way up).</summary>
        public static Texture2D Picture(Ps2Game g)
        {
            if (!Here(g)) return null;
            if (texKey != key || tex == null || tex.width != across * per || tex.height != down * per)
            {
                // a block's pixels in the picture: as many as keep it within 1024 across (32 at most)
                per = 32;
                while (per > 1 && Math.Max(across, down) * per > 1024) per >>= 1;
                if (tex != null) UnityEngine.Object.Destroy(tex);
                tex = new Texture2D(across * per, down * per, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = wraps ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, name = "automap" };
                tex.SetPixels32(new Color32[tex.width * tex.height]);
                texKey = key;
                drawn = new bool[across * down];
            }
            if (block == null) block = new Color32[32 * 32];
            if (small == null || small.Length != per * per) small = new Color32[per * per];
            bool any = false;
            int f = 32 / per;
            for (int k = 0; k < across * down; k++)
            {
                if (drawn[k] || !Visited(k)) continue;
                drawn[k] = true;
                int bx = k % across, by = k / across;
                var black = new Color32(0, 0, 0, 255);
                for (int i = 0; i < block.Length; i++) block[i] = black;
                if (!Ps2Art.DrawMap(g, block, 32, 32, bx * 32, by * 32, false, true)) return null;
                Ps2Art.DrawMap(g, block, 32, 32, bx * 32, by * 32, true, true);
                // each picture pixel the average of the f x f it stands for
                for (int y = 0; y < per; y++)
                    for (int x = 0; x < per; x++)
                    {
                        int r = 0, gg = 0, b = 0;
                        for (int v = 0; v < f; v++)
                            for (int u = 0; u < f; u++)
                            {
                                var c = block[(y * f + v) * 32 + x * f + u];
                                r += c.r; gg += c.g; b += c.b;
                            }
                        int n = f * f;
                        small[(per - 1 - y) * per + x] = new Color32((byte)(r / n), (byte)(gg / n), (byte)(b / n), 255);
                    }
                tex.SetPixels32(bx * per, (down - 1 - by) * per, per, per, small);
                any = true;
            }
            if (any) tex.Apply(false);
            return tex;
        }

        /// <summary>The map's size in blocks (after Picture or Walk).</summary>
        public static Vector2Int Size => new Vector2Int(across, down);

        /// <summary>The open land wraps round: a view may start left of or above 0.</summary>
        public static bool Wraps => wraps;

        /// <summary>The part of the map to show (blocks): a small map whole, a big one round what is
        /// visited, `margin` blocks more on each side and at least `minW` x `minH`. On the open land
        /// the shortest stretch (round the wrap) that holds it all; it may start below 0.</summary>
        public static RectInt View(int margin, int minW, int minH)
        {
            if (Math.Max(across, down) <= 64) return new RectInt(0, 0, across, down);
            Span(true, margin, minW, out int x, out int w);
            Span(false, margin, minH, out int y, out int h);
            return new RectInt(x, y, w, h);
        }

        static void Span(bool columns, int margin, int min, out int start, out int len)
        {
            int n = columns ? across : down, m = columns ? down : across;
            var used = new bool[n];
            bool any = false;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m && !used[i]; j++)
                    used[i] = Visited(columns ? j * across + i : i * across + j);
            for (int i = 0; i < n; i++) any |= used[i];
            if (!any) { start = 0; len = n; return; }
            if (wraps)
            {   // what is visited: everything but the longest unvisited stretch, round the wrap
                int best = 0, bestEnd = 0, run = 0;
                for (int i = 0; i < 2 * n; i++)
                {
                    run = used[i % n] ? 0 : run + 1;
                    if (run > best && run <= n) { best = run; bestEnd = i; }
                }
                start = bestEnd + 1; len = n - best;
                if (start >= n) start -= n;
            }
            else
            {
                int a = 0, b = n - 1;
                while (!used[a]) a++;
                while (!used[b]) b--;
                start = a; len = b - a + 1;
            }
            start -= margin; len += 2 * margin;
            if (len < min) { start -= (min - len) / 2; len = min; }
            if (len >= n) { start = 0; len = n; return; }
            if (!wraps) start = Math.Max(0, Math.Min(start, n - len));
            else if (start < 0) start += n;          // (a view may then run past the end: it repeats)
        }
    }
}
