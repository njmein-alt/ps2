// Ps2World3D.cs - the 3D graphics mode (not in the original): a Motavia town as a 3D scene.
// The game underneath is the original's, unchanged (its map, steps and walls); this only draws it:
//   - the ground: the map's own blocks laid flat, without what stands on it;
//   - the buildings: the Tripo models (Resources/Ps23D/b_*.glb, tools/gen_3d_models.cjs), placed
//     by the map's building blocks;
//   - the party: the Tripo models (p_N.glb), walking;
//   - the bushes and trees: heaps of lumpy balls made here (BushMesh, TreeMesh), leaves from
//     tools/gen_3d_bush.py; the town walls stood up (Walls);
//   - the townspeople: their original sprites scaled up and made round (PersonAt);
//   - everything else (animals, chests): flat cut-outs facing the camera.
// One unit is one 32 px block; the map's x goes along X, its y along -Z.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        public const int Layer = 30;
        // (owner 0.124: the default view should show what the 2D one does - steeper, and the ground's
        // area on screen the 2D view's; it was 42 degrees, more ground top to bottom than 2D)
        public static float Pitch = 55f;               // (-ps2pitch for checks: a low angle shows heights as the 2D view does)
        public static float BasePitch = 55f;           // the view's pitch, but in a gen2 town
        /// <summary>A gen2 town (on gen2's own map, its buildings as models) seen as gen2's 2D view sees it
        /// (owner 2026-12-12): lower, the buildings' fronts showing as much as gen2 painted them, and
        /// the ground across as wide as the 2D view's (-ps2g2townpitch).</summary>
        public static float Gen2TownPitch = 42f;
        bool flatZoom;                                  // the ground across as wide as the 2D view's (a gen2 town)
        const float Fov = 30f;

        /// <summary>The maps drawn in 3D in the 3D mode: Motavia's towns and Dezolis's (the same town
        /// blocks in the snow palette).</summary>
        public static bool Covers(int map) => map >= Ids.MAP_PASEO && map <= Ids.MAP_RYUON;

        /// <summary>With the Gen 2 graphics, the towns on gen2's own maps with its buildings as models
        /// (owner 2026-12-12; -ps2g2town 0: the original's maps, as before).</summary>
        public static bool Gen2Town3D = true;
        public static float Gen2TownTurn = -90f;           // (-ps2g2turn)
        public static float Gen2TownGrow = 1f;             // their width over the picture's (-ps2g2grow)
        public static bool Gen2TownFit = true;             // each as tall on screen as its picture (-ps2g2fit 0: the models' own shape)

        // A building: the front (upper) layer's block at its top left corner, its size in blocks,
        // the model, where the model's middle is across the blocks (px), its width (px), and how
        // far it is turned (the Tripo models face -X here).
        // `tall`: the model stretched up by that much (0: as it is). The original draws the twin, ribbed
        // and cone towers equally tall, two blocks; the ribbed and cone models came out no taller than a shop.
        struct Rule { public int block, bw, bh; public string model; public float cx, width, turn, tall; }
        static readonly Rule[] Rules =
        {
            new Rule { block = 0x01, bw = 2, bh = 2, model = "b_red_shop", cx = 25, width = 50, turn = -90 },
            new Rule { block = 0x0B, bw = 2, bh = 2, model = "b_blue_shop", cx = 25, width = 50, turn = -90 },
            new Rule { block = 0x12, bw = 2, bh = 2, model = "b_blue_house", cx = 25, width = 50, turn = -90 },
            new Rule { block = 0x07, bw = 2, bh = 2, model = "b_clinic", cx = 25, width = 50, turn = -90 },
            new Rule { block = 0x28, bw = 2, bh = 2, model = "b_twin_tower", cx = 32, width = 62, turn = -90 },
            new Rule { block = 0x26, bw = 1, bh = 2, model = "b_ribbed_tower", cx = 16, width = 30, turn = -90, tall = 1.6f },
            new Rule { block = 0x16, bw = 1, bh = 2, model = "b_cone_tower", cx = 16, width = 30, turn = -90, tall = 1.8f },
            new Rule { block = 0x25, bw = 1, bh = 1, model = "b_unit", cx = 16, width = 32, turn = -90, tall = 1.1f },
            new Rule { block = 0x7C, bw = 1, bh = 1, model = "b_flower_pot", cx = 16, width = 30, turn = -90 },
            new Rule { block = 0x7B, bw = 1, bh = 1, model = "b_gravestone", cx = 16, width = 10, turn = -90 },   // (four a block: Graves)
            new Rule { block = 0x18, bw = 2, bh = 2, model = "b_central_tower", cx = 32, width = 60, turn = -90, tall = 1.25f },
            new Rule { block = 0x1E, bw = 2, bh = 2, model = DomeHouseModel },             // (Dezolis: made here, Ps2World3DSnow.cs)
        };

        // the sign by a shop's door: the block at the building's bottom right
        static string Sign(int block) => block == 0x05 ? "s_weapon" : block == 0x06 ? "s_item" : block == 0x04 ? "s_armor" : null;

        readonly GameObject root;
        readonly Camera cam;
        readonly Shader lit, sprite, blend;
        readonly Mesh quad, flat;
        GameObject town;
        int builtMap = -1;
        readonly List<UnityEngine.Object> townOwned = new List<UnityEngine.Object>();
        public static float HoleSize = 0.3f;                 // the ceiling's see-through hole round the party: its radius, of the view's height (-ps2hole; 0 none)

        /// <summary>For the tests' screenshots (-ps2noceiling): a dungeon's overhead strip left off.</summary>
        public static bool TestNoCeiling;

        public Ps2World3D()
        {
            root = new GameObject("Ps2World3D");
            lit = Resources.Load<Shader>("Ps23D/Ps2Lit");
            litCut = Resources.Load<Shader>("Ps23D/Ps2LitCut");
            leaf = Resources.Load<Shader>("Ps23D/Ps2Leaf");
            sprite = Resources.Load<Shader>("Ps23D/Ps2Sprite");
            blend = Resources.Load<Shader>("Ps23D/Ps2Blend");

            var cgo = new GameObject("camera");
            cgo.transform.SetParent(root.transform, false);
            cam = cgo.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.30f, 0.12f);
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 1f; cam.farClipPlane = 400f;
            cam.depth = 10;
            cam.allowHDR = true;                                  // (for the bloom and the roll-off)
            cam.allowMSAA = true;
            cgo.AddComponent<Ps2Post>();
            cam.enabled = false;
            foreach (var other in Camera.allCameras) if (other != cam) other.cullingMask &= ~(1 << Layer);

            var lgo = new GameObject("sun");
            lgo.transform.SetParent(root.transform, false);
            lgo.transform.rotation = Quaternion.Euler(48, -35, 0);
            var sun = sunLight = lgo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.85f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            sun.shadowBias = 0.03f; sun.shadowNormalBias = 0.3f;
            sun.cullingMask = 1 << Layer;
            foreach (var other in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (other != sun) other.cullingMask &= ~(1 << Layer);         // the scene's own light stays off the town

            quad = Quad(false);
            flat = Quad(true);
        }

        /// <summary>A 1 x 1 square: upright with its foot at the origin, or lying on the ground about it.</summary>
        static Mesh Quad(bool lying)
        {
            var m = new Mesh();
            m.vertices = lying
                ? new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) }
                : new[] { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(0.5f, 1, 0), new Vector3(-0.5f, 1, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            if (lying) m.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) };   // u along +x, v along +z
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Vector3 At(float px, float py, float up = 0) => new Vector3(px / 32f, up, -py / 32f);

        static void SetLayer(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        }

        public void Show(bool on)
        {
            if (cam.enabled == on) return;
            cam.enabled = on;
            if (on)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.42f, 0.43f, 0.47f);
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowDistance = 70f;
                QualitySettings.shadowResolution = ShadowResolution.High;
                QualitySettings.shadowCascades = 1;
                QualitySettings.antiAliasing = 4;                 // the models' edges smooth
            }
            else RenderSettings.fog = false;                      // (the haze is the 3D mode's)
        }

        // ---- the town ---------------------------------------------------------------------------

        readonly Dictionary<string, (GameObject prefab, Material mat)> models = new Dictionary<string, (GameObject, Material)>();

        static Shader litBump;

        /// <summary>A model and its material; `skin` is another colour picture for it (the snow's).</summary>
        static readonly Dictionary<string, bool> hasModel = new Dictionary<string, bool>();

        /// <summary>Resources/Ps23D has a model of this name.</summary>
        public static bool HasModel(string name)
        {
            if (!hasModel.TryGetValue(name, out bool has)) hasModel[name] = has = Resources.Load<GameObject>("Ps23D/" + name) != null;
            return has;
        }

        (GameObject prefab, Material mat) Model(string name, string skin = null)
        {
            string key = skin ?? name;
            if (models.TryGetValue(key, out var m)) return m;
            var prefab = Resources.Load<GameObject>("Ps23D/" + name);
            var tex = Resources.Load<Texture2D>("Ps23D/" + key + "_c");
            Material mat = null;
            if (prefab == null) Debug.LogWarning("[ps2] 3D: no model " + name);
            else
            {
                // its own normal map where it has one (and its meshes their tangents for it)
                var nrm = Resources.Load<Texture2D>("Ps23D/" + name + "_n");
                if (litBump == null) litBump = Resources.Load<Shader>("Ps23D/Ps2LitBump");
                bool bump = nrm != null && litBump != null && litBump.isSupported;
                if (bump)
                    foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                    {
                        var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                        if (mesh == null || mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)) continue;
                        if (mesh.isReadable && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) mesh.RecalculateTangents();
                        else bump = false;
                    }
                mat = new Material(bump ? litBump : lit) { mainTexture = tex };
                if (bump) mat.SetTexture("_BumpMap", nrm);
                Debug.Log($"[ps2] 3D model {name}: {(bump ? "with" : "without")} its normal map");
            }
            models[key] = m = (prefab, mat);
            return m;
        }

        /// <summary>A model standing in a holder: turned, its width made `width` units, its floor on the
        /// ground, its middle over the holder's origin across and its front (the -Z side) at the origin.</summary>
        GameObject Place(string name, Transform parent, float turn, float width, string skin = null)
        {
            var (prefab, mat) = Model(name, skin);
            if (prefab == null) return null;
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            var go = UnityEngine.Object.Instantiate(prefab, holder.transform);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0, turn, 0);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            var b = Bounds(holder);
            float s = width / Mathf.Max(0.001f, b.size.x);
            go.transform.localScale *= s;
            b = Bounds(holder);
            go.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.min.z) - holder.transform.position;
            SetLayer(holder);
            return holder;
        }

        /// <summary>A front strip (its first 16 x 8 blocks) that is the Dezolis clouds: thin dotted
        /// rows in two or three colours (white and brown, drawn over the people), not overhead pipes or plates.</summary>
        static bool WeatherStrip(Ps2Image sheet, byte[] fg)
        {
            var colours = new HashSet<int>();
            int opaque = 0, all = 0;
            for (int i = 0; i < 128 && i < fg.Length; i++)
                for (int y = 0; y < 32; y += 2)
                    for (int x = 0; x < 32; x += 2)
                    {
                        var c = Ps2Art.BlockPixel(sheet, 1, fg[i], x, y);
                        if (c.a == 0) c = Ps2Art.BlockPixel(sheet, 3, fg[i], x, y);   // (the clouds are drawn over the people)
                        all++;
                        if (c.a == 0 || c.r + c.g + c.b == 0) continue;
                        opaque++;
                        if (colours.Count < 8) colours.Add(c.r << 16 | c.g << 8 | c.b);
                    }
            bool storm = colours.Count <= 4 && opaque < all * 0.4f;
            Debug.Log($"[ps2] 3D front strip: {colours.Count} colours, {100 * opaque / Mathf.Max(1, all)}% drawn: {(storm ? "clouds" : "overhead")}");
            return storm;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>A map played on gen2's own field (the Motavia overworld): its picture laid flat,
        /// what goes over the characters just above it. Once a field.</summary>
        public void BuildField(int key, Texture2D back, Texture2D top, List<Ps2Gen2Fields.Building3D> buildings = null)
        {
            if (builtMap == 1000 + key && town != null && fieldBack == back) return;
            flatZoom = buildings != null && (key & 255) != Ids.MAP_MOTA_OVERWORLD;   // (the overworld keeps its own view, its objects as models or not)
            Pitch = flatZoom ? Gen2TownPitch : BasePitch;
            if (town != null) UnityEngine.Object.Destroy(town);
            foreach (var o in townOwned) UnityEngine.Object.Destroy(o);
            townOwned.Clear(); origMats.Clear();
            billboards.Clear();
            pan = Vector3.zero;                                      // a new place: the view back on the party
            builtMap = 1000 + key;
            fieldBack = back;
            town = new GameObject("field " + key);
            town.transform.SetParent(root.transform, false);
            float w = back.width / 2f, h = back.height / 2f;
            mapPxW = (int)w; mapPxH = (int)h;
            var ground = Lying("ground", back, lit, w / 2, h / 2, w, h, 0f, Vector2.one);
            // its water moving (owner 2026-12-13: Ps2Gen2Water.shader, the mask from gen_gen2_water.py)
            var water = Gen2WaterMoves ? Ps2Gen2Fields.Water(key) : null;
            if (water != null && (gen2Water ??= Resources.Load<Shader>("Ps23D/Ps2Gen2Water")) != null)
            {
                ground.shader = gen2Water;
                ground.SetTexture("_Water", water);
                ground.SetVector("_Size", new Vector4(w, h, 0, 0));
            }
            if (top != null) Lying("top", top, blend, w / 2, h / 2, w, h, 0.03f, Vector2.one);
            // a town's own buildings (gen2's, painted out of its picture) as models
            if (buildings != null)
                foreach (var b in buildings)
                {
                    var m = Place(b.model, town.transform, Gen2TownTurn, b.width * Gen2TownGrow / 32f);
                    if (m == null) continue;
                    m.transform.position = At(b.cx, b.bottom);
                    // as wide and as tall on screen as its picture, beside the ground round it, seen
                    // by the camera from its usual distance with the building in the middle of the view
                    if (b.tall > 0 && Gen2TownFit) FitSeen(m, b.width * Gen2TownGrow / 32f, b.tall / 32f);
                }
            cam.backgroundColor = flatZoom ? Color.black : back.GetPixel(2, 2);   // (a town: as the 2D view, black past its edges)
            fogOn = false;
            mountains.Clear();
            tubeMats = null;
            if ((key & 255) == Ids.MAP_MOTA_OVERWORLD) StartFog("g", w, h);
            FxField(key & 255);
            SetLayer(town);
        }
        /// <summary>A gen2 town's building made as wide and as tall on screen as its picture (units of
        /// the ground: a picture `wide` x `tall` blocks/32): seen through the camera turned on it from
        /// the distance it was last aimed from, the ground beside it giving the screen's scale there.
        /// Its width first (all of it), then its height (its height and depth together).</summary>
        void FitSeen(GameObject m, float wide, float tall)
        {
            var keepPos = cam.transform.position;
            var keepRot = cam.transform.rotation;
            var root = m.transform.position;
            cam.transform.rotation = Quaternion.Euler(Pitch, Yaw, 0);
            for (int pass = 0; pass < 3; pass++)
            {
                var bb = Bounds(m);
                cam.transform.position = new Vector3(bb.center.x, 0, bb.center.z) - cam.transform.forward * aimDistance;
                Vector3 a = cam.WorldToScreenPoint(new Vector3(bb.center.x - 0.5f, 0, root.z));
                Vector3 c = cam.WorldToScreenPoint(new Vector3(bb.center.x + 0.5f, 0, root.z));
                float unit = Mathf.Max(0.01f, c.x - a.x);              // screen px a unit of ground, at its front
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
                for (int k = 0; k < 8; k++)
                {
                    var q = cam.WorldToScreenPoint(new Vector3(k % 2 == 0 ? bb.min.x : bb.max.x,
                                                               (k >> 1) % 2 == 0 ? bb.min.y : bb.max.y,
                                                               (k >> 2) % 2 == 0 ? bb.min.z : bb.max.z));
                    x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); y0 = Mathf.Min(y0, q.y); y1 = Mathf.Max(y1, q.y);
                }
                float kx = Mathf.Clamp(wide * unit / Mathf.Max(1f, x1 - x0), 0.5f, 2f);
                float ky = Mathf.Clamp(tall * unit / Mathf.Max(1f, y1 - y0), 0.3f, 2f);
                var s = m.transform.localScale;
                m.transform.localScale = new Vector3(s.x * kx, s.y * ky, s.z * ky);
            }
            cam.transform.SetPositionAndRotation(keepPos, keepRot);
        }

        Texture2D fieldBack;
        Shader gen2Water;
        /// <summary>Gen2's painted water moves in the 3D mode (-ps2gen2water 0 for the still picture).</summary>
        public static bool Gen2WaterMoves = true;
        static Texture2D meadow3D;
        Shader litCut;

        /// <summary>The meadow picture (kept for the whole game: 2048 px, made once).</summary>
        static Texture2D Meadow3D()
        {
            if (meadow3D != null) return meadow3D;
            var bytes = Resources.Load<TextAsset>("Ps23D/grass.jpg");
            if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "meadow" };
            if (!t.LoadImage(bytes.bytes, true)) { UnityEngine.Object.Destroy(t); return null; }
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            return meadow3D = t;
        }

        // ---- the bushes (the bush block, 0x7D) --------------------------------------------------
        Shader leaf;
        static Texture2D leaves3D;
        const int BushShapes = 6;
        static readonly Mesh[] bushMeshes = new Mesh[BushShapes];

        /// <summary>The leaf picture (tools/gen_3d_bush.py; kept for the whole game).</summary>
        static Texture2D Leaves3D()
        {
            if (leaves3D != null) return leaves3D;
            var bytes = Resources.Load<TextAsset>("Ps23D/bush.jpg");
            if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "leaves" };
            if (!t.LoadImage(bytes.bytes, true)) { UnityEngine.Object.Destroy(t); return null; }
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            return leaves3D = t;
        }

        /// <summary>A bush about 1 unit across with its foot at the origin: a round heap of lumpy
        /// balls of leaves, its outer lumps lower, darker low down and where the lumps meet. Shape
        /// `n` of BushShapes (each made once).</summary>
        static Mesh BushMesh(int n)
        {
            if (bushMeshes[n] != null) return bushMeshes[n];
            var rnd = new System.Random(1234 + n * 101);
            float R() => (float)rnd.NextDouble();

            // the balls: a big one in the middle, a low ring round it, a higher ring, one on top
            var balls = new List<(Vector3 c, float r)> { (new Vector3(0, 0.3f, 0), 0.3f) };
            void Ring(int count, float dist, float y, float r)
            {
                float a0 = R() * 6.283f;
                for (int i = 0; i < count; i++)
                {
                    float a = a0 + i * 6.283f / count + (R() - 0.5f) * 0.4f, d = dist * (0.9f + 0.2f * R());
                    balls.Add((new Vector3(Mathf.Cos(a) * d, y + (R() - 0.5f) * 0.05f, Mathf.Sin(a) * d), r * (0.85f + 0.3f * R())));
                }
            }
            Ring(7 + rnd.Next(2), 0.25f, 0.16f, 0.17f);
            Ring(5, 0.15f, 0.36f, 0.16f);
            balls.Add((new Vector3((R() - 0.5f) * 0.1f, 0.5f, (R() - 0.5f) * 0.1f), 0.14f));

            // little bumps on the balls: waves each way, the same across the whole bush
            var waves = new (Vector3 k, float phase, float amp)[14];
            for (int i = 0; i < waves.Length; i++)
            {
                var k = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized * (i < 7 ? 24f + R() * 8 : 45f + R() * 14);
                waves[i] = (k, R() * 6.283f, i < 7 ? 0.014f : 0.008f);
            }
            float Bump(Vector3 p)
            {
                float s = 0;
                foreach (var w in waves) s += Mathf.Sin(Vector3.Dot(p, w.k) + w.phase) * w.amp;
                return s;
            }

            var (sv, st) = Sphere();
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            var centre = new Vector3(0, 0.3f, 0);
            for (int b = 0; b < balls.Count; b++)
            {
                var (c, r) = balls[b];
                int first = verts.Count;
                var inside = new bool[sv.Length];
                for (int i = 0; i < sv.Length; i++)
                {
                    var p = c + sv[i] * r;
                    p += sv[i] * Bump(p) * (r / 0.3f);
                    if (p.y < 0.02f) p.y = 0.02f + (p.y - 0.02f) * 0.15f;        // the bottom sits on the ground
                    float deep = 1f;                                            // in the dark where another ball is near
                    for (int o = 0; o < balls.Count; o++)
                    {
                        if (o == b) continue;
                        float q = (p - balls[o].c).magnitude / balls[o].r;
                        if (q < 0.97f) inside[i] = true;
                        deep = Mathf.Min(deep, Mathf.Lerp(0.7f, 1f, Mathf.Clamp01((q - 0.95f) / 0.35f)));
                    }
                    float low = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(p.y / 0.45f));
                    float v = deep * low * (0.92f + 0.16f * R());
                    verts.Add(p);
                    cols.Add(new Color(v, v, v * 0.95f, 1));
                }
                for (int i = 0; i < st.Length; i += 3)
                    if (!(inside[st[i]] && inside[st[i + 1]] && inside[st[i + 2]]))
                    {
                        tris.Add(first + st[i]); tris.Add(first + st[i + 1]); tris.Add(first + st[i + 2]);
                    }
            }
            var m = new Mesh { name = "bush " + n };
            m.SetVertices(verts);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            // the normals lean out from the bush's middle, so it is lit as one round heap
            var norms = m.normals;
            for (int i = 0; i < norms.Length; i++)
                norms[i] = Vector3.Lerp(norms[i], (verts[i] - centre).normalized, 0.4f).normalized;
            m.normals = norms;
            m.RecalculateBounds();
            // made 1 unit across
            float wide = Mathf.Max(m.bounds.size.x, m.bounds.size.z);
            for (int i = 0; i < verts.Count; i++) verts[i] /= wide;
            m.SetVertices(verts);
            m.RecalculateBounds();
            return bushMeshes[n] = m;
        }

        // ---- the trees: the big tree (0x23), the small trees in the bright squares (0x7E-0x85, up to
        // four a block), the bare tree (0x22) -----------------------------------------------------
        const int TreeBig = 0, TreeSmall = 1, TreeBare = 2, TreeShapes = 4;
        static readonly Mesh[] treeMeshes = new Mesh[3 * TreeShapes];

        static bool IsTree(int block) => block == 0x22 || block == 0x23 || block >= 0x7E && block <= 0x85;

        /// <summary>A tree with its foot at the origin, in units: submesh 0 the leaves (heaps of
        /// lumpy balls, as the bushes), submesh 1 the trunk and branches.</summary>
        static Mesh TreeMesh(int style, int n)
        {
            int key = style * TreeShapes + n;
            if (treeMeshes[key] != null) return treeMeshes[key];
            var rnd = new System.Random(777 + key * 31);
            float R() => (float)rnd.NextDouble();
            var lv = new List<Vector3>(); var lc = new List<Color>(); var lt = new List<int>();
            var bv = new List<Vector3>(); var bn = new List<Vector3>(); var bu = new List<Vector2>(); var bt = new List<int>();

            void Tube(Vector3 a, Vector3 b, float ra, float rb)
            {
                const int Sides = 8;
                var axis = (b - a).normalized;
                var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var side2 = Vector3.Cross(axis, side);
                int first = bv.Count;
                float len = (b - a).magnitude;
                for (int e = 0; e < 2; e++)
                    for (int s = 0; s <= Sides; s++)
                    {
                        float ang = s * 2 * Mathf.PI / Sides;
                        var dir = side * Mathf.Cos(ang) + side2 * Mathf.Sin(ang);
                        bv.Add((e == 0 ? a : b) + dir * (e == 0 ? ra : rb));
                        bn.Add(dir);
                        bu.Add(new Vector2(s / (float)Sides, e * len * 3));
                    }
                for (int s = 0; s < Sides; s++)
                {
                    int i0 = first + s, i1 = i0 + 1, j0 = i0 + Sides + 1, j1 = j0 + 1;
                    var out_ = bn[i0] + bn[i1];
                    if (Vector3.Dot(Vector3.Cross(bv[i1] - bv[i0], bv[j0] - bv[i0]), out_) >= 0) bt.AddRange(new[] { i0, i1, j0, i1, j1, j0 });
                    else bt.AddRange(new[] { i0, j0, i1, i1, j0, j1 });
                }
            }
            void Branch(Vector3 from, Vector3 dir, float len, float r, int depth)
            {
                var to = from + dir * len;
                Tube(from, to, r, r * 0.65f);
                if (depth == 0) return;
                for (int i = 0, k = 2 + rnd.Next(2); i < k; i++)
                {
                    var d = (dir + new Vector3(R() - 0.5f, R() * 0.6f, R() - 0.5f) * 1.3f).normalized;
                    Branch(to, d, len * (0.55f + 0.2f * R()), r * 0.6f, depth - 1);
                }
            }

            var balls = new List<(Vector3 c, float r)>();
            void Ring(int count, float dist, float y, float r)
            {
                float a0 = R() * 6.283f;
                for (int i = 0; i < count; i++)
                {
                    float a = a0 + i * 6.283f / count + (R() - 0.5f) * 0.4f, d = dist * (0.9f + 0.2f * R());
                    balls.Add((new Vector3(Mathf.Cos(a) * d, y + (R() - 0.5f) * 0.05f, Mathf.Sin(a) * d), r * (0.85f + 0.3f * R())));
                }
            }
            if (style == TreeBig)
            {
                Tube(Vector3.zero, new Vector3(0, 0.6f, 0), 0.075f, 0.05f);
                balls.Add((new Vector3(0, 0.85f, 0), 0.3f));
                Ring(7, 0.25f, 0.62f, 0.19f);
                Ring(6, 0.22f, 0.9f, 0.19f);
                Ring(4, 0.13f, 1.12f, 0.16f);
                balls.Add((new Vector3((R() - 0.5f) * 0.06f, 1.26f, (R() - 0.5f) * 0.06f), 0.12f));
            }
            else if (style == TreeSmall)
            {
                Tube(Vector3.zero, new Vector3(0, 0.3f, 0), 0.045f, 0.035f);
                balls.Add((new Vector3(0, 0.42f, 0), 0.19f));
                Ring(6, 0.14f, 0.34f, 0.13f);
                Ring(4, 0.09f, 0.5f, 0.12f);
                balls.Add((new Vector3(0, 0.6f, 0), 0.09f));
            }
            else
            {
                Tube(Vector3.zero, new Vector3(0, 0.45f, 0), 0.06f, 0.045f);
                var top = new Vector3(0, 0.45f, 0);
                Branch(top, new Vector3((R() - 0.5f) * 0.3f, 1, (R() - 0.5f) * 0.3f).normalized, 0.3f, 0.045f, 2);
                for (int i = 0; i < 2; i++)
                    Branch(new Vector3(0, 0.25f + 0.1f * i, 0), new Vector3(Mathf.Cos(i * 3.1f + R()), 0.8f, Mathf.Sin(i * 3.1f + R())).normalized, 0.22f, 0.03f, 1);
            }

            var ln = new Vector3[0];
            if (balls.Count > 0)
            {
                var waves = new (Vector3 k, float phase, float amp)[14];
                for (int i = 0; i < waves.Length; i++)
                {
                    var k = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized * (i < 7 ? 24f + R() * 8 : 45f + R() * 14);
                    waves[i] = (k, R() * 6.283f, i < 7 ? 0.014f : 0.008f);
                }
                float lowY = float.MaxValue, highY = 0;
                var centre = Vector3.zero;
                foreach (var (c, r) in balls) { lowY = Mathf.Min(lowY, c.y - r); highY = Mathf.Max(highY, c.y + r); centre += c; }
                centre /= balls.Count;
                var (sv, st) = Sphere();
                for (int b = 0; b < balls.Count; b++)
                {
                    var (c, r) = balls[b];
                    int first = lv.Count;
                    var inside = new bool[sv.Length];
                    for (int i = 0; i < sv.Length; i++)
                    {
                        var p = c + sv[i] * r;
                        float s = 0; foreach (var w in waves) s += Mathf.Sin(Vector3.Dot(p, w.k) + w.phase) * w.amp;
                        p += sv[i] * s * (r / 0.3f);
                        float deep = 1f;
                        for (int o = 0; o < balls.Count; o++)
                        {
                            if (o == b) continue;
                            float q = (p - balls[o].c).magnitude / balls[o].r;
                            if (q < 0.97f) inside[i] = true;
                            deep = Mathf.Min(deep, Mathf.Lerp(0.7f, 1f, Mathf.Clamp01((q - 0.95f) / 0.35f)));
                        }
                        float low = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((p.y - lowY) / ((highY - lowY) * 0.8f)));
                        float shade = deep * low * (0.92f + 0.16f * R());
                        lv.Add(p);
                        lc.Add(new Color(shade, shade, shade * 0.95f, 1));
                    }
                    for (int i = 0; i < st.Length; i += 3)
                        if (!(inside[st[i]] && inside[st[i + 1]] && inside[st[i + 2]]))
                        { lt.Add(first + st[i]); lt.Add(first + st[i + 1]); lt.Add(first + st[i + 2]); }
                }
                // normals: the leaves' own, leaning out from the crown's middle
                var tmp = new Mesh();
                tmp.SetVertices(lv); tmp.SetTriangles(lt, 0); tmp.RecalculateNormals();
                ln = tmp.normals;
                UnityEngine.Object.Destroy(tmp);
                for (int i = 0; i < ln.Length; i++) ln[i] = Vector3.Lerp(ln[i], (lv[i] - centre).normalized, 0.4f).normalized;
            }

            var v = new List<Vector3>(lv); v.AddRange(bv);
            var nn = new List<Vector3>(ln); nn.AddRange(bn);
            var cc = new List<Color>(lc); for (int i = 0; i < bv.Count; i++) cc.Add(Color.white);
            var uu = new List<Vector2>(); for (int i = 0; i < lv.Count; i++) uu.Add(Vector2.zero); uu.AddRange(bu);
            var m = new Mesh { name = "tree " + key, subMeshCount = 2 };
            m.SetVertices(v); m.SetNormals(nn); m.SetColors(cc); m.SetUVs(0, uu);
            m.SetTriangles(lt, 0);
            var shifted = new List<int>(bt.Count); foreach (var i in bt) shifted.Add(i + lv.Count);
            m.SetTriangles(shifted, 1);
            m.RecalculateBounds();
            return treeMeshes[key] = m;
        }

        /// <summary>The town's trees: each tree block's trees, 3D, where its picture has them, the
        /// leaves the bush leaves tinted to the picture's green, the bark the picture's trunk colour.</summary>
        void Trees(Ps2Game g, int across, int down, Func<int, int, int, int, Color32> Px)
        {
            byte[] fg = g.layout_fg;
            var leaves = Leaves3D();
            if (leaves == null || leaf == null) return;
            var rnd = new System.Random(g.map * 104729 + 5);
            var mats = new Dictionary<int, Material[]>();
            Color Mean(int block, Func<Color32, bool> take)
            {
                float r = 0, gg = 0, b = 0; int n = 0;
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        var c = Px(1, block, x, y);
                        if (c.a > 127 && take(c)) { r += c.r; gg += c.g; b += c.b; n++; }
                    }
                return n == 0 ? new Color(0.4f, 0.3f, 0.2f) : new Color(r / n / 255f, gg / n / 255f, b / n / 255f);
            }
            bool Trunk(Color32 c) => c.r > c.g && c.r > 50 && c.b < 90;
            Material[] Mats(int block)
            {
                int style = block == 0x23 ? TreeBig : block == 0x22 ? TreeBare : TreeSmall;
                if (mats.TryGetValue(style, out var m)) return m;
                var bark = Mean(block, Trunk);
                var btex = new Texture2D(16, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                var bpx = new Color32[16 * 64];
                var br = new System.Random(block);
                var streak = new float[16];
                for (int x = 0; x < 16; x++) streak[x] = 0.75f + 0.4f * (float)br.NextDouble();
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        float f = streak[x] * (0.9f + 0.2f * (float)br.NextDouble());
                        bpx[y * 16 + x] = new Color(bark.r * f, bark.g * f, bark.b * f, 1);
                    }
                btex.SetPixels32(bpx);
                btex.Apply(true, true);
                townOwned.Add(btex);
                var bmat = new Material(lit) { mainTexture = btex };
                townOwned.Add(bmat);
                var green = Mean(block, c => c.g > c.r * 1.15f && c.g > c.b && c.g < 170 && !GrassColour(c));
                var bushGreen = new Color(57 / 255f, 91 / 255f, 30 / 255f);
                Material lmat;
                if (pixelLeaves) lmat = PixelLeafMaterial(block, Px);
                else
                {
                    lmat = new Material(leaf) { mainTexture = leaves };
                    lmat.SetFloat("_Scale", 0.3f);
                    lmat.SetColor("_Color", new Color(Mathf.Clamp(green.r / bushGreen.r, 0.5f, 2f), Mathf.Clamp(green.g / bushGreen.g, 0.5f, 2f), Mathf.Clamp(green.b / bushGreen.b, 0.5f, 2f), 1));
                    townOwned.Add(lmat);
                }
                return mats[style] = new[] { lmat, bmat };
            }
            void Put(int block, int style, float x, float y, float scale)
            {
                var go = new GameObject("tree");
                go.transform.SetParent(town.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = TreeMesh(style, rnd.Next(TreeShapes));
                go.AddComponent<MeshRenderer>().sharedMaterials = Mats(block);
                float s = scale * (0.92f + 0.16f * (float)rnd.NextDouble());
                go.transform.localScale = new Vector3(s, s * (0.93f + 0.14f * (float)rnd.NextDouble()), s);
                go.transform.rotation = Quaternion.Euler(0, rnd.Next(360), 0);
                go.transform.position = At(x, y);
            }
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int b = fg[by * across + bx];
                    if (!IsTree(b)) continue;
                    if (b == 0x23) { Put(b, TreeBig, bx * 32 + 16, by * 32 + 29, 0.85f); continue; }
                    if (b == 0x22) { Put(b, TreeBare, bx * 32 + 16, by * 32 + 30, 1.3f); continue; }
                    for (int qy = 0; qy < 2; qy++)                              // a small tree where a quarter has a trunk
                        for (int qx = 0; qx < 2; qx++)
                        {
                            int n = 0, sx = 0, my = 0;
                            for (int y = 0; y < 32; y++)
                                for (int x = 0; x < 32; x++)
                                    if (Trunk(Px(1, b, qx * 32 + x, qy * 32 + y))) { n++; sx += qx * 32 + x; my = Math.Max(my, qy * 32 + y); }
                            if (n < 8) continue;
                            Put(b, TreeSmall, bx * 32 + (sx / (float)n + 0.5f) / 2, by * 32 + (my + 1) / 2f, 0.95f);
                        }
                }
        }

        static Vector3[] sphereV;
        static int[] sphereT;

        /// <summary>A unit ball: an icosahedron split three times (642 points).</summary>
        static (Vector3[] v, int[] t) Sphere()
        {
            if (sphereV != null) return (sphereV, sphereT);
            float f = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3>
            {
                new Vector3(-1, f, 0), new Vector3(1, f, 0), new Vector3(-1, -f, 0), new Vector3(1, -f, 0),
                new Vector3(0, -1, f), new Vector3(0, 1, f), new Vector3(0, -1, -f), new Vector3(0, 1, -f),
                new Vector3(f, 0, -1), new Vector3(f, 0, 1), new Vector3(-f, 0, -1), new Vector3(-f, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var t = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                    3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < 3; s++)
            {
                var mid = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                    if (mid.TryGetValue(key, out int i)) return i;
                    v.Add((v[a] + v[b]).normalized);
                    return mid[key] = v.Count - 1;
                }
                var nt = new List<int>();
                for (int i = 0; i < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                t = nt;
            }
            if (Vector3.Dot(Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]), v[t[0]]) < 0)   // front faces outwards (Unity's way round)
                for (int i = 0; i < t.Count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            sphereV = v.ToArray(); sphereT = t.ToArray();
            return (sphereV, sphereT);
        }

        // ---- the town walls (blocks 0x2C to 0x51: straight pieces, ends and corners) -------------
        const float WallUp = 1.5f;                     // how tall, in units (a 32 px block)
        const int WallThin = 6;                       // how thick, in px at 64 a block (the painted wall is thicker)

        static bool IsWall(int block) => block >= 0x2C && block <= 0x51;

        /// <summary>The town's walls stood up, tall and thinner than painted: the middle of each wall
        /// block's shape (its corners and ends too), topped with the wall's own stripes squeezed in,
        /// the sides in a picture of the same stripes running down, with a joint every block.</summary>
        void Walls(Ps2Game g, int across, int down, Func<int, int, int, int, Color32> Px)
        {
            byte[] fg = g.layout_fg;
            var ids = new List<int>();
            var slot = new Dictionary<int, int>();
            for (int k = 0; k < across * down; k++)
                if (IsWall(fg[k]) && !slot.ContainsKey(fg[k])) { slot[fg[k]] = ids.Count; ids.Add(fg[k]); }
            if (ids.Count == 0) return;

            // the stripes across a straight piece of wall (0x2E, the left wall's middle), edge to middle
            int r0 = 0, r1 = 63;
            while (r0 < 63 && Px(1, 0x2E, r0, 32).a <= 127) r0++;
            while (r1 > r0 && Px(1, 0x2E, r1, 32).a <= 127) r1--;
            int half = Math.Max(2, (r1 - r0 + 1) / 2);
            float thin = Math.Min(half, WallThin / 2f);                  // half the wall's new thickness, px

            // each block's top made thinner: what is more than (half - thin) px in from the painted
            // wall's edge, coloured by the stripes squeezed into the thinner wall
            var tops = new Color32[ids.Count][];
            for (int i = 0; i < ids.Count; i++)
            {
                var d = new float[64 * 64];
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++) d[y * 64 + x] = Px(1, ids[i], x, y).a > 127 ? 999f : 0f;
                for (int y = 0; y < 64; y++)                                  // distance in from the edge (the
                    for (int x = 0; x < 64; x++)                              // block's own edge does not count)
                    {
                        int k = y * 64 + x;
                        if (x > 0) d[k] = Mathf.Min(d[k], d[k - 1] + 1);
                        if (y > 0) d[k] = Mathf.Min(d[k], d[k - 64] + 1);
                        if (x > 0 && y > 0) d[k] = Mathf.Min(d[k], d[k - 65] + 1.414f);
                        if (x < 63 && y > 0) d[k] = Mathf.Min(d[k], d[k - 63] + 1.414f);
                    }
                for (int y = 63; y >= 0; y--)
                    for (int x = 63; x >= 0; x--)
                    {
                        int k = y * 64 + x;
                        if (x < 63) d[k] = Mathf.Min(d[k], d[k + 1] + 1);
                        if (y < 63) d[k] = Mathf.Min(d[k], d[k + 64] + 1);
                        if (x < 63 && y < 63) d[k] = Mathf.Min(d[k], d[k + 65] + 1.414f);
                        if (x > 0 && y < 63) d[k] = Mathf.Min(d[k], d[k + 63] + 1.414f);
                    }
                var t = tops[i] = new Color32[64 * 64];
                float cut = half - thin;
                for (int k = 0; k < t.Length; k++)
                {
                    if (d[k] <= cut) continue;
                    int s = Mathf.Clamp(Mathf.RoundToInt((d[k] - cut) * half / thin) - 1, 0, half - 1);
                    var c = Px(1, 0x2E, r0 + s, 32);
                    c.a = 255;
                    t[k] = c;
                }
            }

            // the tops' pictures side by side, each with a pixel of its own edge round it
            const int Cell = 66;
            int cols = Math.Min(8, ids.Count), rows = (ids.Count + cols - 1) / cols, AW = cols * Cell, AH = rows * Cell;
            var apx = new Color32[AW * AH];
            for (int i = 0; i < ids.Count; i++)
                for (int y = -1; y <= 64; y++)
                    for (int x = -1; x <= 64; x++)
                    {
                        var c = tops[i][Mathf.Clamp(y, 0, 63) * 64 + Mathf.Clamp(x, 0, 63)];
                        apx[(AH - 1 - ((i / cols) * Cell + 1 + y)) * AW + (i % cols) * Cell + 1 + x] = c;
                    }
            var atlas = new Texture2D(AW, AH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            atlas.SetPixels32(apx);
            atlas.Apply(false, true);
            townOwned.Add(atlas);

            // where the wall is, 64 px a block (the map's way down)
            int W2 = across * 64, H2 = down * 64;
            var wall = new bool[W2 * H2];
            var tv = new List<Vector3>(); var tu = new List<Vector2>(); var tt = new List<int>();
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int b = fg[by * across + bx];
                    if (!IsWall(b)) continue;
                    for (int y = 0; y < 64; y++)
                        for (int x = 0; x < 64; x++)
                            wall[(by * 64 + y) * W2 + bx * 64 + x] = tops[slot[b]][y * 64 + x].a > 0;
                    int i = slot[b], n = tv.Count;
                    float u0 = ((i % cols) * Cell + 1f) / AW, u1 = ((i % cols) * Cell + 65f) / AW;
                    float v1 = (AH - ((i / cols) * Cell + 1f)) / AH, v0 = (AH - ((i / cols) * Cell + 65f)) / AH;
                    tv.Add(At(bx * 32, by * 32 + 32, WallUp)); tu.Add(new Vector2(u0, v0));
                    tv.Add(At(bx * 32 + 32, by * 32 + 32, WallUp)); tu.Add(new Vector2(u1, v0));
                    tv.Add(At(bx * 32 + 32, by * 32, WallUp)); tu.Add(new Vector2(u1, v1));
                    tv.Add(At(bx * 32, by * 32, WallUp)); tu.Add(new Vector2(u0, v1));
                    tt.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
                }
            var top = new Mesh { name = "wall tops", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            top.SetVertices(tv); top.SetUVs(0, tu); top.SetTriangles(tt, 0);
            var tn = new Vector3[tv.Count]; for (int i = 0; i < tn.Length; i++) tn[i] = Vector3.up;
            top.normals = tn;
            top.RecalculateBounds();
            townOwned.Add(top);
            var tmat = new Material(litCut ?? lit) { mainTexture = atlas };
            townOwned.Add(tmat);
            var tgo = new GameObject("wall tops");
            tgo.transform.SetParent(town.transform, false);
            tgo.AddComponent<MeshFilter>().sharedMesh = top;
            tgo.AddComponent<MeshRenderer>().sharedMaterial = tmat;

            // the sides: every run of edge between wall and not wall, a pixel (half a map px) at a time
            bool W(int x, int y) => x >= 0 && y >= 0 && x < W2 && y < H2 && wall[y * W2 + x];
            var sv = new List<Vector3>(); var su = new List<Vector2>(); var sn = new List<Vector3>(); var st = new List<int>();
            void Side(float ax, float ay, float bx2, float by2, Vector3 normal, float along0, float along1)
            {
                // (ax, ay) to (bx2, by2): map px on the ground; the face looks along `normal`
                Vector3 a = At(ax, ay), b = At(bx2, by2), up = new Vector3(0, WallUp, 0);
                int n = sv.Count;
                sv.Add(a); sv.Add(b); sv.Add(b + up); sv.Add(a + up);
                su.Add(new Vector2(along0, 0)); su.Add(new Vector2(along1, 0)); su.Add(new Vector2(along1, 1)); su.Add(new Vector2(along0, 1));
                for (int i = 0; i < 4; i++) sn.Add(normal);
                if (Vector3.Dot(Vector3.Cross(b - a, up), normal) > 0) st.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                else st.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
            for (int y = 0; y <= H2; y++)                              // the edges along x: faces north and south
                for (int dir = 0; dir < 2; dir++)
                    for (int x = 0; x < W2;)
                    {
                        bool Edge(int xx) => dir == 0 ? W(xx, y) && !W(xx, y - 1) : W(xx, y - 1) && !W(xx, y);
                        if (!Edge(x)) { x++; continue; }
                        int x0 = x; while (x < W2 && Edge(x)) x++;
                        Side(x0 / 2f, y / 2f, x / 2f, y / 2f, dir == 0 ? Vector3.forward : Vector3.back, x0 / 64f, x / 64f);
                    }
            for (int x = 0; x <= W2; x++)                              // the edges along y: faces west and east
                for (int dir = 0; dir < 2; dir++)
                    for (int y = 0; y < H2;)
                    {
                        bool Edge(int yy) => dir == 0 ? W(x, yy) && !W(x - 1, yy) : W(x - 1, yy) && !W(x, yy);
                        if (!Edge(y)) { y++; continue; }
                        int y0 = y; while (y < H2 && Edge(y)) y++;
                        Side(x / 2f, y0 / 2f, x / 2f, y / 2f, dir == 0 ? Vector3.left : Vector3.right, y0 / 64f, y / 64f);
                    }
            var sides = new Mesh { name = "wall sides", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            sides.SetVertices(sv); sides.SetUVs(0, su); sides.SetNormals(sn); sides.SetTriangles(st, 0);
            sides.RecalculateBounds();
            townOwned.Add(sides);

            // the sides' picture: the stripes across a straight piece of wall (0x2E, the left wall's
            // middle) running along, top to bottom, with a dark joint at each block
            const int SW = 64, SH = 64;
            var spx = new Color32[SW * SH];
            for (int y = 0; y < SH; y++)
                for (int x = 0; x < SW; x++)
                {
                    var c = Px(1, 0x2E, r0 + (r1 - r0) * (SH - 1 - y) / (SH - 1), 32);
                    if (x < 2 || x >= SW - 1) c = new Color32((byte)(c.r / 3), (byte)(c.g / 3), (byte)(c.b / 3), 255);
                    c.a = 255;
                    spx[y * SW + x] = c;
                }
            var stex = new Texture2D(SW, SH, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            stex.SetPixels32(spx);
            stex.Apply(true, true);
            townOwned.Add(stex);
            var smat = new Material(lit) { mainTexture = stex };
            townOwned.Add(smat);
            var sgo = new GameObject("wall sides");
            sgo.transform.SetParent(town.transform, false);
            sgo.AddComponent<MeshFilter>().sharedMesh = sides;
            sgo.AddComponent<MeshRenderer>().sharedMaterial = smat;
        }

        /// <summary>Builds the town the game is on (once a map).</summary>
        public void Build(Ps2Game g)
        {
            if (builtMap == g.map && town != null) return;
            flatZoom = false;
            Pitch = BasePitch;
            cam.backgroundColor = g.map >= Ids.MAP_AUKBA && Covers(g.map) ? new Color(0.78f, 0.88f, 0.92f) : new Color(0.10f, 0.30f, 0.12f);
            if (town != null) UnityEngine.Object.Destroy(town);
            foreach (var o in townOwned) UnityEngine.Object.Destroy(o);
            townOwned.Clear(); origMats.Clear();
            billboards.Clear();
            pan = Vector3.zero;                                      // a new place: the view back on the party
            builtMap = g.map;
            town = new GameObject("town " + g.map);
            town.transform.SetParent(root.transform, false);

            int w = g.camera_max_x, h = g.camera_max_y, across = w >> 5, down = h >> 5;
            mapPxW = w; mapPxH = h;
            var sheet = Ps2Art.Blocks(g.map);
            if (sheet == null || across <= 0 || down <= 0) return;
            byte[] bg = g.layout_bg, fg = g.layout_fg;
            // a town's blocks (the rules, walls, trees and bushes go by them); another map (the
            // original's own field, with the original's graphics) is its flat picture with the people on it
            bool townBlocks = Covers(g.map);
            bool overland = g.map == Ids.MAP_MOTA_OVERWORLD;       // its mountains and tubes, and the fog of war
            fogOn = false;
            mountains.Clear();
            tubeMats = null;

            // what stands on the ground: those blocks are left off the ground's picture
            var standing = new bool[across * down];
            var found = new List<(Rule rule, int bx, int by)>();
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                    foreach (var rule in Rules)
                    {
                        if (!townBlocks || fg[by * across + bx] != rule.block || bx + rule.bw > across || by + rule.bh > down) continue;
                        if (rule.bw == 2 && fg[by * across + bx + 1] != rule.block + 1) continue;
                        found.Add((rule, bx, by));
                        for (int y = 0; y < rule.bh; y++)
                            for (int x = 0; x < rule.bw; x++) standing[(by + y) * across + bx + x] = true;
                    }

            // beside what stands: the original's building pictures reach into the blocks round them
            // (their outlines and shadows); those pixels are left off the ground too
            var beside = new bool[across * down];
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                    for (int dy = -1; dy <= 1 && !beside[by * across + bx]; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = bx + dx, ny = by + dy;
                            if (nx >= 0 && ny >= 0 && nx < across && ny < down && standing[ny * across + nx]) { beside[by * across + bx] = true; break; }
                        }

            // Every picture at twice the map's size: the Gen 2 repaint of the blocks where there is
            // one (64 px a block), else the original's with each pixel doubled.
            var hi = Ps2Art.BlocksHi(g.map);
            pixelLeaves = hi == null;                                   // (the original's graphics: its leaves' pixel style, Ps2World3DPixelLeaves.cs)
            Color32 Px(int band, int blk, int x, int y) =>
                hi != null ? hi.px[(band * 1024 + (blk >> 4) * 64 + y) * 1024 + (blk & 15) * 64 + x]
                           : Ps2Art.BlockPixel(sheet, band, blk, x >> 1, y >> 1);
            const int Grass = 0x52, Paving = 0x56, Tree = 0x23, Bushes = 0x7D, FlowerPot = 0x7C;
            const int FrontGrass = 0x53;        // the other grass block; on the front layer (some towns) the Gen 2 repaint has none, the back layer's shows
            // Dezolis's towns: the land is snow (blocks 71-7A), the commonest of them on the back layer
            bool snowTown = townBlocks && g.map >= Ids.MAP_AUKBA;
            int land = Grass;
            if (snowTown)
            {
                var counts = new int[256];
                foreach (var b in bg) if (b >= 0x71 && b <= 0x7A) counts[b]++;
                for (int b = 0x71; b <= 0x7A; b++) if (counts[b] > counts[land]) land = b;
            }

            // the meadow (tools/gen_3d_grass.py): one seamless picture 16 blocks a side at 128 px a
            // block, in place of the grass block over and over (which has the same bush on every
            // square). It lies under the whole town; the town's grass is left see-through over it.
            var meadow = Meadow3D();
            bool field = hi != null && meadow != null && litCut != null && !snowTown;
            var meadowColour = new Color32(122, 176, 60, 0);
            Color32 Meadow(int x, int y) => field ? meadowColour : Px(0, land, x & 63, y & 63);

            bool IsMeadow(int k) => townBlocks && (bg[k] == 0 || bg[k] == Grass || bg[k] == FrontGrass);
            var leaves = Leaves3D();
            bool bushes = townBlocks && leaves != null && leaf != null;               // the bush blocks: 3D bushes, off the ground's picture

            // the ground
            int W2 = w * 2, H2 = h * 2;
            var px = new Color32[W2 * H2];
            var grassy = field ? new bool[W2 * H2] : null;                  // a thing's own painted grass, on the meadow
            // the owner's ground textures over the original's graphics (Ps2World3DGround.cs): which
            // one each of the map's own pixels takes, from the block and band it came from
            int gsheet = hi == null ? GroundSheet(g.map) : -1;
            int dsheet = hi == null ? DungeonSheet(g.map) : -1;            // (a dungeon: its tiles, a block each)
            bool dungeon = dsheet >= 0 && DungeonArrays();
            CatwalkModel(dungeon ? dsheet : -1);
            // a dungeon's layers: one may be only a strip (Ps2Art.DrawMap), not under the map's blocks
            bool useFront = true, useBack = true, frontStrip = false, backStrip = false;
            // (the Dezolis overworld too: its front layer is the snowstorm's strip)
            // (and any map of the original's whose front layer is a strip: Skure's floors have no textures)
            bool layers = dungeon || hi == null && (g.map == Ids.MAP_DEZOLIS_SKURE || (g.scroll_mode & 0x8000) != 0);
            if (layers)
            {
                Ps2Art.FullLayers(g.map, across * down, out bool backFull, out bool frontFull);
                frontStrip = (g.scroll_mode & 0x8000) != 0; backStrip = (g.scroll_mode & 0x4000) != 0;
                useFront = frontFull && !frontStrip; useBack = backFull && !backStrip;
            }
            bool holes = false;
            // with both layers whole, the front blocks the original draws over the people (the sparkle
            // over Esper Mansion) are the ceiling: off the floor, on their own picture raised with it
            bool overlay = layers && useFront && useBack;
            // the Dezolis overworld's dotted cloud rows over the whole view are left off, and so are the
            // Dezolis dungeons' (their front strip is those clouds, not overhead pipes): clouds drift over
            // both instead, and snow falls out of doors (Ps2World3DFx)
            bool cloudStrip = hi == null && frontStrip && g.map != Ids.MAP_DEZOLIS_SKURE && WeatherStrip(sheet, fg);
            bool snowy = hi == null && g.map == Ids.MAP_DEZOLIS_SKURE || cloudStrip;
            // its peaks and firs stand as models (SnowOverland), on plain snow
            bool snowModels = snowy && g.map == Ids.MAP_DEZOLIS_SKURE && useBack && Model("o_mountain", "o_mountain_snow").prefab != null;
            var overBlock = new Dictionary<int, bool>();
            bool Over(int blk)
            {
                if (overBlock.TryGetValue(blk, out var o)) return o;
                o = false;
                for (int yy = 0; yy < 32 && !o; yy++) for (int xx = 0; xx < 32 && !o; xx++) o = Ps2Art.BlockPixel(sheet, 3, blk, xx, yy).a != 0;
                return overBlock[blk] = o;
            }
            Color32[] cover = null;
            int wsheet = hi == null ? WallSheet(g.map) : -1;              // (its wall tiles, a block each)
            wallLocal.Clear();
            System.Array.Clear(wallList, 0, wallList.Length);
            byte[] gmask = gsheet >= 0 && GroundArrays() || dungeon || wsheet >= 0 ? new byte[w * h] : null;
            var deepCache = new Dictionary<int, bool>();
            bool Deep(int band, int blk)
            {
                if (deepCache.TryGetValue(band * 256 + blk, out var d)) return d;
                int deepN = 0, seaN = 0;
                for (int yy = 0; yy < 32; yy++)
                    for (int xx = 0; xx < 32; xx++)
                    {
                        var q = Ps2Art.BlockPixel(sheet, band, blk, xx, yy);
                        if (Rgb(q, 0, 36, 72)) deepN++; else if (Rgb(q, 0, 0, 109) || Rgb(q, 72, 109, 145)) seaN++;
                    }
                return deepCache[band * 256 + blk] = deepN > seaN;
            }
            Func<int, int, bool> deepOf = Deep;
            for (int y = 0; y < H2; y++)
                for (int x = 0; x < W2; x++)
                {
                    int k = (y >> 6) * across + (x >> 6);
                    Color32 c = default;
                    int srcBand = 1, srcBlk = fg[k];
                    if (!standing[k] && !(overland && IsModelled(fg[k])) && !(townBlocks && fg[k] == FrontGrass) && !(bushes && (fg[k] == Bushes || IsTree(fg[k]))) && !(snowTown && fg[k] == SnowPine) && !(townBlocks && IsWall(fg[k])) && !(dungeon && IsCatwalk(fg[k])) && useFront)
                    {
                        c = Px(1, fg[k], x & 63, y & 63);
                        if (townBlocks && hi == null && c.a != 0 && beside[k] && GroundSlot(gsheet, fg[k], c, 1, deepOf) == -1) c = default;
                        if (overlay && c.a != 0 && Over(fg[k]))
                        {   // (the picture at the map's own size)
                            if (((x | y) & 1) == 0 && !snowy) (cover ??= new Color32[w * h])[(h - 1 - (y >> 1)) * w + (x >> 1)] = c;
                            c = default;
                        }
                    }
                    if (c.a == 0 && townBlocks && fg[k] == FlowerPot) { c = Px(0, Paving, x & 63, y & 63); srcBand = 0; srcBlk = Paving; }   // (the pot stands on paving, not the grass under it)
                    if (field && c.a != 0 && IsMeadow(k))
                        grassy[(H2 - 1 - y) * W2 + x] = GrassColour(c) || (fg[k] == Tree || fg[k] == Bushes) && Ledge(c);
                    bool see = false;                                       // the meadow shows here
                    if (c.a == 0 && !useBack)
                    {   // nothing: black, or the strip under the floor showing
                        c = new Color32(0, 0, 0, 255); srcBlk = -1;
                        if (backStrip) { see = true; holes = true; }
                    }
                    if (c.a == 0) { see = field && IsMeadow(k); c = IsMeadow(k) ? Meadow(x, y) : Px(0, snowModels && IsSnowModelled(bg[k]) ? 0 : bg[k], x & 63, y & 63); srcBand = 0; srcBlk = IsMeadow(k) ? land : snowModels && IsSnowModelled(bg[k]) ? 0 : bg[k]; }   // (block 0 is nothing: under a tree, past the town's edge)
                    if (gmask != null && ((x | y) & 1) == 0)
                    {
                        int slot = dungeon ? (srcBlk < 0 ? -1 : DungeonSlot(dsheet, srcBlk, c))
                                           : srcBlk < 0 ? -1 : GroundSlot(gsheet, srcBlk, c, srcBand, deepOf);
                        if (slot == -2) slot = DryPatch(x >> 1, y >> 1);
                        // (the outline the original paints round a building's foot on the paving: paving, the model has its own)
                        if (slot == -1 && townBlocks && hi == null && beside[k] && srcBlk >= 0x56 && srcBlk <= 0x62) slot = GPaving;
                        int v = slot + 1;
                        if (v == 0) v = WallMask(wsheet, srcBlk, c);
                        gmask[(h - 1 - (y >> 1)) * w + (x >> 1)] = (byte)v;
                    }
                    c.a = see ? (byte)0 : (byte)255;
                    px[(H2 - 1 - y) * W2 + x] = c;
                }
            if (gmask != null && gsheet == SheetOverworld) GrassOrDirt(gmask, w, h);
            if (gmask != null)
            {
                var counts = new int[64];
                int walls = 0;
                foreach (var v in gmask) if (v >= 128) walls++; else if (v > 0) counts[v - 1]++;
                GroundCounts = counts;
                WallPixels = walls;
                if (walls > 0) Debug.Log($"[ps2] 3D map {g.map}: {wallLocal.Count} wall tiles over {walls} px");
            }
            else { GroundCounts = null; WallPixels = 0; }
            // the ground that is snow, for the puffs at walkers' feet: the Dezolis towns' snow blocks
            // (0: the land past the town's edge), the Dezolis overworld's all but its peaks
            snowGroundAll = false; snowGround = null;
            if (snowTown || g.map == Ids.MAP_DEZOLIS_SKURE)
            {
                snowGround = new bool[across * down]; snowGroundAcross = across; snowGroundDown = down;
                for (int k = 0; k < across * down && k < bg.Length; k++)
                    snowGround[k] = snowTown ? bg[k] == 0 || bg[k] >= 0x71 && bg[k] <= 0x7A || bg[k] == land : !IsSnowPeak(bg[k]);
            }
            FxBuild(g, gmask, w, h, gmask == null ? null : dungeon ? dungeonWet : gsheet >= 0 ? groundWet : null, dungeon, snowy && !cloudStrip || g.map == Ids.MAP_DEZOLIS_SKURE && hi == null || snowTown, snowy);
            if (field)
            {   // the painted grass round a tree or a bush comes off where it touches the meadow
                var todo = new Stack<int>();
                for (int i = 0; i < px.Length; i++) if (px[i].a == 0) todo.Push(i);
                while (todo.Count > 0)
                {
                    int i = todo.Pop(), x = i % W2;
                    if (x > 0 && grassy[i - 1]) { grassy[i - 1] = false; px[i - 1].a = 0; todo.Push(i - 1); }
                    if (x < W2 - 1 && grassy[i + 1]) { grassy[i + 1] = false; px[i + 1].a = 0; todo.Push(i + 1); }
                    if (i >= W2 && grassy[i - W2]) { grassy[i - W2] = false; px[i - W2].a = 0; todo.Push(i - W2); }
                    if (i + W2 < px.Length && grassy[i + W2]) { grassy[i + W2] = false; px[i + W2].a = 0; todo.Push(i + W2); }
                }
            }
            var gtex = new Texture2D(W2, H2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            gtex.SetPixels32(px);
            gtex.Apply(true, true);
            townOwned.Add(gtex);
            Lying("ground", gtex, field || holes ? litCut : lit, w / 2f, h / 2f, w, h, 0f, Vector2.one);
            if (gmask != null)
            {
                if (dungeon) GroundLayer("ground textures", gmask, w, h, w / 2f, h / 2f, w, h, 0.006f, dungeonColour, dungeonNormal, DungeonTile);
                else if (gsheet < 0) GroundLayer("ground textures", gmask, w, h, w / 2f, h / 2f, w, h, 0.006f, null, null, 32);
                else GroundLayer("ground textures", gmask, w, h, w / 2f, h / 2f, w, h, 0.006f);
            }

            // the land around the town and under it: the meadow, over and over
            int each = field ? meadow.width / 128 : 1;                  // blocks a picture
            var etex = meadow;
            if (!field)
            {
                etex = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                var epx = new Color32[64 * 64];
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        var c = Px(0, townBlocks ? land : bg[0], x, y); c.a = 255;
                        epx[(63 - y) * 64 + x] = c;
                    }
                etex.SetPixels32(epx);
                etex.Apply(true, true);
                townOwned.Add(etex);
            }
            const int Around = 64;                                      // blocks of land each way
            // (from 64 blocks before the town's corner, a whole number of pictures: it lines up with the town's own grass)
            int wide = (across + Around * 2 + each - 1) / each * each, deep = (down + Around * 2 + each - 1) / each * each;
            Lying("around", etex, lit, (wide / 2f - Around) * 32, (deep / 2f - Around) * 32, wide * 32, deep * 32, -0.02f, new Vector2(wide / (float)each, deep / (float)each));
            if (gmask != null && !dungeon)
            {   // and its texture, where the land's block has one
                int ab = townBlocks ? land : bg[0];
                int aslot = GroundSlot(gsheet, ab, Px(0, ab, 0, 0), 0, (_, __) => false);
                if (aslot == GGrassDirt) aslot = GGrass;
                waterAround = aslot >= 0 && groundWet[aslot] > 0;
                if (aslot >= 0) GroundLayer("around textures", new[] { (byte)(aslot + 1) }, 1, 1, (wide / 2f - Around) * 32, (deep / 2f - Around) * 32, wide * 32, deep * 32, -0.016f);
            }

            CatwalkCount = 0; SignCount = 0;
            ceiling = under = overhead = null;
            if (layers)
            {
                if (cover != null)
                {
                    var ct = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                    ct.SetPixels32(cover);
                    ct.Apply(true, true);
                    townOwned.Add(ct);
                    overhead = new GameObject("overhead").transform;
                    overhead.SetParent(town.transform, false);
                    Lying("overhead picture", ct, litCut, w / 2f, h / 2f, w, h, 0f, Vector2.one);
                    town.transform.GetChild(town.transform.childCount - 1).SetParent(overhead, false);
                }
                if (frontStrip && !snowy && !TestNoCeiling) ceiling = CeilingWindow(sheet, dsheet, fg);
                if (backStrip)
                {
                    const int M = 96;                                 // blocks past the map (a multiple of the strip's size)
                    under = Strip("under the floor", sheet, 0, bg, -M * 32, -M * 32, w + M * 64, h + M * 64, false);
                }
                if (!frontStrip && useFront)
                {
                    var spots = new List<Vector2>();
                    for (int by = 0; by < down; by++)
                        for (int bx = 0; bx < across; bx++)
                            if (IsCatwalk(fg[by * across + bx])) spots.Add(new Vector2(bx * 32, by * 32));
                    Catwalks(dsheet, spots, town.transform);
                    foreach (var r in town.GetComponentsInChildren<Renderer>())      // (on the floor: never see-through)
                        foreach (var m in r.sharedMaterials) if (m != null && m.HasProperty("_Hole") && m.GetFloat("_Hole") > 0) m.SetFloat("_Hole", 0);
                }
                int tex = 0; if (gmask != null) foreach (var v in gmask) if (v > 0) tex++;
                if (dungeon) Debug.Log($"[ps2] 3D dungeon map {g.map} (sheet {dsheet >> 8}/{dsheet & 0xFF}): textures on {tex} of {gmask.Length} px, {CatwalkCount} catwalks");
            }
            if (dungeon) RaisedWallBoxes(g, sheet, wsheet, across, down, bg, fg, useFront, useBack);
            if (dungeon) BlockWalls(g, sheet, wsheet, across, down, bg, fg, useFront, useBack, gmask, w, h); else BlockWallCount = 0;
            if (dungeon || snowy) WallModels(g, wsheet, across, down, bg, fg, useFront, useBack); else WallModelCount = 0;
            if (townBlocks) Walls(g, across, down, Px);
            if (bushes) Trees(g, across, down, Px);
            if (snowTown) SnowPines(g, across, down, Px);
            if (overland) { Overland(across, down, bg, fg); MetalRelief(sheet, across, down, fg, gtex, w, h); StartFog("0", w, h); } else ReliefBlocks = 0;
            if (snowModels) SnowOverland(across, down, bg);

            if (bushes)
            {   // two bushes a block, where the block's picture has them (one above the other, right of
                // the middle), a little bigger or smaller and turned each way
                var bmat = pixelLeaves ? PixelLeafMaterial(Bushes, Px) : new Material(leaf) { mainTexture = leaves };
                if (!pixelLeaves) { bmat.SetFloat("_Scale", 0.3f); townOwned.Add(bmat); }
                var rnd = new System.Random(g.map * 7919 + 17);
                for (int by = 0; by < down; by++)
                    for (int bx = 0; bx < across; bx++)
                    {
                        if (fg[by * across + bx] != Bushes) continue;
                        for (int j = 0; j < 2; j++)
                        {
                            var go = new GameObject("bush");
                            go.transform.SetParent(town.transform, false);
                            go.AddComponent<MeshFilter>().sharedMesh = BushMesh(rnd.Next(BushShapes));
                            go.AddComponent<MeshRenderer>().sharedMaterial = bmat;
                            float s = 0.52f * (0.9f + 0.2f * (float)rnd.NextDouble());
                            go.transform.localScale = new Vector3(s, s * (0.9f + 0.15f * (float)rnd.NextDouble()), s);
                            go.transform.rotation = Quaternion.Euler(0, rnd.Next(360), 0);
                            go.transform.position = At(bx * 32 + 17.5f + (float)rnd.NextDouble() - 0.5f, by * 32 + (j == 0 ? 10 : 26));
                        }
                    }
            }

            foreach (var (rule, bx, by) in found)
            {
                float left = bx * 32, bottom = (by + rule.bh) * 32;
                if (rule.model == "b_gravestone")
                {   // the block holds four small stones, two rows of two
                    foreach (var (gx, gy) in new[] { (9, 15), (24, 13), (8, 30), (23, 29) })
                    {
                        var gs = Place(rule.model, town.transform, rule.turn, rule.width / 32f);
                        if (gs != null) gs.transform.position = At(left + gx, by * 32 + gy);
                    }
                    continue;
                }
                if (rule.model == DomeHouseModel)
                {
                    var dh = DomeHouse(left, bottom, new int[] { fg[by * across + bx], fg[by * across + bx + 1], fg[(by + 1) * across + bx], fg[(by + 1) * across + bx + 1] }, Px);
                    if (dh != null && hi == null && !Ps2Art.Gen2 && OrigMatch) { var dr = rule; dr.model = dh.name; MatchOriginal(dh, dr, bx, by, across, fg, bg, Px, Paving, Grass); }
                    continue;
                }
                if (rule.model != null)
                {
                    var b = Place(rule.model, town.transform, rule.turn, rule.width / 32f);
                    if (b != null && hi == null && !Ps2Art.Gen2 && OrigMatch) MatchOriginal(b, rule, bx, by, across, fg, bg, Px, Paving, Grass);
                    if (b != null) b.transform.position = At(left + rule.cx, bottom - 3);
                    if (b != null && rule.tall > 0) b.transform.localScale = new Vector3(1, rule.tall, 1);
                    string sign = rule.bw == 2 ? Sign(fg[(by + rule.bh - 1) * across + bx + 1]) : null;
                    if (sign != null && HasModel(sign))
                    {
                        var s = Place(sign, town.transform, 180, 13 / 32f);
                        if (s != null) s.transform.position = At(left + 56, bottom - 3, 0.3f);
                    }
                    else if (rule.bw == 2 && (rule.model == "b_red_shop" || rule.model == "b_blue_shop"))
                        ShopSign(left, by + rule.bh - 1, (by + rule.bh - 1) * across + bx + 1, fg, bg, Px, Paving, Grass, hi != null);
                    continue;
                }
                // a cut-out of the blocks' own picture, standing at their foot
                int cw = rule.bw * 64, ch = rule.bh * 64;
                var tex = new Texture2D(cw, ch, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = hi != null ? FilterMode.Bilinear : FilterMode.Point };
                var tpx = new Color32[cw * ch];
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                        tpx[(ch - 1 - y) * cw + x] = Px(1, fg[(by + (y >> 6)) * across + bx + (x >> 6)], x & 63, y & 63);
                // the ground painted around the thing comes off: what is the plain paving's or the
                // grass's own pixel there, reached from the picture's edge
                var plain = new bool[cw * ch];
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        var c = tpx[(ch - 1 - y) * cw + x];
                        plain[(ch - 1 - y) * cw + x] = c.a == 0 || Near(c, Px(0, Paving, x & 63, y & 63)) || Near(c, Px(0, Grass, x & 63, y & 63));
                    }
                CutOut(tpx, cw, ch, plain);
                cw /= 2; ch /= 2;
                tex.SetPixels32(tpx);
                tex.Apply(false, true);
                townOwned.Add(tex);
                var go = new GameObject("cutout");
                go.transform.SetParent(town.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mat = new Material(sprite) { mainTexture = tex };
                townOwned.Add(mat);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.position = At(left + cw / 2f, bottom - 2);
                go.transform.rotation = Quaternion.Euler(90 - Pitch, 0, 0);
                go.transform.localScale = new Vector3(cw / 32f, ch / 32f, 1);
                billboards.Add(go.transform);
            }
            SetLayer(town);
        }

        /// <summary>The Gen 2 town grass's own colours (its mean is about 120, 175, 58).</summary>
        static bool GrassColour(Color32 c) =>
            Math.Abs(c.r - 120) < 42 && Math.Abs(c.g - 176) < 40 && Math.Abs(c.b - 58) < 30 && c.g > c.r * 1.25f;

        /// <summary>Grey-blue: the paving ledge and edge line that the Gen 2 tree and bush blocks have
        /// painted along their top and left, which only fit beside paving.</summary>
        static bool Ledge(Color32 c) => c.b > c.r * 0.72f && c.b > 60;

        // ---- the buildings' colours in ORIGINAL graphics (owner 0.142: "shades are off" against the 2D)
        // The Tripo buildings were made from Gen 2's pictures. With the original's graphics each one's
        // colours are matched to its own original picture: per colour, the texture's mean and spread
        // made the picture's (Reinhard), as Colour (x) and ColAdd (+) on its material.
        public static bool OrigMatch = true;                 // (-ps2origmatch 0: as made, for checks)
        public static float OrigLight = 1f;                  // (the 2D picture's colours over this: brighter under 1; -ps2origlight for checks)
        public static float OrigStrength = 1f;               // how far the spread is matched (1 fully)
        readonly Dictionary<string, Material> origMats = new Dictionary<string, Material>();

        void MatchOriginal(GameObject b, Rule rule, int bx, int by, int across, byte[] fg, byte[] bg, Func<int, int, int, int, Color32> Px, int Paving, int Grass)
        {
            var rs = b.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            if (!origMats.TryGetValue(rule.model, out var mat))
            {
                var src = rs[0].sharedMaterial;
                // the picture: the blocks' own pixels, the paving and grass round it left out
                var pic = new List<Color32>();
                for (int y = 0; y < rule.bh * 64; y++)
                    for (int x = 0; x < rule.bw * 64; x++)
                    {
                        int k = (by + (y >> 6)) * across + bx + (x >> 6);
                        var c = Px(1, fg[k], x & 63, y & 63);
                        if (c.a == 0 || Near(c, Px(0, Paving, x & 63, y & 63)) || Near(c, Px(0, Grass, x & 63, y & 63)) || Near(c, Px(0, bg[k], x & 63, y & 63))) continue;
                        if (c.r + c.g + c.b < 30) continue;       // (its black outline)
                        pic.Add(c);
                    }
                var tex = src.mainTexture;
                mat = src;
                if (pic.Count > 50 && tex != null)
                {
                    const int R = 256;
                    var rt = RenderTexture.GetTemporary(R, R, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(tex, rt);
                    var was = RenderTexture.active; RenderTexture.active = rt;
                    var small = new Texture2D(R, R, TextureFormat.RGBA32, false);
                    small.ReadPixels(new Rect(0, 0, R, R), 0, 0); small.Apply();
                    RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
                    var tpx = small.GetPixels32();
                    UnityEngine.Object.Destroy(small);
                    var (rm, rs2, lm) = SeenColours(b, tpx, R);   // as the camera sees it now, lit
                    var (pm, ps) = Stats(pic);
                    var gain = new Vector3(); var add = new Vector3();
                    for (int k = 0; k < 3; k++)
                    {
                        float g = rs2[k] > 0.01f ? Mathf.Lerp(1, ps[k] / rs2[k], OrigStrength) : 1;
                        g = Mathf.Clamp(g, 0.5f, 1.8f);
                        gain[k] = g; add[k] = (pm[k] / OrigLight - g * rm[k]) / lm;
                    }
                    if (rule.model == "b_dome_owner")
                    {   // (2026-12-10 owner: darker blue: matched, it still showed (49,153,170) on average, the picture (19,109,136))
                        gain = Vector3.Scale(gain, (Vector3)(Vector4)Ps2World3D.SpriteDomeTint);
                        add = Vector3.Scale(add, (Vector3)(Vector4)Ps2World3D.SpriteDomeTint);
                    }
                    mat = new Material(src);
                    mat.SetColor("_Color", new Color(gain.x, gain.y, gain.z, 1));
                    mat.SetColor("_ColAdd", new Color(add.x, add.y, add.z, 0));
                    townOwned.Add(mat);
                    Debug.Log($"[ps2] 3D {rule.model} matched to the original: seen {rm} -> {pm}, light {lm:0.00}, x{gain} +{add}");
                }
                origMats[rule.model] = mat;
            }
            foreach (var r in rs) if (r.sharedMaterial == rs[0].sharedMaterial || r.sharedMaterial == null) r.sharedMaterial = mat;
        }

        /// <summary>A model's colours as the camera sees them: each face it sees, its texture at its
        /// middle lit as Ps2/Lit lights it (Lambert from the sun, its 0.85; 0.42 all round; shadows
        /// left out), weighted by how much of the view it fills: their mean and spread, and the light's mean.</summary>
        (Vector3 mean, Vector3 sd, float light) SeenColours(GameObject b, Color32[] tpx, int R)
        {
            var toSun = -(Quaternion.Euler(48, -35, 0) * Vector3.forward);
            var toCam = -(Quaternion.Euler(Pitch, Yaw, 0) * Vector3.forward);
            double wsum = 0, lsum = 0; var m1 = Vector3.zero; var m2 = Vector3.zero;
            foreach (var mf in b.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var v = mesh.vertices; var t = mesh.triangles; var nv = mesh.normals; var uv = mesh.uv;
                if (uv.Length != v.Length) continue;
                var m = mf.transform.localToWorldMatrix; var mn = m.inverse.transpose;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    var a = m.MultiplyPoint3x4(v[t[i]]); var c1 = m.MultiplyPoint3x4(v[t[i + 1]]); var c2 = m.MultiplyPoint3x4(v[t[i + 2]]);
                    var n = Vector3.Cross(c1 - a, c2 - a);
                    float area = n.magnitude;
                    if (area <= 0) continue;
                    // its way out: the mesh's own normals (the winding is turned over on import)
                    if (nv.Length == v.Length) n = mn.MultiplyVector(nv[t[i]] + nv[t[i + 1]] + nv[t[i + 2]]).normalized;
                    else n /= area;
                    float seen = Vector3.Dot(n, toCam);
                    if (seen <= 0) continue;                       // (turned away: not seen)
                    float w = area * seen, l = 0.85f * Mathf.Max(0, Vector3.Dot(n, toSun)) + 0.42f;
                    var q = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3;
                    int px = Mathf.Clamp((int)(Mathf.Repeat(q.x, 1) * R), 0, R - 1), py = Mathf.Clamp((int)(Mathf.Repeat(q.y, 1) * R), 0, R - 1);
                    var c = tpx[py * R + px];
                    var col = new Vector3(c.r, c.g, c.b) / 255f * l;
                    col = Vector3.Min(col, Vector3.one);
                    m1 += col * w; m2 += Vector3.Scale(col, col) * w; wsum += w; lsum += l * w;
                }
            }
            if (wsum <= 0) return (Vector3.one * 0.5f, Vector3.one * 0.2f, 1f);
            m1 /= (float)wsum; m2 /= (float)wsum;
            var sd = new Vector3(Mathf.Sqrt(Mathf.Max(0, m2.x - m1.x * m1.x)), Mathf.Sqrt(Mathf.Max(0, m2.y - m1.y * m1.y)), Mathf.Sqrt(Mathf.Max(0, m2.z - m1.z * m1.z)));
            return (m1, sd, (float)(lsum / wsum));
        }

        // ---- the shops' signs (owner 0.143): no sign models were ever made, so each shop's sign is
        // its own picture: the board the original draws on the shop's bottom right block, right of a
        // gap of ground, standing up there as a thin board (as tall as it is drawn, x MapTall as the people).
        public int SignCount { get; private set; }

        public static float SignShiftX = -11, SignShiftY = 3, SignLean = 0, SignUp = 0.2f;   // (-ps2signx, -ps2signy, -ps2signlean, -ps2signup)
        void ShopSign(float left, int row, int k, byte[] fg, byte[] bg, Func<int, int, int, int, Color32> Px, int Paving, int Grass, bool smooth)
        {
            // the board: the drawn rectangle at the right of the shop's bottom right block (its
            // rightmost drawn column's rows; left while every column is drawn down all of them)
            bool Ground(int x, int y)
            {
                var c = Px(1, fg[k], x, y);
                return c.a == 0 || Near(c, Px(0, bg[k], x, y)) || Near(c, Px(0, Paving, x, y)) || Near(c, Px(0, Grass, x, y));
            }
            int x1 = 63;
            while (x1 >= 0) { bool any = false; for (int y = 0; y < 64 && !any; y++) any = !Ground(x1, y); if (any) break; x1--; }
            if (x1 < 16) return;
            int y0 = 0, y1 = 63;
            while (y0 < 64 && Ground(x1, y0)) y0++;
            y1 = y0;
            while (y1 < 63 && !Ground(x1, y1 + 1)) y1++;
            // left along its top edge: drawn there, ground over it (the shop beside it is drawn higher up)
            if (y0 == 0) return;
            int x0 = x1;
            while (x0 > 0 && !Ground(x0 - 1, y0) && Ground(x0 - 1, y0 - 1)) x0--;
            if (x0 == 0 || x1 - x0 + 1 < 10 || x1 - x0 + 1 > 44 || y1 - y0 + 1 < 10) return;      // (no board apart from the shop)
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = Px(1, fg[k], x0 + x, y0 + y);
                    c.a = 255;
                    px[(h - 1 - y) * w + x] = c;
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point };
            tex.SetPixels32(px); tex.Apply(false, true);
            townOwned.Add(tex);
            var mat = new Material(lit) { mainTexture = tex };
            townOwned.Add(mat);
            float bw = w / 2f / 32f, bh = h / 2f / 32f * MapTall, depth = 2f / 32f;
            float cx = left + 32 + (x0 + x1 + 1) / 4f, foot = row * 32 + (y1 + 1) / 2f;
            // a thin board: its picture on the front (facing the camera, south) and the back, the
            // edges the picture's edge colours
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
            {
                int n = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3); uv.Add(u0); uv.Add(u1); uv.Add(u2); uv.Add(u3);
                t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            float hx = bw / 2, hz = depth / 2;
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            // front (-Z), seen from the south: bottom left, top left, top right, bottom right (clockwise)
            Quad(P(-hx, 0, -hz), P(-hx, bh, -hz), P(hx, bh, -hz), P(hx, 0, -hz), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
            Quad(P(hx, 0, hz), P(hx, bh, hz), P(-hx, bh, hz), P(-hx, 0, hz), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0));
            Quad(P(-hx, bh, -hz), P(-hx, bh, hz), P(hx, bh, hz), P(hx, bh, -hz), new Vector2(0, 0.99f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0.99f));
            Quad(P(-hx, 0, hz), P(-hx, bh, hz), P(-hx, bh, -hz), P(-hx, 0, -hz), new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.01f, 1), new Vector2(0.01f, 0));
            Quad(P(hx, 0, -hz), P(hx, bh, -hz), P(hx, bh, hz), P(hx, 0, hz), new Vector2(0.99f, 0), new Vector2(0.99f, 1), new Vector2(1, 1), new Vector2(1, 0));
            var mesh = new Mesh { name = "shop sign" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            townOwned.Add(mesh);
            var go = new GameObject("shop sign");
            go.transform.SetParent(town.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            // over the shop model's own small sign (its front right corner), hiding it: one sign, the 2D picture's
            go.transform.position = At(cx + SignShiftX, foot - 1.5f + SignShiftY, SignUp);
            go.transform.rotation = Quaternion.Euler(-SignLean, 0, 0);
            SetLayer(go);
            SignCount++;
        }

        static (Vector3 mean, Vector3 sd) Stats(List<Color32> px)
        {
            var m = Vector3.zero; var q = Vector3.zero;
            foreach (var c in px) { var v = new Vector3(c.r, c.g, c.b) / 255f; m += v; q += Vector3.Scale(v, v); }
            m /= px.Count; q /= px.Count;
            var sd = new Vector3(Mathf.Sqrt(Mathf.Max(0, q.x - m.x * m.x)), Mathf.Sqrt(Mathf.Max(0, q.y - m.y * m.y)), Mathf.Sqrt(Mathf.Max(0, q.z - m.z * m.z)));
            return (m, sd);
        }

        static bool Near(Color32 a, Color32 b) => Math.Abs(a.r - b.r) < 20 && Math.Abs(a.g - b.g) < 20 && Math.Abs(a.b - b.b) < 20;

        /// <summary>Clears the ground around the thing in a cut-out: every `plain` pixel that can be
        /// reached from the picture's edge through such pixels.</summary>
        static void CutOut(Color32[] px, int w, int h, bool[] plain)
        {
            var todo = new Stack<int>();
            for (int x = 0; x < w; x++) { todo.Push(x); todo.Push((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { todo.Push(y * w); todo.Push(y * w + w - 1); }
            while (todo.Count > 0)
            {
                int i = todo.Pop();
                if (!plain[i]) continue;
                plain[i] = false;
                px[i] = default;
                int x = i % w, y = i / w;
                if (x > 0) todo.Push(i - 1);
                if (x < w - 1) todo.Push(i + 1);
                if (y > 0) todo.Push(i - w);
                if (y < h - 1) todo.Push(i + w);
            }
        }

        Material Lying(string name, Texture2D tex, Shader shader, float cx, float cy, float w, float h, float up, Vector2 tiling)
        {
            var go = new GameObject(name);
            go.transform.SetParent(town.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = flat;
            var mat = new Material(shader) { mainTexture = tex, mainTextureScale = tiling };
            townOwned.Add(mat);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = At(cx, cy, up);
            go.transform.localScale = new Vector3(w / 32f, 1, h / 32f);
            return mat;
        }

        // ---- the Motavia overworld (not in the original) -----------------------------------------
        // With the original's graphics its mountains are the Tripo peak (o_mountain) and its forests
        // the Tripo pine clump (o_pines), one a block, turned and sized each its own way; its tubes are glass over the original's tube floor,
        // joined block to block as the floor runs. (The Blender tube pieces in
        // tripo/overland/motavia/tubes are thin pipes, a third of a block across; the party walks
        // inside these tubes, a whole block wide, so they are made here in the same colours.)
        static bool IsMountain(int b) => b >= 0x4C && b <= 0x4F || b >= 0x82 && b <= 0x86;
        static bool IsPines(int b) => b >= 0x65 && b <= 0x6E;
        // the other Tripo models on the overworld: the biodome (2 x 2 blocks, 50 51 / 52 53), the
        // generator (01), rack (05), vent (06), pod (07), turret (08) and console (0D-0F, 3 wide)
        static bool IsDome(int b) => b >= 0x50 && b <= 0x53;
        static string Machine(int b) => b == 0x01 ? "o_engine" : b == 0x05 ? "o_rack" : b == 0x06 ? "o_vent" : b == 0x07 ? "o_pod" : b == 0x08 ? "o_turret" : b == 0x0D ? "o_console" : null;
        static bool IsModelled(int b) => IsMountain(b) || IsPines(b) || IsDome(b) || Machine(b) != null || b == 0x0E || b == 0x0F;
        static bool IsTubeFloor(int b) => b >= 0x8D && b <= 0x91 || b >= 0x96 && b <= 0x99 || b >= 0xA2 && b <= 0xA5;   // (back layer)
        const float TubeR = 0.44f;
        readonly List<(GameObject go, int bx, int by)> mountains = new List<(GameObject, int, int)>();
        Shader glass, fogShader;

        // The Dezolis overworld (blocks_1_4): its ranges are blocks 0x42-0x5F and its fir woods
        // 0x27-0x41 of the back layer. The ranges stand as the Motavia peak in a snow skin
        // (tools/gen_snow_skins.py), the woods as the towns' Tripo snow pine, three a block (the
        // Motavia pine clump in its snow skin, a round green bush, where that model is missing).
        static bool IsSnowPeak(int b) => b >= 0x42 && b <= 0x5F;
        static bool IsSnowFirs(int b) => b >= 0x27 && b <= 0x41 && b != 0x2B && b != 0x30 && b != 0x37 && b != 0x3E;
        static bool IsSnowModelled(int b) => IsSnowPeak(b) || IsSnowFirs(b);

        void SnowOverland(int across, int down, byte[] bg)
        {
            var rnd = new System.Random(4243);
            int peaks = 0, firs = 0;
            bool snowPines = TripoDezolis && HasModel("o_snowpine_orig");
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int b = bg[by * across + bx];
                    bool peak = IsSnowPeak(b);
                    if (!peak && !IsSnowFirs(b)) continue;
                    if (!peak && snowPines)
                    {   // the fir woods: the Tripo snow pine (the towns' one), three to a block
                        for (int j = 0; j < 3; j++)
                        {
                            var p = Place("o_snowpine_orig", town.transform, rnd.Next(360), 30 / 32f * (0.85f + 0.3f * (float)rnd.NextDouble()));
                            if (p == null) continue;
                            p.transform.position = At(bx * 32 + new[] { 8, 24, 16 }[j] + rnd.Next(-3, 4), by * 32 + new[] { 14, 18, 30 }[j] + rnd.Next(-2, 3));
                            mountains.Add((p, bx, by));
                        }
                        firs++;
                        continue;
                    }
                    var m = peak ? Place("o_mountain", town.transform, rnd.Next(360), 1.45f * (0.85f + 0.35f * (float)rnd.NextDouble()), "o_mountain_snow")
                                 : Place("o_pines", town.transform, rnd.Next(360), 1.05f * (0.85f + 0.3f * (float)rnd.NextDouble()), "o_pines_snow");
                    if (m == null) continue;
                    m.transform.position = peak ? At(bx * 32 + 16 + rnd.Next(-4, 5), by * 32 + 30 + rnd.Next(0, 6))
                                                : At(bx * 32 + 16 + rnd.Next(-3, 4), by * 32 + 30 + rnd.Next(-2, 3));
                    mountains.Add((m, bx, by));
                    if (peak) peaks++; else firs++;
                }
            Debug.Log($"[ps2] 3D Dezolis: {peaks} peaks and {firs} fir woods of {across * down} blocks");
        }

        void Overland(int across, int down, byte[] bg, byte[] fg)
        {
            var rnd = new System.Random(4242);
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int b = fg[by * across + bx];
                    if (b == 0x50 && bx + 1 < across && by + 1 < down && fg[by * across + bx + 1] == 0x51 && fg[(by + 1) * across + bx] == 0x52)
                    {
                        var d = Place("o_dome", town.transform, -90, 1.6f);                // (and lower: the model is a full half ball)
                        if (d != null) d.transform.localScale = new Vector3(1, 0.8f, 1);
                        if (d != null) { d.transform.position = At(bx * 32 + 32, by * 32 + 60); mountains.Add((d, bx, by)); }
                        continue;
                    }
                    var machine = Machine(b);
                    if (machine != null)
                    {
                        bool wide = b == 0x0D;
                        // (the original draws each a block wide and no taller than a block: the vent and
                        // the turret models came out as towers, so they are pressed down)
                        var mc = Place(machine, town.transform, -90, wide ? 2.85f : b == 0x08 ? 1.1f : b == 0x06 ? 1f : 0.92f);
                        if (mc != null && (b == 0x06 || b == 0x08)) mc.transform.localScale = new Vector3(1, b == 0x06 ? 0.6f : 0.7f, 1);
                        if (mc != null) { mc.transform.position = At(bx * 32 + (wide ? 48 : 16), by * 32 + 30); mountains.Add((mc, bx, by)); }
                        continue;
                    }
                    bool peak = IsMountain(b);
                    if (!peak && !IsPines(b)) continue;
                    if (!peak && TallPines && HasModel("o_snowpine_orig"))
                    {   // the pine woods: three tall pines a block, as the original's three cones (the
                        // Tripo clump, o_pines, came out one round bush); the Dezolis woods' pine
                        for (int j = 0; j < 3; j++)
                        {
                            var p = Place("o_snowpine_orig", town.transform, rnd.Next(360), 30 / 32f * (0.85f + 0.3f * (float)rnd.NextDouble()), "o_pine_green");   // (its snow painted out)
                            if (p == null) continue;
                            p.transform.position = At(bx * 32 + new[] { 7, 16, 25 }[j] + rnd.Next(-2, 3), by * 32 + new[] { 24, 28, 24 }[j] + rnd.Next(-2, 3));
                            mountains.Add((p, bx, by));
                        }
                        continue;
                    }
                    var m = peak ? Place("o_mountain", town.transform, rnd.Next(360), 1.45f * (0.85f + 0.35f * (float)rnd.NextDouble()))
                                 : Place("o_pines", town.transform, rnd.Next(360), 0.85f * (0.85f + 0.3f * (float)rnd.NextDouble()));
                    if (m == null) continue;
                    m.transform.position = peak ? At(bx * 32 + 16 + rnd.Next(-4, 5), by * 32 + 30 + rnd.Next(0, 6))
                                                : At(bx * 32 + 16 + rnd.Next(-3, 4), by * 32 + 30 + rnd.Next(-2, 3));
                    mountains.Add((m, bx, by));
                }

            if (glass == null) glass = Resources.Load<Shader>("Ps23D/Ps2Glass");
            if (glass == null) return;
            bool T(int x, int y) => x >= 0 && y >= 0 && x < across && y < down && IsTubeFloor(bg[y * across + x]);
            var gm = new MeshBits(); var bm = new MeshBits();
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    if (!T(bx, by)) continue;
                    var c = At(bx * 32 + 16, by * 32 + 16, TubeR);
                    var dirs = new List<Vector3>();
                    if (T(bx, by - 1)) dirs.Add(Vector3.forward);
                    if (T(bx + 1, by)) dirs.Add(Vector3.right);
                    if (T(bx, by + 1)) dirs.Add(Vector3.back);
                    if (T(bx - 1, by)) dirs.Add(Vector3.left);
                    if (dirs.Count == 2 && Vector3.Dot(dirs[0], dirs[1]) > -0.5f)
                    {   // a bend: a quarter round the corner between the two ways
                        Vector3 a = dirs[0], b = dirs[1], k = c + (a + b) * 0.5f;
                        var rings = new List<(Vector3 p, Vector3 t)>();
                        for (int i = 0; i <= 12; i++)
                        {
                            float f = i / 12f * Mathf.PI / 2;
                            var p = k + 0.5f * (Mathf.Cos(f) * -b + Mathf.Sin(f) * -a);
                            var t = (-Mathf.Sin(f) * -b + Mathf.Cos(f) * -a).normalized;
                            rings.Add((p, t));
                        }
                        gm.Sweep(rings, TubeR);
                    }
                    else
                    {
                        foreach (var d in dirs) gm.Sweep(new List<(Vector3, Vector3)> { (c, d), (c + d * 0.5f, d) }, TubeR);
                        if (dirs.Count != 2) gm.Ball(c, TubeR);            // a meeting of three or four, or an end
                    }
                    foreach (var d in dirs)                                 // the bands where blocks join (once a join)
                        if (d == Vector3.right || d == Vector3.back)
                            bm.Sweep(new List<(Vector3, Vector3)> { (c + d * 0.46f, d), (c + d * 0.54f, d) }, TubeR * 1.07f);
                }
            var mat = new Material(glass);
            var band = new Material(glass) { color = new Color(0.16f, 0.27f, 0.31f, 1f) };
            band.SetFloat("_Solid", 1);
            townOwned.Add(mat); townOwned.Add(band);
            tubeMats = new[] { mat, band };
            foreach (var (bits, m, name) in new[] { (gm, mat, "tubes"), (bm, band, "tube bands") })
            {
                if (bits.v.Count == 0) continue;
                var mesh = bits.Mesh();
                townOwned.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(town.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = m;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        Material[] tubeMats;

        /// <summary>A mesh put together from tubes swept along a line and balls.</summary>
        sealed class MeshBits
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<int> i = new List<int>();
            const int Round = 20;

            /// <summary>A tube of radius r through the points (each with the way it runs there).</summary>
            public void Sweep(List<(Vector3 p, Vector3 t)> line, float r) => Rings(line.ConvertAll(q => (q.p, q.t, r)), null);

            public void Ball(Vector3 c, float r)
            {
                var line = new List<(Vector3, Vector3, float)>();
                for (int k = 0; k <= 10; k++)
                {
                    float f = Mathf.PI * (1 - k / 10f);
                    line.Add((c + Vector3.up * r * Mathf.Cos(f), Vector3.up, Mathf.Max(0.0001f, r * Mathf.Sin(f))));
                }
                Rings(line, c);
            }

            // rings round each point, joined: outward faces front (Unity's Cross(b - a, c - a))
            void Rings(List<(Vector3 p, Vector3 t, float r)> line, Vector3? centre)
            {
                int first = v.Count;
                foreach (var (p, t, r) in line)
                {
                    var u = Mathf.Abs(Vector3.Dot(t, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
                    u = (u - t * Vector3.Dot(u, t)).normalized;
                    var w = Vector3.Cross(t, u);
                    for (int j = 0; j < Round; j++)
                    {
                        float f = j * Mathf.PI * 2 / Round;
                        var o = u * Mathf.Cos(f) + w * Mathf.Sin(f);
                        v.Add(p + o * r);
                        n.Add(centre.HasValue ? (p + o * r - centre.Value).normalized : o);
                    }
                }
                for (int k = 0; k + 1 < line.Count; k++)
                    for (int j = 0; j < Round; j++)
                    {
                        int a = first + k * Round + j, b = first + k * Round + (j + 1) % Round, c = a + Round, d = b + Round;
                        i.Add(a); i.Add(b); i.Add(c);
                        i.Add(b); i.Add(d); i.Add(c);
                    }
            }

            public Mesh Mesh()
            {
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetTriangles(i, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        // ---- the fog of war on the overworld (not in the original; owner 2026-12-03) -----------
        // Black where the party has not been near yet; the view does not zoom out past, or drag
        // away from, what is explored. Kept between plays (PlayerPrefs "ps2.fog.0", the original's
        // map, "ps2.fog.g", gen2's), cleared by a new game.
        const int SeeBlocks = 6;                        // how far round the party is explored (blocks)
        bool fogOn;
        bool[] seen;
        int fogW, fogH, seenX0, seenY0, seenX1, seenY1;
        string fogKey;
        Texture2D fogTex;
        Color32[] fogPx;
        int fogEpochHere;
        static int fogEpoch;

        /// <summary>A new game: nothing explored.</summary>
        public static void ClearFog()
        {
            PlayerPrefs.DeleteKey("ps2.fog.0");
            PlayerPrefs.DeleteKey("ps2.fog.g");
            fogEpoch++;
        }

        void StartFog(string key, float w, float h)
        {
            if (fogShader == null) fogShader = Resources.Load<Shader>("Ps23D/Ps2Fog");
            if (fogShader == null) return;
            fogKey = key;
            fogW = Mathf.CeilToInt(w / 32); fogH = Mathf.CeilToInt(h / 32);
            seen = new bool[fogW * fogH];
            fogPx = new Color32[fogW * fogH];
            fogEpochHere = fogEpoch;
            var bits = PlayerPrefs.GetString("ps2.fog." + key, "");
            if (bits.Length > 0)
                try
                {
                    var b = Convert.FromBase64String(bits);
                    for (int k = 0; k < seen.Length && (k >> 3) < b.Length; k++) seen[k] = (b[k >> 3] >> (k & 7) & 1) != 0;
                }
                catch (FormatException) { }
            seenX0 = seenY0 = int.MaxValue; seenX1 = seenY1 = int.MinValue;
            for (int y = 0; y < fogH; y++)
                for (int x = 0; x < fogW; x++)
                    if (seen[y * fogW + x]) Widen(x, y);
            for (int k = 0; k < seen.Length; k++) fogPx[(fogH - 1 - k / fogW) * fogW + k % fogW] = seen[k] ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
            fogTex = new Texture2D(fogW, fogH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "fog" };
            fogTex.SetPixels32(fogPx);
            fogTex.Apply(false);
            townOwned.Add(fogTex);
            // the black lies over the map and the land round it (the map's edge blocks reach out)
            const int Out = 80;
            var go = new GameObject("fog");
            go.transform.SetParent(town.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = flat;
            var mat = new Material(fogShader) { mainTexture = fogTex };
            mat.mainTextureScale = new Vector2((fogW + 2f * Out) / fogW, (fogH + 2f * Out) / fogH);
            mat.mainTextureOffset = new Vector2(-(float)Out / fogW, -(float)Out / fogH);
            townOwned.Add(mat);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.position = At(fogW * 16, fogH * 16, 0.02f);
            go.transform.localScale = new Vector3(fogW + 2f * Out, 1, fogH + 2f * Out);
            if (reliefMat != null)
            {
                reliefMat.SetTexture("_Fog", fogTex);
                reliefMat.SetVector("_FogRect", new Vector4(0, -fogH, 1f / fogW, 1f / fogH));
            }
            if (tubeMats != null)
                foreach (var m in tubeMats)
                {
                    m.SetTexture("_Fog", fogTex);
                    m.SetVector("_FogRect", new Vector4(0, -fogH, 1f / fogW, 1f / fogH));
                }
            cam.backgroundColor = Color.black;
            fogOn = true;
            ShowMountains();
        }

        void Widen(int x, int y)
        {
            seenX0 = Math.Min(seenX0, x); seenX1 = Math.Max(seenX1, x);
            seenY0 = Math.Min(seenY0, y); seenY1 = Math.Max(seenY1, y);
        }

        bool Seen(int x, int y) => seen[Mathf.Clamp(y, 0, fogH - 1) * fogW + Mathf.Clamp(x, 0, fogW - 1)];

        void ShowMountains()
        {
            foreach (var (go, bx, by) in mountains) if (go != null) go.SetActive(!fogOn || Seen(bx, by));
        }

        /// <summary>The party leader is at (x, y) on the map (px): what is round it is explored.</summary>
        public void Explore(float x, float y)
        {
            if (!fogOn) return;
            if (fogEpochHere != fogEpoch)
            {   // a new game since: all dark again
                fogEpochHere = fogEpoch;
                Array.Clear(seen, 0, seen.Length);
                for (int k = 0; k < fogPx.Length; k++) fogPx[k] = new Color32(0, 0, 0, 255);
                seenX0 = seenY0 = int.MaxValue; seenX1 = seenY1 = int.MinValue;
            }
            int cx = Mathf.FloorToInt(x / 32), cy = Mathf.FloorToInt(y / 32);
            bool more = false;
            for (int dy = -SeeBlocks; dy <= SeeBlocks; dy++)
                for (int dx = -SeeBlocks; dx <= SeeBlocks; dx++)
                {
                    int bx = cx + dx, by = cy + dy;
                    if (bx < 0 || by < 0 || bx >= fogW || by >= fogH || dx * dx + dy * dy > SeeBlocks * SeeBlocks + 1) continue;
                    int k = by * fogW + bx;
                    if (seen[k]) continue;
                    seen[k] = true;
                    fogPx[(fogH - 1 - by) * fogW + bx] = new Color32(255, 255, 255, 255);
                    Widen(bx, by);
                    more = true;
                }
            if (!more) return;
            fogTex.SetPixels32(fogPx);
            fogTex.Apply(false);
            ShowMountains();
            var b = new byte[(seen.Length + 7) / 8];
            for (int k = 0; k < seen.Length; k++) if (seen[k]) b[k >> 3] |= (byte)(1 << (k & 7));
            PlayerPrefs.SetString("ps2.fog." + fogKey, Convert.ToBase64String(b));
        }

        /// <summary>The view is as far out as the explored land allows (zooming out stops).</summary>
        public bool ZoomCapped { get; private set; }

        // ---- the party --------------------------------------------------------------------------

        sealed class Hero
        {
            public GameObject go;
            public int character = -1;
            public string set;                  // the model set: "p_" or "m_" (Party)
            public string model;                // its model's name
            public PlayableGraph graph;
            public AnimationClipPlayable walk;
            public Animation legacy;
            public string legacyClip;
            public float length = 1f, phase, yaw, lastX, lastY;
            public float still, size = 1f, kick;
            public float snow;                  // how much snow lies on them (builds standing, falls off walking)
            public Transform hip;               // the walk's hip bone, held over its place at the start of the step
            public Vector3 hipHome;             //   (in the figure's own space)
            public float shift, stride = 1f;    // its own step: where in the step it sets off, and how long a stride
            public MaterialPropertyBlock block;
            public bool placed, used;
        }

        const float HeroDeep = 1.35f;                  // the model's depth (its facing axis, X) stretched by this
        const float HeroHeight = 1.3f;                 // units (a 32 px block)
        const float FigureTall = 1.17f;                // heroes and townspeople, upward only
        const float PeopleSize = 0.85f;                // owner 0.124: heroes and townspeople were too big beside the 2D sprites' world
        public static float MapThin = 1.0f;            // owner 0.131: thinner (0.8); owner 0.141: "thicken them" back to 1
        public static float MapTall = 1.3f;            // owner 0.140: "too short": the 55 degree camera shortens standing people; taller only (2D sprites stand full height)
        public static float MapHeroSize = 0.64f;       // owner 0.131 (was 0.82): the m_ heroes and t_ townspeople as big beside the tiles as the 2D sprites
        const float Stride = 1.47f;                    // how far the walk goes in one turn of its clip, in the model's heights
        const float StandPhase = 0.25f;                // where in the walk the feet are together
        readonly Hero[] heroes = new Hero[16];

        void LoadHero(Hero h, int character, string set)
        {
            h.character = character; h.set = set;
            LoadFigure(h, set + (character & 7), set == "m_", set == "m_" ? MapHeroSize : PeopleSize);
        }

        /// <summary>Model `name` into `h`: `mapShape` for those made from the map sprites (not stretched,
        /// `size` times the hero height every way), else the fight models' shape.</summary>
        void LoadFigure(Hero h, string name, bool mapShape, float size)
        {
            if (h.go != null) { if (h.graph.IsValid()) h.graph.Destroy(); UnityEngine.Object.Destroy(h.go); }
            h.placed = false; h.legacy = null; h.model = name; h.snow = 0; h.block = null;
            var (prefab, mat) = Model(name);
            h.go = new GameObject(name);
            h.go.transform.SetParent(root.transform, false);
            if (prefab == null) return;
            var body = UnityEngine.Object.Instantiate(prefab, h.go.transform);
            body.transform.localRotation = Quaternion.Euler(0, 90, 0);         // the models face -X: now +Z
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
            }
            float tall = 1f;                                                   // the model's own height
            foreach (var s in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (s.sharedMesh != null) tall = Mathf.Max(s.sharedMesh.bounds.size.x, Mathf.Max(s.sharedMesh.bounds.size.y, s.sharedMesh.bounds.size.z));
            body.transform.localScale *= HeroHeight / Mathf.Max(0.001f, tall);
            // (deeper front to back: seen from the side the models were thin beside the original's figures)
            // (the m_ models already have the map sprite's shape: not stretched, sized like the 2D sprite on screen)
            if (!mapShape) body.transform.localScale = Vector3.Scale(body.transform.localScale, new Vector3(HeroDeep, 1, 1));
            // (taller, not wider: against a shop the original's figures stand two thirds of its height and are slim)
            h.size = size;
            h.go.transform.localScale = mapShape ? new Vector3(MapThin, MapTall, MapThin) * size : new Vector3(1, FigureTall, 1) * size;
            AnimationClip clip = null;
            foreach (var c in Resources.LoadAll<AnimationClip>("Ps23D/" + name)) if (c.name == "walk") clip = c;
            if (clip != null)
            {
                h.length = Mathf.Max(0.01f, clip.length);
                if (clip.legacy)
                {
                    h.legacy = body.GetComponent<Animation>() ?? body.AddComponent<Animation>();
                    h.legacy.playAutomatically = false;
                    h.legacy.AddClip(clip, "walk");
                    h.legacyClip = "walk";
                }
                else
                {
                    var animator = body.GetComponent<Animator>() ?? body.AddComponent<Animator>();
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    h.graph = PlayableGraph.Create(name);
                    h.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var output = AnimationPlayableOutput.Create(h.graph, "walk", animator);
                    h.walk = AnimationClipPlayable.Create(h.graph, clip);
                    output.SetSourcePlayable(h.walk);
                }
            }
            else Debug.LogWarning("[ps2] 3D: no walk for " + name);
            // The Tripo walks slide the hips back over a step and snap them forward at its end (the walk
            // was made to move on its own): on the map, where the game moves the figure, that looked
            // like walking on the spot and then jumping ahead. The hip is held over its place at the
            // walk's start, front to back and side to side; it still rises and falls.
            h.hip = null;
            foreach (var tr in body.GetComponentsInChildren<Transform>())
            {
                string n = tr.name.ToLowerInvariant();
                if (n.Contains("hip") || n.Contains("pelvis")) { h.hip = tr; break; }
            }
            if (h.hip != null && clip != null) { SampleWalk(h, 0); h.hipHome = h.go.transform.InverseTransformPoint(h.hip.position); }
            SetLayer(h.go);
        }

        public void Begin()
        {
            foreach (var h in heroes) if (h != null) h.used = false;
            foreach (var h in townsfolk.Values) h.used = false;
            foreach (var f in figures.Values) f.used = false;
            foreach (var p in persons.Values) p.used = false;
            foreach (var p in props.Values) p.used = false;
            lyingUsed = 0;
        }

        /// <summary>A party member at its feet's place on the map (px), facing the engine's way.</summary>
        /// <summary>A hero of the party as a Tripo model at their feet's place on the map (px): `set` "p_"
        /// for the fight models, "m_" for those made from the original's map sprites (HasModel).</summary>
        public void Party(int slot, int character, float x, float y, int facing, string set = "p_")
        {
            if (slot < 0 || slot >= heroes.Length) return;
            var h = heroes[slot] ?? (heroes[slot] = new Hero());
            if (h.character != character || h.set != set || h.go == null) LoadHero(h, character, set);
            Step(h, slot * 0.29f);
            Pose(h, x, y, facing >= 9 ? 90 : facing >= 6 ? -90 : facing >= 3 ? 180 : 0);      // up, down, left, right
        }

        // ---- townspeople as Tripo models (t_<key>, made from the owner's renders of their map sprites) ----
        readonly Dictionary<int, Hero> townsfolk = new Dictionary<int, Hero>();

        /// <summary>Each one's standing height in its map sprite (px), against the heroes' 30.</summary>
        static float SpriteTall(string key) => key switch
        {
            "child" => 23, "motavian" => 23, "dezolian" => 36, "young_woman" => 29, "old_man" => 29, "earthman" => 31, _ => 30,
        };

        /// <summary>A townsperson as its Tripo model at its feet's place on the map (px); `way` is the
        /// sprite's column (0 up, 1 down, 2 left, 3 right). False when there is no model for `key`.</summary>
        public bool Townsperson(int slot, string key, float x, float y, int way)
        {
            string name = "t_" + key;
            if (!HasModel(name)) return false;
            if (!townsfolk.TryGetValue(slot, out var h)) townsfolk[slot] = h = new Hero();
            if (h.model != name || h.go == null) LoadFigure(h, name, true, MapHeroSize * SpriteTall(key) / 30f);
            Step(h, slot * 0.37f + 0.11f);
            Pose(h, x, y, way == 0 ? 0 : way == 1 ? 180 : way == 2 ? -90 : 90);
            return true;
        }

        /// <summary>Each figure its own step, so the party's feet are not all in time: it sets off `shift`
        /// of a step on from the others, with a stride a few hundredths longer or shorter.</summary>
        static void Step(Hero h, float shift)
        {
            h.shift = Mathf.Repeat(shift, 1f);
            h.stride = 0.96f + 0.08f * Mathf.Repeat(shift * 2.7f, 1f);
        }

        void Pose(Hero h, float x, float y, float want)
        {
            h.used = true;
            float moved = 0;
            if (!h.placed) { h.yaw = want; h.phase = StandPhase; h.still = 1; }
            else
            {
                moved = Mathf.Sqrt((x - h.lastX) * (x - h.lastX) + (y - h.lastY) * (y - h.lastY)) / 32f;
                if (moved > 2f) moved = 0;                                   // put somewhere else, not walked
                h.yaw = Mathf.MoveTowardsAngle(h.yaw, want, 900f * Ps2Art.Dt);
            }
            h.placed = true; h.lastX = x; h.lastY = y;
            SnowKick(x, y, moved, h.yaw, h.size * HeroHeight, ref h.kick);
            // snow on them: building while they stand (PeopleSnowBuild s), shaken off quickly as they walk
            float lay = moved > 0 ? Mathf.Max(0, h.snow - Ps2Art.Dt * 3f)
                                   : Mathf.Min(1, h.snow + Ps2Art.Dt / Mathf.Max(0.1f, PeopleSnowBuild));
            if (!snowOn) lay = 0;
            if (h.block == null || Mathf.Abs(lay - h.snow) > 0.004f || lay == 0 && h.snow != 0)
            {
                h.snow = lay;
                h.block ??= new MaterialPropertyBlock();
                h.block.SetFloat("_SnowOK", h.snow);
                foreach (var r in h.go.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(h.block);
            }
            if (moved > 0)
            {
                if (h.still > 0.08f) h.phase += h.shift;     // setting off: at its own place in the step
                h.phase = Mathf.Repeat(h.phase + moved / (Stride * h.stride * HeroHeight * h.size), 1f); h.still = 0;
            }
            else if ((h.still += Ps2Art.Dt) > 0.08f)
            {   // standing: on to where the feet come together
                float rest = h.phase < 0.5f ? StandPhase : StandPhase + 0.5f;
                h.phase = Mathf.MoveTowards(h.phase, rest, 1.2f * Ps2Art.Dt);
            }
            h.go.transform.position = At(x, y);
            h.go.transform.rotation = Quaternion.Euler(0, h.yaw, 0);
            SampleWalk(h, h.phase * h.length);
            if (h.hip != null)
            {
                var rel = h.go.transform.InverseTransformPoint(h.hip.position);
                h.hip.position = h.go.transform.TransformPoint(new Vector3(h.hipHome.x, rel.y, h.hipHome.z));
            }
        }

        /// <summary>The figure's walk as it is `time` seconds in.</summary>
        static void SampleWalk(Hero h, float time)
        {
            if (h.legacy != null)
            {
                var st = h.legacy[h.legacyClip];
                st.enabled = true; st.weight = 1; st.time = time;
                h.legacy.Sample();
                st.enabled = false;
            }
            else if (h.graph.IsValid())
            {
                h.walk.SetTime(time);
                h.graph.Evaluate();
            }
        }

        // ---- flat figures -----------------------------------------------------------------------

        sealed class Figure
        {
            public GameObject go, shade;
            public MeshRenderer mr;
            public Texture tex;
            public bool used;
        }

        readonly Dictionary<int, Figure> figures = new Dictionary<int, Figure>();
        readonly Dictionary<Texture, Material> spriteMats = new Dictionary<Texture, Material>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        Material shadeMat;

        sealed class PropModel { public GameObject go; public string model; public bool used; }
        readonly Dictionary<int, PropModel> props = new Dictionary<int, PropModel>();

        /// <summary>A game object (a chest) as a model standing at (x, y) on the map (px), its front at y,
        /// `width` px wide; false where there is no such model (then it is drawn flat). Owner 2026-12-15.</summary>
        public bool Prop(int slot, string model, float x, float y, float width)
        {
            if (!HasModel(model)) return false;
            if (!props.TryGetValue(slot, out var p)) props[slot] = p = new PropModel();
            if (p.model != model || p.go == null)
            {
                if (p.go != null) UnityEngine.Object.Destroy(p.go);
                p.go = Place(model, root.transform, Gen2TownTurn, width / 32f);
                p.model = model;
                if (p.go == null) return false;
            }
            p.used = true;
            p.go.transform.position = At(x, y);
            return true;
        }

        /// <summary>A flat figure standing at (x, y) on the map (px): part `uv` of a texture, w x h px;
        /// `still`: facing south whatever the camera's turn (a door, a chest), else facing the camera (an effect).</summary>
        public void Flat(int slot, Texture2D tex, Rect uv, float x, float y, float w, float h, bool shadow, bool still = true)
        {
            if (tex == null) return;
            if (!figures.TryGetValue(slot, out var f))
            {
                figures[slot] = f = new Figure { go = new GameObject("figure " + slot) };
                f.go.transform.SetParent(root.transform, false);
                f.go.AddComponent<MeshFilter>().sharedMesh = quad;
                f.mr = f.go.AddComponent<MeshRenderer>();
                f.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                f.mr.receiveShadows = false;
                f.shade = new GameObject("shade " + slot);
                f.shade.transform.SetParent(root.transform, false);
                f.shade.AddComponent<MeshFilter>().sharedMesh = flat;
                if (shadeMat == null) shadeMat = new Material(blend) { mainTexture = Ps2Gen2Battle.Shadow() };
                var sr = f.shade.AddComponent<MeshRenderer>();
                sr.sharedMaterial = shadeMat;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                f.go.layer = f.shade.layer = Layer;
            }
            f.used = true;
            if (f.tex != tex)
            {
                if (!spriteMats.TryGetValue(tex, out var mat)) spriteMats[tex] = mat = new Material(sprite) { mainTexture = tex };
                f.mr.sharedMaterial = mat;
                f.tex = tex;
            }
            block.SetVector("_MainTex_ST", new Vector4(uv.width, uv.height, uv.x, uv.y));
            f.mr.SetPropertyBlock(block);
            f.go.SetActive(true);
            f.go.transform.position = At(x, y);
            // (owner 2026-12-15: an object - a door, a machine - stands still as drawn, facing south;
            // turned with the camera it looked to spin. People still face the camera.)
            f.go.transform.rotation = Quaternion.Euler(90 - Pitch, still ? 0 : Yaw, 0);
            f.go.transform.localScale = new Vector3(w / 32f, h / 32f, 1);
            f.shade.SetActive(shadow);
            if (shadow)
            {
                f.shade.transform.position = At(x, y - 1, 0.01f);
                f.shade.transform.localScale = new Vector3(18 / 32f, 1, 9 / 32f);
            }
        }

        // ---- townspeople: the original's sprites, scaled up and made round ----------------------------------------
        // Each row of the sprite's front picture becomes a rounded slice as wide as the figure is
        // there (two slices where the legs part); the front picture is laid on the front, the back
        // picture on the back. The legs swing from the hip as they walk, and the arms (cut off the body
        // beside the waist's width, from the shoulder down) swing from the shoulder the other way.

        static readonly string[] PersonKeys = { "young_man", "young_woman", "old_man", "child", "dezolian", "motavian", "esper", "earthman" };

        static readonly Dictionary<string, Ps2Sheet> gen2Sheets = new Dictionary<string, Ps2Sheet>();

        /// <summary>gen2's map sprites as a sheet laid out as the original's `like` (one cell for each
        /// of its frames): Resources/Ps2Gen2/`name`.png, or null.</summary>
        public static Ps2Sheet Gen2Sheet(string name, Ps2Sheet like)
        {
            if (gen2Sheets.TryGetValue(name, out var s)) return s;
            var img = Ps2Art.LoadImage("Ps2Gen2/" + name + ".png");
            int cols = like.cols, frames = Math.Max(1, like.frames), rows = Math.Max(1, (frames + cols - 1) / cols);
            if (img != null && img.w % cols == 0 && img.h % rows == 0)
                s = new Ps2Sheet { img = img, key = "gen2 " + name, cols = cols, rows = rows, cellW = img.w / cols, cellH = img.h / rows, frames = frames };
            return gen2Sheets[name] = s;
        }

        /// <summary>The townspeople drawn as 3D figures (the rest, animals, chests and doors, stay flat).</summary>
        public static bool IsPerson(string key) => key != null && Array.IndexOf(PersonKeys, key) >= 0;

        sealed class PersonKind
        {
            public Mesh body, legL, legR, armL, armR;
            public Vector3 hipL, hipR, shoulderL, shoulderR;
            public Material mat;
        }

        sealed class Person
        {
            public GameObject go;
            public Transform legL, legR, armL, armR;
            public PersonKind kind;
            public float phase, yaw, lastX, lastY, still;
            public bool placed, used;
        }

        readonly Dictionary<string, PersonKind> kinds = new Dictionary<string, PersonKind>();
        readonly Dictionary<int, Person> persons = new Dictionary<int, Person>();

        /// <summary>Scale2x (EPX): twice the size, the stairs along a slanting edge made smooth and
        /// the edges kept sharp. `px` is w x h, rows from the top.</summary>
        static Color32[] Scale2x(Color32[] px, int w, int h)
        {
            var o = new Color32[w * h * 4];
            bool Same(Color32 a, Color32 b) => a.a == 0 && b.a == 0 || a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
            Color32 At2(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? default : px[y * w + x];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 e = px[y * w + x], b = At2(x, y - 1), d = At2(x - 1, y), f = At2(x + 1, y), hh = At2(x, y + 1);
                    int i = (y * 2) * w * 2 + x * 2;
                    o[i] = Same(d, b) && !Same(b, f) && !Same(d, hh) ? d : e;
                    o[i + 1] = Same(b, f) && !Same(b, d) && !Same(f, hh) ? f : e;
                    o[i + w * 2] = Same(d, hh) && !Same(d, b) && !Same(hh, f) ? d : e;
                    o[i + w * 2 + 1] = Same(hh, f) && !Same(d, hh) && !Same(b, f) ? f : e;
                }
            return o;
        }

        /// <summary>Each flat colour darker towards its edge: by up to `dark` where it meets another
        /// colour, nothing from `reach` pixels in.</summary>
        static void Rounded(Color32[] px, int w, int h, int reach, float dark)
        {
            bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;
            var dist = new int[px.Length];
            var todo = new Queue<int>();
            for (int i = 0; i < px.Length; i++)
            {
                int x = i % w, y = i / w;
                bool edge = x > 0 && !Same(px[i], px[i - 1]) || x < w - 1 && !Same(px[i], px[i + 1])
                         || y > 0 && !Same(px[i], px[i - w]) || y < h - 1 && !Same(px[i], px[i + w]);
                dist[i] = edge ? 0 : int.MaxValue;
                if (edge) todo.Enqueue(i);
            }
            while (todo.Count > 0)
            {
                int i = todo.Dequeue(), d = dist[i] + 1, x = i % w;
                if (d > reach) continue;
                void Go(int j) { if (dist[j] > d) { dist[j] = d; todo.Enqueue(j); } }
                if (x > 0) Go(i - 1);
                if (x < w - 1) Go(i + 1);
                if (i >= w) Go(i - w);
                if (i + w < px.Length) Go(i + w);
            }
            for (int i = 0; i < px.Length; i++)
            {
                float t = 1 - Mathf.Min(dist[i], reach) / (float)reach, f = 1 - dark * t * t;
                var c = px[i];
                px[i] = new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), 255);
            }
        }

        /// <summary>Each pixel with the 8 round it (1 2 1 each way), not across `half` (where the
        /// front picture meets the back one).</summary>
        static Color32[] Smooth(Color32[] px, int w, int h, int half)
        {
            var o = new Color32[px.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= w || yy >= h || xx / half != x / half) continue;   // (each picture on its own)
                            int k = (dx == 0 ? 2 : 1) * (dy == 0 ? 2 : 1);
                            var c = px[yy * w + xx];
                            r += c.r * k; g += c.g * k; b += c.b * k; n += k;
                        }
                    o[y * w + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
                }
            return o;
        }

        /// <summary>A kind of townsperson, from the original's sprite sheet (Ps2Art), scaled up four
        /// times (Scale2x twice): 128 px a unit.</summary>
        PersonKind Kind(string key, Ps2Sheet sheet, int frontCell, int backCell, Ps2Sheet sizeOf = null, int sizeCell = 0)
        {
            // the original's sprites go up four times; gen2's (sizeOf: the original's sheet, whose
            // figure's height it takes) are drawn at about twice the size, and go up twice
            int up = sizeOf == null ? 4 : 2;
            if (kinds.TryGetValue(key, out var kind)) return kind;
            int cells = Math.Max(1, sheet.frames);
            int ow = sheet.cellW, oh = sheet.cellH;
            Color32[] Cell(int c)
            {
                var a = new Color32[ow * oh];
                int cx = (c % sheet.cols) * ow, cy = (c / sheet.cols) * oh;
                for (int y = 0; y < oh; y++)
                    for (int x = 0; x < ow; x++) a[y * ow + x] = sheet.img.px[(cy + y) * sheet.img.w + cx + x];
                return up == 4 ? Scale2x(Scale2x(a, ow, oh), ow * 2, oh * 2) : Scale2x(a, ow, oh);
            }
            int cw = ow * up, ch = oh * up;
            // the sheets that turn (12 frames: down, up, left, right, 3 each in the party's; the
            // townspeople's in their own order, the same columns for left and right) give the sides too
            int row12 = frontCell / 12 * 12;
            bool turns = cells >= 12 && row12 + 10 < cells;
            var pics = turns ? new[] { Cell(frontCell), Cell(backCell), Cell(row12 + 7), Cell(row12 + 10) }
                             : new[] { Cell(frontCell), Cell(backCell) };
            Color32 P(int cell, int x, int y) => pics[cell][y * cw + x];                          // y from the top
            int front = 0, back = 1;
            int Count(int cell) { int n = 0; for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) if (P(cell, x, y).a > 128) n++; return n; }
            if (Count(back) < Count(front) * 0.6f) back = front;              // no back picture (the child)
            bool sides = turns && Count(2) > 0 && Count(3) > 0;
            int panels = sides ? 4 : 2;                                       // front, back (, left, right)
            var panelCell = new[] { front, back, 2, 3 };

            // the picture: front, back (, the left and right sides), the colour spread out past their edges
            int TW = cw * panels;
            var px = new Color32[TW * ch];
            var on = new bool[TW * ch];
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                    for (int q = 0; q < panels; q++)
                    {
                        var f = P(panelCell[q], x, y);
                        int i = (ch - 1 - y) * TW + q * cw + x;
                        px[i] = f; on[i] = f.a > 128;
                    }
            // the black outline round the sprite comes off (on a round figure it would be a dark band
            // down its sides): dark pixels at the edge, a few deep (one original pixel is 4 here)
            for (int pass = 0; pass < (up == 4 ? 5 : 3); pass++)
            {
                var next = (bool[])on.Clone();
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < TW; x++)
                    {
                        int i = y * TW + x;
                        var c = px[i];
                        if (!on[i] || c.r + c.g + c.b > 90) continue;
                        bool edge = x % cw == 0 || x % cw == cw - 1 || y == 0 || y == ch - 1
                                    || !on[i - 1] || !on[i + 1] || !on[i - TW] || !on[i + TW];
                        if (edge) next[i] = false;
                    }
                on = next;
            }
            for (int pass = 0; pass < 16; pass++)
            {
                var next = (bool[])on.Clone();
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < TW; x++)
                    {
                        int i = y * TW + x;
                        if (on[i]) continue;
                        int r = 0, g = 0, b = 0, n = 0;
                        void Take(int j) { if (on[j]) { r += px[j].r; g += px[j].g; b += px[j].b; n++; } }
                        if (x % cw != 0) Take(i - 1);
                        if (x % cw != cw - 1) Take(i + 1);
                        if (y > 0) Take(i - TW);
                        if (y < ch - 1) Take(i + TW);
                        if (n > 0) { px[i] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255); next[i] = true; }
                    }
                on = next;
            }
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            // the original's (4 times up): its picture twice as fine again, each flat colour shaded
            // darker towards where it meets another (so it looks rounded, as a painted one), and
            // the steps along its edges smoothed (each picture on its own)
            var tpx = px; int tw = TW, th = ch;
            if (up == 4)
            {
                tpx = Scale2x(px, TW, ch); tw = TW * 2; th = ch * 2;
                Rounded(tpx, tw, th, 10, 0.25f);
                tpx = Smooth(tpx, tw, th, cw * 2);
            }
            // the owner's repainted figure where there is one (tools/gen_3d_people.py: the same
            // pictures side by side, fitted onto these pictures' outlines), else these pictures
            var t = Resources.Load<Texture2D>("Ps23D/People/" + key.Replace(' ', '_'));
            if (t != null) { t.wrapMode = TextureWrapMode.Clamp; t.anisoLevel = 4; }
            else
            {
                t = new Texture2D(tw, th, TextureFormat.RGBA32, true) { name = "person " + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                t.SetPixels32(tpx);
                t.Apply(true, true);
            }

            // the front picture's shape: runs of figure along each row
            bool Solid(int x, int y) => x >= 0 && x < cw && y >= 0 && y < ch && P(front, x, y).a > 128;
            List<(int x0, int x1)> Runs(int y)
            {
                var runs = new List<(int, int)>();
                bool C(int x) => Solid(x, y) || Solid(x, y + 1);             // two rows at a time
                for (int x = 0; x < cw;)
                {
                    if (!C(x)) { x++; continue; }
                    int x0 = x;
                    while (x < cw && C(x)) x++;
                    if (x - x0 >= 6) runs.Add((x0, x - 1));
                }
                return runs;
            }
            int top = 0, bottom = ch - 1;
            while (top < ch && Runs(top).Count == 0) top++;
            while (bottom > top && Runs(bottom).Count == 0) bottom--;
            float mid = 0; int midN = 0;
            for (int y = top; y <= bottom; y++) foreach (var (x0, x1) in Runs(y)) { mid += (x0 + x1 + 1) / 2f; midN++; }
            mid = midN > 0 ? mid / midN : cw / 2f;
            // the legs: the sprites draw them touching, a dark line between them down the middle; the
            // longest such line in the lower half, figure on both sides, runs from the hip down
            int hip = bottom + 1, split = -1;
            {
                // (gen2's draw a gap between the legs instead: see-through counts as the line)
                bool Dark(int x, int y) { var c = P(front, x, y); return c.a > 128 && c.r + c.g + c.b < 90; }
                int from = top + (bottom - top) / 2, bestLen = 0, bestX = -1, bestTop = 0;
                for (int x = (int)mid - 8; x <= (int)mid + 8; x++)
                {
                    int len = 0;
                    for (int y = bottom; y >= from; y--)
                    {
                        if ((Dark(x, y) || !Solid(x, y)) && Solid(x - 6, y) && Solid(x + 6, y)) { if (++len > bestLen) { bestLen = len; bestX = x; bestTop = y; } }
                        else len = 0;
                    }
                }
                if (bestLen >= 12 && bestLen >= (bottom - from) / 3)
                {
                    int x2 = bestX, at = bestTop + bestLen / 2;
                    while (x2 < cw - 1 && Dark(x2 + 1, at)) x2++;
                    hip = bestTop; split = (bestX + x2) / 2;
                }
            }

            // the arms: below the neck (the narrowest row of the upper body), whatever reaches past
            // the waist (the narrowest row of the lower body) on either side, down to where nothing does
            int armTop = -1, armBot = -1, c0 = 0, c1 = cw - 1;
            {
                (int a, int b) Ext(int y)
                {
                    int a = cw, b = -1;
                    for (int x = 0; x < cw; x++) if (Solid(x, y)) { if (a == cw) a = x; b = x; }
                    return (a, b);
                }
                int h = bottom - top, neck = -1, core = -1, nw = int.MaxValue, coreW = int.MaxValue;
                for (int y = top + h * 15 / 100; y <= top + h * 45 / 100; y++) { var (a, b) = Ext(y); if (b >= a && b - a <= nw) { nw = b - a; neck = y; } }
                for (int y = top + h / 2; y <= bottom - h * 15 / 100; y++) { var (a, b) = Ext(y); if (b >= a && b - a < coreW) { coreW = b - a; core = y; } }
                if (neck >= 0 && core > neck)
                {
                    (c0, c1) = Ext(core);
                    for (int y = neck + 1; y < core; y++)
                    {
                        var (a, b) = Ext(y);
                        if (a <= c0 - 6 || b >= c1 + 6) { if (armTop < 0) armTop = y; armBot = y; }
                        else if (armTop >= 0) break;
                    }
                    if (armBot >= hip) armBot = hip - 1;
                    if (armTop < 0 || armBot - armTop < 16) armTop = armBot = -1;
                }
            }
            // a row's runs cut into parts: 0 body, 1 and 2 the legs, 3 and 4 the arms
            List<(int x0, int x1, int part)> Pieces(int y)
            {
                var list = new List<(int x0, int x1, int part)>();
                foreach (var (x0, x1) in Runs(y))
                {
                    if (y >= hip)
                    {
                        if (x0 < split - 4 && x1 > split + 5) { list.Add((x0, split, 1)); list.Add((split + 1, x1, 2)); }
                        else list.Add((x0, x1, (x0 + x1) / 2f <= split ? 1 : 2));
                        continue;
                    }
                    int part = 0;
                    if (armTop < 0 || y < armTop || y > armBot) { list.Add((x0, x1, part)); continue; }
                    int b0 = x0, b1 = x1;
                    if (x0 < c0 && Math.Min(x1, c0 - 1) - x0 >= 5) { list.Add((x0, Math.Min(x1, c0 - 1), 3)); b0 = c0; }
                    if (x1 > c1 && x1 - Math.Max(x0, c1 + 1) >= 5) { list.Add((Math.Max(x0, c1 + 1), x1, 4)); b1 = c1; }
                    if (b1 - b0 >= 5) list.Add((b0, b1, part));
                }
                return list;
            }

            var parts = new (List<Vector3> v, List<Vector3> n, List<Vector2> u, List<int> t)[5];
            for (int i = 0; i < 5; i++) parts[i] = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
            const int Half = 6;                                              // slices round half a ring
            // with the sides: four sections a ring (front, the figure's left (+X), back, right), each
            // its own picture; without: two halves (front, back)
            int Sections = sides ? 4 : 2, Q = sides ? 4 : Half, RingN = Sections * (Q + 1);
            // the side pictures' extent each row (the figure's depth there, its front to the left in
            // the left picture, to the right in the right one)
            var sideRows = new (int a, int b)[2, ch];
            for (int sd = 0; sd < (sides ? 2 : 0); sd++)
            {
                int ga = cw, gb = -1;
                for (int y = 0; y < ch; y++)
                {
                    int a = cw, b = -1;
                    for (int x = 0; x < cw; x++) if (P(2 + sd, x, y).a > 128) { if (a == cw) a = x; b = x; }
                    sideRows[sd, y] = (a, b);
                    if (b >= a) { ga = Math.Min(ga, a); gb = Math.Max(gb, b); }
                }
                for (int y = 0; y < ch; y++) if (sideRows[sd, y].b < sideRows[sd, y].a) sideRows[sd, y] = (ga, gb);   // (a row with none: the whole side)
            }
            float S = 1 / 128f;                                              // a (scaled) sprite pixel, in units
            if (sizeOf != null)
            {   // as tall as the original's figure (its rows at 4 times, 128 a unit)
                int rows = 0;
                int sx = sizeCell % sizeOf.cols * sizeOf.cellW, sy = sizeCell / sizeOf.cols * sizeOf.cellH;
                for (int y = 0; y < sizeOf.cellH; y++)
                    for (int x = 0; x < sizeOf.cellW; x++)
                        if (sizeOf.img.px[(sy + y) * sizeOf.img.w + sx + x].a > 128) { rows++; break; }
                if (rows > 0) S = rows * 4 / 128f / (bottom - top + 1);
            }
            // a ring: its sections one after the other, Q+1 points each (the ends shared in place)
            int Ring(int part, float y, int x0, int x1)
            {
                var (v, n, u, _) = parts[part];
                int first = v.Count;
                float cx = (x0 + x1 + 1) / 2f, hw = (x1 - x0 + 1) / 2f, hd = Mathf.Min(hw * (part == 0 ? 0.95f : 1f), 24f);   // (nearly as deep as wide)
                int row = Mathf.Clamp((int)y, 0, ch - 1);
                for (int sec = 0; sec < Sections; sec++)
                    for (int k = 0; k <= Q; k++)
                    {
                        // sides: front 1.25..1.75 pi, left 1.75..2.25, back 0.25..0.75, right 0.75..1.25;
                        // halves: front 1..2 pi, back 0..1
                        float a = sides ? Mathf.PI * (1.25f + 0.5f * sec + 0.5f * k / Q) : Mathf.PI * ((sec == 0 ? 1 : 0) + k / (float)Q);
                        float x = cx + Mathf.Cos(a) * hw, z = Mathf.Sin(a) * hd;
                        v.Add(new Vector3((x - mid) * S, (bottom + 1 - y) * S, z * S));
                        n.Add(new Vector3(Mathf.Cos(a) / hw, 0, Mathf.Sin(a) / hd).normalized);
                        float xs = Mathf.Clamp(x, 0.5f, cw - 0.5f), us;
                        int panel = sides ? new[] { 0, 2, 1, 3 }[sec] : sec;
                        if (panel == 0) us = xs;                                       // the front: as drawn
                        else if (panel == 1) us = cw + cw - xs;                        // the back: seen from behind
                        else
                        {   // a side: front to back across the side picture's row
                            var (sa, sb) = sideRows[panel - 2, row];
                            float t = (z + hd) / (2 * hd), along = panel == 2 ? sa + t * (sb + 1 - sa) : sb + 1 - t * (sb + 1 - sa);
                            us = panel * cw + Mathf.Clamp(along, 0.5f, cw - 0.5f);
                        }
                        u.Add(new Vector2(us / TW, 1 - y / ch));
                    }
                return first;
            }
            void Join(int part, int a, int b)                                // ring a above ring b
            {
                for (int sec = 0; sec < Sections; sec++)
                    for (int k = 0; k < Q; k++)
                    {
                        int i0 = a + sec * (Q + 1) + k, i1 = i0 + 1, j0 = b + sec * (Q + 1) + k, j1 = j0 + 1;
                        Tri(part, i0, i1, j0); Tri(part, i1, j1, j0);
                    }
            }
            void Tri(int part, int a, int b, int c)
            {
                var (v, n, _, tl) = parts[part];
                var out_ = n[a] + n[b] + n[c];
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), out_) >= 0) { tl.Add(a); tl.Add(b); tl.Add(c); }
                else { tl.Add(a); tl.Add(c); tl.Add(b); }
            }
            void Cap(int part, int ring, bool up)
            {
                var (v, n, u, _) = parts[part];
                var c = Vector3.zero; var cu = Vector2.zero;
                for (int k = 0; k < RingN; k++) c += v[ring + k];
                c /= RingN; cu = u[ring + Q / 2];                             // (the front picture's colour: between the pictures is nothing)
                int ci = v.Count;
                v.Add(c); n.Add(up ? Vector3.up : Vector3.down); u.Add(cu);
                var tl = parts[part].t;
                for (int k = 0; k < RingN - 1; k++)
                {
                    int a = ring + k, b = ring + k + 1;
                    if (k % (Q + 1) == Q) continue;                          // the seam between sections: the same place
                    if (Vector3.Dot(Vector3.Cross(v[b] - v[a], c - v[a]), up ? Vector3.up : Vector3.down) >= 0) { tl.Add(a); tl.Add(b); tl.Add(ci); }
                    else { tl.Add(a); tl.Add(ci); tl.Add(b); }
                }
            }

            // follow each run down the rows: a run goes on from the one above if they overlap one to
            // one (and are the same part); else the one above is closed and a new one starts
            var open = new List<(int part, int x0, int x1, int ring)>();
            for (int y = top; y <= bottom + 3; y += 4)
            {
                var runs = y <= bottom ? Pieces(y) : new List<(int x0, int x1, int part)>();
                var now = new List<(int part, int x0, int x1, int ring)>();
                var used = new bool[open.Count];
                foreach (var (x0, x1, part) in runs)
                {
                    int match = -1, matches = 0;
                    for (int i = 0; i < open.Count; i++)
                        if (open[i].part == part && open[i].x0 <= x1 && x0 <= open[i].x1) { match = i; matches++; }
                    int ring = Ring(part, y, x0, x1);
                    if (matches == 1 && !used[match])
                    {
                        int others = 0;
                        foreach (var (a0, a1, ap) in runs) if (ap == part && a0 <= open[match].x1 && open[match].x0 <= a1) others++;
                        if (others == 1) { Join(part, open[match].ring, ring); used[match] = true; now.Add((part, x0, x1, ring)); continue; }
                    }
                    Cap(part, ring, true);
                    now.Add((part, x0, x1, ring));
                }
                for (int i = 0; i < open.Count; i++) if (!used[i]) Cap(open[i].part, open[i].ring, false);
                open = now;
            }

            kind = new PersonKind { mat = new Material(lit) { mainTexture = t } };
            Mesh Make(int part, int pivotRow, out Vector3 pivot)
            {
                var (v, n, u, tl) = parts[part];
                pivot = Vector3.zero;
                if (v.Count == 0) return null;
                if (part != 0)
                {
                    float x = 0; foreach (var p in v) x += p.x;
                    pivot = new Vector3(x / v.Count, (bottom + 1 - pivotRow) * S, 0);
                    for (int i = 0; i < v.Count; i++) v[i] -= pivot;
                }
                var m = new Mesh { name = key + " " + part };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(tl, 0);
                m.RecalculateBounds();
                return m;
            }
            kind.body = Make(0, 0, out _);
            kind.legL = Make(1, hip, out kind.hipL);
            kind.legR = Make(2, hip, out kind.hipR);
            kind.armL = Make(3, armTop + 4, out kind.shoulderL);           // (turning a little below the top: the shoulder)
            kind.armR = Make(4, armTop + 4, out kind.shoulderR);
            return kinds[key] = kind;
        }

        /// <summary>A townsperson or one of the party standing at their feet's place on the map (px):
        /// `sheet` is their original sprite sheet, `frontCell` and `backCell` their pictures from the
        /// front and back, `way` where they face now (0 up, 1 down, 2 left, 3 right).</summary>
        public void PersonAt(int slot, string key, Ps2Sheet sheet, int frontCell, int backCell, int way, float x, float y,
                             Ps2Sheet sizeOf = null, int sizeCell = 0)
        {
            if (sheet == null) return;
            var kind = Kind(key, sheet, frontCell, backCell, sizeOf, sizeCell);
            if (!persons.TryGetValue(slot, out var p) || p.kind != kind)
            {
                if (p != null) UnityEngine.Object.Destroy(p.go);
                persons[slot] = p = new Person { kind = kind, go = new GameObject("person " + slot) };
                p.go.transform.SetParent(root.transform, false);
                Transform Piece(string name, Mesh mesh, Vector3 at)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(p.go.transform, false);
                    go.transform.localPosition = at;
                    if (mesh != null)
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        go.AddComponent<MeshRenderer>().sharedMaterial = kind.mat;
                    }
                    return go.transform;
                }
                Piece("body", kind.body, Vector3.zero);
                p.legL = Piece("left leg", kind.legL, kind.hipL);
                p.legR = Piece("right leg", kind.legR, kind.hipR);
                p.armL = Piece("left arm", kind.armL, kind.shoulderL);
                p.armR = Piece("right arm", kind.armR, kind.shoulderR);
                SetLayer(p.go);
            }
            p.used = true;
            float want = way == 0 ? 180 : way == 1 ? 0 : way == 2 ? 90 : -90;   // (the figure faces -Z, down the map)
            float moved = 0;
            if (!p.placed) p.yaw = want;
            else
            {
                moved = Mathf.Sqrt((x - p.lastX) * (x - p.lastX) + (y - p.lastY) * (y - p.lastY)) / 32f;
                if (moved > 2f) moved = 0;
                p.yaw = Mathf.MoveTowardsAngle(p.yaw, want, 900f * Ps2Art.Dt);
            }
            p.placed = true; p.lastX = x; p.lastY = y;
            if (moved > 0) { p.phase = Mathf.Repeat(p.phase + moved / 1.1f, 1f); p.still = 0; }
            else if ((p.still += Ps2Art.Dt) > 0.08f)
            {   // standing: the legs come together
                float rest = p.phase < 0.25f ? 0 : p.phase < 0.75f ? 0.5f : 1f;
                p.phase = Mathf.Repeat(Mathf.MoveTowards(p.phase, rest, 1.5f * Ps2Art.Dt), 1f);
            }
            float swing = Mathf.Sin(p.phase * 2 * Mathf.PI) * 26f;
            p.legL.localRotation = Quaternion.Euler(swing, 0, 0);
            p.legR.localRotation = Quaternion.Euler(-swing, 0, 0);
            p.armL.localRotation = Quaternion.Euler(-swing * 0.8f, 0, 0);    // each arm with the other side's leg
            p.armR.localRotation = Quaternion.Euler(swing * 0.8f, 0, 0);
            p.go.SetActive(true);
            p.go.transform.position = At(x, y);
            p.go.transform.rotation = Quaternion.Euler(0, p.yaw, 0);
            p.go.transform.localScale = new Vector3(1.15f, 1.15f * FigureTall, 1.15f) * PeopleSize;   // as tall as the party beside them
        }

        readonly List<(GameObject go, MeshRenderer mr)> lying = new List<(GameObject, MeshRenderer)>();
        int lyingUsed;

        /// <summary>A picture lying on the ground: its top left at (x, y) on the map (px), w x h px.</summary>
        public void Lie(Texture2D tex, float x, float y, float w, float h)
        {
            if (tex == null) return;
            if (lyingUsed == lying.Count)
            {
                var go = new GameObject("lying");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = flat;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.layer = Layer;
                lying.Add((go, r));
            }
            var (g, mr) = lying[lyingUsed++];
            if (!spriteMats.TryGetValue(tex, out var mat)) spriteMats[tex] = mat = new Material(sprite) { mainTexture = tex };
            mr.sharedMaterial = mat;
            g.SetActive(true);
            g.transform.position = At(x + w / 2, y + h / 2, 0.015f);
            g.transform.localScale = new Vector3(w / 32f, 1, h / 32f);
        }

        public void End()
        {
            for (int i = lyingUsed; i < lying.Count; i++) lying[i].go.SetActive(false);
            foreach (var h in heroes) if (h?.go != null) { h.go.SetActive(h.used); if (!h.used) h.placed = false; }
            foreach (var h in townsfolk.Values) if (h.go != null) { h.go.SetActive(h.used); if (!h.used) h.placed = false; }
            foreach (var f in figures.Values) if (!f.used) { f.go.SetActive(false); f.shade.SetActive(false); }
            foreach (var p in props.Values) if (p.go != null) p.go.SetActive(p.used);
            foreach (var p in persons.Values) if (!p.used) { p.go.SetActive(false); p.placed = false; }
            if (fogOn)
            {   // the fog of war: no one shows where it is still dark
                foreach (var f in figures.Values) if (f.used && !SeenAt(f.go.transform.position)) { f.go.SetActive(false); f.shade.SetActive(false); }
                foreach (var p in persons.Values) if (p.used && !SeenAt(p.go.transform.position)) p.go.SetActive(false);
                foreach (var h in townsfolk.Values) if (h.used && h.go != null && !SeenAt(h.go.transform.position)) h.go.SetActive(false);
            }
        }

        bool SeenAt(Vector3 w) => Seen(Mathf.FloorToInt(w.x), Mathf.FloorToInt(-w.z));

        // ---- the camera -------------------------------------------------------------------------

        /// <summary>Looks at (x, y) on the map (px) from the south, tilted, so that `across` px of
        /// ground fit the width there. `area`: the part of the screen to draw in (GUI's way round).</summary>
        public static bool EdgeStop = true;                  // (-ps2edgestop 0: the view runs past the map's edges, as before)
        int mapPxW, mapPxH;                                  // the map built last, px (for EdgeStop)

        public void Aim(float x, float y, float across, Rect area)
        {
            cam.pixelRect = new Rect(area.x, Screen.height - area.yMax, area.width, area.height);
            float aspect = area.width / Mathf.Max(1f, area.height);
            ZoomCapped = false;
            if (fogOn && seenX1 >= seenX0)
            {   // the fog of war: no further out than the explored land, the view kept over it
                float most = Mathf.Max(320f, Mathf.Max((seenX1 - seenX0 + 1) * 32f, (seenY1 - seenY0 + 1) * 32f * aspect));
                if (across >= most) { across = most; ZoomCapped = true; }
                var look = At(x, y) + pan;
                look.x = Mathf.Clamp(look.x, seenX0, seenX1 + 1);
                look.z = Mathf.Clamp(look.z, -(seenY1 + 1), -seenY0);
                pan = look - At(x, y);
            }
            // (tilted, the ground runs 1/sin(pitch) further top to bottom than across: closer by the root
            // of that, the ground on screen is as much as the flat view's)
            // (a gen2 town: the ground across as wide as the 2D view's, as its buildings were sized)
            float d = across * (flatZoom ? 1f : Mathf.Sqrt(Mathf.Sin(Pitch * Mathf.Deg2Rad))) / 64f / (Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * aspect);
            aimDistance = d;
            cam.transform.rotation = Quaternion.Euler(Pitch, Yaw, 0);
            cam.transform.position = At(x, y) + pan - cam.transform.forward * d;
            var edge = Vector3.zero;
            if (EdgeStop && !fogOn && Mathf.Abs(Mathf.DeltaAngle(Yaw, 0)) < 0.5f && mapPxW > 0 && mapPxH > 0)
            {   // the view stops at the map's edges, as the 2D one does: the ground seen (along the middle of
                // the view across, and its bottom and top in the middle) kept on the map, or centred on it
                // where the map is smaller than the view
                Vector3 Hit(float vx, float vy)
                {
                    var r = cam.ViewportPointToRay(new Vector3(vx, vy, 0));
                    return r.direction.y < -0.01f ? r.origin + r.direction * (-r.origin.y / r.direction.y) : r.origin + r.direction * d * 4;
                }
                Vector3 l = Hit(0, 0.5f), rr = Hit(1, 0.5f), bot = Hit(0.5f, 0), topv = Hit(0.5f, 1);
                float mw = mapPxW / 32f, mh = mapPxH / 32f, dx = 0, dz = 0;
                if (rr.x - l.x >= mw) dx = mw / 2 - (l.x + rr.x) / 2;
                else if (l.x < 0) dx = -l.x;
                else if (rr.x > mw) dx = mw - rr.x;
                if (topv.z - bot.z >= mh) dz = -mh / 2 - (bot.z + topv.z) / 2;
                else if (topv.z > 0) dz = -topv.z;
                else if (bot.z < -mh) dz = -mh - bot.z;
                edge = new Vector3(dx, 0, dz);              // (this frame's: the view comes back to the party as it walks away from the edge)
                cam.transform.position += edge;
            }
            cam.farClipPlane = d * 4 + 100;
            cam.nearClipPlane = Mathf.Max(0.5f, d * 0.2f);
            StripHeights(d * Mathf.Sin(Pitch * Mathf.Deg2Rad), At(x, y) + pan + edge);
            FxFrame(At(x, y) + pan + edge, d);
            // the see-through hole in a dungeon's overhead ceiling (Ps2Hole.cginc), round the party's middle
            var toParty = (At(x, y) + Vector3.up * 0.45f - cam.transform.position).normalized;
            Shader.SetGlobalVector("_Ps2HoleCam", cam.transform.position);
            Shader.SetGlobalVector("_Ps2HoleDir", new Vector4(toParty.x, toParty.y, toParty.z, ceiling != null ? HoleSize * Fov * Mathf.Deg2Rad : 0));
            var face = Quaternion.Euler(90 - Pitch, 0, 0);                    // the flat pictures stand still, facing south (owner 2026-12-15)
            foreach (var b in billboards) if (b != null) b.rotation = face;
        }

        // ---- the camera turned and moved by the player (not in the original) ---------------------

        /// <summary>How far the camera is turned round the place it looks at (degrees; 0: from the south).</summary>
        public float Yaw;
        Vector3 pan;                                    // how far the place it looks at is moved off the party
        float aimDistance = 10;
        readonly List<Transform> billboards = new List<Transform>();

        /// <summary>Moves the view as a finger or the mouse dragged the ground by `screen` pixels
        /// (the screen's way up).</summary>
        public void PanBy(Vector2 screen)
        {
            float k = 2 * aimDistance * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1f, cam.pixelRect.height);
            var turn = Quaternion.Euler(0, Yaw, 0);
            Vector3 right = turn * Vector3.right, ahead = turn * Vector3.forward;
            pan -= right * screen.x * k + ahead * screen.y * k / Mathf.Sin(Pitch * Mathf.Deg2Rad);
            if (pan.magnitude > 40) pan = pan.normalized * 40;
        }

        /// <summary>Eases the view back onto the party (it is walking), `t` of the way.</summary>
        public void Recentre(float t) => pan *= 1 - Mathf.Clamp01(t);

        /// <summary>The view as it was: from the south, on the party.</summary>
        public void ResetView() { Yaw = 0; pan = Vector3.zero; }

        public bool Moved => Yaw != 0 || pan.sqrMagnitude > 1e-6f;
    }
}
