// Ps2World3DPixelLeaves.cs - with the original's graphics (not Gen 2), the 3D trees, bushes and
// snow pines wear leaves in the original's own pixel style (owner 0.134: "closer to the 2D tree"):
// a picture made of the tree block's own colours, one texel the size of one of the original's
// pixels, in little clusters lit from the top left as the original draws its leaves, with its
// fruit or flowers dotted in.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        /// <summary>The original's graphics are on: the leaves in its pixel style.</summary>
        bool pixelLeaves;
        const float PixelLeafScale = 0.5f;              // (pictures a unit: the 64 texel picture two blocks across, a texel one pixel)

        /// <summary>A block's leaf colours (the greens, darkest first) and its other colour among
        /// them (fruit, flowers, snow: a pixel not green with green round it), and how much of it.</summary>
        static (List<Color32> greens, Color32 accent, float share) LeafColours(int block, Func<int, int, int, int, Color32> Px)
        {
            bool Green(Color32 c) => c.a > 127 && c.g > c.r && c.g > c.b + 20;   // (not the snow's cyan or white)
            var count = new Dictionary<int, int>();
            var odd = new Dictionary<int, int>();
            int greenN = 0, oddN = 0;
            for (int y = 0; y < 64; y += 2)                    // (the pictures are at twice the original's size)
                for (int x = 0; x < 64; x += 2)
                {
                    var c = Px(1, block, x, y);
                    if (c.a < 128) continue;
                    int key = c.r << 16 | c.g << 8 | c.b;
                    if (Green(c)) { count[key] = count.TryGetValue(key, out int n) ? n + 1 : 1; greenN++; continue; }
                    int round = 0;
                    for (int dy = -2; dy <= 2; dy += 2)
                        for (int dx = -2; dx <= 2; dx += 2)
                            if ((dx | dy) != 0 && x + dx >= 0 && y + dy >= 0 && x + dx < 64 && y + dy < 64 && Green(Px(1, block, x + dx, y + dy))) round++;
                    if (round >= 4) { odd[key] = odd.TryGetValue(key, out int n) ? n + 1 : 1; oddN++; }
                }
            var greens = new List<(int key, int n)>();
            foreach (var kv in count) if (kv.Value * 40 >= greenN) greens.Add((kv.Key, kv.Value));   // (the main ones)
            if (greens.Count == 0) foreach (var kv in count) greens.Add((kv.Key, kv.Value));
            Color32 C(int k) => new Color32((byte)(k >> 16), (byte)(k >> 8), (byte)k, 255);
            float Lum(Color32 c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
            var list = greens.ConvertAll(q => C(q.key));
            list.Sort((a, b) => Lum(a).CompareTo(Lum(b)));
            if (list.Count == 0) list.Add(new Color32(36, 109, 36, 255));
            int best = -1, bestN = 0;
            foreach (var kv in odd) if (kv.Value > bestN) { best = kv.Key; bestN = kv.Value; }
            return (list, best < 0 ? list[list.Count - 1] : C(best), best < 0 ? 0 : oddN / (float)(greenN + oddN));
        }

        /// <summary>A 64 x 64 repeating leaf picture in a block's own colours.</summary>
        Texture2D PixelLeafPicture(int block, Func<int, int, int, int, Color32> Px)
        {
            var (greens, accent, share) = LeafColours(block, Px);
            var rnd = new System.Random(block * 131 + 7);
            const int N = 64;
            var px = new Color32[N * N];
            for (int i = 0; i < px.Length; i++) px[i] = greens[Math.Min(rnd.Next(3) == 0 ? 1 : 0, greens.Count - 1)];
            Color32 Shade(float level) => greens[Mathf.Clamp((int)(level * greens.Count), 0, greens.Count - 1)];
            int blobs = 420;
            for (int b = 0; b < blobs; b++)
            {
                int cx = rnd.Next(N), cy = rnd.Next(N);
                float r = 1.6f + 1.3f * (float)rnd.NextDouble();
                int ri = Mathf.CeilToInt(r);
                for (int dy = -ri; dy <= ri; dy++)
                    for (int dx = -ri; dx <= ri; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d > r) continue;
                        // (row 0 at the bottom: up is +dy; the light from the top left)
                        float lit = (-dx + dy) / (2 * r) + 0.5f;
                        float level = d > r - 0.8f ? 0.1f : 0.2f + 0.8f * lit + ((float)rnd.NextDouble() - 0.5f) * 0.45f;   // (dithered, as the original)
                        px[((cy + dy) & (N - 1)) * N + ((cx + dx) & (N - 1))] = Shade(level);
                    }
                // the fruit or flowers: dotted in where the original has them
                if (share > 0.01f && rnd.NextDouble() < share * 4)
                {
                    int ax = (cx + rnd.Next(-1, 2)) & (N - 1), ay = (cy + rnd.Next(-1, 2)) & (N - 1);
                    px[ay * N + ax] = accent;
                    if (rnd.NextDouble() < 0.5) px[ay * N + ((ax + 1) & (N - 1))] = accent;
                }
            }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, name = "pixel leaves " + block };
            t.SetPixels32(px);
            t.Apply(true, true);
            townOwned.Add(t);
            return t;
        }

        /// <summary>The leaf material in the pixel style for this block.</summary>
        Material PixelLeafMaterial(int block, Func<int, int, int, int, Color32> Px)
        {
            var m = new Material(leaf) { mainTexture = PixelLeafPicture(block, Px) };
            m.SetFloat("_Scale", PixelLeafScale);
            m.SetColor("_Color", new Color(PixelLeafTint, PixelLeafTint, PixelLeafTint, 1));
            townOwned.Add(m);
            return m;
        }
        public static float PixelLeafTint = 0.95f;     // (-ps2leaftint for checks: the shader brightens the leaves)
    }
}
