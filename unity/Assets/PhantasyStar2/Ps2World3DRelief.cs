// The 3D mode's raised metal on the Motavia overworld (not in the original as height): the pipes
// that wall the lake and line the canals, and the dams' great cylinders, are front-layer blocks
// drawn in one teal ramp. Every such pixel is raised by how far it is inside the metal: a pipe
// stands as a wall with a round top (WallHigh), a dam's cylinder half a block high, and the
// cylinder's front (block TubeFront) is a flat upright end with the original's picture of it. The shape
// carries the map's own picture, so it lines up with the flat blocks round it.
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        const float ReliefScale = 1.3f, ReliefMost = 0.62f;      // height against the half width; the most, units
        const float WallHigh = 0.5f;                             // a pipe's height as a wall, units
        const int TubeFront = 0x3B;                              // the block with the dam cylinder's front
        const int ReliefStep = 2;                                // px a mesh square
        static Shader reliefShader;
        Material reliefMat;

        /// <summary>Blocks raised as metal on the map built last (for the checks).</summary>
        public int ReliefBlocks { get; private set; }

        /// <summary>The original's metal colours: (36,72,72) to (182,255,255) and white.</summary>
        static bool MetalColour(Color32 c) => c.a != 0 && c.g == c.b && c.r <= c.g && c.g >= 72;

        /// <summary>Raises the overworld's metal. `gtex`: the map's picture (w x h map px over it).</summary>
        void MetalRelief(Ps2Image sheet, int across, int down, byte[] fg, Texture gtex, int w, int h)
        {
            ReliefBlocks = 0;
            reliefMat = null;
            if (reliefShader == null) reliefShader = Resources.Load<Shader>("Ps23D/Ps2Relief");
            if (reliefShader == null || !reliefShader.isSupported) return;

            // each block's metal pixels (null: none to speak of)
            var masks = new Dictionary<int, bool[]>();
            bool[] Mask(int blk)
            {
                if (masks.TryGetValue(blk, out var m)) return m;
                m = null;
                if (blk != 0 && !IsModelled(blk))
                {
                    var q = new bool[32 * 32];
                    int n = 0;
                    for (int y = 0; y < 32; y++)
                        for (int x = 0; x < 32; x++)
                            if (q[y * 32 + x] = MetalColour(Ps2Art.BlockPixel(sheet, 1, blk, x, y))) n++;
                    if (n >= 24) m = q;
                }
                return masks[blk] = m;
            }
            bool Metal(int px, int py)
            {
                if (px < 0 || py < 0 || px >= across * 32 || py >= down * 32) return false;
                int blk = fg[(py >> 5) * across + (px >> 5)];
                if (blk == TubeFront) return Ps2Art.BlockPixel(sheet, 1, blk, px & 31, py & 31).a != 0;   // (its dark lines too)
                var m = Mask(blk);
                return m != null && m[(py & 31) * 32 + (px & 31)];
            }

            const int Margin = 32, Win = 32 + 2 * Margin;        // the window round a block, px
            var d = new int[Win * Win];                          // chamfer distance to the metal's edge (3 a px)
            var r = new int[Win * Win];                          // the same at the nearest ridge: the metal's half width
            var high = new float[Win * Win];
            var order = new List<int>[Win * 3 + 8];
            for (int i = 0; i < order.Length; i++) order[i] = new List<int>();
            // (a mesh for every 16 x 16 blocks, so what is out of view is not drawn)
            var parts = new Dictionary<int, (List<Vector3> v, List<Vector2> uv, List<Vector3> nm, List<int> t)>();
            List<Vector3> v = null, nm = null; List<Vector2> uv = null; List<int> t = null;
            int side = 32 / ReliefStep + 1;
            var index = new int[side * side];

            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    if (Mask(fg[by * across + bx]) == null) continue;
                    int part = (by >> 4) * 4096 + (bx >> 4);
                    if (!parts.TryGetValue(part, out var lists)) parts[part] = lists = (new List<Vector3>(), new List<Vector2>(), new List<Vector3>(), new List<int>());
                    (v, uv, nm, t) = lists;
                    int ox = bx * 32 - Margin, oy = by * 32 - Margin;
                    for (int y = 0; y < Win; y++)
                        for (int x = 0; x < Win; x++)
                            d[y * Win + x] = Metal(ox + x, oy + y) ? 1 << 20 : 0;
                    for (int y = 0; y < Win; y++)                // (two passes: 3 straight, 4 cornerwise)
                        for (int x = 0; x < Win; x++)
                        {
                            int k = y * Win + x, m = d[k];
                            if (m == 0) continue;
                            if (x > 0) m = Mathf.Min(m, d[k - 1] + 3);
                            if (y > 0)
                            {
                                m = Mathf.Min(m, d[k - Win] + 3);
                                if (x > 0) m = Mathf.Min(m, d[k - Win - 1] + 4);
                                if (x < Win - 1) m = Mathf.Min(m, d[k - Win + 1] + 4);
                            }
                            d[k] = m;
                        }
                    for (int y = Win - 1; y >= 0; y--)
                        for (int x = Win - 1; x >= 0; x--)
                        {
                            int k = y * Win + x, m = d[k];
                            if (m == 0) continue;
                            if (x < Win - 1) m = Mathf.Min(m, d[k + 1] + 3);
                            if (y < Win - 1)
                            {
                                m = Mathf.Min(m, d[k + Win] + 3);
                                if (x < Win - 1) m = Mathf.Min(m, d[k + Win + 1] + 4);
                                if (x > 0) m = Mathf.Min(m, d[k + Win - 1] + 4);
                            }
                            d[k] = Mathf.Min(m, order.Length - 1);
                        }
                    // each pixel's ridge: from the deepest pixels outwards, a pixel takes its deeper neighbour's
                    foreach (var o in order) o.Clear();
                    for (int k = 0; k < d.Length; k++) if (d[k] > 0) order[d[k]].Add(k);
                    for (int dd = order.Length - 1; dd > 0; dd--)
                        foreach (int k in order[dd])
                        {
                            int x = k % Win, y = k / Win, best = dd;
                            for (int j = -1; j <= 1; j++)
                                for (int i = -1; i <= 1; i++)
                                {
                                    int xx = x + i, yy = y + j;
                                    if (xx < 0 || yy < 0 || xx >= Win || yy >= Win) continue;
                                    int q = yy * Win + xx;
                                    if (d[q] > dd && r[q] > best) best = r[q];
                                }
                            r[k] = best;
                        }
                    for (int k = 0; k < d.Length; k++)
                    {
                        if (d[k] == 0) { high[k] = 0; r[k] = 0; continue; }
                        float rr = r[k] / 3f - 0.5f, tt = Mathf.Min(d[k] / 3f - 0.5f, rr);    // px, to the pixel's middle
                        // (a thin pipe is a wall: as high as WallHigh, whatever its width)
                        float round = Mathf.Sqrt(Mathf.Max(0, rr * rr - (rr - tt) * (rr - tt))) / 32f * ReliefScale;
                        // (the wall: upright sides and a flat top with the pipe's picture on it)
                        float wall = WallHigh * Mathf.Clamp01((rr - 1) / 2f) * Mathf.Clamp01((tt + 0.5f) / 1.5f);
                        high[k] = Mathf.Min(ReliefMost, Mathf.Max(round, wall));
                    }
                    // a corner's height: the four pixels round it (x, y: px from the block's corner)
                    float H(int x, int y)
                    {
                        int k = (y + Margin) * Win + x + Margin;
                        return (high[k] + high[k - 1] + high[k - Win] + high[k - Win - 1]) / 4;
                    }
                    for (int i = 0; i < index.Length; i++) index[i] = -1;
                    int Corner(int cx, int cy)
                    {
                        int at = cy * side + cx;
                        if (index[at] >= 0) return index[at];
                        int x = cx * ReliefStep, y = cy * ReliefStep;
                        float px = bx * 32 + x, py = by * 32 + y;
                        v.Add(At(px, py, H(x, y) + 0.012f));
                        uv.Add(new Vector2(px / w, 1 - py / h));
                        // (x across the map, z up it; heights in units, the step in px)
                        float sx = (H(x + ReliefStep, y) - H(x - ReliefStep, y)) * 32f / (2 * ReliefStep);
                        float sz = -(H(x, y + ReliefStep) - H(x, y - ReliefStep)) * 32f / (2 * ReliefStep);
                        nm.Add(new Vector3(-sx, 1, -sz).normalized);
                        return index[at] = v.Count - 1;
                    }
                    bool any = false;
                    if (fg[by * across + bx] == TubeFront)
                    {   // the cylinder's front: its top runs on to the foot of the picture, and the picture
                        // from its dark arch down stands upright there
                        int foot = 0;
                        var arch = new int[33];
                        for (int x = 0; x < 32; x++)
                        {
                            arch[x] = -1;
                            for (int y = 0; y < 32; y++)
                            {
                                var q = Ps2Art.BlockPixel(sheet, 1, TubeFront, x, y);
                                if (q.a == 0) continue;
                                if (y + 1 > foot) foot = y + 1;
                                if (arch[x] < 0 && !MetalColour(q)) arch[x] = y;
                            }
                        }
                        for (int x = 0; x < 32; x++) if (arch[x] < 0) arch[x] = foot;
                        arch[32] = arch[31];
                        float Top(int x) => Mathf.Min(ReliefMost, Mathf.Sqrt(Mathf.Max(0, 256 - (x - 16) * (x - 16))) / 32f * ReliefScale);
                        Vector3 P(int x, int y)
                        {
                            int a2 = Mathf.Max(1, arch[x]);
                            float top = Top(x);
                            return y < a2 ? At(bx * 32 + x, by * 32 + y * (float)foot / a2, top + 0.012f)
                                          : At(bx * 32 + x, by * 32 + foot, top * (1 - (y - a2) / Mathf.Max(1f, foot - a2)) + 0.012f);
                        }
                        for (int y = 0; y < foot; y++)
                            for (int x = 0; x < 32; x += 2)
                            {
                                int n0 = v.Count;
                                v.Add(P(x, y + 1)); v.Add(P(x + 2, y + 1)); v.Add(P(x + 2, y)); v.Add(P(x, y));
                                foreach (var (ux, uy) in new[] { (x, y + 1), (x + 2, y + 1), (x + 2, y), (x, y) })
                                    uv.Add(new Vector2((bx * 32 + ux) / (float)w, 1 - (by * 32 + uy) / (float)h));
                                bool face = y >= Mathf.Max(arch[x], arch[x + 2]);
                                float slope = (Top(x + 2) - Top(x)) * 16f;
                                var n1 = face ? new Vector3(0, 0.35f, -1).normalized : new Vector3(-slope, 1, 0).normalized;
                                for (int i = 0; i < 4; i++) nm.Add(n1);
                                t.Add(n0); t.Add(n0 + 2); t.Add(n0 + 1); t.Add(n0); t.Add(n0 + 3); t.Add(n0 + 2);
                            }
                        ReliefBlocks++;
                        continue;
                    }
                    for (int cy = 0; cy < side - 1; cy++)
                        for (int cx = 0; cx < side - 1; cx++)
                        {
                            int x = cx * ReliefStep, y = cy * ReliefStep;
                            if (H(x, y) <= 0 && H(x + ReliefStep, y) <= 0 && H(x, y + ReliefStep) <= 0 && H(x + ReliefStep, y + ReliefStep) <= 0) continue;
                            int a = Corner(cx, cy + 1), b = Corner(cx + 1, cy + 1), c = Corner(cx + 1, cy), e = Corner(cx, cy);
                            t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(e); t.Add(c);
                            any = true;
                        }
                    if (any) ReliefBlocks++;
                }
            if (ReliefBlocks == 0) return;
            reliefMat = new Material(reliefShader) { mainTexture = gtex };
            townOwned.Add(reliefMat);
            int triangles = 0;
            foreach (var kv in parts)
            {
                (v, uv, nm, t) = kv.Value;
                if (t.Count == 0) continue;
                // (front faces Unity's way round: checked on the first square)
                if (Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).y < 0)
                    for (int i = 0; i < t.Count; i += 3) { int s = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = s; }
                var mesh = new Mesh { name = "metal relief", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(nm); mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                townOwned.Add(mesh);
                var go = new GameObject("metal relief");
                go.transform.SetParent(town.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = reliefMat;
                SetLayer(go);
                triangles += t.Count / 3;
            }
            int pipeAt = System.Array.IndexOf(fg, (byte)0x21), damAt = System.Array.IndexOf(fg, (byte)0x3D);
            Debug.Log($"[ps2] 3D map: {ReliefBlocks} metal blocks raised, {triangles} triangles in {parts.Count} meshes (a pipe corner at {pipeAt % across},{pipeAt / across}, a dam at {damAt % across},{damAt / across})");
        }
    }
}
