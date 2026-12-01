// Ps2ArtImport.cs - turns the repo's art PNGs (../assets) into game-ready art: sprite
// sheets and pictures at 1x, sheet backgrounds made transparent,
// stored as PNG bytes under Assets/PhantasyStar2/Resources/Ps2Art/ with a manifest.
//
// Menu: PS2 > Import Art. Batch: -executeMethod PhantasyStar2.EditorTools.Ps2ArtImport.Run
//
// The source sheets were drawn by tools/objects.py and tools/walk.py: frames in equal
// cells, 12 per row, 4 px of padding (at 1x) around a box shared by all frames, then
// scaled up 4x. The maps' block sheets are made separately, by
// ps2cs/tools/gen_map_art.py.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2ArtImport
    {
        const string OutDir = "Assets/PhantasyStar2/Resources/Ps2Art";
        static readonly Color32 SheetBg = new Color32(200, 200, 210, 255);

        // sprite sheet key -> file under assets/map_npcs_and_objects (drawn at 4x, frames in mapping order)
        static readonly (string key, string file)[] Sheets =
        {
            ("young_man", "m_people/m-people-young-man"),
            ("young_woman", "m_people/m-people-young-woman"),
            ("old_man", "m_people/m-people-old-man"),
            ("child", "m_people/m-people-child"),
            ("motavian", "m_people/m-people-atomvian"),
            ("dezolian", "d_people/d-people-d"),
            ("musk_cat", "creatures/c-musk-cat"),
            ("darum", "creatures/c-darum"),
            ("teim", "creatures/c-teim"),
            ("explosion", "effects/e-explosion"),
            ("esper", "story/s-esper-walking"),
            ("lutz_seated", "story/s-l-seated"),
            ("lutz_chair", "story/s-l-chair"),
            ("neifirst", "story/s-n-first"),
            ("corpse", "story/s-corpse"),
            ("earthman", "story/s-earthman"),
            ("dezo_chest", "objects/o-d-treasure-chest"),
            ("mota_chest", "objects/o-m-treasure-chest"),
            ("door", "objects/o-door"),
            ("pouring_water", "objects/o-pouring-water"),
            ("jet_scooter", "vehicles/v-jet-scooter"),
        };

        // full-screen pictures: key -> file under assets/screens (320x224, drawn at 3x)
        static readonly (string key, string file)[] Screens =
        {
            ("battle", "backgrounds/b-battle-background"),
            ("lutz", "cutscenes/c-l"),
            ("tyler", "cutscenes/c-t-spaceship-1"),
            ("title", "title/t-background-only"),
            ("title_full", "title/t-title"),            // the whole title (ps2cs/tools/gen_title.py)
            ("title_full_push", "title/t-title-push"),  // ... with PUSH START BUTTON
            ("gameover", "title/t-game-over-background"),
            ("ending", "ending/e-background"),
            ("ending_0", "ending/e-r"),     // by character id: Rolf
            ("ending_2", "ending/e-r-2"),   // Rudo
            ("ending_3", "ending/e-a-2"),   // Amy
            ("ending_4", "ending/e-h"),     // Hugh
            ("ending_5", "ending/e-a"),     // Anna
            ("ending_6", "ending/e-k"),     // Kain
            ("ending_7", "ending/e-s"),     // Shir
        };

        // 80x80 portraits (drawn at 3x). portrait_N: the number a building passes to its scene,
        // matched from the doors in the map data and the file names; face_N: party member N.
        static readonly (string key, string file)[] Portraits =
        {
            ("portrait_8", "n/n-librarian-portrait"),
            ("portrait_9", "n/n-m-save-employee-portrait"),
            ("portrait_10", "n/n-m-doctor-portrait"),
            ("portrait_11", "n/n-clone-lab-grandma-portrait"),
            ("portrait_12", "n/n-m-item-seller-portrait"),
            ("portrait_13", "n/n-m-weapon-seller-portrait"),
            ("portrait_14", "n/n-m-armor-seller-portrait"),
            ("portrait_15", "n/n-u-portrait"),                       // the musician
            ("portrait_16", "n/n-d-1-save-armor-item-portrait"),
            ("portrait_17", "n/n-d-2-doctor-weapon-portrait"),
            ("portrait_18", "n/n-d-3-item-armor-portrait"),
            ("portrait_19", "n/n-d-4-teleport-item-weapon-portrait"),
            ("portrait_20", "n/n-item-keeper-portrait"),
            ("portrait_21", "places/p-central-tower-outside-portrait"),
            ("portrait_23", "n/n-governor-portrait"),
            ("portrait_24", "places/p-central-tower-roof-spaceship-portrait"),
            ("portrait_30", "n/n-m-teleport-employee-portrait"),
            ("face_0", "party/p-r-portrait-2"),      // Rolf
            ("face_1", "party/p-n-portrait"),        // Nei
            ("face_2", "party/p-r-portrait"),        // Rudo
            ("face_3", "party/p-a-portrait-2"),      // Amy
            ("face_4", "party/p-h-portrait"),        // Hugh
            ("face_5", "party/p-a-portrait"),        // Anna
            ("face_6", "party/p-k-portrait"),        // Kain
            ("face_7", "party/p-s-portrait"),        // Shir
        };

        // enemies whose picture file is not simply named after them: id -> file name
        static readonly Dictionary<int, string> EnemyFiles = new Dictionary<int, string>
        {
            { 40, "a-unnamed-s" }, { 41, "a-unnamed-k" }, { 42, "a-unnamed-h" },
            { 55, "a-unnamed-s2" }, { 56, "a-unnamed-s3" }, { 57, "a-unnamed-s4" },
            { 97, "d-owl-ozed-owl" }, { 124, "n-n-first" }, { 125, "d-force-dark-force" }, { 126, "m-brain-mother-brain" },
        };

        static string Letters(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) b.Append(c);
            return b.ToString();
        }

        /// <summary>The picture of each enemy: its sheet's first frame, trimmed.</summary>
        static void ImportEnemies(string assets, StringBuilder manifest)
        {
            var files = new List<string>();
            foreach (var f in Directory.GetFiles(Path.Combine(assets, "enemies"), "*.png", SearchOption.AllDirectories))
                if (!Path.GetFileNameWithoutExtension(f).EndsWith("effects")) files.Add(f);
            for (int id = 1; id < Ids.PS2_ENEMY_COUNT; id++)
            {
                string found = null;
                if (EnemyFiles.TryGetValue(id, out var fixedName))
                    found = files.Find(f => Path.GetFileNameWithoutExtension(f) == fixedName);
                else
                {
                    // the file whose name ends with the enemy's, the shortest such name
                    string want = Letters(Ps2.ps2_enemies[id].name);
                    foreach (var f in files)
                    {
                        string have = Letters(Path.GetFileNameWithoutExtension(f));
                        if (want.Length > 0 && have.EndsWith(want) &&
                            (found == null || have.Length < Letters(Path.GetFileNameWithoutExtension(found)).Length)) found = f;
                    }
                }
                if (found == null) { Debug.LogWarning($"[ps2 art] enemy {id} {Ps2.ps2_enemies[id].name}: no picture"); continue; }
                var src = Load(found);
                if (!FindGrid(src, 3, 8, out int cols, out int rows, out _))
                {
                    Debug.LogWarning($"[ps2 art] enemy {id}: no frame grid in {Path.GetFileName(found)}");
                    continue;
                }
                var sheet = Downsample(src, 3, SheetBg);
                var img = Trim(sheet, sheet.w / cols, sheet.h / rows);
                string name = $"enemy_{id}";
                Save(img, name);
                manifest.Append($"enemy {id} {name} 1 1 {img.w} {img.h} 1 0\n");
            }
        }

        // the party seen from behind in battle (tools/battle.py: 96x96 cells, origin at 48,72), by character id
        static readonly string[] BattleParty =
        {
            "b-sprites-r-battle-2", "b-sprites-n-battle", "b-sprites-r-battle", "b-sprites-a-battle",
            "b-sprites-h-battle", "b-sprites-a-battle-2", "b-sprites-k-battle", "b-sprites-s-battle",
        };

        /// <summary>Battle animation sheets: the party's battle sprites ("bparty_N"), each enemy's
        /// body frames ("ebody_ID") and its effect frames ("efx_ID"), and the weapon and technique
        /// effects ("fx_NAME"). Frames are cells in order, as the tools laid them out.</summary>
        static void ImportBattle(string assets, StringBuilder manifest)
        {
            for (int ch = 0; ch < BattleParty.Length; ch++)
            {
                var src = Load(Path.Combine(assets, "party", "battle_sprites", BattleParty[ch] + ".png"));
                var img = Downsample(src, 3, SheetBg);
                string key = "bparty_" + ch;
                Save(img, key);
                manifest.Append($"sheet {key} {key} {img.w / 96} 1 96 96 {img.w / 96} 0\n");
            }

            var bodies = new List<string>();
            foreach (var f in Directory.GetFiles(Path.Combine(assets, "enemies"), "*.png", SearchOption.AllDirectories))
                if (!Path.GetFileNameWithoutExtension(f).EndsWith("effects")) bodies.Add(f);
            for (int id = 1; id < Ids.PS2_ENEMY_COUNT; id++)
            {
                string body = EnemyFile(bodies, id);
                if (body == null) continue;
                AddSheet(manifest, Load(body), 3, 8, "ebody_" + id);
                // its effects: "<name>-effects", else the family's "<letter>-effects"
                string dir = Path.GetDirectoryName(body), name = Path.GetFileNameWithoutExtension(body);
                string fx = Path.Combine(dir, name + "-effects.png");
                if (!File.Exists(fx)) fx = Path.Combine(dir, Path.GetFileName(dir) + "-effects.png");
                // else the name cut short at a dash ("m-brain-mother-brain" -> "m-brain-effects")
                for (int cut = name.LastIndexOf('-'); !File.Exists(fx) && cut > 0; cut = name.LastIndexOf('-', cut - 1))
                    fx = Path.Combine(dir, name.Substring(0, cut) + "-effects.png");
                if (File.Exists(fx)) AddSheet(manifest, Load(fx), 3, 8, "efx_" + id);
            }

            foreach (var f in Directory.GetFiles(Path.Combine(assets, "battle_effects"), "*.png", SearchOption.AllDirectories))
                AddSheet(manifest, Load(f), 3, 8, "fx_" + Path.GetFileNameWithoutExtension(f));
        }

        static void AddSheet(StringBuilder manifest, Img src, int scale, int perRow, string key)
        {
            if (!FindGrid(src, scale, perRow, out int cols, out int rows, out int frames))
            {
                Debug.LogWarning($"[ps2 art] {key}: no frame grid ({src.w}x{src.h})");
                return;
            }
            var img = Downsample(src, scale, SheetBg);
            Save(img, key);
            manifest.Append($"sheet {key} {key} {cols} {rows} {img.w / cols} {img.h / rows} {frames} 0\n");
        }

        static string EnemyFile(List<string> files, int id)
        {
            if (EnemyFiles.TryGetValue(id, out var fixedName))
                return files.Find(f => Path.GetFileNameWithoutExtension(f) == fixedName);
            string found = null, want = Letters(Ps2.ps2_enemies[id].name);
            foreach (var f in files)
            {
                string have = Letters(Path.GetFileNameWithoutExtension(f));
                if (want.Length > 0 && have.EndsWith(want) &&
                    (found == null || have.Length < Letters(Path.GetFileNameWithoutExtension(found)).Length)) found = f;
            }
            return found;
        }

        /// <summary>The top-left cell, cut down to what is drawn in it.</summary>
        static Img Trim(Img s, int cellW, int cellH)
        {
            int x0 = cellW, y0 = cellH, x1 = 0, y1 = 0;
            for (int y = 0; y < cellH; y++)
                for (int x = 0; x < cellW; x++)
                    if (s.px[y * s.w + x].a != 0)
                    {
                        x0 = Math.Min(x0, x); y0 = Math.Min(y0, y);
                        x1 = Math.Max(x1, x + 1); y1 = Math.Max(y1, y + 1);
                    }
            var o = new Img { w = Math.Max(1, x1 - x0), h = Math.Max(1, y1 - y0) };
            o.px = new Color32[o.w * o.h];
            for (int y = 0; y < y1 - y0; y++) Array.Copy(s.px, (y0 + y) * s.w + x0, o.px, y * o.w, o.w);
            return o;
        }

        [MenuItem("PS2/Import Art")]
        public static void Run()
        {
            string assets = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "assets"));
            if (!Directory.Exists(assets)) { Debug.LogError("[ps2 art] not found: " + assets); return; }
            Directory.CreateDirectory(OutDir);
            var manifest = new StringBuilder();
            manifest.Append("# kind key file cols rows cellW cellH frames padBottom (generated by Ps2ArtImport)\n");

            {
                var src = Load(Path.Combine(assets, "party", "walking_sprites", "w-sprites-party-walking-all-directions.png"));
                var img = Downsample(src, 4, SheetBg);
                Save(img, "party");
                manifest.Append($"sheet party party 12 8 {img.w / 12} {img.h / 8} 96 4\n");
                Debug.Log($"[ps2 art] party: {img.w}x{img.h}");
            }

            foreach (var (key, file) in Sheets)
            {
                var src = Load(Path.Combine(assets, "map_npcs_and_objects", file + ".png"));
                if (!FindGrid(src, 4, 12, out int cols, out int rows, out int frames))
                {
                    Debug.LogWarning($"[ps2 art] {key}: no frame grid found in {file} ({src.w}x{src.h}); skipped");
                    continue;
                }
                var img = Downsample(src, 4, SheetBg);
                string name = "sheet_" + key;
                Save(img, name);
                manifest.Append($"sheet {key} {name} {cols} {rows} {img.w / cols} {img.h / rows} {frames} 4\n");
                Debug.Log($"[ps2 art] {key}: {frames} frames, {cols}x{rows} cells of {img.w / cols}x{img.h / rows}");
            }

            foreach (var (key, file) in Screens)
            {
                var src = Load(Path.Combine(assets, "screens", file + ".png"));
                var img = Downsample(src, 3, null);
                string name = "screen_" + key;
                Save(img, name);
                manifest.Append($"screen {key} {name} 1 1 {img.w} {img.h} 1 0\n");
                Debug.Log($"[ps2 art] screen {key}: {img.w}x{img.h}");
            }

            foreach (var (key, file) in Portraits)
            {
                var img = Downsample(Load(Path.Combine(assets, "portraits", file + ".png")), 3, null);
                Save(img, key);
                manifest.Append($"screen {key} {key} 1 1 {img.w} {img.h} 1 0\n");
            }
            ImportEnemies(assets, manifest);
            ImportBattle(assets, manifest);

            File.WriteAllText(Path.Combine(OutDir, "manifest.txt"), manifest.ToString());
            AssetDatabase.Refresh();
            Debug.Log("[ps2 art] done");
        }

        // ---- images: top-down rows -------------------------------------------------------

        struct Img { public int w, h; public Color32[] px; }

        static Img Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            var raw = t.GetPixels32();                 // bottom-up
            var img = new Img { w = t.width, h = t.height, px = new Color32[t.width * t.height] };
            for (int y = 0; y < img.h; y++) Array.Copy(raw, (img.h - 1 - y) * img.w, img.px, y * img.w, img.w);
            UnityEngine.Object.DestroyImmediate(t);
            return img;
        }

        static readonly Color32 EffectBg = new Color32(40, 40, 60, 255);   // tools/effects.py's background

        static bool IsBg(Color32 c) => c.r == SheetBg.r && c.g == SheetBg.g && c.b == SheetBg.b ||
                                       c.r == EffectBg.r && c.g == EffectBg.g && c.b == EffectBg.b;

        /// <summary>Every `scale`-th pixel; `transparent` becomes alpha 0.</summary>
        static Img Downsample(Img s, int scale, Color32? transparent)
        {
            var o = new Img { w = s.w / scale, h = s.h / scale };
            o.px = new Color32[o.w * o.h];
            for (int y = 0; y < o.h; y++)
                for (int x = 0; x < o.w; x++)
                {
                    var c = s.px[(y * scale + scale / 2) * s.w + x * scale + scale / 2];
                    if (transparent.HasValue && IsBg(c)) c = new Color32(0, 0, 0, 0);
                    o.px[y * o.w + x] = c;
                }
            return o;
        }

        static void Save(Img img, string name)
        {
            var t = new Texture2D(img.w, img.h, TextureFormat.RGBA32, false);
            var raw = new Color32[img.px.Length];
            for (int y = 0; y < img.h; y++) Array.Copy(img.px, y * img.w, raw, (img.h - 1 - y) * img.w, img.w);
            t.SetPixels32(raw);
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png.bytes"), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
        }

        /// <summary>Finds the cell grid of a sheet: up to 12 columns, cells whose 4 px padding
        /// (at 1x) is background on every side, frames filling the cells in order.</summary>
        static bool FindGrid(Img s, int scale, int perRow, out int cols, out int rows, out int frames)
        {
            int pad = 4 * scale;
            for (cols = perRow; cols >= 1; cols--)
            {
                if (s.w % cols != 0 || (s.w / cols) % scale != 0 || s.w / cols <= 2 * pad) continue;
                for (rows = s.h / (2 * pad + scale); rows >= 1; rows--)
                {
                    if (s.h % rows != 0 || (s.h / rows) % scale != 0 || s.h / rows <= 2 * pad) continue;
                    if (rows > 1 && cols != perRow) continue;       // only full rows wrap
                    int cw = s.w / cols, ch = s.h / rows;
                    bool ok = true, ended = false;
                    frames = 0;
                    for (int r = 0; r < rows && ok; r++)
                        for (int c = 0; c < cols && ok; c++)
                        {
                            int x0 = c * cw, y0 = r * ch;
                            bool empty = true;
                            for (int y = 0; y < ch && ok; y++)
                                for (int x = 0; x < cw; x++)
                                {
                                    bool bg = IsBg(s.px[(y0 + y) * s.w + x0 + x]);
                                    bool inPad = x < pad || x >= cw - pad || y < pad || y >= ch - pad;
                                    if (!bg) { if (inPad) { ok = false; break; } empty = false; }
                                }
                            if (!ok) break;
                            if (empty) ended = true;
                            else if (ended) ok = false;               // a gap before a frame
                            else frames++;
                        }
                    if (ok && frames > 0) return true;
                }
            }
            cols = rows = frames = 0;
            return false;
        }
    }
}
