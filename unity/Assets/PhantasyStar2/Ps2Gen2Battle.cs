// Ps2Gen2Battle.cs - the enemies and the party in the Gen 2 graphics mode's battles:
// generation:2's own monsters and battle sprites, built from its parts and animations
// (ps2cs/tools/gen_gen2_enemies.py and gen_gen2_party.py write Resources/Ps2Gen2/enemies.txt
// with enemy_ID.png, and party.txt with party_CH.png).
//
// An enemy with a gen2 monster is drawn as it, at gen2's resolution: standing, its standing
// loop; while it acts, its attack (the other attack for a technique, where it has one), stretched
// so that gen2's moment of the hit falls where the original's does. It stands where the original's
// enemy stands, its feet on the original's floor line. A party member is drawn as gen2 draws them
// from behind: standing; while acting, gen2's attack, casting or gun, where the original's
// animation puts them. While the screen fades, the original's sprites are drawn (gen2's sheets
// stay on the graphics card).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public static class Ps2Gen2Battle
    {
        public const int Kinds = 4;          // animations: 0 standing, then (enemies) 1, 2 the attacks;
                                             // (the party) 1 attack, 2 casting, 3 gun

        sealed class Figure
        {
            public int foot;                                    // gen2 pixels below its middle that it stands on
            public int scale = 1;                               // the sheet is at 1/scale of gen2's size
            public readonly int[] footOf = new int[Kinds];      // the same for each animation (the party)
            public readonly List<RectInt> poses = new List<RectInt>();      // on the sheet (gen2 pixels)
            public readonly List<Vector2Int> corners = new List<Vector2Int>();  // each pose's corner from the middle
            public readonly List<(int cell, int frames)>[] anims = new List<(int, int)>[Kinds];
            public readonly int[] hit = { -1, -1, -1, -1 };
            public readonly List<(int step, int sample)>[] sounds = new List<(int, int)>[Kinds];   // gen2's own, by step
            public Texture2D tex;
        }

        sealed class Set
        {
            public readonly string index, sheet;               // Resources/Ps2Gen2/<index>.txt, <sheet>N.png
            public Dictionary<int, Figure> figures;
            public readonly List<int> loaded = new List<int>();
            public readonly int kept;                           // sheets kept loaded
            public Set(string index, string sheet, int kept) { this.index = index; this.sheet = sheet; this.kept = kept; }
        }

        static readonly Set Enemies = new Set("enemies", "enemy_", 2), Party = new Set("party", "party_", 4),
                            Effects = new Set("effects", "fx_", 2);

        static void Index(Set set)
        {
            if (set.figures != null) return;
            var figures = set.figures = new Dictionary<int, Figure>();
            var text = Resources.Load<TextAsset>("Ps2Gen2/" + set.index);
            if (text == null) return;
            foreach (var raw in text.text.Split('\n'))
            {
                var p = raw.Trim().Split(' ');
                if (p.Length < 3) continue;
                int I(int k) => int.Parse(p[k]);
                switch (p[0])
                {
                    case "enemy":
                    {
                        var f = figures[I(1)] = new Figure { foot = I(2) };
                        for (int k = 0; k < Kinds; k++) f.footOf[k] = f.foot;
                        break;
                    }
                    case "foot": if (I(2) >= 0 && I(2) < Kinds) figures[I(1)].footOf[I(2)] = I(3); break;
                    case "scale": figures[I(1)].scale = Math.Max(1, I(2)); break;
                    case "pose":
                    {
                        var m = figures[I(1)];
                        while (m.poses.Count <= I(2)) { m.poses.Add(default); m.corners.Add(default); }
                        m.poses[I(2)] = new RectInt(I(3), I(4), I(5), I(6));
                        m.corners[I(2)] = new Vector2Int(I(7), I(8));
                        break;
                    }
                    case "anim":
                    {
                        var m = figures[I(1)];
                        int kind = I(2);
                        if (kind < 0 || kind >= Kinds) break;
                        var seq = new List<(int, int)>();
                        var snd = new List<(int, int)>();
                        bool sounds = false;
                        for (int k = 3; k < p.Length; k++)
                        {
                            if (p[k] == "hit" && k + 1 < p.Length) { m.hit[kind] = int.Parse(p[++k]); continue; }
                            if (p[k] == "snd") { sounds = true; continue; }
                            var c = p[k].Split(':');
                            if (c.Length != 2) continue;
                            if (sounds) snd.Add((int.Parse(c[0]), int.Parse(c[1])));
                            else seq.Add((int.Parse(c[0]), Math.Max(1, int.Parse(c[1]))));
                        }
                        m.anims[kind] = seq;
                        m.sounds[kind] = snd;
                        break;
                    }
                }
            }
        }

        static bool HasIn(Set set, int id)
        {
            if (!Ps2Art.Gen2) return false;
            Index(set);
            return set.figures.TryGetValue(id, out var m) && m.anims[0] != null && m.anims[0].Count > 0;
        }

        /// <summary>The Gen 2 mode draws this enemy as gen2's monster.</summary>
        public static bool Has(int id) => HasIn(Enemies, id);

        /// <summary>The Gen 2 mode draws this party member (0 Rolf ... 7 Shir) as gen2 does.</summary>
        public static bool HasMember(int ch) => HasIn(Party, ch);

        static Figure Get(Set set, int id)
        {
            Index(set);
            if (!set.figures.TryGetValue(id, out var m)) return null;
            if (m.tex == null)
            {
                if (set.loaded.Count >= set.kept)
                {
                    var old = set.figures[set.loaded[0]];
                    if (old.tex != null) UnityEngine.Object.Destroy(old.tex);
                    old.tex = null;
                    set.loaded.RemoveAt(0);
                }
                var bytes = Resources.Load<TextAsset>($"Ps2Gen2/{set.sheet}{id}.png");
                if (bytes == null) return null;
                m.tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                m.tex.LoadImage(bytes.bytes, true);             // on the graphics card only (a sheet is up to 47 MB)
                set.loaded.Add(id);
            }
            return m;
        }

        static int PoseIn(Set set, int id, int kind, int t, int end, int hitAt)
        {
            Index(set);
            if (!set.figures.TryGetValue(id, out var m)) return 0;
            if (kind > 0 && (m.anims[kind] == null || m.anims[kind].Count == 0))
                kind = kind == 2 && m.anims[1] != null && m.anims[1].Count > 0 ? 1 : 0;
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

        /// <summary>gen2's sounds (its sample numbers, assets/gen2/sfx) that animation `kind` starts after
        /// frame `from` up to frame `to`, timed as PoseIn shows its steps (an attack stretched to the
        /// original's `end` frames, the hit at `hitAt`; a loop not at all).</summary>
        static void SoundsIn(Set set, int id, int kind, int from, int to, int end, int hitAt, List<int> into)
        {
            Index(set);
            if (!set.figures.TryGetValue(id, out var m) || kind <= 0 || end <= 0) return;
            if (m.anims[kind] == null || m.anims[kind].Count == 0)
                kind = kind == 2 && m.anims[1] != null && m.anims[1].Count > 0 ? 1 : 0;
            var seq = m.anims[kind];
            var snd = m.sounds[kind];
            if (kind == 0 || seq == null || snd == null || snd.Count == 0) return;
            int total = 0;
            foreach (var st in seq) total += st.frames;
            int hit = 0;
            if (m.hit[kind] >= 0) for (int k = 0; k < m.hit[kind] && k < seq.Count; k++) hit += seq[k].frames;
            bool lined = m.hit[kind] >= 0 && hitAt > 0 && hitAt < end && hit > 0;
            foreach (var (step, sample) in snd)
            {
                int at = 0;
                for (int k = 0; k < step && k < seq.Count; k++) at += seq[k].frames;
                // the inverse of PoseIn's stretch: gen2's frame `at` on the original's clock
                int t = !lined ? at * end / Math.Max(1, total)
                      : at < hit ? at * hitAt / hit
                      : hitAt + (at - hit) * (end - hitAt) / Math.Max(1, total - hit);
                if (t > from && t <= to) into.Add(sample);
            }
        }

        /// <summary>The sounds an enemy's attack (kind 1, 2), a member's action (kind 1-3) or a
        /// technique's effect starts between two moments of it (see SoundsIn).</summary>
        public static void EnemySounds(int id, int kind, int from, int to, int end, int hitAt, List<int> into) => SoundsIn(Enemies, id, kind, from, to, end, hitAt, into);
        public static void MemberSounds(int ch, int kind, int from, int to, int end, int hitAt, List<int> into) => SoundsIn(Party, ch, kind, from, to, end, hitAt, into);
        public static void TechSounds(int tech, int from, int to, int end, int hitAt, List<int> into) => SoundsIn(Effects, tech, 1, from, to, end, hitAt, into);

        /// <summary>The pose shown `t` frames into animation `kind` (0 standing, a loop; 1 and 2 the
        /// attacks): for an attack lasting `end` frames whose hit the original shows at `hitAt`,
        /// gen2's animation stretched to the same length, its hit at the same moment.</summary>
        public static int Pose(int id, int kind, int t, int end = -1, int hitAt = -1) => PoseIn(Enemies, id, kind, t, end, hitAt);

        /// <summary>The same for a party member (kinds: 0 standing, 1 attack, 2 casting, 3 gun).</summary>
        public static int MemberPose(int ch, int kind, int t, int end = -1, int hitAt = -1) => PoseIn(Party, ch, kind, t, end, hitAt);

        /// <summary>Animation `kind` of the party, for the original's party animation (act.anim:
        /// 0-7 attacks, 8 gun, 9 slasher, 10 technique, 11 guns, 12 item, 13 lost turn).</summary>
        public static int MemberKind(int anim) =>
            anim < 8 || anim == 9 ? 1 : anim == 8 || anim == 11 ? 3 : anim == 10 || anim == 12 ? 2 : 0;

        static bool PlaceIn(Set set, int id, int cell, int kind, int x, int y, out Rect at, out Texture2D tex, out Rect uv)
        {
            at = default; uv = default; tex = null;
            var m = Get(set, id);
            if (m == null || m.tex == null || cell < 0 || cell >= m.poses.Count) return false;
            var r = m.poses[cell];
            var c = m.corners[cell];
            float midX = x, midY = y - m.footOf[Math.Max(0, Math.Min(Kinds - 1, kind))] / 2f, k = m.scale / 2f;
            at = new Rect(midX + c.x * k, midY + c.y * k, r.width * k, r.height * k);
            tex = m.tex;
            float tw = tex.width, th = tex.height;
            uv = new Rect(r.x / tw, 1f - (r.y + r.height) / th, r.width / tw, r.height / th);
            return true;
        }

        /// <summary>Where pose `cell` of the monster goes on the screen (engine pixels), standing at
        /// x on the floor line y; and its picture and part of it. False if it cannot be drawn.</summary>
        public static bool Place(int id, int cell, int x, int y, out Rect at, out Texture2D tex, out Rect uv) =>
            PlaceIn(Enemies, id, cell, 0, x, y, out at, out tex, out uv);

        /// <summary>The Gen 2 mode shows this technique (Ids.TECH_*) with gen2's effect.</summary>
        public static bool HasTech(int tech) => HasIn(Effects, tech);

        /// <summary>The effect's pose `t` frames into an effect lasting `end`, the hit at `hitAt`.</summary>
        public static int TechPose(int tech, int t, int end, int hitAt) => PoseIn(Effects, tech, 1, t, end, hitAt);

        /// <summary>Where the effect's pose goes, its middle at (x, y).</summary>
        public static bool PlaceTech(int tech, int cell, int x, int y, out Rect at, out Texture2D tex, out Rect uv) =>
            PlaceIn(Effects, tech, cell, 0, x, y, out at, out tex, out uv);

        /// <summary>How wide the monster stands (engine pixels), for its shadow on the floor.</summary>
        public static float StandWidth(int id)
        {
            Index(Enemies);
            if (!Enemies.figures.TryGetValue(id, out var m) || m.anims[0] == null || m.anims[0].Count == 0) return 0;
            int cell = m.anims[0][0].cell;
            return cell < m.poses.Count ? m.poses[cell].width / 2f : 0;
        }

        // the battle room of each place (gen_gen2_backs.py: gen2's BTLDAT pictures), by the
        // original's map, as a longplay of gen2 shows them (Motavia, Shure, the Biosystems lab, Roron,
        // Uzo, Climatrol, the Blue, Yellow and Green dams, Dezolis, the Crevice, Guaron, Noah seen;
        // the rest by their look); the places not listed fight on Motavia's grassland
        static readonly Dictionary<int, int> rooms = new Dictionary<int, int>();
        static readonly Dictionary<int, Texture2D> roomTex = new Dictionary<int, Texture2D>();

        static Ps2Gen2Battle()
        {
            void Set(int room, params int[] maps) { foreach (int m in maps) rooms[m] = room; }
            Set(5, 0);                                       // Motavia: grassland and mountains
            Set(17, 18);                                     // Uzo: the forest cave
            Set(11, 3);                                      // Dezolis: snow
            Set(13, 13, 14, 15, 64, 23, 24, 25, 26);         // the tubes, Shure: the grey hall
            Set(19, 27, 28, 29);                             // Nido
            Set(51, 30, 31, 32, 33, 34, 35);                 // Roron: the ruined hall
            Set(49, 36, 37, 38, 39);                         // the Yellow dam
            Set(25, 40, 41, 42);                             // the Red dam
            Set(47, 43, 44, 45, 46, 47);                     // the Blue dam
            Set(45, 48, 49);                                 // the Green dam
            Set(15, 50, 51, 52, 53);                         // the Biosystems lab: the tanks
            Set(19, 19, 54, 55, 56, 57, 58, 59, 60, 61);     // Climatrol: the grey hall
            Set(29, 20, 21, 22);                             // the Crevice: the ice cave
            Set(31, 16, 17);                                 // the Esper Mansion
            Set(37, 62, 63);                                 // the control tower
            Set(41, 65, 66);                                 // Gaira
            Set(33, 67, 68, 69, 70, 71, 72, 73, 74, 75);     // Naval, Menobe: the ice towers
            Set(21, 76, 77, 78, 79, 80, 81, 82);             // Ikuto
            Set(31, 83, 84, 85, 86, 87, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98);   // Guaron: the stone temple
            Set(31, 99, 100);                                // Noah: the stone temple
            Set(51, 1, 2);                                   // Skure
        }

        /// <summary>The battle room (its picture's number) of map `map`.</summary>
        public static int Room(int map) => rooms.TryGetValue(map, out var r) ? r : 5;

        /// <summary>The battle background for a battle on map `map` in the Gen 2 mode, or null.</summary>
        public static Texture2D Background(int map)
        {
            if (!Ps2Art.Gen2) return null;
            int room = rooms.TryGetValue(map, out var r) ? r : 5;
            if (!roomTex.TryGetValue(room, out var t))
            {
                var bytes = Resources.Load<TextAsset>($"Ps2Gen2/bback_{room:D4}.png");
                if (bytes != null)
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    t.LoadImage(bytes.bytes, true);
                }
                roomTex[room] = t;
            }
            return t;
        }

        static Texture2D shadow;

        /// <summary>A soft dark oval (gen2 draws one under every figure standing on the ground).</summary>
        public static Texture2D Shadow()
        {
            if (shadow != null) return shadow;
            const int w = 64, h = 32;
            shadow = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - w / 2f) / (w / 2f), dy = (y + 0.5f - h / 2f) / (h / 2f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * w + x] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01((1f - d) * 2.5f) * 170));
                }
            shadow.SetPixels32(px);
            shadow.Apply(false, true);
            return shadow;
        }

        /// <summary>The same for a party member standing at (x, y), in animation `kind`.</summary>
        public static bool PlaceMember(int ch, int cell, int kind, int x, int y, out Rect at, out Texture2D tex, out Rect uv) =>
            PlaceIn(Party, ch, cell, kind, x, y, out at, out tex, out uv);
    }
}
