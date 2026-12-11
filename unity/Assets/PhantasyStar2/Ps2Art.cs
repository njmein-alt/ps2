// Ps2Art.cs - the art the views draw with (Resources/Ps2Art), as plain pixel arrays (top
// row first): the maps, the sprites and which sheet and cell draws an actor, and the
// full pictures, portraits and enemies.
//
// Maps are assembled as they are drawn: the engine's own layouts say which 32x32 block
// goes where, and the block sheets (ps2cs/tools/gen_map_art.py, one per tileset and
// palette) say what each block looks like. The rest comes from PS2 > Import Art.
using System;
using System.Collections.Generic;
using UnityEngine;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public sealed class Ps2Image
    {
        public int w, h;
        public Color32[] px;       // top row first
    }

    public sealed class Ps2Sheet
    {
        public Ps2Image img;
        public string key;
        public int cols, rows, cellW, cellH, frames, padBottom;
    }

    public static class Ps2Art
    {
        static readonly Dictionary<int, Ps2Image> blockSheets = new Dictionary<int, Ps2Image>();
        static Dictionary<string, Ps2Sheet> sheets;
        static Dictionary<string, Ps2Image> screens;
        static Dictionary<int, Ps2Image> enemies;

        static void Load()
        {
            if (sheets != null) return;
            sheets = new Dictionary<string, Ps2Sheet>();
            screens = new Dictionary<string, Ps2Image>();
            enemies = new Dictionary<int, Ps2Image>();
            var manifest = Resources.Load<TextAsset>("Ps2Art/manifest");
            if (manifest == null) { Debug.LogWarning("[ps2] no map art: run PS2 > Import Art"); return; }
            foreach (var line in manifest.text.Split('\n'))
            {
                var f = line.Trim().Split(' ');
                if (f.Length < 9 || f[0].StartsWith("#")) continue;
                var img = LoadImage("Ps2Art/" + f[2] + ".png");
                if (img == null) continue;
                if (f[0] == "screen") screens[f[1]] = img;
                else if (f[0] == "enemy") enemies[int.Parse(f[1])] = img;
                else sheets[f[1]] = new Ps2Sheet
                {
                    img = img, key = f[1], cols = int.Parse(f[3]), rows = int.Parse(f[4]), cellW = int.Parse(f[5]),
                    cellH = int.Parse(f[6]), frames = int.Parse(f[7]), padBottom = int.Parse(f[8]),
                };
            }
        }

        internal static Ps2Image LoadImage(string resource)
        {
            var bytes = Resources.Load<TextAsset>(resource);
            if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(bytes.bytes);
            var raw = t.GetPixels32();
            var img = new Ps2Image { w = t.width, h = t.height, px = new Color32[t.width * t.height] };
            for (int y = 0; y < img.h; y++) Array.Copy(raw, (img.h - 1 - y) * img.w, img.px, y * img.w, img.w);
            UnityEngine.Object.Destroy(t);
            return img;
        }

        static readonly Dictionary<string, Ps2Image> pictures = new Dictionary<string, Ps2Image>();

        /// <summary>A picture made by one of ps2cs/tools' generators (Resources/Ps2Art/NAME.png.bytes,
        /// not in the manifest), or null.</summary>
        public static Ps2Image Picture(string name)
        {
            if (!pictures.TryGetValue(name, out var img)) pictures[name] = img = LoadImage("Ps2Art/" + name + ".png");
            return img;
        }

        // ---- maps -------------------------------------------------------------------------

        /// <summary>The block sheet of a map's tileset and palette, or null. 512 x 2048: four
        /// 512 x 512 bands of 256 blocks (back layer, front layer, and the parts of each
        /// that cover sprites).</summary>
        public static Ps2Image Blocks(int map)
        {
            Ps2MapInfo info = Ps2.ps2_maps[map % Consts.PS2_MAP_COUNT];
            // animated tiles (asm: loc_118F4): a set is swapped in every 32 map frames from the load
            int set = -1;
            if (map == 0) set = (animTick >> 5) & 1;                              // Motavia's water
            else if (map == 0x13) set = new[] { 0, 1, 2, 1 }[(animTick >> 5) & 3];
            bool gen2On = Gen2;
            int key = (((info.tileset & 0x0F) * 256 + info.palette) * 8 + set + 1) * 2 + (gen2On ? 1 : 0);
            if (!blockSheets.TryGetValue(key, out var sheet))
            {
                string name = $"blocks_{info.tileset & 0x0F}_{info.palette}{(set >= 0 ? $"_a{set}" : "")}";
                // the Gen 2 mode: the blocks repainted with generation:2 art (ps2cs/tools/
                // gen_gen2_blocks.py, at twice the size), where that tileset has been done
                if (gen2On && Resources.Load<TextAsset>("Ps2Gen2/" + name + ".png") is TextAsset g2)
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    t.LoadImage(g2.bytes);
                    sheet = Half(t);
                    UnityEngine.Object.Destroy(t);
                }
                else sheet = LoadImage($"Ps2Art/{name}.png");
                blockSheets[key] = sheet;
            }
            return sheet;
        }

        static readonly Dictionary<int, Ps2Image> blockSheetsHi = new Dictionary<int, Ps2Image>();

        /// <summary>In the Gen 2 mode, a map's repainted block sheet at its full size (1024 x 4096:
        /// as Blocks, every block 64 x 64), or null. For the 3D mode's ground.</summary>
        public static Ps2Image BlocksHi(int map)
        {
            if (!Gen2) return null;
            Ps2MapInfo info = Ps2.ps2_maps[map % Consts.PS2_MAP_COUNT];
            int key = (info.tileset & 0x0F) * 256 + info.palette;
            if (!blockSheetsHi.TryGetValue(key, out var sheet))
                blockSheetsHi[key] = sheet = LoadImage($"Ps2Gen2/blocks_{info.tileset & 0x0F}_{info.palette}.png");
            return sheet != null && sheet.w == 1024 ? sheet : null;
        }

        static int animTick;

        /// <summary>Draws the part of the current map that the camera sees (the map wraps), from
        /// the engine's layouts. With `covering`, draws only what goes over the sprites.
        /// False if there is no art or no map loaded. With `still` (the automap), the strip planes that
        /// move on their own are left out and nothing about the scrolling is changed.</summary>
        public static bool DrawMap(Ps2Game g, Color32[] dst, int dw, int dh, int camX, int camY, bool covering, bool still = false)
        {
            if (g.gen2 != null) return Ps2Gen2Fields.Draw(g, dst, dw, dh, camX, camY, covering);   // gen2's own map
            Ps2Image sheet = Blocks(g.map);
            int mapW = g.camera_max_x, mapH = g.camera_max_y;
            if (sheet == null || mapW <= 0 || mapH <= 0) return false;
            int across = mapW >> 5;
            FullLayers(g.map, across * (mapH >> 5), out bool backFull, out bool frontFull);

            // A strip is one whole 512x256 hardware plane (16x8 blocks), drawn once at the map's
            // load and moved only by scrolling (asm: Map_LoadData, loc_8BBA, loc_8E00):
            //  - front strip (scroll_mode bit 15, the dungeons): plane A follows the camera, twice
            //    as fast when the map's flag bit 7 is set, starting from 0 at the load;
            //  - back strip (bit 14, Gaira and Noah): plane B stays put, or drifts by itself.
            bool frontStrip = !still && (g.scroll_mode & 0x8000) != 0, backStrip = !still && (g.scroll_mode & 0x4000) != 0;
            if (!still && (stripMap != g.map || stripReset)) { stripMap = g.map; stripReset = false; stripX0 = camX; stripY0 = camY; }
            int speed = (Ps2.ps2_maps[g.map % Consts.PS2_MAP_COUNT].flags & 0x80) != 0 ? 2 : 1;
            int fx0 = speed * (camX - stripX0), fy0 = speed * (camY - stripY0);
            if (frontStrip) frontFull = true;
            if (backStrip) backFull = true;

            var nothing = new Color32(0, 0, 0, 0);
            for (int sy = 0; sy < dh; sy++)
            {
                int wy = ((camY + sy) % mapH + mapH) % mapH;
                int fy = (fy0 + sy) & 255, by = (backY + sy) & 255;
                for (int sx = 0; sx < dw; sx++)
                {
                    int wx = ((camX + sx) % mapW + mapW) % mapW;
                    int k = (wy >> 5) * across + (wx >> 5);
                    if (k >= g.layout_bg.Length) continue;
                    // the front layer where it draws anything, else the back layer
                    Color32 c = nothing;
                    if (frontStrip)
                    {
                        int fx = (fx0 + sx) & 511;
                        c = BlockPixel(sheet, covering ? 3 : 1, g.layout_fg[(fy >> 5) * 16 + (fx >> 5)], fx & 31, fy & 31);
                    }
                    else if (frontFull) c = BlockPixel(sheet, covering ? 3 : 1, g.layout_fg[k], wx & 31, wy & 31);
                    if (c.a == 0 && backStrip)
                    {
                        int bx = (backX + sx) & 511;
                        c = BlockPixel(sheet, covering ? 2 : 0, g.layout_bg[(by >> 5) * 16 + (bx >> 5)], bx & 31, by & 31);
                    }
                    else if (c.a == 0 && backFull) c = BlockPixel(sheet, covering ? 2 : 0, g.layout_bg[k], wx & 31, wy & 31);
                    if (c.a != 0) dst[sy * dw + sx] = c;
                    else if (!covering && !backFull) dst[sy * dw + sx] = new Color32(0, 0, 0, 255);
                }
            }
            return true;
        }

        static int stripMap = -1, stripX0, stripY0, backX, backY;
        static bool stripReset;

        /// <summary>Call after every map load (Ps2Session.BeginMap): the original draws a strip
        /// plane afresh at each load, its scroll starting from 0.</summary>
        public static void MapLoaded() { stripReset = true; backX = backY = 0; animTick = 0; }

        /// <summary>Call once per map frame: a back strip that moves by itself (asm: the map main
        /// loop) - Noah's drifts 1 px down a frame, Gaira's 1 px up and left once the alarm goes.</summary>
        public static void MapFrame(Ps2Game g)
        {
            animTick++;
            if ((g.scroll_mode & 0x4000) == 0) return;
            if (g.map >= Ids.MAP_NOAH_GROUND_F) backY -= 1;
            else if (g.flags[Consts.FLAGS_EVENT + 0x2E] != 0) { backX += 1; backY += 1; }
        }

        static readonly Dictionary<int, int> layerSizes = new Dictionary<int, int>();
        static readonly byte[] unpacked = new byte[0x1800];

        /// <summary>Which of a map's layers cover all of it. The layer used for collision always
        /// does. In many dungeons the other is only a 128-block strip, a separate plane (overhead
        /// pipes and the like) that the original positions on its own; loading it leaves the
        /// previous map's blocks in the rest of the buffer, so it is not drawn.</summary>
        public static void FullLayers(int map, int blocks, out bool back, out bool front)
        {
            map %= Consts.PS2_MAP_COUNT;
            if (!layerSizes.TryGetValue(map, out int packed))
            {
                Ps2MapLayout l = Ps2.ps2_map_layouts[map];
                int bg = Ps2.ps2_decompress(Ps2.ps2_map_layout_data, (int)l.bg, unpacked, unpacked.Length);
                int fg = Ps2.ps2_decompress(Ps2.ps2_map_layout_data, (int)l.fg, unpacked, unpacked.Length);
                packed = bg << 16 | fg;
                layerSizes[map] = packed;
            }
            back = packed >> 16 >= blocks;
            front = (packed & 0xFFFF) >= blocks;
        }

        internal static Color32 BlockPixel(Ps2Image sheet, int band, int block, int x, int y) =>
            sheet.px[(band * 512 + (block >> 4) * 32 + y) * 512 + (block & 15) * 32 + x];

        /// <summary>A full 320x224 picture ("title", "gameover", "ending", "ending_0"...), or null.
        /// In the Gen 2 mode, the gen2 picture where there is one (at the Mega Drive size).</summary>
        public static Ps2Image Screen(string key)
        {
            Load();
            if (key != null && Gen2 && Gen2Picture(key) is Gen2Art art) return art.small;
            return key != null && screens.TryGetValue(key, out var img) ? img : null;
        }

        // ---- the Gen 2 graphics mode ------------------------------------------------------
        // Not in the original: the pictures of Phantasy Star generation:2 (Sega Ages 2500
        // Vol. 17) in place of the Mega Drive's, where assets/gen2/mapping.csv pairs them
        // (ps2cs/tools/gen_gen2_art.py -> Resources/Ps2Gen2, at twice the Mega Drive size).
        // The views draw the Mega Drive-sized copy into the screen and, once nothing is fading,
        // the full-size picture over it (Gen2Texture).

        /// <summary>The Gen 2 graphics mode (a title menu option, kept: PlayerPrefs "ps2.gen2b";
        /// off at first. Before 0.27 it was kept as "ps2.gen2": a new key, so everyone starts once
        /// in the original's graphics.)</summary>
        public static bool Gen2
        {
            get
            {
                if (gen2 < 0) gen2 = PlayerPrefs.GetInt("ps2.gen2b", 0);
                return gen2 != 0;
            }
            set
            {
                gen2 = value ? 1 : 0;
                PlayerPrefs.SetInt("ps2.gen2b", gen2);
                PlayerPrefs.Save();
            }
        }
        static int gen2 = -1;

        /// <summary>The 3D mode (not in the original; kept: PlayerPrefs "ps2.3d"), on its own switch
        /// beside the graphics (original or Gen 2): the maps Ps2World3D covers drawn as 3D scenes on
        /// the original's own maps, everything else in the graphics chosen.</summary>
        public static bool ThreeD
        {
            get
            {
                if (threeD < 0) threeD = PlayerPrefs.GetInt("ps2.3d", 0);
                return threeD != 0;
            }
            set
            {
                threeD = value ? 1 : 0;
                PlayerPrefs.SetInt("ps2.3d", threeD);
                PlayerPrefs.Save();
            }
        }
        static int threeD = -1;

        /// <summary>The music (not in the original's choice; kept: PlayerPrefs "ps2.music"): 0 Luke Jansen's
        /// remix (Ps2Music), 1 the original's Mega Drive music (Ps2MusicMd), 2 generation:2's (Ps2MusicG2).
        /// A track a set lacks plays from the remix.</summary>
        public static int Music
        {
            get
            {
                if (music < 0) music = Mathf.Clamp(PlayerPrefs.GetInt("ps2.music", 0), 0, 2);
                return music;
            }
            set
            {
                music = ((value % 3) + 3) % 3;
                PlayerPrefs.SetInt("ps2.music", music);
                PlayerPrefs.Save();
            }
        }
        static int music = -1;

        public static void NextMusic() => Music = Music + 1;

        public static string MusicName => Music == 1 ? "ORIGINAL" : Music == 2 ? "GEN 2" : "REMIX";

        /// <summary>The graphics option's next choice: original, Gen 2 (3D is its own switch).</summary>
        public static void NextGraphics() => Gen2 = !Gen2;

        public static string GraphicsName => Gen2 ? "GEN 2" : "ORIGINAL";

        sealed class Gen2Art { public Ps2Image small; public Texture2D full; }
        static readonly Dictionary<string, Gen2Art> gen2Art = new Dictionary<string, Gen2Art>();

        static Gen2Art Gen2Picture(string key)
        {
            if (gen2Art.TryGetValue(key, out var art)) return art;
            var bytes = Resources.Load<TextAsset>("Ps2Gen2/" + key + ".png");
            if (bytes != null)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                t.LoadImage(bytes.bytes);
                art = new Gen2Art { full = t, small = Half(t) };
            }
            gen2Art[key] = art;
            return art;
        }

        /// <summary>A Resources picture (PNG bytes) at half size, or null.</summary>
        public static Ps2Image HalfImage(string resource)
        {
            var bytes = Resources.Load<TextAsset>(resource);
            if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(bytes.bytes);
            var img = Half(t);
            UnityEngine.Object.Destroy(t);
            return img;
        }

        // ---- the title at high resolution (not in the original) ------------------------------------
        // Both titles enlarged by an image upscaler (ps2cs/tools/gen_title_hi.py, Resources/Ps2Hi),
        // drawn over the 320 x 224 picture; PUSH START BUTTON as a picture of its own over that.
        static readonly Dictionary<string, Texture2D> hiTextures = new Dictionary<string, Texture2D>();

        static Texture2D HiTexture(string name, FilterMode filter)
        {
            if (hiTextures.TryGetValue(name, out var t)) return t;
            var bytes = Resources.Load<TextAsset>("Ps2Hi/" + name);
            if (bytes != null)
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = filter };
                t.LoadImage(bytes.bytes, true);
            }
            hiTextures[name] = t;
            return t;
        }

        /// <summary>The high-resolution title for the title's picture key ("title_full", or its
        /// "_push" one), in the graphics mode on show; null for any other picture.</summary>
        public static Texture2D TitleHi(string key) =>
            key == "title_full" || key == "title_full_push" ? HiTexture((Gen2 ? "g2_" : "") + "title_full.jpg", FilterMode.Bilinear) : null;

        /// <summary>PUSH START BUTTON, to lay over the high-resolution title.</summary>
        public static Texture2D TitlePush() => HiTexture((Gen2 ? "g2_" : "") + "push.png", FilterMode.Bilinear);

        /// <summary>The Gen 2 mode's full-size picture for a key, or null (mode off, or none).</summary>
        public static Texture2D Gen2Texture(string key) =>
            key != null && Gen2 && Gen2Picture(key) is Gen2Art art ? art.full : null;

        /// <summary>A picture at half size, top row first: each pixel the average of the opaque
        /// ones of its 2x2, transparent when most of them are.</summary>
        static Ps2Image Half(Texture2D t)
        {
            var raw = t.GetPixels32();                 // bottom row first
            var img = new Ps2Image { w = t.width / 2, h = t.height / 2 };
            img.px = new Color32[img.w * img.h];
            for (int y = 0; y < img.h; y++)
                for (int x = 0; x < img.w; x++)
                {
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            var c = raw[(t.height - 1 - (y * 2 + dy)) * t.width + x * 2 + dx];
                            if (c.a < 128) continue;
                            r += c.r; g += c.g; b += c.b; n++;
                        }
                    img.px[y * img.w + x] = n >= 2 ? new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255) : new Color32(0, 0, 0, 0);
                }
            return img;
        }

        /// <summary>An enemy's battle picture (transparent around it), or null.</summary>
        public static Ps2Image Enemy(int id)
        {
            Load();
            return enemies.TryGetValue(id, out var img) ? img : null;
        }

        /// <summary>Draws a picture with its top-left corner at (left, top), skipping transparent pixels.</summary>
        public static void Draw(Ps2Image img, Color32[] dst, int dw, int dh, int left, int top)
        {
            for (int y = Math.Max(0, -top); y < img.h && top + y < dh; y++)
                for (int x = Math.Max(0, -left); x < img.w && left + x < dw; x++)
                {
                    var c = img.px[y * img.w + x];
                    if (c.a != 0) dst[(top + y) * dw + left + x] = c;
                }
        }

        /// <summary>The sheets map actors are drawn from (for ps2cs/tools/gen_tweens.py).</summary>
        public static List<string> MapSheetKeys()
        {
            var keys = new List<string> { "party" };
            for (int obj = 0; obj < 256; obj++)
            {
                var k = SheetFor(obj);
                if (k != null && !keys.Contains(k)) keys.Add(k);
            }
            return keys;
        }

        /// <summary>The sheet key an object is drawn from, or null.</summary>
        public static string SheetFor(int obj)
        {
            switch (obj)
            {
                case OBJ_MOTA_MAN: case OBJ_MOTA_MAN2: case OBJ_MOTA_MAN3: return "young_man";
                case OBJ_MOTA_WOMAN: case OBJ_MOTA_WOMAN2: return "young_woman";
                case OBJ_MOTA_OLD_MAN: case OBJ_MOTA_OLD_MAN2: return "old_man";
                case OBJ_MOTA_CHILD: case OBJ_MOTA_CHILD2: return "child";
                case OBJ_DEZOLIAN: return "dezolian";
                case OBJ_MOTAVIAN: return "motavian";
                case OBJ_MUSK_CAT: return "musk_cat";
                case OBJ_JET_SCOOTER: return "jet_scooter";
                case OBJ_EARTHMAN: return "earthman";
                case OBJ_DARUM: return "darum";
                case OBJ_TEIM: return "teim";
                case OBJ_DARUM_TEIM_EXPLOSION: case OBJ_EXPLOSION: return "explosion";
                case OBJ_ESPER: case OBJ_MOVING_ESPER: return "esper";
                case OBJ_CORPSE: return "corpse";
                case OBJ_LUTZ_CHAIR: return "lutz_chair";
                case OBJ_NEIFIRST: return "neifirst";
                case OBJ_LUTZ: return "lutz_seated";
                case OBJ_DEZO_TREASURE_CHEST: return "dezo_chest";
                case OBJ_MOTA_TREASURE_CHEST: return "mota_chest";
                case OBJ_DOOR: case OBJ_BREAKABLE_DOOR: return "door";
                case OBJ_POURING_WATER: return "pouring_water";
                default: return null;
            }
        }

        /// <summary>A sheet by its manifest key ("bparty_0", "ebody_12", "fx_t-foi"...), or null.</summary>
        public static Ps2Sheet Sheet(string key)
        {
            Load();
            return key != null && sheets.TryGetValue(key, out var s) ? s : null;
        }

        static readonly Dictionary<Ps2Sheet, (int x0, int y0, int x1, int y1)> inked = new Dictionary<Ps2Sheet, (int, int, int, int)>();

        /// <summary>Where the picture of an enemy's body sprite stands on the 320 x 224 screen: the
        /// middle of its feet and its size (what its frame inks), for the 3D enemies.</summary>
        public static bool BattleInk(BattleSprite sp, out float x, out float feet, out int w, out int h)
        {
            x = feet = 0; w = h = 0;
            var s = Sheet(sp.sheet);
            if (s == null || sp.frame < 0 || sp.frame >= s.frames) return false;
            int left, top;
            switch (sp.anchor)
            {
                case BattleAnchor.PartyOrigin: left = sp.x - 48; top = sp.y - 72; break;
                case BattleAnchor.TopLeft: left = sp.x; top = sp.y; break;
                case BattleAnchor.Feet: { var b = Inked(s); left = sp.x - (b.x0 + b.x1) / 2; top = sp.y - b.y1; break; }
                default: return false;
            }
            int cx = (sp.frame % s.cols) * s.cellW, cy = (sp.frame / s.cols) * s.cellH;
            int x0 = s.cellW, y0 = s.cellH, x1 = 0, y1 = 0;
            for (int yy = 0; yy < s.cellH; yy++)
                for (int xx = 0; xx < s.cellW; xx++)
                    if (s.img.px[(cy + yy) * s.img.w + cx + xx].a != 0)
                    {
                        if (xx < x0) x0 = xx; if (yy < y0) y0 = yy;
                        if (xx + 1 > x1) x1 = xx + 1; if (yy + 1 > y1) y1 = yy + 1;
                    }
            if (x1 <= x0 || y1 <= y0) return false;
            x = left + (x0 + x1) / 2f; feet = top + y1; w = x1 - x0; h = y1 - y0;
            return true;
        }

        /// <summary>What all of a sheet's frames draw, as one box within a cell.</summary>
        static (int x0, int y0, int x1, int y1) Inked(Ps2Sheet s)
        {
            if (inked.TryGetValue(s, out var box)) return box;
            int x0 = s.cellW, y0 = s.cellH, x1 = 0, y1 = 0;
            for (int cell = 0; cell < s.frames; cell++)
            {
                int cx = (cell % s.cols) * s.cellW, cy = (cell / s.cols) * s.cellH;
                for (int y = 0; y < s.cellH; y++)
                    for (int x = 0; x < s.cellW; x++)
                        if (s.img.px[(cy + y) * s.img.w + cx + x].a != 0)
                        {
                            if (x < x0) x0 = x; if (y < y0) y0 = y;
                            if (x + 1 > x1) x1 = x + 1; if (y + 1 > y1) y1 = y + 1;
                        }
            }
            return inked[s] = (x0, y0, x1, y1);
        }

        // ---- in-between frames ------------------------------------------------------------------
        // Made by ps2cs/tools/gen_tweens.py (RIFE v4.25) for every pair of frames that can follow
        // each other: Resources/Ps2Tween/index.txt lists, for a sheet's frames a -> b and step k
        // (1..7 of 8), where the picture is in tw_SHEET.png and where it goes, from the top-left
        // of frame a's cell. With them sprites change picture every 2 frames (30 a second).

        /// <summary>Draw in-between frames (off: only the original's frames). A title menu
        /// option; kept between runs (PlayerPrefs "ps2.smooth").</summary>
        /// <summary>Fill screen (a title menu option, kept: PlayerPrefs "ps2.fill2"): the game's
        /// picture stays the same size in the middle, and the rest of the screen shows more of the
        /// map, of the battle's room or of the scene's picture; the touch controls lie over it.
        /// On at first (off in the editor, for the checks). Before 0.31 kept as "ps2.fill", off at
        /// first on phones: a new key, so everyone starts once with it on.</summary>
        public static bool FillScreen
        {
            get
            {
                if (fill < 0) fill = PlayerPrefs.GetInt("ps2.fill2", Application.isEditor ? 0 : 1);
                return fill != 0;
            }
            set
            {
                fill = value ? 1 : 0;
                PlayerPrefs.SetInt("ps2.fill2", fill);
                PlayerPrefs.Save();
            }
        }

        static int fill = -1;

        /// <summary>Speed walk (a title menu option, kept: PlayerPrefs "ps2.walk"; off at first):
        /// on the map, while a direction is held, the game runs twice as fast.</summary>
        public static bool SpeedWalk
        {
            get
            {
                if (walk < 0) walk = PlayerPrefs.GetInt("ps2.walk", 0);
                return walk != 0;
            }
            set
            {
                walk = value ? 1 : 0;
                PlayerPrefs.SetInt("ps2.walk", walk);
                PlayerPrefs.Save();
            }
        }

        static int walk = -1;

        /// <summary>Explore mode (an option, kept: PlayerPrefs "ps2.explore"; off at first): no random
        /// battles (Ps2.explore_mode); the story's own fights still happen.</summary>
        public static bool Explore
        {
            get
            {
                if (explore < 0) explore = PlayerPrefs.GetInt("ps2.explore", 0);
                return explore != 0;
            }
            set
            {
                explore = value ? 1 : 0;
                PlayerPrefs.SetInt("ps2.explore", explore);
                PlayerPrefs.Save();
            }
        }

        static int explore = -1;

        /// <summary>Show the frames a second in a corner (an option, kept: PlayerPrefs "ps2.fps";
        /// off at first).</summary>
        public static bool ShowFps
        {
            get
            {
                if (fps < 0) fps = PlayerPrefs.GetInt("ps2.fps", 0);
                return fps != 0;
            }
            set
            {
                fps = value ? 1 : 0;
                PlayerPrefs.SetInt("ps2.fps", fps);
                PlayerPrefs.Save();
            }
        }

        static int fps = -1;

        /// <summary>Frames are being recorded (the test script's record): the game's clock then
        /// moves on exactly a frame's time (1/30 s) a picture, however long a picture takes.</summary>
        public static bool Recording;
        /// <summary>The time since the last picture, for the game and its 3D views.</summary>
        public static float Dt => Recording ? 1f / 30f : Time.unscaledDeltaTime;
        public static double Now;               // seconds of the game's own clock (Dt added each picture; recording too)

        public static bool Tweening
        {
            get
            {
                if (tweening < 0) tweening = PlayerPrefs.GetInt("ps2.smooth", 1);
                return tweening != 0;
            }
            set
            {
                tweening = value ? 1 : 0;
                PlayerPrefs.SetInt("ps2.smooth", tweening);
                PlayerPrefs.Save();
            }
        }
        static int tweening = -1;
        public const int TweenSteps = 8;

        struct TweenPiece { public int ax, ay, w, h, ox, oy; }
        static Dictionary<(string, int, int), TweenPiece[]> tweens;
        static readonly Dictionary<string, Ps2Image> tweenAtlases = new Dictionary<string, Ps2Image>();

        static void LoadTweens()
        {
            if (tweens != null) return;
            tweens = new Dictionary<(string, int, int), TweenPiece[]>();
            var index = Resources.Load<TextAsset>("Ps2Tween/index");
            if (index == null) return;
            foreach (var line in index.text.Split('\n'))
            {
                var f = line.Trim().Split(' ');
                if (f.Length < 10 || f[0].StartsWith("#")) continue;
                var key = (f[0], int.Parse(f[1]), int.Parse(f[2]));
                if (!tweens.TryGetValue(key, out var steps)) tweens[key] = steps = new TweenPiece[TweenSteps];
                int k = int.Parse(f[3]);
                if (k <= 0 || k >= TweenSteps) continue;
                steps[k] = new TweenPiece
                {
                    ax = int.Parse(f[4]), ay = int.Parse(f[5]), w = int.Parse(f[6]), h = int.Parse(f[7]),
                    ox = int.Parse(f[8]), oy = int.Parse(f[9]),
                };
            }
        }

        /// <summary>True if there are in-between frames from cell a to cell b of the sheet.</summary>
        public static bool HasTween(string sheet, int a, int b)
        {
            if (!Tweening || sheet == null || a == b) return false;
            LoadTweens();
            return tweens.ContainsKey((sheet, a, b));
        }

        /// <summary>Draws step k (1..7) of the way from cell a to cell b, frame a's cell having
        /// its top-left at (left, top). False if there is no such picture.</summary>
        static bool DrawTween(string sheet, int a, int b, int k, Color32[] dst, int dw, int dh, int left, int top)
        {
            if (k <= 0 || k >= TweenSteps || !HasTween(sheet, a, b)) return false;
            var p = tweens[(sheet, a, b)][k];
            if (p.w <= 0) return false;
            if (!tweenAtlases.TryGetValue(sheet, out var atlas)) tweenAtlases[sheet] = atlas = LoadImage("Ps2Tween/tw_" + sheet + ".png");
            if (atlas == null) return false;
            for (int y = 0; y < p.h; y++)
            {
                int dy = top + p.oy + y;
                if (dy < 0 || dy >= dh) continue;
                int src = (p.ay + y) * atlas.w + p.ax;
                for (int x = 0; x < p.w; x++)
                {
                    int dx = left + p.ox + x;
                    if (dx < 0 || dx >= dw) continue;
                    var c = atlas.px[src + x];
                    if (c.a != 0) dst[dy * dw + dx] = c;
                }
            }
            return true;
        }

        /// <summary>Where a battle sprite's cell goes: the top-left corner on the screen.</summary>
        public static bool BattlePlace(BattleSprite sp, out int left, out int top)
        {
            left = top = 0;
            var s = Sheet(sp.sheet);
            if (s == null || sp.frame < 0 || sp.frame >= s.frames) return false;
            switch (sp.anchor)
            {
                case BattleAnchor.PartyOrigin: left = sp.x - 48; top = sp.y - 72; break;
                case BattleAnchor.TopLeft: left = sp.x; top = sp.y; break;
                case BattleAnchor.Feet:
                {
                    var b = Inked(s);
                    left = sp.x - (b.x0 + b.x1) / 2; top = sp.y - b.y1;
                    break;
                }
                default: left = sp.x - s.cellW / 2; top = sp.y - s.cellH / 2; break;
            }
            return true;
        }

        /// <summary>Draws a battle sprite (see Ps2BattleView): party frames by their origin (48, 72
        /// in the cell), enemy bodies standing on their feet, effects by their middle. On its way
        /// to another frame (tween > 0) the in-between picture is drawn instead.</summary>
        public static void DrawBattleSprite(BattleSprite sp, Color32[] dst, int dw, int dh)
        {
            var s = Sheet(sp.sheet);
            if (s == null || sp.frame < 0 || sp.frame >= s.frames) return;
            int left, top;
            if (sp.tween > 0 && BattlePlace(sp, out left, out top) && DrawTween(sp.sheet, sp.frame, sp.next, sp.tween, dst, dw, dh, left, top))
                return;
            switch (sp.anchor)
            {
                case BattleAnchor.PartyOrigin: left = sp.x - 48; top = sp.y - 72; break;
                case BattleAnchor.TopLeft: left = sp.x; top = sp.y; break;
                case BattleAnchor.Feet:
                {
                    var b = Inked(s);
                    left = sp.x - (b.x0 + b.x1) / 2; top = sp.y - b.y1;
                    break;
                }
                default: left = sp.x - s.cellW / 2; top = sp.y - s.cellH / 2; break;
            }
            int cx = (sp.frame % s.cols) * s.cellW, cy = (sp.frame / s.cols) * s.cellH;
            for (int y = 0; y < s.cellH; y++)
            {
                int dy = top + y;
                if (dy < 0 || dy >= dh) continue;
                int src = (cy + y) * s.img.w + cx;
                for (int x = 0; x < s.cellW; x++)
                {
                    int dx = left + x;
                    if (dx < 0 || dx >= dw) continue;
                    var c = s.img.px[src + x];
                    if (c.a != 0) dst[dy * dw + dx] = c;
                }
            }
        }

        /// <summary>The sheet and cell for an actor. `character` is the party member for party
        /// slots (ignored otherwise); `frame` is the engine's mapping frame.</summary>
        public static bool Sprite(int obj, int character, int frame, out Ps2Sheet sheet, out int cell)
        {
            Load();
            cell = 0;
            if (obj == OBJ_MAP_CHARACTER || obj == OBJ_FOLLOWING_CHARACTER)
            {
                if (!sheets.TryGetValue("party", out sheet)) return false;
                // the party sheet's columns are down, up, left, right (3 each); frames are up, down, left, right
                int f = frame % 12;
                int col = f < 3 ? f + 3 : f < 6 ? f - 3 : f;
                cell = (character & 7) * 12 + col;
                return true;
            }
            string key = SheetFor(obj);
            if (key == null || !sheets.TryGetValue(key, out sheet)) { sheet = null; return false; }
            cell = sheet.frames > 0 ? frame % sheet.frames : 0;
            return true;
        }

        /// <summary>Where a map figure's picture ends below its place: the original's sprite mappings
        /// end at the object's y (asm: loc_12B58, Map_MotaYoungMan ... the people, chests, doors: their
        /// pieces from -32 or -24 to 0), the musk cat's 9 above it (loc_5A394), the jet scooter and the
        /// pouring water centred on it (16 below). (Drawn 8 lower before: the feet of anyone walking
        /// behind a building showed under its front.)</summary>
        internal static int SpriteBottom(string key) =>
            key == "musk_cat" ? -9 : key == "jet_scooter" || key == "pouring_water" ? 16 : 0;

        /// <summary>Draws a cell with its bottom centre where the original's sprite ends (SpriteBottom
        /// below the engine's screen position, the middle of the actor's 16x16 tile).</summary>
        public static void Blit(Ps2Sheet s, int cell, Color32[] dst, int dw, int dh, int sx, int sy) =>
            Blit(s, cell, -1, 0, dst, dw, dh, sx, sy);

        /// <summary>As Blit, or step k (1..7) of the way from `cell` to `next`.</summary>
        public static void Blit(Ps2Sheet s, int cell, int next, int k, Color32[] dst, int dw, int dh, int sx, int sy)
        {
            int cx = (cell % s.cols) * s.cellW, cy = (cell / s.cols) * s.cellH;
            int left = sx - s.cellW / 2, top = sy + SpriteBottom(s.key) - (s.cellH - s.padBottom);
            if (k > 0 && DrawTween(s.key, cell, next, k, dst, dw, dh, left, top)) return;
            for (int y = 0; y < s.cellH; y++)
            {
                int dy = top + y;
                if (dy < 0 || dy >= dh) continue;
                int src = (cy + y) * s.img.w + cx;
                for (int x = 0; x < s.cellW; x++)
                {
                    int dx = left + x;
                    if (dx < 0 || dx >= dw) continue;
                    var c = s.img.px[src + x];
                    if (c.a != 0) dst[dy * dw + dx] = c;
                }
            }
        }
    }
}
