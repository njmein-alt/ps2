// The 3D mode's ground textures with the original's graphics: the owner's seamless tiles
// (tripo/textures, packed by tools/gen_ground_textures.py into Resources/Ps23D/ground_c.jpg and
// ground_n.jpg, imported as texture arrays) drawn over the map's own flat blocks wherever the
// block's pixel is that ground's colour, so the original's shapes (river banks, coasts, paths,
// paving shadows) stay. Each tile is two blocks a side (the 2 x 2 originals they were made from).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        // the array's slots (tools/gen_ground_textures.py)
        const int GTownGrass = 0, GDryGrass = 1, GPaving = 2, GRuin = 3, GSnow = 4, GWalkAcross = 5, GWalkDown = 6,
                  GRiver = 7, GGrass = 8, GGrassDirt = 9, GDesert = 10, GSea = 11, GDeep = 12;
        const int GroundTile = 64;                       // original px a tile

        // the block sheets that have ground textures: tileset * 256 + palette
        const int SheetOverworld = 0x003, SheetDezolis = 0x104, SheetTowns = 0x205, SheetSnowTowns = 0x24C;

        static Texture2DArray groundColour, groundNormal;
        static Shader groundShader;

        static bool GroundArrays()
        {
            if (groundColour == null) groundColour = Resources.Load<Texture2DArray>("Ps23D/ground_c");
            if (groundNormal == null) groundNormal = Resources.Load<Texture2DArray>("Ps23D/ground_n");
            if (groundShader == null) groundShader = Resources.Load<Shader>("Ps23D/Ps2Ground");
            return groundColour != null && groundNormal != null && groundShader != null && groundShader.isSupported;
        }

        static int GroundSheet(int map)
        {
            var info = Ps2.ps2_maps[map % Consts.PS2_MAP_COUNT];
            int key = (info.tileset & 0x0F) * 256 + info.palette;
            return key == SheetOverworld || key == SheetDezolis || key == SheetTowns || key == SheetSnowTowns ? key : -1;
        }

        static bool Rgb(Color32 c, int r, int g, int b) => c.r == r && c.g == g && c.b == b;

        /// <summary>The ground texture for a pixel of colour `c` from block `blk` of a sheet, or -1
        /// (the original's pixel stays). `deepBlock(band, blk)`: that block's water is mostly the deep kind.</summary>
        static int GroundSlot(int sheet, int blk, Color32 c, int band, Func<int, int, bool> deepBlock)
        {
            if (c.a == 0) return -1;
            if (sheet == SheetTowns || sheet == SheetSnowTowns)
            {
                if (blk == 0x66) return GDryGrass;
                if (blk >= 0x63 && blk <= 0x65) return GRuin;
                if (blk == 0x55) return GWalkAcross;
                if (blk == 0x54) return GWalkDown;
                if (blk >= 0x56 && blk <= 0x62)
                    return Rgb(c, 145, 145, 145) || Rgb(c, 182, 182, 182) || Rgb(c, 72, 72, 72) || Rgb(c, 255, 255, 255) ? GPaving : -1;
                if (blk == 0x52 || blk == 0x53 || blk >= 0x7B && blk <= 0x85)
                    return Rgb(c, 36, 182, 36) || Rgb(c, 0, 145, 0) || Rgb(c, 109, 218, 36) ? GTownGrass : -1;
                if (sheet == SheetTowns && blk >= 0x67 && blk <= 0x70)
                    return Rgb(c, 0, 36, 182) || Rgb(c, 0, 109, 255) || Rgb(c, 0, 182, 255) ? GRiver : -1;
                if (sheet == SheetSnowTowns && blk >= 0x71 && blk <= 0x7A)
                    return Rgb(c, 145, 255, 255) || Rgb(c, 255, 255, 255) || Rgb(c, 109, 218, 218) || Rgb(c, 72, 182, 182) ? GSnow : -1;
                return -1;
            }
            if (sheet == SheetOverworld)
            {
                if (blk == 0x8B) return GDesert;
                if (Rgb(c, 0, 36, 72)) return GDeep;
                if (Rgb(c, 0, 0, 109) || Rgb(c, 72, 109, 145)) return GSea;
                if (Rgb(c, 36, 36, 182)) return deepBlock(band, blk) ? GDeep : GSea;
                if (Rgb(c, 0, 109, 0) || Rgb(c, 36, 145, 36) || Rgb(c, 72, 182, 36)) return GGrass;
                if (Rgb(c, 182, 109, 0) || Rgb(c, 145, 72, 0)) return GGrassDirt;   // (a dirt speck: GrassOrDirt decides)
                return -1;
            }
            if (sheet == SheetDezolis && (blk <= 0x0F || blk >= 0x27 && blk <= 0x3F))
                return Rgb(c, 182, 218, 255) || Rgb(c, 218, 255, 255) || Rgb(c, 255, 255, 255) ? GSnow : -1;
            return -1;
        }

        /// <summary>The overworld's grass: a pixel is the grass-with-dirt tile where dirt specks are
        /// thick round it (a path, a patch), else the plain grass tile. The mask holds slot + 1.</summary>
        static void GrassOrDirt(byte[] m, int w, int h)
        {
            const int R = 4;                                         // a 9 x 9 neighbourhood
            byte grass = GGrass + 1, dirt = GGrassDirt + 1;
            var rows = new byte[m.Length];
            for (int y = 0; y < h; y++)
            {
                int o = y * w, n = 0;
                for (int x = -R; x < w; x++)
                {
                    int a = x + R, b = x - R - 1;
                    if (a < w && m[o + a] == dirt) n++;
                    if (b >= 0 && m[o + b] == dirt) n--;
                    if (x >= 0) rows[o + x] = (byte)n;
                }
            }
            var thick = new bool[m.Length];
            for (int x = 0; x < w; x++)
            {
                int n = 0;
                for (int y = -R; y < h; y++)
                {
                    int a = y + R, b = y - R - 1;
                    if (a < h) n += rows[a * w + x];
                    if (b >= 0) n -= rows[b * w + x];
                    if (y >= 0) thick[y * w + x] = n >= 16;          // about a fifth of the 81
                }
            }
            for (int i = 0; i < m.Length; i++)
                if (m[i] == grass || m[i] == dirt) m[i] = thick[i] ? dirt : grass;
        }

        /// <summary>The textures over the ground where the mask says: a quad w x h px with its middle
        /// at (cx, cy) on the map; `mask` rows bottom up, `maskW` x `maskH` texels across it.</summary>
        void GroundLayer(string name, byte[] mask, int maskW, int maskH, float cx, float cy, float w, float h, float up)
        {
            var mt = new Texture2D(maskW, maskH, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            mt.LoadRawTextureData(mask);
            mt.Apply(false, true);
            townOwned.Add(mt);
            var go = new GameObject(name);
            go.transform.SetParent(town.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = flat;
            var mat = new Material(groundShader) { mainTexture = mt };
            mat.SetTexture("_Ground", groundColour);
            mat.SetTexture("_Bump", groundNormal);
            mat.SetVector("_Tiles", new Vector4(w / GroundTile, h / GroundTile, 0, 0));
            townOwned.Add(mat);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = At(cx, cy, up);
            go.transform.localScale = new Vector3(w / 32f, 1, h / 32f);
        }

        /// <summary>The walkway bridge (tripo/textures/walkway, b_walkway): one a walkway block
        /// (0x54 runs up and down, 0x55 across), its rails along the run's sides, so only on runs one
        /// block wide; its deck just over the ground, its beams below it.</summary>
        void Walkways(int across, int down, byte[] bg, byte[] fg)
        {
            const int Down = 0x54, Across = 0x55;
            int Walk(int bx, int by)
            {
                if (bx < 0 || by < 0 || bx >= across || by >= down) return 0;
                int k = by * across + bx, b = fg[k] == Down || fg[k] == Across ? fg[k] : bg[k];
                return b == Down || b == Across ? b : 0;
            }
            int n = 0;
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int b = Walk(bx, by);
                    if (b == 0) continue;
                    bool upDown = b == Down;
                    if (upDown ? Walk(bx - 1, by) == b || Walk(bx + 1, by) == b : Walk(bx, by - 1) == b || Walk(bx, by + 1) == b) continue;
                    var h = Place("b_walkway", town.transform, upDown ? 0 : 90, 1f);
                    if (h == null) return;
                    h.transform.position = At(bx * 32 + 16, by * 32 + 32, -0.2f);   // (its deck is 0.21 over its foot)
                    n++;
                }
            WalkwayCount = n;
        }

        /// <summary>Walkway bridges on the map built last (for the checks).</summary>
        public int WalkwayCount { get; private set; }

        /// <summary>How many of the map's pixels a ground texture covers (for the checks), by slot.</summary>
        public int[] GroundCounts { get; private set; }
    }
}
