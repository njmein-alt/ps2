// Ps2Art.cs - the map art made by PS2 > Import Art (Resources/Ps2Art): town pictures
// and sprite sheets as plain pixel arrays (top row first), plus which sheet and cell
// draws an actor.
//
// What there is: the 9 towns as whole pictures (back and front layers already merged,
// so sprites always draw on top), the party, the townspeople and most map objects.
// Overworlds and dungeons have no picture: callers fall back to their own view.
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
        public int cols, rows, cellW, cellH, frames, padBottom;
    }

    public static class Ps2Art
    {
        static Dictionary<int, Ps2Image> towns;
        static Dictionary<string, Ps2Sheet> sheets;
        static Dictionary<string, Ps2Image> screens;
        static Dictionary<int, Ps2Image> enemies;

        static void Load()
        {
            if (sheets != null) return;
            towns = new Dictionary<int, Ps2Image>();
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
                if (f[0] == "town") towns[int.Parse(f[1])] = img;
                else if (f[0] == "screen") screens[f[1]] = img;
                else if (f[0] == "enemy") enemies[int.Parse(f[1])] = img;
                else sheets[f[1]] = new Ps2Sheet
                {
                    img = img, cols = int.Parse(f[3]), rows = int.Parse(f[4]), cellW = int.Parse(f[5]),
                    cellH = int.Parse(f[6]), frames = int.Parse(f[7]), padBottom = int.Parse(f[8]),
                };
            }
        }

        static Ps2Image LoadImage(string resource)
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

        /// <summary>The whole-map picture of a town (map pixels, 1:1), or null.</summary>
        public static Ps2Image Town(int map)
        {
            Load();
            return towns.TryGetValue(map, out var img) ? img : null;
        }

        /// <summary>A full 320x224 picture ("title", "gameover", "ending", "ending_0"...), or null.</summary>
        public static Ps2Image Screen(string key)
        {
            Load();
            return key != null && screens.TryGetValue(key, out var img) ? img : null;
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

        static string SheetFor(int obj)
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

        /// <summary>Draws a cell with its bottom centre on the tile under (sx, sy): the
        /// engine's screen position is the middle of the actor's 16x16 tile.</summary>
        public static void Blit(Ps2Sheet s, int cell, Color32[] dst, int dw, int dh, int sx, int sy)
        {
            int cx = (cell % s.cols) * s.cellW, cy = (cell / s.cols) * s.cellH;
            int left = sx - s.cellW / 2, top = sy + 8 - (s.cellH - s.padBottom);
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
