// Ps2Battle3D.cs - the enemies of a fight as 3D models (the 3D mode; not in the original).
//
// tripo/enemies has a model for 35 of the enemies, in two colourings: the HD views' (with GEN 2
// graphics) and the Mega Drive sprites' (ORIGINAL). tools/gen_3d_enemies.cjs cuts them down into
// Resources/Ps23D (e_SHAPE.glb, e_ID_c / e_ID_o textures, e_SHAPE_n normal maps) and
// enemy_models.txt says, a line an enemy: its number, its texture's name, its shape's name.
//
// The models stand in a small room of their own (a layer no other camera sees), seen from the
// front by an orthographic camera that looks at the 320 x 224 picture of the fight: each model's
// feet where the sprite's are, the sprite's size, a little turn to and fro so it reads as solid.
// The picture goes to a RenderTexture that the fight draws under its party and effects.
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed class Ps2Battle3D
    {
        public const int W = 320, H = 224, Scale = 4;
        const int Layer = 29;
        static readonly Vector3 Room = new Vector3(40000, 40000, 40000);   // far from everything else

        struct Entry { public string texture, shape; }
        static Dictionary<int, Entry> table;
        static Shader litBump, lit;

        /// <summary>Which enemies have a model, from enemy_models.txt; false if the game has none.</summary>
        static bool Load()
        {
            if (table != null) return table.Count > 0;
            table = new Dictionary<int, Entry>();
            var txt = Resources.Load<TextAsset>("Ps23D/enemy_models");
            if (txt == null) return false;
            foreach (var line in txt.text.Split('\n'))
            {
                var w = line.Trim().Split(' ');
                if (w.Length == 3 && int.TryParse(w[0], out int id)) table[id] = new Entry { texture = w[1], shape = w[2] };
            }
            litBump = Resources.Load<Shader>("Ps23D/Ps2LitBump");
            lit = Resources.Load<Shader>("Ps23D/Ps2Lit");
            return table.Count > 0 && litBump != null && litBump.isSupported;
        }

        public static bool Available => Load();
        public static bool Has(int id) => Load() && table.ContainsKey(id);

        // ---- the room ---------------------------------------------------------------------------

        GameObject root;
        Camera cam;
        Light sun;
        RenderTexture rt;
        readonly Dictionary<string, (GameObject prefab, Material mat)> models = new Dictionary<string, (GameObject, Material)>();

        sealed class Figure
        {
            public GameObject holder, body;
            public string key;
            public Vector3 size;            // the model's own width, height and depth, as it stands
        }
        readonly Figure[] figures = new Figure[8];

        void Build()
        {
            root = new GameObject("fight 3D");
            root.transform.position = Room;
            Object.DontDestroyOnLoad(root);
            var cgo = new GameObject("camera");
            cgo.transform.SetParent(root.transform, false);
            cam = cgo.AddComponent<Camera>();
            cam.enabled = false;                                  // drawn by hand, once a frame
            cam.orthographic = true;
            cam.orthographicSize = H / 2f;
            cam.aspect = W / (float)H;
            cam.nearClipPlane = 1; cam.farClipPlane = 2000;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << Layer;
            cam.allowHDR = false;
            cam.transform.localRotation = Quaternion.Euler(10, 0, 0);
            cam.transform.localPosition = new Vector3(W / 2f, H / 2f, 0) - cam.transform.forward * 600;
            var lgo = new GameObject("sun");
            lgo.transform.SetParent(root.transform, false);
            sun = lgo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.85f;
            sun.shadows = LightShadows.None;
            sun.cullingMask = 1 << Layer;
            sun.transform.localRotation = Quaternion.Euler(38, -22, 0);
            rt = new RenderTexture(W * Scale, H * Scale, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, filterMode = FilterMode.Bilinear, name = "fight 3D" };
            rt.Create();
            Isolate();
        }

        /// <summary>No other camera sees the room and no other light lights it.</summary>
        void Isolate()
        {
            foreach (var other in Camera.allCameras) if (other != cam) other.cullingMask &= ~(1 << Layer);
            foreach (var other in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (other != sun) other.cullingMask &= ~(1 << Layer);
        }

        (GameObject prefab, Material mat) Model(Entry e, bool original)
        {
            string key = e.shape + "/" + e.texture + (original ? "o" : "c");
            if (models.TryGetValue(key, out var m)) return m;
            var prefab = Resources.Load<GameObject>("Ps23D/e_" + e.shape);
            var tex = Resources.Load<Texture2D>("Ps23D/e_" + e.texture + (original ? "_o" : "_c"));
            var nrm = Resources.Load<Texture2D>("Ps23D/e_" + e.shape + "_n");
            Material mat = null;
            if (prefab != null && tex != null)
            {
                bool bump = nrm != null;
                if (bump)
                    foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                    {
                        var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                        if (mesh == null || mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)) continue;
                        if (mesh.isReadable && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) mesh.RecalculateTangents();
                        else bump = false;
                    }
                mat = new Material(bump ? litBump : lit) { mainTexture = tex };
                if (bump) mat.SetTexture("_BumpMap", nrm);
            }
            else Debug.LogWarning("[ps2] fight 3D: no model for " + key);
            models[key] = m = (prefab, mat);
            return m;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        Figure FigureFor(int slot, Entry e, bool original)
        {
            string key = e.shape + "/" + e.texture + (original ? "o" : "c");
            var f = figures[slot];
            if (f != null && f.key == key) return f;
            if (f != null) Object.Destroy(f.holder);
            figures[slot] = null;
            var (prefab, mat) = Model(e, original);
            if (prefab == null || mat == null) return null;
            f = new Figure { key = key, holder = new GameObject("enemy " + slot) };
            f.holder.transform.SetParent(root.transform, false);
            f.body = Object.Instantiate(prefab, f.holder.transform);
            f.body.transform.localRotation = Quaternion.Euler(0, FaceCamera, 0);
            foreach (var r in f.body.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; r.gameObject.layer = Layer; }
            f.body.layer = Layer; f.holder.layer = Layer;
            // as it stands, 1 unit across: feet and middle at the holder's origin
            f.holder.transform.position = Room;
            var b = BoundsOf(f.holder);
            f.size = b.size;
            f.body.transform.localPosition = -(new Vector3(b.center.x, b.min.y, b.center.z) - Room);
            figures[slot] = f;
            return f;
        }

        /// <summary>The way the models face, about up (they face -X as they come in).</summary>
        const float FaceCamera = -90;

        /// <summary>An enemy to draw: its slot and number, where its feet are (game pixels), the
        /// sprite's size, how far along its attack it is (0..1, negative: not attacking).</summary>
        public struct Item { public int slot, id; public float x, y, w, h, attack; }

        /// <summary>The picture of `items` (null: nothing to show). `original`: the sprites' colours.</summary>
        public RenderTexture Draw(List<Item> items, bool original, float time)
        {
            if (!Load()) return null;
            if (root == null) Build();
            root.SetActive(true);
            Isolate();
            bool any = false;
            for (int i = 0; i < figures.Length; i++)
                if (figures[i] != null) figures[i].holder.SetActive(false);
            foreach (var it in items)
            {
                var f = it.slot >= 0 && it.slot < figures.Length && table.TryGetValue(it.id, out var e) ? FigureFor(it.slot, e, original) : null;
                if (f == null) continue;
                // the sprite's box is the model's: as large as fits it, standing on the sprite's feet
                float s = Mathf.Min(it.w / Mathf.Max(0.001f, f.size.x), it.h / Mathf.Max(0.001f, f.size.y));
                float lunge = it.attack >= 0 ? Mathf.Sin(it.attack * Mathf.PI) : 0;
                float sway = Mathf.Sin(time * 1.3f + it.slot * 1.7f) * 14 + lunge * 18;
                float bob = Mathf.Sin(time * 2.1f + it.slot * 0.9f) * 0.015f * it.h;
                f.holder.SetActive(true);
                f.holder.transform.position = Room + new Vector3(it.x, H - it.y + bob, -lunge * 24);
                f.holder.transform.localRotation = Quaternion.Euler(0, sway, 0);
                f.holder.transform.localScale = Vector3.one * s * (1 + 0.12f * lunge);
                any = true;
            }
            if (!any) { root.SetActive(false); return null; }
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            return rt;
        }

        /// <summary>The fight is over (or has none of these).</summary>
        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }
    }
}
