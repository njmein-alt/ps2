// Ps2Gen2Fields.cs - the maps the Gen 2 graphics mode plays on generation:2's own version of
// (Core/Ps2.Gen2.cs): loads Resources/Ps2Gen2/field_NN.* (ps2cs/tools/gen_gen2_fields.py)
// and draws them.
//
//   Ps2.ps2_gen2_field = Ps2Gen2Fields.Provider;     // once, at start
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public static class Ps2Gen2Fields
    {
        static readonly Dictionary<int, Ps2Gen2Field> fields = new Dictionary<int, Ps2Gen2Field>();
        static readonly Dictionary<int, (Ps2Image back, Ps2Image top)> pictures = new Dictionary<int, (Ps2Image, Ps2Image)>();

        /// <summary>For the engine: the gen2 field of a map in the Gen 2 mode, else null.</summary>
        public static Ps2Gen2Field Provider(Ps2Game g, int key) =>
            Ps2Art.Gen2 && !(Ps2Art.ThreeD && Ps2World3D.Covers(key & 255)) ? For(key) : null;   // the 3D towns are the original's maps

        /// <summary>The files' name for a field: the map, and which of its gen2 floors after the first.</summary>
        static string Name(int key) => key < 256 ? $"{key:D2}" : $"{key & 255:D2}_{key >> 8}";

        /// <summary>The field of a map (key: the map + 256 * which of its gen2 floors).</summary>
        public static Ps2Gen2Field For(int key)
        {
            if (fields.TryGetValue(key, out var f)) return f;
            fields[key] = f = Load(key);
            return f;
        }

        static Ps2Gen2Field Load(int key)
        {
            string map = Name(key);
            var text = Resources.Load<TextAsset>($"Ps2Gen2/field_{map}");
            var maskBytes = Resources.Load<TextAsset>($"Ps2Gen2/field_{map}_mask.png");
            if (text == null || maskBytes == null) return null;
            var f = new Ps2Gen2Field { map = key & 255, key = key };
            var triggers = new List<Ps2Gen2Field.Box>();
            foreach (var raw in text.text.Split('\n'))
            {
                var p = raw.Trim().Split(' ');
                if (p.Length < 2) continue;
                int I(int k) => int.Parse(p[k]);
                switch (p[0])
                {
                    case "gen2": f.gen2 = I(1); f.w = I(2); f.h = I(3); break;
                    case "trigger": triggers.Add(new Ps2Gen2Field.Box { id = I(1), y = I(2), x = I(3), h = I(4), w = I(5) }); break;
                    case "door": f.doors[I(1)] = ((ushort)I(2), (ushort)I(3)); break;
                    case "exit": f.exits.Add(I(1)); break;
                    case "fall": f.falls.Add(I(1)); break;
                    case "floors": f.floors = I(1); break;
                    case "decor":
                        var need = new int[Math.Max(0, p.Length - 6)];
                        for (int k = 0; k < need.Length; k++) need[k] = I(6 + k);
                        f.decor.Add((p[1], I(2), I(3), I(4), I(5), need));
                        break;
                    case "link": f.links[I(1)] = (I(2), I(3), (ushort)I(4), (ushort)I(5)); break;
                    case "below": f.belowMap = I(1); f.belowSub = I(2); break;
                    case "event": f.events[I(1)] = (I(2), (ushort)I(3)); break;
                    case "shut": f.shuts.Add((I(1), new Ps2Gen2Field.Box { id = -1, y = I(2), x = I(3), h = I(4), w = I(5) })); break;
                    case "things": f.things = new List<(int, int, int, ushort, ushort)>(); break;
                    case "thing": f.things.Add((I(1), I(2), I(3), (ushort)I(4), (ushort)I(5))); break;
                    case "void": f.voidPits = I(1) != 0; break;
                    case "hole": f.holes[I(1)] = ((ushort)I(2), (ushort)I(3)); break;
                    case "gate": f.gates.Add((I(1), new Ps2Gen2Field.Box { id = -1, y = I(2), x = I(3), h = I(4), w = I(5) })); break;
                    case "step": f.steps[I(1)] = ((ushort)I(2), (ushort)I(3)); break;
                    case "md": f.mdh = I(1); f.mdw = I(2); break;
                    case "prism": f.prism.Add(((ushort)I(1), (ushort)I(2))); break;
                    case "anchor": f.anchors.Add(((ushort)I(1), (ushort)I(2), (ushort)I(3), (ushort)I(4))); break;
                    case "object": f.objects[I(1)] = ((ushort)I(2), (ushort)I(3)); break;
                }
            }
            f.triggers = triggers.ToArray();
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(maskBytes.bytes);
            var px = t.GetPixels32();                         // bottom row first
            f.solid = new bool[f.w * f.h];
            for (int y = 0; y < f.h && y < t.height; y++)
                for (int x = 0; x < f.w && x < t.width; x++)
                    f.solid[y * f.w + x] = px[(t.height - 1 - y) * t.width + x].r > 127;
            UnityEngine.Object.Destroy(t);
            // the jet scooter's sea (Motavia)
            var seaBytes = Resources.Load<TextAsset>($"Ps2Gen2/field_{map}_sea.png");
            if (seaBytes != null)
            {
                var st = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                st.LoadImage(seaBytes.bytes);
                var sp = st.GetPixels32();
                f.sea = new bool[f.w * f.h];
                for (int y = 0; y < f.h && y < st.height; y++)
                    for (int x = 0; x < f.w && x < st.width; x++)
                        f.sea[y * f.w + x] = sp[(st.height - 1 - y) * st.width + x].r > 127;
                UnityEngine.Object.Destroy(st);
            }
            return f;
        }

        // maps whose pictures stay loaded (a floor is up to 20 MB of texture, an overworld 88)
        const int Kept = 2;

        static (Ps2Image back, Ps2Image top) Pictures(int key)
        {
            if (pictures.TryGetValue(key, out var p)) return p;
            if (pictures.Count >= Kept) pictures.Clear();
            pictures[key] = p = (Ps2Art.HalfImage($"Ps2Gen2/field_{Name(key)}.png"), Ps2Art.HalfImage($"Ps2Gen2/field_{Name(key)}_top.png"));
            return p;
        }

        static readonly Dictionary<int, (Texture2D back, Texture2D top)> textures = new Dictionary<int, (Texture2D, Texture2D)>();

        /// <summary>The field's picture and top layer at gen2's own size (twice the engine's).</summary>
        public static bool FullSize(int key, out Texture2D back, out Texture2D top)
        {
            string map = Name(key);
            if (!textures.TryGetValue(key, out var p))
            {
                if (textures.Count >= Kept)
                {
                    foreach (var old in textures.Values)
                    {
                        if (old.back != null) UnityEngine.Object.Destroy(old.back);
                        if (old.top != null) UnityEngine.Object.Destroy(old.top);
                    }
                    textures.Clear();
                }
                textures[key] = p = (Texture($"Ps2Gen2/field_{map}.png"), Texture($"Ps2Gen2/field_{map}_top.png"));
            }
            back = p.back; top = p.top;
            return back != null;
        }

        static readonly Dictionary<string, Texture2D> people = new Dictionary<string, Texture2D>();

        /// <summary>gen2's sprites for a kind of townsperson (the original's sheet key), or null.</summary>
        public static Texture2D People(string key)
        {
            if (key == null) return null;
            if (!people.TryGetValue(key, out var t)) people[key] = t = Texture($"Ps2Gen2/people_{key}.png");
            return t;
        }

        static readonly Dictionary<string, Texture2D> decor = new Dictionary<string, Texture2D>();

        /// <summary>A picture drawn on a gen2 map (Ps2Gen2Field.decor), or null.</summary>
        public static Texture2D Decor(string name)
        {
            if (!decor.TryGetValue(name, out var t)) decor[name] = t = Texture($"Ps2Gen2/{name}.png");
            return t;
        }

        static Texture2D party;
        static bool partyLoaded;

        /// <summary>gen2's party walking sprites (ps2cs/tools/gen_gen2_sprites.py), or null.</summary>
        public static Texture2D Party()
        {
            if (!partyLoaded) { party = Texture("Ps2Gen2/party.png"); partyLoaded = true; }
            return party;
        }

        static Texture2D Texture(string resource)
        {
            var bytes = Resources.Load<TextAsset>(resource);
            if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.LoadImage(bytes.bytes);
            return t;
        }

        /// <summary>Draws the part of a gen2 field the camera sees (`covering`: only what goes
        /// over the characters). False if there is no picture.</summary>
        public static bool Draw(Ps2Game g, Color32[] dst, int dw, int dh, int camX, int camY, bool covering)
        {
            var (back, top) = Pictures(g.gen2.key);
            var img = covering ? top : back;
            if (img == null) return !covering && back != null;
            var black = new Color32(0, 0, 0, 255);
            for (int y = 0; y < dh; y++)
            {
                int sy = camY + y;
                for (int x = 0; x < dw; x++)
                {
                    int sx = camX + x;
                    bool inside = sy >= 0 && sx >= 0 && sy < img.h && sx < img.w;
                    if (covering)
                    {
                        if (!inside) continue;
                        var c = img.px[sy * img.w + sx];
                        if (c.a != 0) dst[y * dw + x] = c;
                    }
                    else dst[y * dw + x] = inside ? img.px[sy * img.w + sx] : black;
                }
            }
            return true;
        }
    }
}
