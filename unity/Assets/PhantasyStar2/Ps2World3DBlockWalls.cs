// The 3D mode's other dungeon walls raised (not in the original as height): where the game blocks
// a half-block square (its collision) on a block that has none of the owner's wall tiles
// (Ps2World3DWalls.cs raises those), the square still rises as a box, the original's own picture
// of the block on its top and sides. Left flat: water (the ground textures' pools), nothing (black),
// plain sky (one or two colours),
// the blocks that stand as models (Ps2World3DWallModels.cs) and the catwalks. Green Dam, Blue Dam
// and Gaira had few of the owner's wall tiles, so their walls lay flat until this.
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        /// <summary>Squares raised with the block's own picture on the map built last (for the checks): blocks.</summary>
        public int BlockWallCount { get; private set; }
        public static bool BlockWallsOn = true;              // (-ps2blockwalls 0: left flat, for checks)

        void BlockWalls(Ps2Game g, Ps2Image sheet, int wsheet, int across, int down, byte[] bg, byte[] fg, bool useFront, bool useBack, byte[] gmask, int w, int h)
        {
            BlockWallCount = 0;
            if (!BlockWallsOn || g.gen2 != null || lit == null) return;

            // the block's picture as the original draws it: the front layer over the back
            Color32 Pixel(int k, int x, int y)
            {
                if (useFront && fg[k] != 0)
                {
                    var c = Ps2Art.BlockPixel(sheet, 1, fg[k], x, y);
                    if (c.a != 0) return c;
                }
                return useBack ? Ps2Art.BlockPixel(sheet, 0, bg[k], x, y) : new Color32(0, 0, 0, 255);
            }
            int Key(int k) => (useFront ? fg[k] : 0) << 8 | (useBack ? bg[k] : 0);
            var solid = new Dictionary<int, bool>();        // mostly drawn, not black
            bool Solid(int k)
            {
                int key = Key(k);
                if (solid.TryGetValue(key, out var s)) return s;
                int n = 0;
                var colours = new HashSet<int>();
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        var c = Pixel(k, x, y);
                        if (c.a != 0 && c.r + c.g + c.b > 72) n++;
                        if (colours.Count < 4) colours.Add(c.r << 16 | c.g << 8 | c.b);
                    }
                // (a block of one or two plain colours is sky or nothing past the edge: Naval's, Menobe's)
                return solid[key] = n >= 32 * 32 * 6 / 10 && colours.Count > 2;
            }
            bool OwnerWall(int k) => wsheet >= 0 && WallArrays() &&
                (useFront && fg[k] != 0 && wallSlots.ContainsKey(wsheet * 256 + fg[k]) || useBack && wallSlots.ContainsKey(wsheet * 256 + bg[k]));
            bool Wet(int px, int py)
            {
                if (gmask == null || px < 0 || py < 0 || px >= w || py >= h) return false;
                int v = gmask[(h - 1 - py) * w + px];
                return v > 0 && v < 128 && v - 1 < dungeonWet.Length && dungeonWet[v - 1] > 0;
            }

            int qa = across * 2, qd = down * 2;
            var tile = new int[qa * qd];                     // the square's picture in the atlas, or -1
            var blocked = new bool[qa * qd];
            var atlasOf = new Dictionary<int, int>();
            var atlasBlock = new List<int>();               // a block (map index) showing each picture
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int k = by * across + bx;
                    bool raise = (!useFront || !IsCatwalk(fg[k])) && !OwnerWall(k) && WallModelBlock(wsheet, k, bg, fg, useFront, useBack) < 0 && Solid(k);
                    bool any = false;
                    for (int q = 0; q < 4; q++)
                    {
                        int qx = bx * 2 + (q & 1), qy = by * 2 + (q >> 1);
                        byte c = Ps2.ps2_map_collision_at(g, qy * 16, qx * 16, g.collide_bg, out _, out uint bit);
                        bool bl = ((c >> (int)bit) & 1) != 0;
                        blocked[qy * qa + qx] = bl;
                        tile[qy * qa + qx] = -1;
                        if (!raise || !bl || Wet(qx * 16 + 8, qy * 16 + 8)) continue;
                        int key = Key(k);
                        if (!atlasOf.TryGetValue(key, out int a)) { a = atlasBlock.Count; atlasOf[key] = a; atlasBlock.Add(k); }
                        tile[qy * qa + qx] = a;
                        any = true;
                    }
                    if (any) BlockWallCount++;
                }
            if (BlockWallCount == 0) return;

            // the atlas: each picture 32 px with its edge pixels repeated round it (34 px a cell)
            const int Cell = 34, Row = 16;
            int rows = (atlasBlock.Count + Row - 1) / Row, tw = Row * Cell, th = rows * Cell;
            var apx = new Color32[tw * th];
            for (int i = 0; i < atlasBlock.Count; i++)
            {
                int k = atlasBlock[i], cx = (i % Row) * Cell, cy = (i / Row) * Cell;
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        var c = Pixel(k, Mathf.Clamp(x - 1, 0, 31), Mathf.Clamp(y - 1, 0, 31));
                        c.a = 255;
                        apx[(th - 1 - (cy + y)) * tw + cx + x] = c;     // (rows bottom up: v up the map)
                    }
            }
            var atlas = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            atlas.SetPixels32(apx);
            atlas.Apply(false, true);
            townOwned.Add(atlas);
            // a point (fx across, fy down the picture, 0-1) of picture `a`
            Vector2 UV(int a, float fx, float fy) =>
                new Vector2(((a % Row) * Cell + 1 + fx * 32) / tw, 1 - ((a / Row) * Cell + 1 + fy * 32) / th);

            int Tile(int qx, int qy) => qx < 0 || qy < 0 || qx >= qa || qy >= qd ? -1 : tile[qy * qa + qx];
            bool Blocked(int qx, int qy) => qx < 0 || qy < 0 || qx >= qa || qy >= qd || blocked[qy * qa + qx];
            var high = new float[qa * qd];
            for (int qy = 0; qy < qd; qy++)
                for (int qx = 0; qx < qa; qx++)
                    if (tile[qy * qa + qx] >= 0) high[qy * qa + qx] = Blocked(qx, qy - 1) && Blocked(qx, qy - 2) ? WallTall : WallLow;
            float High(int qx, int qy) => qx < 0 || qy < 0 || qx >= qa || qy >= qd ? 0 : high[qy * qa + qx];

            var v = new List<Vector3>(); var uv = new List<Vector2>(); var nm = new List<Vector3>(); var t = new List<int>();
            void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3)
            {
                int n = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                uv.Add(t0); uv.Add(t1); uv.Add(t2); uv.Add(t3);
                for (int i = 0; i < 4; i++) nm.Add(normal);
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p3 - p0), normal) > 0) t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                else t.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
            for (int qy = 0; qy < qd; qy++)
                for (int qx = 0; qx < qa; qx++)
                {
                    int a = Tile(qx, qy);
                    if (a < 0) continue;
                    float hh = High(qx, qy);
                    float x0 = qx * 16, x1 = x0 + 16, y0 = qy * 16, y1 = y0 + 16;
                    float fx0 = (qx & 1) * 0.5f, fx1 = fx0 + 0.5f, fy0 = (qy & 1) * 0.5f, fy1 = fy0 + 0.5f;
                    // the top: the square's quarter of the picture
                    Face(At(x0, y1, hh), At(x1, y1, hh), At(x1, y0, hh), At(x0, y0, hh), Vector3.up,
                         UV(a, fx0, fy1), UV(a, fx1, fy1), UV(a, fx1, fy0), UV(a, fx0, fy0));
                    // the sides: the picture's edge row (or column) at that side, drawn down the side
                    void Side(float ax, float ay, float bx2, float by2, float lo, Vector3 normal, Vector2 ta, Vector2 tb, Vector2 tc, Vector2 td)
                    {
                        if (hh <= lo) return;
                        var pa = At(ax, ay); var pb = At(bx2, by2);
                        Face(pa + Vector3.up * lo, pb + Vector3.up * lo, pb + Vector3.up * hh, pa + Vector3.up * hh, normal, ta, tb, tc, td);
                    }
                    // south: the bottom quarter row stretched down; north and the ends likewise
                    Side(x0, y1, x1, y1, High(qx, qy + 1), Vector3.back, UV(a, fx0, fy1), UV(a, fx1, fy1), UV(a, fx1, fy0), UV(a, fx0, fy0));
                    Side(x1, y0, x0, y0, High(qx, qy - 1), Vector3.forward, UV(a, fx1, fy0), UV(a, fx0, fy0), UV(a, fx0, fy1), UV(a, fx1, fy1));
                    Side(x0, y0, x0, y1, High(qx - 1, qy), Vector3.left, UV(a, fx0, fy0), UV(a, fx0, fy1), UV(a, fx1, fy1), UV(a, fx1, fy0));
                    Side(x1, y1, x1, y0, High(qx + 1, qy), Vector3.right, UV(a, fx1, fy1), UV(a, fx1, fy0), UV(a, fx0, fy0), UV(a, fx0, fy1));
                }
            var mesh = new Mesh { name = "block walls", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(nm); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            townOwned.Add(mesh);
            var mat = new Material(lit) { mainTexture = atlas };
            townOwned.Add(mat);
            var go = new GameObject("block walls");
            go.transform.SetParent(town.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            SetLayer(go);
            Debug.Log($"[ps2] 3D map {g.map}: {BlockWallCount} blocks raised with their own picture ({atlasBlock.Count} pictures)");
        }
    }
}
