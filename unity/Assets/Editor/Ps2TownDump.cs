// Ps2TownDump.cs - saves a map's whole picture (original graphics) and its block numbers, for
// working out where the 3D mode's buildings stand (not part of the game).
//
//   Unity -batchmode -quit -projectPath unity -executeMethod PhantasyStar2.EditorTools.Ps2TownDump.Batch
//         -ps2out <folder> -ps2maps "4;5;6"
//
// For each map: map_NN.png (the picture, roofs included), map_NN_back.png (without what covers
// the sprites), map_NN_front.png (the front layer's blocks alone, see-through) and map_NN.txt (size, then the back and front block numbers, a row a line).
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2TownDump
    {
        public static void Batch()
        {
            string[] a = Environment.GetCommandLineArgs();
            string dir = "TownDump", maps = "4";
            for (int i = 0; i + 1 < a.Length; i++)
            {
                if (a[i] == "-ps2out") dir = a[i + 1];
                if (a[i] == "-ps2maps") maps = a[i + 1];
            }
            Directory.CreateDirectory(dir);
            Ps2Art.Gen2 = false;
            foreach (var m in maps.Split(';'))
            {
                int map = int.Parse(m);
                using (var s = new Ps2Session(1))
                {
                    var g = s.Game;
                    g.map = (ushort)map; g.map_y = 0x100; g.map_x = 0x100;
                    g.game_mode = (byte)Ids.GAMEMODE_MAP;
                    s.BeginMap();
                    Ps2Art.MapLoaded();
                    int w = g.camera_max_x, h = g.camera_max_y;
                    if (w <= 0 || h <= 0) { Debug.Log($"[ps2 dump] map {map}: no size"); continue; }
                    var px = new Color32[w * h];
                    Ps2Art.DrawMap(g, px, w, h, 0, 0, false);
                    Save(Path.Combine(dir, $"map_{map:D2}_back.png"), px, w, h);
                    Ps2Art.DrawMap(g, px, w, h, 0, 0, true);
                    Save(Path.Combine(dir, $"map_{map:D2}.png"), px, w, h);
                    var cover = new Color32[w * h];
                    Ps2Art.DrawMap(g, cover, w, h, 0, 0, true);
                    Save(Path.Combine(dir, $"map_{map:D2}_cover.png"), cover, w, h);
                    // the front layer's blocks alone, see-through where they are (for cutting a thing out of its ground)
                    var sheet = Ps2Art.Blocks(map);
                    var blockPixel = typeof(Ps2Art).GetMethod("BlockPixel", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    if (sheet != null && blockPixel != null)
                    {
                        var front = new Color32[w * h];
                        for (int y = 0; y < h; y++)
                            for (int x = 0; x < w; x++)
                                front[y * w + x] = (Color32)blockPixel.Invoke(null, new object[] { sheet, 1, (int)g.layout_fg[(y >> 5) * (w >> 5) + (x >> 5)], x & 31, y & 31 });
                        Save(Path.Combine(dir, $"map_{map:D2}_front.png"), front, w, h);
                    }
                    var t = new StringBuilder();
                    t.Append($"size {w} {h}\n");
                    int across = w >> 5, down = h >> 5;
                    foreach (var (name, layer) in new[] { ("bg", g.layout_bg), ("fg", g.layout_fg) })
                    {
                        t.Append(name).Append('\n');
                        for (int y = 0; y < down; y++)
                        {
                            for (int x = 0; x < across; x++) t.Append(layer[y * across + x].ToString("X2")).Append(' ');
                            t.Append('\n');
                        }
                    }
                    t.Append("solid\n");                        // 16 px squares the party cannot enter
                    for (int y = 0; y < h; y += 16)
                    {
                        for (int x = 0; x < w; x += 16) { byte c = Ps2.ps2_map_collision_at(g, y, x, g.collide_bg, out _, out uint bit); t.Append(((c >> (int)bit) & 1) != 0 ? '#' : '.'); }
                        t.Append('\n');
                    }
                    File.WriteAllText(Path.Combine(dir, $"map_{map:D2}.txt"), t.ToString());
                    Debug.Log($"[ps2 dump] map {map}: {w} x {h}");
                }
            }
        }

        static void Save(string file, Color32[] px, int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var flipped = new Color32[px.Length];
            for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
            t.SetPixels32(flipped);
            File.WriteAllBytes(file, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
        }
    }
}
