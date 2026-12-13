// The 3D mode's ground textures with the original's graphics: the owner's seamless tiles
// (tripo/textures, packed by tools/gen_ground_textures.py into Resources/Ps23D/ground_c.jpg and
// ground_n.jpg, imported as texture arrays) drawn over the map's own flat blocks wherever the
// block's pixel is that ground's colour, so the original's shapes (river banks, coasts, paths,
// paving shadows) stay. Each tile is two blocks a side (the 2 x 2 originals they were made from).
// Dungeons: the owner's dungeon tiles (tripo/textures/dungeon, packed into dungeon_c.jpg and
// dungeon_n.jpg, dungeon_slots.txt saying which tileset, palette and block each is) over their whole
// block, one tile a block; the pipe catwalk (front-layer blocks 40 and 41) is a model
// (tripo/textures/dungeon_catwalk).
// Walls and the rest (tripo/textures/walls, packed into walls_c.jpg and walls_n.jpg, walls_slots.txt
// saying which tileset, palette and block each is): the same, a tile over its whole block, on any
// map whose sheet has them, where no ground or floor texture is.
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

        static Texture2DArray groundColour, groundNormal, dungeonColour, dungeonNormal;
        static Dictionary<int, int> dungeonSlots;            // ((tileset * 256 + palette) * 256 + block) -> slot
        static readonly HashSet<int> dungeonSheets = new HashSet<int>();
        const int DungeonTile = 32;
        bool IsCatwalk(int blk) => (blk == 40 || blk == 41) && catwalkModel;
        bool catwalkModel;                                   // the dungeon's catwalk model is there

        static Texture2DArray wallColour, wallNormal;
        static Dictionary<int, int> wallSlots;               // ((tileset * 256 + palette) * 256 + block) -> slot
        static readonly HashSet<int> wallSheets = new HashSet<int>();
        // this map's wall tiles: the mask's 128 + i is wallList[i]'s slot
        readonly Dictionary<int, int> wallLocal = new Dictionary<int, int>();
        readonly float[] wallList = new float[128];

        static bool WallArrays()
        {
            if (!GroundArrays()) return false;
            if (wallColour == null) wallColour = Resources.Load<Texture2DArray>("Ps23D/walls_c");
            if (wallNormal == null) wallNormal = Resources.Load<Texture2DArray>("Ps23D/walls_n");
            if (wallSlots == null)
            {
                var txt = Resources.Load<TextAsset>("Ps23D/walls_slots");
                if (txt == null) return false;
                wallSlots = new Dictionary<int, int>();
                int slot = 0;
                foreach (var line in txt.text.Split('\n'))
                {
                    var f = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length < 3) continue;
                    int sheet = int.Parse(f[0]) * 256 + int.Parse(f[1]);
                    wallSlots[sheet * 256 + int.Parse(f[2])] = slot++;
                    wallSheets.Add(sheet);
                }
            }
            return wallColour != null && wallNormal != null;
        }

        /// <summary>A map's sheet (tileset * 256 + palette) if it has wall tiles, else -1.</summary>
        static int WallSheet(int map)
        {
            var info = Ps2.ps2_maps[map % Consts.PS2_MAP_COUNT];
            int sheet = (info.tileset & 0x0F) * 256 + info.palette;
            return WallArrays() && wallSheets.Contains(sheet) ? sheet : -1;
        }

        /// <summary>The mask's value for a wall tile on a pixel from block `blk` (128 + its place in
        /// this map's list), or 0.</summary>
        int WallMask(int sheet, int blk, Color32 c)
        {
            if (sheet < 0 || blk < 0 || c.a == 0 || !wallSlots.TryGetValue(sheet * 256 + blk, out var s)) return 0;
            if (!wallLocal.TryGetValue(s, out var i))
            {
                if (wallLocal.Count >= wallList.Length) return 0;
                i = wallLocal.Count;
                wallLocal[s] = i;
                wallList[i] = s;
            }
            return 128 + i;
        }

        /// <summary>How many of the map's pixels a wall tile covers (for the checks).</summary>
        public int WallPixels { get; private set; }

        static readonly float[] groundWet = Sea(Wet(GRiver, GSea, GDeep)), dungeonWet = new float[64];
        static float[] Sea(float[] a) { a[GSea] = a[GDeep] = 2; return a; }   // (2: the sea, for the shader)
        static float[] Wet(params int[] slots) { var a = new float[64]; foreach (int k in slots) a[k] = 1; return a; }

        static bool DungeonArrays()
        {
            if (!GroundArrays()) return false;
            if (dungeonColour == null) dungeonColour = Resources.Load<Texture2DArray>("Ps23D/dungeon_c");
            if (dungeonNormal == null) dungeonNormal = Resources.Load<Texture2DArray>("Ps23D/dungeon_n");
            if (dungeonSlots == null)
            {
                var txt = Resources.Load<TextAsset>("Ps23D/dungeon_slots");
                if (txt == null) return false;
                dungeonSlots = new Dictionary<int, int>();
                int slot = 0;
                string last = null;
                foreach (var line in txt.text.Split('\n'))
                {
                    var f = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length < 3) continue;
                    int sheet = int.Parse(f[0]) * 256 + int.Parse(f[1]);
                    // (the same tile on more blocks: its lines one after another, one slot)
                    if (f.Length > 3 && f[3] == last) { dungeonSlots[sheet * 256 + int.Parse(f[2])] = slot - 1; continue; }
                    last = f.Length > 3 ? f[3] : null;
                    if (slot < dungeonWet.Length && f.Length > 3 && f[3].StartsWith("pool_water")) dungeonWet[slot] = 1;
                    dungeonSlots[sheet * 256 + int.Parse(f[2])] = slot++;
                    dungeonSheets.Add(sheet);
                }
            }
            return dungeonColour != null && dungeonNormal != null;
        }

        /// <summary>A dungeon's sheet (tileset * 256 + palette), or -1.</summary>
        static int DungeonSheet(int map)
        {
            var info = Ps2.ps2_maps[map % Consts.PS2_MAP_COUNT];
            int set = info.tileset & 0x0F;
            return set == 3 || set == 5 || set == 6 ? set * 256 + info.palette : -1;
        }

        /// <summary>A dungeon the 3D mode shows (with the original's graphics): one with the owner's floor textures.</summary>
        public static bool Dungeon(int map)
        {
            int sheet = DungeonSheet(map);
            return sheet >= 0 && DungeonArrays() && (dungeonSheets.Contains(sheet) || WallArrays() && wallSheets.Contains(sheet));
        }

        /// <summary>The dungeon texture for a pixel from block `blk`, or -1. (Either layer: both draw
        /// the same blocks, and some dungeons have their floors on the front one.)</summary>
        static int DungeonSlot(int sheet, int blk, Color32 c) =>
            c.a != 0 && dungeonSlots.TryGetValue(sheet * 256 + blk, out var s) ? s : -1;

        /// <summary>The dungeon's catwalk model, if it has one (before its ground is drawn).</summary>
        void CatwalkModel(int sheet) => catwalkModel = sheet >= 0 && Resources.Load<GameObject>("Ps23D/d_catwalk_" + (sheet & 0xFF)) != null;

        /// <summary>The pipe catwalks (tripo/textures/dungeon_catwalk, d_catwalk_<palette>): one on each
        /// front-layer block 40 and 41 (the pipe's housings with their lights, the owner's tile being 41;
        /// 39, the plain pipe, and 42, two thin pipes up and down, stay flat), the pipe across as the
        /// blocks draw it, at `spots` (blocks' top left corners, px) under `parent`. Its floor plate is
        /// left off: the layer is see-through round the pipe.</summary>
        void Catwalks(int sheet, List<Vector2> spots, Transform parent)
        {
            string name = "d_catwalk_" + (sheet & 0xFF);
            if (!catwalkModel) return;
            Material light = null;
            var names = Resources.Load<GameObject>("Ps23D/" + name).GetComponentsInChildren<Renderer>(true);
            foreach (var p in spots)
            {
                var h = Place(name, parent, 180, 1f);                // (the model's X is the map's across, turned as glTFast imports it)
                if (h == null) return;
                var rs = h.GetComponentsInChildren<Renderer>();
                for (int i = 0; i < rs.Length && i < names.Length; i++)
                {
                    var mats = (Material[])names[i].sharedMaterials.Clone();
                    for (int j = 0; j < mats.Length; j++)
                    {
                        if (mats[j] != null && mats[j].name.StartsWith("light"))
                        {
                            if (light == null) { light = new Material(sprite) { color = new Color(0.35f, 1f, 0.45f) }; light.SetFloat("_Cutoff", 0); townOwned.Add(light); }
                            mats[j] = light;
                        }
                        else mats[j] = rs[i].sharedMaterial;
                    }
                    rs[i].sharedMaterials = mats;
                    if (names[i].gameObject.name == "base") rs[i].enabled = false;
                }
                h.transform.localPosition = At(p.x + 16, p.y + 32);
                CatwalkCount++;
            }
        }

        // ---- the strips: a dungeon's separate plane (not in the original as height) -------------------
        // In many dungeons one layer is only a 16 x 8 block strip, a whole hardware plane repeated over
        // the screen: the front one overhead (pipes, the sparkle over Esper Mansion), drawn over the
        // people and scrolled with the camera, twice as fast in some; the back one under the floor
        // (Gaira's and Noah's space). Here the front strip is a ceiling high over the floor and the
        // back one a floor far under it, so they slide past by themselves as the view moves. Their
        // heights go with the camera's (Aim), so the slide stays the same at any zoom: the ceiling at
        // Ceiling of the camera's height, the floor under at Below of it. The ceiling (with its
        // catwalk models) is only a window of strips round the view, moved a whole strip at a time.
        const float Ceiling = 0.42f, Below = 0.6f;
        const int StripW = 16, StripH = 8;                   // blocks
        const int WinW = 3, WinH = 5;                        // the ceiling's window, in strips, round where the view meets it
        Transform ceiling, under, overhead;                  // (overhead: a whole front layer's over-the-people blocks)

        /// <summary>A strip's picture (band 1 the front, 0 the back) on a lying, lit, see-through quad
        /// from (x0, y0) px, qw x qh px (whole strips from the map's corner), under a new holder.</summary>
        Transform Strip(string name, Ps2Image sheet, int band, byte[] layer, float x0, float y0, float qw, float qh, bool catwalksOff)
        {
            var px = new Color32[StripW * 64 * StripH * 64];
            for (int y = 0; y < StripH * 64; y++)
                for (int x = 0; x < StripW * 64; x++)
                {
                    int blk = layer[(y >> 6) * StripW + (x >> 6)];
                    if (catwalksOff && IsCatwalk(blk)) continue;
                    px[(StripH * 64 - 1 - y) * StripW * 64 + x] = Ps2Art.BlockPixel(sheet, band, blk, (x >> 1) & 31, (y >> 1) & 31);
                }
            var tex = new Texture2D(StripW * 64, StripH * 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            townOwned.Add(tex);
            var holder = new GameObject(name).transform;
            holder.SetParent(town.transform, false);
            var go = new GameObject(name + " picture");
            go.transform.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = flat;
            var mat = new Material(litCut) { mainTexture = tex, mainTextureScale = new Vector2(qw / (StripW * 32), qh / (StripH * 32)) };
            townOwned.Add(mat);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = band == 1 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localPosition = At(x0 + qw / 2, y0 + qh / 2);
            go.transform.localScale = new Vector3(qw / 32f, 1, qh / 32f);
            return holder;
        }

        /// <summary>The ceiling: the front strip's window, its catwalks as models (merged).</summary>
        Transform CeilingWindow(Ps2Image sheet, int dsheet, byte[] fg)
        {
            var holder = Strip("ceiling", sheet, 1, fg, 0, 0, WinW * StripW * 32, WinH * StripH * 32, catwalkModel);
            foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_Hole", 1);   // (see-through round the party)
            var spots = new List<Vector2>();
            for (int sy = 0; sy < StripH; sy++)
                for (int sx = 0; sx < StripW; sx++)
                    if (IsCatwalk(fg[sy * StripW + sx]))
                        for (int wy = 0; wy < WinH; wy++)
                            for (int wx = 0; wx < WinW; wx++) spots.Add(new Vector2((wx * StripW + sx) * 32, (wy * StripH + sy) * 32));
            Catwalks(dsheet, spots, holder);
            // (the catwalks' material is theirs alone: on a strip map they are only overhead)
            foreach (var r in holder.GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials) if (m != null && m.HasProperty("_Hole")) m.SetFloat("_Hole", 1);
            if (spots.Count > 0) StaticBatchingUtility.Combine(holder.gameObject);
            return holder;
        }

        /// <summary>The strips for a camera `high` units over the ground looking at `look`.</summary>
        void StripHeights(float high, Vector3 look)
        {
            // A plane at Ceiling of the camera's height looks 1 / (1 - Ceiling) times bigger than the
            // floor: made that much smaller, it covers no more of the view than the 2D's layer does.
            const float s = 1 - Ceiling;
            float back = high / Mathf.Tan(Pitch * Mathf.Deg2Rad);        // the camera, south of `look`
            if (ceiling != null)
            {
                // the line from the camera to `look` meets the ceiling nearer the camera (south); the
                // window round there, moved a whole (smaller) strip at a time, so it slides past
                float south = Ceiling * back;
                float sx = Mathf.Floor(look.x / (StripW * s)) - (WinW - 1) / 2, sy = Mathf.Floor((-look.z + south) / (StripH * s)) - (WinH - 1) / 2;
                ceiling.localPosition = new Vector3(sx * StripW * s, high * Ceiling, -sy * StripH * s);
                ceiling.localScale = new Vector3(s, s, s);
            }
            if (overhead != null)
            {   // the map's own picture: on the line from the camera to where the 2D draws it
                var c = new Vector3(look.x, 0, look.z - back);
                overhead.localPosition = c * (1 - s) + new Vector3(0, high * Ceiling, 0);
                overhead.localScale = new Vector3(s, s, s);
            }
            if (under != null) under.localPosition = new Vector3(0, -high * Below, 0);
        }

        /// <summary>Pipe catwalks on the map built last (for the checks).</summary>
        public int CatwalkCount { get; private set; }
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

        /// <summary>The dry grass block: a round patch with a ragged edge in the town's grass, as the
        /// original paints it (not the whole square). (x, y): the pixel on the map.</summary>
        static int DryPatch(int x, int y)
        {
            float dx = (x & 31) - 15.5f, dy = (y & 31) - 15.5f;
            uint n = (uint)(x * 73856093) ^ (uint)(y * 19349663);
            n ^= n >> 13; n *= 0x5bd1e995; n ^= n >> 15;
            float ragged = (n & 255) / 255f * 5f - 2.5f;
            return dx * dx + dy * dy < (13.5f + ragged) * (13.5f + ragged) ? GDryGrass : GTownGrass;
        }

        static bool Rgb(Color32 c, int r, int g, int b) => c.r == r && c.g == g && c.b == b;

        /// <summary>The ground texture for a pixel of colour `c` from block `blk` of a sheet, or -1
        /// (the original's pixel stays). `deepBlock(band, blk)`: that block's water is mostly the deep kind.</summary>
        static int GroundSlot(int sheet, int blk, Color32 c, int band, Func<int, int, bool> deepBlock)
        {
            if (c.a == 0) return -1;
            if (sheet == SheetTowns || sheet == SheetSnowTowns)
            {
                if (blk == 0x66) return -2;                           // (a dry patch: DryPatch decides, by where in the block)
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
        void GroundLayer(string name, byte[] mask, int maskW, int maskH, float cx, float cy, float w, float h, float up,
                         Texture2DArray colours = null, Texture2DArray normals = null, int tile = GroundTile)
        {
            var mt = new Texture2D(maskW, maskH, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            mt.LoadRawTextureData(mask);
            mt.Apply(false, true);
            townOwned.Add(mt);
            var go = new GameObject(name);
            go.transform.SetParent(town.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = flat;
            var mat = new Material(groundShader) { mainTexture = mt };
            mat.SetTexture("_Ground", colours ?? groundColour);
            mat.SetTexture("_Bump", normals ?? groundNormal);
            mat.SetVector("_Tiles", new Vector4(w / tile, h / tile, 0, 0));
            bool walls = wallColour != null && wallNormal != null;
            mat.SetTexture("_Walls", walls ? wallColour : colours ?? groundColour);
            mat.SetTexture("_WallBump", walls ? wallNormal : normals ?? groundNormal);
            mat.SetVector("_WallTiles", new Vector4(w / 32f, h / 32f, 0, 0));
            mat.SetFloatArray("_WallSlot", wallList);
            mat.SetFloatArray("_Wet", colours != null && colours == dungeonColour ? dungeonWet : colours == null ? groundWet : new float[64]);
            float[] wets = colours != null && colours == dungeonColour ? dungeonWet : colours == null ? groundWet : null;
            var st = maskW > 1 && wets != null ? ShoreTexture(mask, maskW, maskH, wets) : null;
            if (st != null) { mat.SetTexture("_Shore", st); townOwned.Add(st); }
            townOwned.Add(mat);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = At(cx, cy, up);
            go.transform.localScale = new Vector3(w / 32f, 1, h / 32f);
        }

        /// <summary>How far each water pixel of a mask is from land: a texture half the mask's size,
        /// 16 a pixel (255: 16 px or more), 0 on land; its green the same out to 128 px (2 a pixel: the
        /// waves rolling in). Null: no water. The red kept for the shore's spray too.</summary>
        Texture2D ShoreTexture(byte[] mask, int w, int h, float[] wet)
        {
            const ushort Far = 384;                                  // (3 a step, 4 a diagonal one: 128 px)
            var d = new ushort[w * h];
            bool any = false;
            for (int i = 0; i < d.Length; i++)
            {
                int v = mask[i];
                bool water = v > 0 && v < 128 && v - 1 < wet.Length && wet[v - 1] > 0;
                d[i] = water ? Far : (ushort)0;
                any |= water;
            }
            if (!any) return null;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, v = d[i];
                    if (v == 0) continue;
                    if (x > 0) v = Math.Min(v, d[i - 1] + 3);
                    if (y > 0)
                    {
                        v = Math.Min(v, d[i - w] + 3);
                        if (x > 0) v = Math.Min(v, d[i - w - 1] + 4);
                        if (x + 1 < w) v = Math.Min(v, d[i - w + 1] + 4);
                    }
                    d[i] = (ushort)v;
                }
            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x, v = d[i];
                    if (v == 0) continue;
                    if (x + 1 < w) v = Math.Min(v, d[i + 1] + 3);
                    if (y + 1 < h)
                    {
                        v = Math.Min(v, d[i + w] + 3);
                        if (x + 1 < w) v = Math.Min(v, d[i + w + 1] + 4);
                        if (x > 0) v = Math.Min(v, d[i + w - 1] + 4);
                    }
                    d[i] = (ushort)v;
                }
            int hw = (w + 1) / 2, hh = (h + 1) / 2;
            var s = new byte[hw * hh];
            var rg = new byte[hw * hh * 2];
            for (int y = 0; y < hh; y++)
                for (int x = 0; x < hw; x++)
                {
                    int x1 = Math.Min(w - 1, x * 2 + 1), y1 = Math.Min(h - 1, y * 2 + 1);
                    int v = Math.Min(Math.Min(d[y * 2 * w + x * 2], d[y * 2 * w + x1]), Math.Min(d[y1 * w + x * 2], d[y1 * w + x1]));
                    s[y * hw + x] = (byte)Math.Min(255, v * 16 / 3);
                    rg[(y * hw + x) * 2] = s[y * hw + x];
                    rg[(y * hw + x) * 2 + 1] = (byte)Math.Min(255, v * 2 / 3);
                }
            var t = new Texture2D(hw, hh, TextureFormat.RG16, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.LoadRawTextureData(rg);
            t.Apply(false, false);
            shoreMap = s; shoreW = hw; shoreH = hh;
            return t;
        }

        /// <summary>How many of the map's pixels a ground texture covers (for the checks), by slot.</summary>
        public int[] GroundCounts { get; private set; }
    }
}
