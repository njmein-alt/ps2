// Ps2ColourMatch.cs - a model's texture recoloured to a picture's colours (the 3D fights with Gen 2
// graphics: the enemy models' "HD" textures and the heroes' were not Gen 2's own colours; owner
// 2026-12-11: "the textures should look like gen2 non 3d").
//
// The colours are moved as a whole, mean and spread together (the linear Monge-Kantorovich transfer:
// x' = mt + A (x - ms), A the 3 x 3 matrix taking the texture's colour spread to the picture's),
// so a green monster whose Gen 2 picture is maroon comes out maroon, its light and dark parts kept.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public static class Ps2ColourMatch
    {
        public static bool On = true;                 // (-ps2g2match 0: the textures as made, for checks)
        public static float Light = 1.15f;            // the picture's colours over this: a lit model is darker than its texture (-ps2g2light)
        public static float Strength = 1f;            // how far the spread is moved (1 fully)
        public static bool Heroes = false;            // the heroes too (-ps2g2heroes 1): no - a whole-model match turned Nei's pink hair mauve, Amy's dark red

        /// <summary>Part `uv` of `tex` read back at w x h (textures on the graphics card only too).</summary>
        public static Color32[] Read(Texture tex, Rect uv, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, rt, uv.size, uv.position);
            var was = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            UnityEngine.Object.Destroy(t);
            return px;
        }

        /// <summary>`tex` recoloured to the colours of the picture's pixels (`pic`, opaque ones only),
        /// as a new texture; null if either has too few colours to go by.</summary>
        public static Texture2D Match(Texture tex, Color32[] pic, string name)
        {
            if (!On || tex == null || pic == null) return null;
            var want = new List<Vector3>();
            foreach (var c in pic)
                if (c.a > 160 && c.r + c.g + c.b > 24) want.Add(new Vector3(c.r, c.g, c.b) / (255f * Light));
            var small = Read(tex, new Rect(0, 0, 1, 1), 256, 256);
            var have = new List<Vector3>();
            foreach (var c in small)
                if (c.r + c.g + c.b > 18) have.Add(new Vector3(c.r, c.g, c.b) / 255f);    // (not the texture's empty black)
            if (want.Count < 40 || have.Count < 400) return null;
            var (ms, cs) = Stats(have);
            var (mt, ct) = Stats(want);
            var a = Transfer(cs, ct);
            // (part way: the matrix and the mean moved `Strength` of the way)
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) a[i, j] = Mathf.Lerp(i == j ? 1 : 0, a[i, j], Strength);
            mt = Vector3.Lerp(ms, mt, Strength);

            int w = Mathf.Min(tex.width, 1024), h = Mathf.Min(tex.height, 1024);
            var px = Read(tex, new Rect(0, 0, 1, 1), w, h);
            for (int k = 0; k < px.Length; k++)
            {
                var c = px[k];
                var d = new Vector3(c.r / 255f - ms.x, c.g / 255f - ms.y, c.b / 255f - ms.z);
                float r = mt.x + a[0, 0] * d.x + a[0, 1] * d.y + a[0, 2] * d.z;
                float g = mt.y + a[1, 0] * d.x + a[1, 1] * d.y + a[1, 2] * d.z;
                float b = mt.z + a[2, 0] * d.x + a[2, 1] * d.y + a[2, 2] * d.z;
                px[k] = new Color32((byte)(Mathf.Clamp01(r) * 255), (byte)(Mathf.Clamp01(g) * 255), (byte)(Mathf.Clamp01(b) * 255), c.a);
            }
            var o = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = tex.wrapMode, filterMode = FilterMode.Bilinear, anisoLevel = 2 };
            o.SetPixels32(px);
            o.Apply(true, true);
            Debug.Log($"[ps2] 3D colours of {name} matched to Gen 2's picture: {ms} -> {mt}");
            return o;
        }

        static (Vector3, float[,]) Stats(List<Vector3> v)
        {
            var m = Vector3.zero;
            foreach (var x in v) m += x;
            m /= v.Count;
            var c = new float[3, 3];
            foreach (var x in v)
            {
                var d = x - m;
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) c[i, j] += d[i] * d[j];
            }
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) c[i, j] = c[i, j] / v.Count + (i == j ? 1e-5f : 0);
            return (m, c);
        }

        /// <summary>A = S^-1/2 (S^1/2 T S^1/2)^1/2 S^-1/2: takes spread S to spread T.</summary>
        static float[,] Transfer(float[,] s, float[,] t)
        {
            var sh = Power(s, 0.5f); var shi = Power(s, -0.5f);
            var mid = Power(Mul(Mul(sh, t), sh), 0.5f);
            return Mul(Mul(shi, mid), shi);
        }

        static float[,] Mul(float[,] a, float[,] b)
        {
            var c = new float[3, 3];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) c[i, j] += a[i, k] * b[k, j];
            return c;
        }

        /// <summary>A symmetric matrix to a power, through its eigenvalues (Jacobi turns).</summary>
        static float[,] Power(float[,] m, float p)
        {
            double[,] a = new double[3, 3], v = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) a[i, j] = (m[i, j] + m[j, i]) / 2;
            for (int sweep = 0; sweep < 30; sweep++)
                for (int pI = 0; pI < 2; pI++)
                    for (int q = pI + 1; q < 3; q++)
                    {
                        if (Math.Abs(a[pI, q]) < 1e-14) continue;
                        double th = (a[q, q] - a[pI, pI]) / (2 * a[pI, q]);
                        double tn = Math.Sign(th == 0 ? 1 : th) / (Math.Abs(th) + Math.Sqrt(th * th + 1));
                        double cs = 1 / Math.Sqrt(tn * tn + 1), sn = tn * cs;
                        for (int k = 0; k < 3; k++)
                        {   // a = J^T a J, v = v J
                            double akp = a[k, pI], akq = a[k, q];
                            a[k, pI] = cs * akp - sn * akq; a[k, q] = sn * akp + cs * akq;
                        }
                        for (int k = 0; k < 3; k++)
                        {
                            double apk = a[pI, k], aqk = a[q, k];
                            a[pI, k] = cs * apk - sn * aqk; a[q, k] = sn * apk + cs * aqk;
                        }
                        for (int k = 0; k < 3; k++)
                        {
                            double vkp = v[k, pI], vkq = v[k, q];
                            v[k, pI] = cs * vkp - sn * vkq; v[k, q] = sn * vkp + cs * vkq;
                        }
                    }
            var r = new float[3, 3];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    double s = 0;
                    for (int k = 0; k < 3; k++) s += v[i, k] * Math.Pow(Math.Max(a[k, k], 1e-8), p) * v[j, k];
                    r[i, j] = (float)s;
                }
            return r;
        }
    }
}
