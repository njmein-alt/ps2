// The 3D mode's wall-block models (tripo/textures/wall_models): map blocks that show real objects
// stand as models, one a block, with the original graphics:
//   set 5 blocks 73 and 74   the big pipes, down and across the map (w_pipe<block>_<palette>, Blender)
//   set 1 blocks 17, 18, 24-27   Skure's hatch and grating plates (w_skure_<block>, Blender)
//   set 5 blocks 59-67       machinery: console bank, tanks, robot panel, twin units (Tripo, made in
//                            Blue Dam's teal; the other dungeons' colours by turning the hue)
//   set 6 blocks 24 and 27   Noah's statues, two a block (Tripo)
// tools/gen_wall_models.py and tools/gen_3d_models.cjs make the game's copies.
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        enum WallModelKind { None, Plate, Pipes, Machine, Panel, Statues }

        /// <summary>Wall-block models placed on the map built last (for the checks).</summary>
        public int WallModelCount { get; private set; }

        // each dungeon's machinery colour against Blue Dam's (palette 10), measured from the owner's
        // tiles (set 5 blocks 59-67): the hue turned by so many degrees, the colour's strength and
        // its brightness times (the models' teal is weaker than the tiles': the strength is against 0.75)
        static readonly Dictionary<int, (float turn, float strength, float bright)> machineColour = new Dictionary<int, (float, float, float)>
        {
            { 10, (0, 1f, 1f) }, { 11, (-136, 1.23f, 0.9f) }, { 12, (-75, 1.03f, 0.9f) }, { 13, (167, 0.97f, 1.2f) },
            { 14, (169, 0.6f, 0.9f) }, { 15, (48, 0.48f, 0.96f) }, { 51, (-78, 0.59f, 0.85f) }, { 52, (0, 0.04f, 0.85f) },
        };

        readonly Dictionary<string, bool> wallModelThere = new Dictionary<string, bool>();

        /// <summary>The model for block `blk` of sheet (set * 256 + palette), or null.</summary>
        string WallModel(int sheet, int blk, out WallModelKind kind)
        {
            kind = WallModelKind.None;
            if (sheet < 0) return null;
            int set = sheet >> 8, pal = sheet & 0xFF;
            string name = null;
            if (set == 1 && pal == 4 && (blk == 17 || blk == 18 || blk >= 24 && blk <= 27)) { name = "w_skure_" + blk; kind = WallModelKind.Plate; }
            else if (set == 5 && (blk == 73 || blk == 74)) { name = "w_pipe" + blk + "_" + pal; kind = WallModelKind.Pipes; }
            else if (set == 5 && blk >= 59 && blk <= 67 && machineColour.ContainsKey(pal))
            {
                name = blk <= 62 ? "w_console" : blk <= 64 ? "w_tanks" : blk == 65 ? "w_robot" : "w_units";
                kind = blk == 65 ? WallModelKind.Panel : WallModelKind.Machine;
            }
            else if (set == 6 && pal == 62 && (blk == 24 || blk == 27)) { name = blk == 24 ? "w_statue_gold" : "w_statue_red"; kind = WallModelKind.Statues; }
            if (name == null) return null;
            if (!wallModelThere.TryGetValue(name, out var there))
                wallModelThere[name] = there = Resources.Load<GameObject>("Ps23D/" + name) != null;
            if (!there) kind = WallModelKind.None;
            return there ? name : null;
        }

        /// <summary>The block shown at map block k that stands as a model (the front layer's where it
        /// has one, else the back's), or -1.</summary>
        int WallModelBlock(int sheet, int k, byte[] bg, byte[] fg, bool useFront, bool useBack)
        {
            if (sheet < 0) return -1;
            if (useFront && fg[k] != 0) return WallModel(sheet, fg[k], out _) != null ? fg[k] : -1;
            return useBack && WallModel(sheet, bg[k], out _) != null ? bg[k] : -1;
        }

        bool SolidBlock(Ps2Game g, int bx, int by, int across, int down)
        {
            if (bx < 0 || by < 0 || bx >= across || by >= down) return true;
            for (int q = 0; q < 4; q++)
            {
                byte c = Ps2.ps2_map_collision_at(g, by * 32 + (q >> 1) * 16, bx * 32 + (q & 1) * 16, g.collide_bg, out _, out uint bit);
                if (((c >> (int)bit) & 1) == 0) return false;
            }
            return true;
        }

        /// <summary>Stands the map's wall-block models on their blocks.</summary>
        void WallModels(Ps2Game g, int sheet, int across, int down, byte[] bg, byte[] fg, bool useFront, bool useBack)
        {
            WallModelCount = 0;
            if (sheet < 0 || g.gen2 != null) return;
            int pal = sheet & 0xFF;
            var mats = new Dictionary<string, Material>();          // the machinery in this dungeon's colour
            Material Coloured(string name)
            {
                if (mats.TryGetValue(name, out var m)) return m;
                var (_, mat) = Model(name);
                var (turn, strength, bright) = machineColour[pal];
                if (mat != null && (turn != 0 || strength != 1 || bright != 1))
                {
                    mat = new Material(mat);
                    float a = turn * Mathf.Deg2Rad;
                    mat.SetVector("_HueCS", new Vector4(Mathf.Cos(a), Mathf.Sin(a), strength, bright));
                    townOwned.Add(mat);
                }
                return mats[name] = mat;
            }
            var counts = new SortedDictionary<int, int>();
            var first = new Dictionary<int, string>();
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int k = by * across + bx;
                    int blk = WallModelBlock(sheet, k, bg, fg, useFront, useBack);
                    if (blk < 0) continue;
                    string name = WallModel(sheet, blk, out var kind);
                    var foot = At(bx * 32 + 16, by * 32 + 32);            // the middle of the block's south edge
                    bool solid = SolidBlock(g, bx, by, across, down);
                    bool northOpen = !SolidBlock(g, bx, by - 1, across, down);
                    GameObject h = null;
                    switch (kind)
                    {
                        case WallModelKind.Plate:
                        case WallModelKind.Pipes:
                            h = Place(name, town.transform, 180, 1f);      // (the model's X is the map's across, turned as glTFast imports it)
                            if (h != null) h.transform.position = foot;
                            break;
                        case WallModelKind.Machine:
                            h = Place(name, town.transform, MachineTurn, 1f);
                            if (h == null) break;
                            h.transform.position = foot;
                            // (as the raised walls: low where someone can stand just north of it)
                            Squash(h, solid && !northOpen ? WallTall : MachineLow);
                            foreach (var r in h.GetComponentsInChildren<Renderer>()) r.sharedMaterial = Coloured(name);
                            break;
                        case WallModelKind.Panel:
                        {   // a thin panel: lying on its wall block's top, its head to the north
                            h = Place(name, town.transform, MachineTurn, 1f);
                            if (h == null) break;
                            float top = solid ? (northOpen ? WallLow : WallTall) : 0;
                            // (turned onto its back its depth is under its foot: lifted by it)
                            h.transform.position = At(bx * 32 + 16, by * 32 + 32, top + Bounds(h).size.z);
                            h.transform.rotation = Quaternion.Euler(90, 0, 0);
                            foreach (var r in h.GetComponentsInChildren<Renderer>()) r.sharedMaterial = Coloured(name);
                            break;
                        }
                        case WallModelKind.Statues:
                            for (int i = 0; i < 2; i++)
                            {   // the block shows two, one behind the other
                                h = Place(name, town.transform, StatueTurn, StatueWide);
                                if (h != null) h.transform.position = At(bx * 32 + 16, by * 32 + 16 + i * 16);
                            }
                            break;
                    }
                    if (h == null) continue;
                    WallModelCount++;
                    counts[blk] = counts.TryGetValue(blk, out var n) ? n + 1 : 1;
                    if (!first.ContainsKey(blk)) first[blk] = $"{bx},{by}{(solid ? "" : " free")}";
                }
            if (WallModelCount > 0)
            {
                var list = new List<string>();
                foreach (var kv in counts) list.Add($"{kv.Key} x{kv.Value} first at {first[kv.Key]}");
                Debug.Log($"[ps2] 3D map {g.map}: {WallModelCount} wall-block models (block {string.Join(", ", list)})");
            }
        }

        const float MachineTurn = 180, StatueTurn = 180, StatueWide = 0.8f, MachineLow = 0.45f;

        /// <summary>Makes a placed model `high` units tall where it is taller (its width kept).</summary>
        static void Squash(GameObject holder, float high)
        {
            var b = Bounds(holder);
            if (b.size.y <= high) return;
            var s = holder.transform.localScale;
            holder.transform.localScale = new Vector3(s.x, s.y * high / b.size.y, s.z);
        }
    }
}
