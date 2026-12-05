// The 3D mode's dungeon walls raised (not in the original as height): each blocked half-block square
// (the game's own collision) of a block whose picture is the owner's wall tile
// (tripo/textures/walls) becomes a box (WallLow or WallTall high), the tile on its top and its open sides
// (tripo/textures/walls/README.md: "put the texture on the vertical faces of a raised block").
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        // how tall, in units (a 32 px block): from the camera's tilt (Pitch) a wall hides about 1.1 x
        // its height of floor north of it, so it is low (never hiding someone on the free square half a
        // block on, as the 2D never does) where the block north of it is free, tall where that is solid
        const float WallLow = 0.3f, WallTall = 0.9f;
        static Shader wallShader;

        /// <summary>Raised walls built last (for the checks): blocks.</summary>
        public int RaisedWalls { get; private set; }

        /// <summary>Raises the map's wall blocks. `wsheet`: the map's sheet with wall tiles;
        /// `useFront`/`useBack`: which layers are under the map's blocks.</summary>
        void RaisedWallBoxes(Ps2Game g, Ps2Image sheet, int wsheet, int across, int down, byte[] bg, byte[] fg, bool useFront, bool useBack)
        {
            RaisedWalls = 0;
            if (wsheet < 0 || g.gen2 != null || !WallArrays()) return;
            if (wallShader == null) wallShader = Resources.Load<Shader>("Ps23D/Ps2Wall");
            if (wallShader == null || !wallShader.isSupported) return;

            var shown = new Dictionary<int, bool>();        // band * 256 + block: mostly drawn, not black
            bool Shown(int band, int blk)
            {
                if (shown.TryGetValue(band * 256 + blk, out var s)) return s;
                int n = 0;
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        var c = Ps2Art.BlockPixel(sheet, band, blk, x, y);
                        if (c.a != 0 && c.r + c.g + c.b > 72) n++;
                    }
                return shown[band * 256 + blk] = n >= 32 * 32 * 6 / 10;
            }
            // each half-block square's wall slot, or -1: the game's collision is by these squares (a
            // thin wall blocks half its block), so a wall block rises where it is blocked
            int qa = across * 2, qd = down * 2;
            var slot = new int[qa * qd];
            var blocked = new bool[qa * qd];
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int k = by * across + bx, s = -1;
                    if (useFront && fg[k] != 0 && !IsCatwalk(fg[k]) && Shown(1, fg[k]))
                        s = wallSlots.TryGetValue(wsheet * 256 + fg[k], out var f) ? f : -2;
                    if (s == -1 && useBack && Shown(0, bg[k]))
                        s = wallSlots.TryGetValue(wsheet * 256 + bg[k], out var b) ? b : -1;
                    // (a block that stands as a model is not a box; the robot panel lies on its box)
                    int mb = WallModelBlock(wsheet, k, bg, fg, useFront, useBack);
                    if (mb >= 0) { WallModel(wsheet, mb, out var kind); if (kind != WallModelKind.Panel) s = -1; }
                    bool any = false;
                    for (int q = 0; q < 4; q++)
                    {
                        int qx = bx * 2 + (q & 1), qy = by * 2 + (q >> 1);
                        byte c = Ps2.ps2_map_collision_at(g, qy * 16, qx * 16, g.collide_bg, out _, out uint bit);
                        bool bl = ((c >> (int)bit) & 1) != 0;
                        blocked[qy * qa + qx] = bl;
                        slot[qy * qa + qx] = s >= 0 && bl ? s : -1;
                        any |= s >= 0 && bl;
                    }
                    if (any) RaisedWalls++;
                }
            int Slot(int qx, int qy) => qx < 0 || qy < 0 || qx >= qa || qy >= qd ? -1 : slot[qy * qa + qx];
            bool Blocked(int qx, int qy) => qx < 0 || qy < 0 || qx >= qa || qy >= qd || blocked[qy * qa + qx];
            // (tall only with a whole block of wall north of it: what it hides is wall)
            var high = new float[qa * qd];
            for (int qy = 0; qy < qd; qy++)
                for (int qx = 0; qx < qa; qx++)
                    if (slot[qy * qa + qx] >= 0) high[qy * qa + qx] = Blocked(qx, qy - 1) && Blocked(qx, qy - 2) ? WallTall : WallLow;
            float High(int qx, int qy) => qx < 0 || qy < 0 || qx >= qa || qy >= qd ? 0 : high[qy * qa + qx];

            var v = new List<Vector3>(); var uv = new List<Vector2>(); var sl = new List<Vector2>(); var nm = new List<Vector3>(); var t = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float s, float ua, float ub, float v0, float v1)
            {   // a b c d round the face (a, b along its foot), uv (ua, v0) (ub, v0) (ub, v1) (ua, v1)
                int n = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                uv.Add(new Vector2(ua, v0)); uv.Add(new Vector2(ub, v0)); uv.Add(new Vector2(ub, v1)); uv.Add(new Vector2(ua, v1));
                for (int i = 0; i < 4; i++) { sl.Add(new Vector2(s, 0)); nm.Add(normal); }
                if (Vector3.Dot(Vector3.Cross(b - a, d - a), normal) > 0) t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                else t.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });   // (as the town walls: front faces Unity's way round)
            }
            // a side from (ax, ay) to (bx2, by2) px, from `lo` up to `hi` units: the tile's top part, upright
            void Side(float ax, float ay, float bx2, float by2, float lo, float hi, Vector3 normal, float s, float ua, float ub)
            {
                if (hi <= lo) return;
                var a = At(ax, ay); var b = At(bx2, by2);
                Face(a + Vector3.up * lo, b + Vector3.up * lo, b + Vector3.up * hi, a + Vector3.up * hi, normal, s, ua, ub, Mathf.Max(0, 1 - hi), 1 - hi + (hi - lo));
            }
            for (int qy = 0; qy < qd; qy++)
                for (int qx = 0; qx < qa; qx++)
                {
                    int s = Slot(qx, qy);
                    if (s < 0) continue;
                    float h = High(qx, qy);
                    float x0 = qx * 16, x1 = x0 + 16, y0 = qy * 16, y1 = y0 + 16;   // (y down the map: y1 is the south edge)
                    // (the square's quarter of the tile: u across, v up the map)
                    float u0 = (qx & 1) * 0.5f, u1 = u0 + 0.5f, v0 = (1 - (qy & 1)) * 0.5f, v1 = v0 + 0.5f;
                    Face(At(x0, y1, h), At(x1, y1, h), At(x1, y0, h), At(x0, y0, h), Vector3.up, s, u0, u1, v0, v1);
                    Side(x0, y1, x1, y1, High(qx, qy + 1), h, Vector3.back, s, u0, u1);
                    Side(x1, y0, x0, y0, High(qx, qy - 1), h, Vector3.forward, s, 1 - u1, 1 - u0);
                    Side(x0, y0, x0, y1, High(qx - 1, qy), h, Vector3.left, s, 1 - v1, 1 - v0);
                    Side(x1, y1, x1, y0, High(qx + 1, qy), h, Vector3.right, s, v0, v1);
                }
            if (RaisedWalls == 0) return;
            var mesh = new Mesh { name = "raised walls", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, sl); mesh.SetNormals(nm); mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            townOwned.Add(mesh);
            var mat = new Material(wallShader);
            mat.SetTexture("_Walls", wallColour);
            mat.SetTexture("_WallBump", wallNormal);
            townOwned.Add(mat);
            var go = new GameObject("raised walls");
            go.transform.SetParent(town.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            Debug.Log($"[ps2] 3D map {g.map}: {RaisedWalls} wall blocks raised");
        }
    }
}
