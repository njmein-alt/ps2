// Ps2World3DSnow.cs - the Dezolis towns' own things in the 3D mode (not in the original):
//   - the dome house (front blocks 1E 1F / 20 21): three round towers, each under a dome, made
//     the Tripo model of the graphics mode (b_dome_orig / b_dome_gen2, from ChatGPT's four views
//     of the block), or else made here in the colours of the block's own picture;
//   - the snow pine (front block 24): likewise o_snowpine_orig / _gen2, or else made here (the
//     Tripo pine clump, o_pines, came out a round green bush beside the 2D's tall pine).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        const int SnowPine = 0x24;
        const string DomeHouseModel = "dome_house";        // (Rules: made here, not a file)

        /// <summary>The snow pines, one a block, at the foot of the block's picture of one: a trunk
        /// under tiers of cones, needles green with snow lying on them, the green the picture's own.</summary>
        void SnowPines(Ps2Game g, int across, int down, Func<int, int, int, int, Color32> Px)
        {
            byte[] fg = g.layout_fg;
            // the Tripo pine (tripo/buildings/dezolis) of this graphics mode where there is one
            string tm = Ps2Art.Gen2 ? "o_snowpine_gen2" : "o_snowpine_orig";   // (the setting: Dezolis has no Gen 2 blocks)
            if (TripoDezolis && HasModel(tm))
            {
                var tr0 = new System.Random(g.map * 7907 + 3);
                int k = 0;
                for (int by = 0; by < down; by++)
                    for (int bx = 0; bx < across; bx++)
                    {
                        if (fg[by * across + bx] != SnowPine) continue;
                        float s = PineWidth * (0.9f + 0.2f * (float)tr0.NextDouble());
                        var p = Place(tm, town.transform, tr0.Next(360), TripoPineWidth / 32f * s);
                        if (p == null) continue;
                        p.transform.position = At(bx * 32 + 16 + tr0.Next(-2, 3), by * 32 + 24);
                        k++;
                    }
                Debug.Log($"[ps2] 3D map {g.map}: {k} snow pines ({tm})");
                return;
            }
            float r = 0, gg = 0, bb = 0; int m = 0;
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    var c = Px(1, SnowPine, x, y);
                    if (c.a > 127 && c.g > c.r * 1.1f && c.g > c.b) { r += c.r; gg += c.g; bb += c.b; m++; }
                }
            var green = m == 0 ? new Color(0.16f, 0.36f, 0.18f) : new Color(r / m / 255f * 0.5f, gg / m / 255f * 0.62f, bb / m / 255f * 0.5f);
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = pixelLeaves ? FilterMode.Point : FilterMode.Bilinear };
            var px = new Color32[64 * 64];
            var tr = new System.Random(24);
            // (the original's graphics: its own greens, a pixel each at random, and its own snow white)
            List<Color32> pg = null; Color32 pw = default;
            if (pixelLeaves) (pg, pw, _) = LeafColours(SnowPine, Px);
            // (v: 0 under a tier, a third its rim, 1 its tip; u: 16 branches round, snow lying along each)
            var lean = new float[16];
            for (int i = 0; i < 16; i++) lean[i] = (float)tr.NextDouble() * 2 - 1;
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float v = y / 63f, needle = 0.7f + 0.45f * (float)tr.NextDouble();
                    int br = x >> 2; float off = (x & 3) - 1.5f + lean[br] * (v - 0.5f) * 2;
                    bool snow = v > 0.36f && (Mathf.Abs(off) < 0.5f + 0.5f * v && tr.NextDouble() < 0.7f || tr.NextDouble() < 0.06f + 0.2f * v);
                    float shade = v < 0.33f ? 0.55f : 0.8f + 0.3f * v;
                    // (the original's pine: dark greens, now and then a light one, its snow single white dots)
                    if (pg != null) px[y * 64 + x] = v > 0.36f && tr.NextDouble() < 0.1f + 0.08f * v ? pw
                                                   : v < 0.33f ? pg[0] : pg[Math.Min(tr.Next(pg.Count), tr.Next(pg.Count))];
                    else px[y * 64 + x] = snow ? (Color)(new Color(0.88f, 0.93f, 0.97f) * (0.88f + 0.12f * needle))
                                               : (Color)(green * needle * shade);
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            townOwned.Add(tex);
            var nmat = new Material(lit) { mainTexture = tex };
            var bmat = new Material(lit) { mainTexture = Texture2D.whiteTexture, color = new Color(0.32f, 0.22f, 0.14f) };
            townOwned.Add(nmat); townOwned.Add(bmat);
            var shapes = new Mesh[3];
            for (int i = 0; i < shapes.Length; i++)
            {
                var sr = new System.Random(500 + i);
                var tiers = new LatheBits();
                int count = 4 + (i & 1);
                float y0 = 0.22f, rad = 0.36f + 0.04f * (float)sr.NextDouble();
                for (int k = 0; k < count; k++)
                {
                    float th = 0.42f - 0.03f * k, rk = rad * (1 - k / (float)(count + 0.6f));
                    tiers.Lathe(Vector3.zero, new[] { new Vector2(rk * 0.5f, y0 + 0.07f), new Vector2(rk, y0 - 0.01f), new Vector2(rk * 0.55f, y0 + th * 0.45f), new Vector2(0.01f, y0 + th) }, 1, 1, 0.22f);
                    y0 += th * 0.55f;
                }
                shapes[i] = tiers.Mesh();
                townOwned.Add(shapes[i]);
            }
            var trunk = new LatheBits();
            trunk.Lathe(Vector3.zero, new[] { new Vector2(0.06f, 0), new Vector2(0.045f, 0.3f) }, 1);
            var trunkMesh = trunk.Mesh();
            townOwned.Add(trunkMesh);

            var rnd = new System.Random(g.map * 7907 + 3);
            int n = 0;
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    if (fg[by * across + bx] != SnowPine) continue;
                    var go = new GameObject("snow pine");
                    go.transform.SetParent(town.transform, false);
                    go.transform.position = At(bx * 32 + 16 + rnd.Next(-2, 3), by * 32 + 28);
                    go.transform.rotation = Quaternion.Euler(0, rnd.Next(360), 0);
                    float s = PineWidth * (0.9f + 0.2f * (float)rnd.NextDouble());
                    go.transform.localScale = new Vector3(s, s * (0.95f + 0.15f * (float)rnd.NextDouble()), s);
                    go.AddComponent<MeshFilter>().sharedMesh = shapes[rnd.Next(shapes.Length)];
                    go.AddComponent<MeshRenderer>().sharedMaterial = nmat;
                    var t = new GameObject("trunk");
                    t.transform.SetParent(go.transform, false);
                    t.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
                    t.AddComponent<MeshRenderer>().sharedMaterial = bmat;
                    n++;
                }
            Debug.Log($"[ps2] 3D map {g.map}: {n} snow pines");
        }
        public static float PineWidth = 1f;                // (a scale; -ps2pinewidth for checks)
        public static float DomeTurn = -90f;
        public static bool TripoDezolis = true;            // (-ps2tripodez 0: the ones made here, for checks)
        public static bool TallPines = true;               // the Motavia overworld's pine woods as three tall pines a block (false: the old clump)
        public static float TripoPineWidth = 34f;          // px across
        public static float TripoDomeWidth = 62f;          // px across
        public static bool DomeSprite = true;              // (-ps2domesprite 0: the older ChatGPT-views dome)
        public static float SpriteDomeTurn = -90f;           // (-ps2spriteturn)
        public static float SpriteDomeWidth = 37f;         // px across (-ps2spritewidth)
        public static float SpriteDomeDepth = 34f;         // px front to back (-ps2spritedepth)
        public static float SpriteDomeTall = 0.5f;         // its height in the sprite's 64 px (-ps2spritetall)
        public static Color SpriteDomeTint = new Color(0.42f, 0.72f, 0.8f, 1f);   // its colours darker, to the picture's blue
        public static float SpriteDomeGrow = 1.2f;         // all of it larger, to match the 2D picture (-ps2domegrow)

        /// <summary>The dome house over the 2 x 2 blocks whose bottom left is (left, bottom) px.</summary>
        GameObject DomeHouse(float left, float bottom, int[] blocks, Func<int, int, int, int, Color32> Px)
        {
            string tm = Ps2Art.Gen2 ? "b_dome_gen2" : "b_dome_orig";
            bool sprite = !Ps2Art.Gen2 && DomeSprite && HasModel("b_dome_owner");   // (2026-12-09: the owner's four renders of the original's dome)
            if (sprite) tm = "b_dome_owner";
            if (TripoDezolis && HasModel(tm))
            {
                var dh = Place(tm, town.transform, sprite ? SpriteDomeTurn : DomeTurn, (sprite ? SpriteDomeWidth : TripoDomeWidth) / 32f);
                if (dh != null && sprite)
                {   // fitted to the sprite's two blocks
                    var bb = Bounds(dh);
                    dh.transform.localScale = new Vector3(1, SpriteDomeTall * 64f / 32f / Mathf.Max(0.001f, bb.size.y),
                        SpriteDomeDepth / 32f / Mathf.Max(0.001f, bb.size.z));
                    dh.transform.localScale *= SpriteDomeGrow;     // (2026-12-10 owner: smaller than the 2D picture's)
                }
                if (dh != null) { dh.transform.position = At(left + 32, bottom - 3); return dh; }
            }
            // its colours from its picture: the walls the lower half's, the domes the upper half's,
            // the door the darkest
            Color Mean(bool upper, Func<Color32, bool> take)
            {
                float r = 0, g = 0, b = 0; int n = 0;
                for (int y = upper ? 0 : 64; y < (upper ? 64 : 128); y++)
                    for (int x = 0; x < 128; x++)
                    {
                        var c = Px(1, blocks[(y >> 6) * 2 + (x >> 6)], x & 63, y & 63);
                        if (c.a < 128 || !take(c)) continue;
                        r += c.r; g += c.g; b += c.b; n++;
                    }
                return n == 0 ? new Color(0.25f, 0.45f, 0.55f) : new Color(r / n / 255f, g / n / 255f, b / n / 255f);
            }
            float Lum(Color32 c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
            bool Bluish(Color32 c) => c.b >= c.r && Lum(c) > 30;
            var wall = Mean(false, c => Bluish(c) && Lum(c) < 150) * 0.8f;
            var dome = Mean(true, c => Bluish(c) && Lum(c) > 60);
            var door = Mean(false, c => Lum(c) < 30);

            var holder = new GameObject("dome house");
            holder.transform.SetParent(town.transform, false);
            holder.transform.position = At(left + 32, bottom - 3);

            // walls: panels with dark seams, a light rim at the top and a darker foot
            var wtex = new Texture2D(64, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var wpx = new Color32[64 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    float f = y < 3 ? 0.7f : y > 28 ? 1.35f : (x & 7) == 0 ? 0.62f : 1f;
                    if (y > 18 && y < 24 && (x & 7) > 2 && (x & 7) < 6) f = 0.5f;        // a row of windows
                    wpx[y * 64 + x] = (Color)(wall * f);
                }
            wtex.SetPixels32(wpx);
            wtex.Apply(true, true);
            // domes: the glass lighter towards the top, with ribs
            var dtex = new Texture2D(64, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var dpx = new Color32[64 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    float f = 0.85f + 0.35f * y / 31f;
                    if ((x & 15) == 0 && y < 30) f *= 0.8f;
                    dpx[y * 64 + x] = (Color)(dome * f);
                }
            dtex.SetPixels32(dpx);
            dtex.Apply(true, true);
            townOwned.Add(wtex); townOwned.Add(dtex);
            var wmat = new Material(lit) { mainTexture = wtex };
            var dmat = new Material(lit) { mainTexture = dtex };
            var kmat = new Material(lit) { mainTexture = Texture2D.whiteTexture, color = door };
            townOwned.Add(wmat); townOwned.Add(dmat); townOwned.Add(kmat);

            // (units: x across, z back from the front edge; the original's front tower stands
            // before the two others, all three the same)
            const float R = 0.44f, H = 0.62f;
            var towers = new[] { new Vector3(-0.42f, 0, 1.25f), new Vector3(0.42f, 0, 1.25f), new Vector3(0, 0, 0.72f) };
            var walls = new LatheBits(); var domes = new LatheBits();
            foreach (var t in towers)
            {
                walls.Lathe(t, new[] { new Vector2(R, 0), new Vector2(R, H) }, 2);
                var arc = new Vector2[9];
                for (int k = 0; k <= 8; k++)
                {
                    float a = Mathf.PI / 2 * k / 8;
                    arc[k] = new Vector2(R * 0.96f * Mathf.Cos(a), H + R * 0.96f * Mathf.Sin(a));
                }
                domes.Lathe(t, arc, 1);
            }
            Part("walls", walls.Mesh(), wmat);
            Part("domes", domes.Mesh(), dmat);
            // the door, in the front tower's face
            var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(d.GetComponent<Collider>());
            d.name = "door";
            d.transform.SetParent(holder.transform, false);
            d.transform.localPosition = new Vector3(0, 0.21f, 0.72f - R - 0.01f);
            d.transform.localScale = new Vector3(0.3f, 0.42f, 0.08f);
            d.GetComponent<MeshRenderer>().sharedMaterial = kmat;
            SetLayer(holder);

            void Part(string name, Mesh mesh, Material mat)
            {
                townOwned.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(holder.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return null;
        }

        /// <summary>Shapes turned about an upright axis, with their texture going once round
        /// (u) and up the profile (v, `bands` times).</summary>
        sealed class LatheBits
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tri = new List<int>();
            const int Round = 28;

            /// <summary>(`teeth`: profile point `rim` alternately that much further out and in, round
            /// the shape: branch tips.)</summary>
            public void Lathe(Vector3 at, Vector2[] profile, float bands, int rim = -1, float teeth = 0)
            {
                int first = v.Count;
                for (int k = 0; k < profile.Length; k++)
                {
                    // the profile's outward normal: across its run, out from the axis
                    var run = profile[Math.Min(k + 1, profile.Length - 1)] - profile[Math.Max(k - 1, 0)];
                    var out2 = new Vector2(run.y, -run.x).normalized;
                    for (int j = 0; j <= Round; j++)
                    {
                        float a = Mathf.PI * 2 * j / Round;
                        var dir = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));                 // (j = 0: the front)
                        float rr = profile[k].x * (k == rim ? 1 + ((j & 1) == 0 ? teeth : -teeth * 0.6f) : 1);
                        v.Add(at + dir * rr + Vector3.up * profile[k].y);
                        n.Add((dir * out2.x + Vector3.up * out2.y).normalized);
                        uv.Add(new Vector2(j / (float)Round * 4, bands * k / (profile.Length - 1f)));
                    }
                }
                for (int k = 0; k + 1 < profile.Length; k++)
                    for (int j = 0; j < Round; j++)
                    {
                        int a = first + k * (Round + 1) + j, b = a + 1, c = a + Round + 1, d = c + 1;
                        tri.AddRange(new[] { a, c, b, b, c, d });
                    }
            }

            public Mesh Mesh()
            {
                var m = new Mesh();
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
                // (outward faces front, Unity's way round: flipped if not)
                if (tri.Count >= 3 && Vector3.Dot(Vector3.Cross(v[tri[1]] - v[tri[0]], v[tri[2]] - v[tri[0]]), n[tri[0]]) < 0)
                {
                    for (int i = 0; i < tri.Count; i += 3) (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]);
                    m.SetTriangles(tri, 0);
                }
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
