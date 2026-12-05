// The 3D mode's dungeon walls raised (not in the original as height): each solid block (the game's
// own collision: all four of its squares blocked) whose picture is the owner's wall tile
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
            bool Solid(int bx, int by)
            {
                for (int q = 0; q < 4; q++)
                {
                    byte c = Ps2.ps2_map_collision_at(g, by * 32 + (q >> 1) * 16, bx * 32 + (q & 1) * 16, g.collide_bg, out _, out uint bit);
                    if (((c >> (int)bit) & 1) == 0) return false;
                }
                return true;
            }
            // each block's wall slot, or -1
            var slot = new int[across * down];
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
                    slot[k] = s >= 0 && Solid(bx, by) ? s : -1;
                }
            int Slot(int bx, int by) => bx < 0 || by < 0 || bx >= across || by >= down ? -1 : slot[by * across + bx];
            var high = new float[across * down];
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                    if (slot[by * across + bx] >= 0) high[by * across + bx] = by > 0 && Solid(bx, by - 1) ? WallTall : WallLow;
            float High(int bx, int by) => bx < 0 || by < 0 || bx >= across || by >= down ? 0 : high[by * across + bx];

            var v = new List<Vector3>(); var uv = new List<Vector2>(); var sl = new List<Vector2>(); var nm = new List<Vector3>(); var t = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float s, float v0, float v1)
            {   // a b c d round the face (a, b along its foot), uv (0, v0) (1, v0) (1, v1) (0, v1)
                int n = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                uv.Add(new Vector2(0, v0)); uv.Add(new Vector2(1, v0)); uv.Add(new Vector2(1, v1)); uv.Add(new Vector2(0, v1));
                for (int i = 0; i < 4; i++) { sl.Add(new Vector2(s, 0)); nm.Add(normal); }
                if (Vector3.Dot(Vector3.Cross(b - a, d - a), normal) > 0) t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                else t.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });   // (as the town walls: front faces Unity's way round)
            }
            // a side from (ax, ay) to (bx2, by2) px, from `lo` up to `hi` units: the tile's top part, upright
            void Side(float ax, float ay, float bx2, float by2, float lo, float hi, Vector3 normal, float s)
            {
                if (hi <= lo) return;
                var a = At(ax, ay); var b = At(bx2, by2);
                Face(a + Vector3.up * lo, b + Vector3.up * lo, b + Vector3.up * hi, a + Vector3.up * hi, normal, s, Mathf.Max(0, 1 - hi), 1 - hi + (hi - lo));
            }
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int s = Slot(bx, by);
                    if (s < 0) continue;
                    RaisedWalls++;
                    float h = High(bx, by);
                    float x0 = bx * 32, x1 = x0 + 32, y0 = by * 32, y1 = y0 + 32;   // (y down the map: y1 is the south edge)
                    Face(At(x0, y1, h), At(x1, y1, h), At(x1, y0, h), At(x0, y0, h), Vector3.up, s, 0, 1);
                    Side(x0, y1, x1, y1, High(bx, by + 1), h, Vector3.back, s);
                    Side(x1, y0, x0, y0, High(bx, by - 1), h, Vector3.forward, s);
                    Side(x0, y0, x0, y1, High(bx - 1, by), h, Vector3.left, s);
                    Side(x1, y1, x1, y0, High(bx + 1, by), h, Vector3.right, s);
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
