// Ps2Gen2Battle.cs - the enemies of the Gen 2 graphics mode's battles: generation:2's own
// monsters, built from its parts and animations (ps2cs/tools/gen_gen2_enemies.py writes
// Resources/Ps2Gen2/enemies.txt and enemy_ID.png).
//
// An enemy with a gen2 monster is drawn as it, at gen2's resolution: standing, its standing
// loop; while it acts, its attack (the other attack for a technique, where it has one), stretched
// so that gen2's moment of the hit falls where the original's does. It stands where the original's
// enemy stands, its feet on the original's floor line.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public static class Ps2Gen2Battle
    {
        sealed class Monster
        {
            public int foot;                                    // gen2 pixels below its middle that it stands on
            public readonly List<RectInt> poses = new List<RectInt>();      // on the sheet (gen2 pixels)
            public readonly List<Vector2Int> corners = new List<Vector2Int>();  // each pose's corner from the middle
            public readonly List<(int cell, int frames)>[] anims = new List<(int, int)>[3];
            public readonly int[] hit = { -1, -1, -1 };
            public Texture2D tex;
            public Color32[] px;                                // the sheet's pixels, top row first (the fades)
        }

        static Dictionary<int, Monster> monsters;
        static readonly List<int> loaded = new List<int>();
        const int Kept = 3;                                     // sheets kept loaded (a battle has 2 kinds at most)

        static void Index()
        {
            if (monsters != null) return;
            monsters = new Dictionary<int, Monster>();
            var text = Resources.Load<TextAsset>("Ps2Gen2/enemies");
            if (text == null) return;
            foreach (var raw in text.text.Split('\n'))
            {
                var p = raw.Trim().Split(' ');
                if (p.Length < 3) continue;
                int I(int k) => int.Parse(p[k]);
                switch (p[0])
                {
                    case "enemy": monsters[I(1)] = new Monster { foot = I(2) }; break;
                    case "pose":
                    {
                        var m = monsters[I(1)];
                        while (m.poses.Count <= I(2)) { m.poses.Add(default); m.corners.Add(default); }
                        m.poses[I(2)] = new RectInt(I(3), I(4), I(5), I(6));
                        m.corners[I(2)] = new Vector2Int(I(7), I(8));
                        break;
                    }
                    case "anim":
                    {
                        var m = monsters[I(1)];
                        int kind = I(2);
                        if (kind < 0 || kind > 2) break;
                        var seq = new List<(int, int)>();
                        for (int k = 3; k < p.Length; k++)
                        {
                            if (p[k] == "hit" && k + 1 < p.Length) { m.hit[kind] = int.Parse(p[k + 1]); break; }
                            var c = p[k].Split(':');
                            if (c.Length == 2) seq.Add((int.Parse(c[0]), Math.Max(1, int.Parse(c[1]))));
                        }
                        m.anims[kind] = seq;
                        break;
                    }
                }
            }
        }

        /// <summary>The Gen 2 mode draws this enemy as gen2's monster.</summary>
        public static bool Has(int id)
        {
            if (!Ps2Art.Gen2) return false;
            Index();
            return monsters.TryGetValue(id, out var m) && m.anims[0] != null && m.anims[0].Count > 0;
        }

        static Monster Get(int id)
        {
            Index();
            if (!monsters.TryGetValue(id, out var m)) return null;
            if (m.tex == null)
            {
                if (loaded.Count >= Kept)
                {
                    var old = monsters[loaded[0]];
                    if (old.tex != null) UnityEngine.Object.Destroy(old.tex);
                    old.tex = null; old.px = null;
                    loaded.RemoveAt(0);
                }
                var bytes = Resources.Load<TextAsset>($"Ps2Gen2/enemy_{id}.png");
                if (bytes == null) return null;
                m.tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                m.tex.LoadImage(bytes.bytes);
                var up = m.tex.GetPixels32();                   // bottom row first
                int w = m.tex.width, h = m.tex.height;
                m.px = new Color32[w * h];
                for (int y = 0; y < h; y++) Array.Copy(up, (h - 1 - y) * w, m.px, y * w, w);
                loaded.Add(id);
            }
            return m;
        }

        /// <summary>The pose shown `t` frames into animation `kind` (0 standing, a loop; 1 and 2 the
        /// attacks): for an attack lasting `end` frames whose hit the original shows at `hitAt`,
        /// gen2's animation stretched to the same length, its hit at the same moment.</summary>
        public static int Pose(int id, int kind, int t, int end = -1, int hitAt = -1)
        {
            Index();
            if (!monsters.TryGetValue(id, out var m)) return 0;
            if (kind > 0 && (m.anims[kind] == null || m.anims[kind].Count == 0)) kind = kind == 2 && m.anims[1] != null && m.anims[1].Count > 0 ? 1 : 0;
            var seq = m.anims[kind];
            if (seq == null || seq.Count == 0) return 0;
            int total = 0;
            foreach (var s in seq) total += s.frames;
            int at;
            if (kind == 0 || end <= 0) at = ((t % total) + total) % total;
            else
            {
                // gen2's time for the original's: the hit lined up, both parts stretched to fit
                int hit = 0;
                if (m.hit[kind] >= 0) for (int k = 0; k < m.hit[kind] && k < seq.Count; k++) hit += seq[k].frames;
                if (m.hit[kind] >= 0 && hitAt > 0 && hitAt < end)
                    at = t < hitAt ? t * hit / hitAt : hit + (t - hitAt) * (total - hit) / Math.Max(1, end - hitAt);
                else at = t * total / end;
                at = Math.Min(total - 1, Math.Max(0, at));
            }
            foreach (var s in seq)
            {
                if (at < s.frames) return s.cell;
                at -= s.frames;
            }
            return seq[seq.Count - 1].cell;
        }

        /// <summary>Where pose `cell` of the monster goes on the screen (engine pixels), standing at
        /// x on the floor line y; and its picture and part of it. False if it cannot be drawn.</summary>
        public static bool Place(int id, int cell, int x, int y, out Rect at, out Texture2D tex, out Rect uv)
        {
            at = default; uv = default; tex = null;
            var m = Get(id);
            if (m == null || m.tex == null || cell < 0 || cell >= m.poses.Count) return false;
            var r = m.poses[cell];
            var c = m.corners[cell];
            float midX = x, midY = y - m.foot / 2f;
            at = new Rect(midX + c.x / 2f, midY + c.y / 2f, r.width / 2f, r.height / 2f);
            tex = m.tex;
            float tw = tex.width, th = tex.height;
            uv = new Rect(r.x / tw, 1f - (r.y + r.height) / th, r.width / tw, r.height / th);
            return true;
        }

        /// <summary>The pose drawn at the screen's size (for the fades): every other gen2 pixel.</summary>
        public static void Blit(int id, int cell, int x, int y, Color32[] dst, int dw, int dh)
        {
            var m = Get(id);
            if (m == null || m.px == null || !Place(id, cell, x, y, out var at, out _, out _)) return;
            var r = m.poses[cell];
            int w = m.tex.width;
            int left = Mathf.RoundToInt(at.x), top = Mathf.RoundToInt(at.y);
            for (int yy = 0; yy < r.height / 2; yy++)
            {
                int dy = top + yy;
                if (dy < 0 || dy >= dh) continue;
                int src = (r.y + yy * 2) * w + r.x;
                for (int xx = 0; xx < r.width / 2; xx++)
                {
                    int dx = left + xx;
                    if (dx < 0 || dx >= dw) continue;
                    var c = m.px[src + xx * 2];
                    if (c.a > 127) dst[dy * dw + dx] = c;
                }
            }
        }
    }
}
