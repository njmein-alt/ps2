// Ps2Battle3D.cs - the enemies of a fight as 3D models (the 3D mode; not in the original).
//
// tripo/enemies has a model for 35 of the enemies, in two colourings: the HD views' (with GEN 2
// graphics) and the Mega Drive sprites' (ORIGINAL). tools/gen_3d_enemies.cjs cuts them down into
// Resources/Ps23D (e_SHAPE.glb, e_ID_c / e_ID_o textures, e_SHAPE_n normal maps) and
// enemy_models.txt says, a line an enemy: its number, its texture's name, its shape's name.
//
// The models stand in an arena of their own (a layer no other camera sees): a floor and a back
// wall with the fight's backdrop picture thrown onto them from the camera (Ps2Arena.shader), so
// the picture is the one the 2D fight shows, but the figures stand on it at their depth and
// their shadows fall on it. The camera has depth; it looks at the 320 x 224 picture of the fight:
// each model's feet where the sprite's are (the row gives how far away it stands), the sprite's
// size, a little turn to and fro.
// The party stands the same way, seen from behind and nearer: the heroes' models (p_N, as on the
// map), the walk's standing pose, the slash played through a fighting attack.
// The picture goes to a RenderTexture that the fight draws under the effects.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PhantasyStar2
{
    public sealed class Ps2Battle3D
    {
        public const int W = 320, H = 224, Scale = 4;
        const int Layer = 29;
        static readonly Vector3 Room = new Vector3(40000, 40000, 40000);   // far from everything else

        struct Entry { public string texture, shape; public int id; }
        static Dictionary<int, Entry> table;
        static Shader litBump, lit, arena;
        bool gen2Colours;                                   // (the fighters in Gen 2's colours: Draw with Gen 2 graphics)
        readonly List<Object> owned = new List<Object>();   // (the recoloured textures)

        // The camera: the picture's rows meet at row Vanish, far away; the back wall stands on the
        // floor at row WallRow (behind the enemies, whose feet are at row 120). One unit is one
        // pixel where the enemies stand.
        const float Fov = 30, Vanish = 92, WallRow = 106, EnemyRow = Ps2BattleView.EnemyFloor;
        static readonly float Focal = H / 2f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);     // (pixels)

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
                if (w.Length == 3 && int.TryParse(w[0], out int id)) table[id] = new Entry { texture = w[1], shape = w[2], id = id };
            }
            litBump = Resources.Load<Shader>("Ps23D/Ps2LitBump");
            lit = Resources.Load<Shader>("Ps23D/Ps2Lit");
            arena = Resources.Load<Shader>("Ps23D/Ps2Arena");
            return table.Count > 0 && litBump != null && litBump.isSupported;
        }

        public static bool Available => Load();
        public static bool Has(int id) => Load() && table.ContainsKey(id);

        static readonly bool[] heroChecked = new bool[8], heroHas = new bool[8];
        /// <summary>The character has a model (Resources/Ps23D/p_N).</summary>
        public static bool HasHero(int ch)
        {
            if (!Load() || ch < 0) return false;
            ch &= 7;
            if (!heroChecked[ch]) { heroChecked[ch] = true; heroHas[ch] = Resources.Load<GameObject>("Ps23D/p_" + ch) != null; }
            return heroHas[ch];
        }

        // ---- the room ---------------------------------------------------------------------------

        GameObject root;
        Camera cam;
        (Vector3 pos, Quaternion rot) baseCam;
        /// <summary>The camera's swing about the middle of the fight (degrees; 0: the picture's view).</summary>
        public float Swing;
        public float Zoom = 1;          // how much more the camera takes in than the picture (drawn back)
        Vector3? actingHero;            // where the member acting stands (the swing keeps them in sight)
        Vector3? swingPivot;
        readonly Vector3?[] heroHome = new Vector3?[4];    // where each party place's member stands
        /// <summary>The party place of the member acting now (-1: none, or an enemy).</summary>
        public int ActorSlot = -1;
        // (owner 2026-12-11: "zoom and follow the hero but keep the enemy in view") During an action the
        // camera closes in on the member (ActorSlot) and the enemies in FocusEnemies (bits = slots),
        // framed together, and follows them as they move; Follow (0-1) how far it has come in.
        public float Follow;
        public int FocusEnemies;
        public bool FollowHold;                         // (the action over: the framing kept as it is while the camera comes back)
        public static bool FollowOn = true;             // (-ps2follow 0: the swing alone, as before)
        public static float FollowFill = 0.62f;         // how much of the screen they fill (-ps2followfill)
        public static float FollowMost = 2.2f;          // closing in no more than this (-ps2followmost)
        Vector2 followAt; float followZoom = 1, followTime = -1;
        (Vector3 pos, Quaternion rot, Matrix4x4 proj) shown;    // the camera as it took the last picture
        Matrix4x4 baseVP;
        Light sun;
        RenderTexture rt;
        GameObject ground;              // the floor and the back wall
        Material groundMat;
        readonly Dictionary<string, (GameObject prefab, Material mat)> models = new Dictionary<string, (GameObject, Material)>();

        sealed class Figure
        {
            public GameObject holder, body;
            public string key;
            public Vector3 size;            // the model's own width, height and depth, as it stands
            public PlayableGraph graph;     // a hero's: its clips by name (walk, slash, idle, fall, fire)
            public readonly Dictionary<string, AnimationClipPlayable> clips = new Dictionary<string, AnimationClipPlayable>();
            public AnimationPlayableOutput output;
            public AnimationMixerPlayable mixer;                // two clips at a time, one fading into the other
            public readonly string[] inputs = new string[2];
            public string playing;
            public float fellAt = -1;       // when it was first seen fallen
            // the arm bones, sword side and other, and how each stands at rest (in the chest's frame)
            public (Transform right, Transform left, Quaternion rightRest, Quaternion leftRest)[] arms;
            public Transform chest; public Vector3 across;      // the shoulders' parent, and the way from one to the other in it
            public Transform head;          // a hero's
            // running: the legs and arms, each with its mean turn over the run clip - the swing about
            // it is made wider (`stride`: how far, 0 none), for longer strides than Tripo's run
            public (Transform bone, Quaternion mid, float k)[] limbs;
            public float stride;
            public Kind kind;               // an enemy's: how its body moves
            public Renderer[] renderers;
            public bool lit;                // the flash is on
            public Vector4 pose = new Vector4(1, 1, 0, 0);     // its attack's shape now: taller, wider, aside, up
            public Transform[] block;       // a hero's upper arm, forearm and hand, right then left (the guard)
        }
        readonly Figure[] figures = new Figure[12];       // 0-7 the enemies' slots, 8-11 the party's

        void Build()
        {
            root = new GameObject("fight 3D");
            root.transform.position = Room;
            Object.DontDestroyOnLoad(root);
            var cgo = new GameObject("camera");
            cgo.transform.SetParent(root.transform, false);
            cam = cgo.AddComponent<Camera>();
            cam.enabled = false;                                  // drawn by hand, once a frame
            cam.orthographic = false;
            cam.fieldOfView = Fov;
            cam.aspect = W / (float)H;
            cam.nearClipPlane = 4; cam.farClipPlane = 4000;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << Layer;
            cam.allowHDR = false;
            // (level with row Vanish; as high over the floor as the enemies' row is below it)
            cam.transform.localRotation = Quaternion.Euler(Mathf.Atan((H / 2f - Vanish) / Focal) * Mathf.Rad2Deg, 0, 0);
            cam.transform.localPosition = new Vector3(0, EnemyRow - Vanish, 0);
            baseCam = (cam.transform.localPosition, cam.transform.localRotation);
            var lgo = new GameObject("sun");
            lgo.transform.SetParent(root.transform, false);
            sun = lgo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.5f;
            sun.shadowBias = 0.05f; sun.shadowNormalBias = 0.4f;
            sun.cullingMask = 1 << Layer;
            sun.transform.localRotation = Quaternion.Euler(40, -42, 0);         // (from the front right: the shadows fall back and left)
            if (arena != null && arena.isSupported) BuildGround();
            Isolate();
        }

        // The room each backdrop picture shows, in the picture's own pixels (320x224), so that the
        // camera's swing shows its depth. Parts, ';' between them:
        //   back F        the back wall, its foot on row F (no nearer than row Vanish + 6)
        //   ceil T F      a ceiling as high as row T is at row F's depth
        //   left X, right X   a side wall going straight back, meeting the back wall at column X
        //   block X0 X1 T F   a block standing on the floor, its front on row F from column X0 to X1,
        //                     row T high, going back to the back wall (walls, pillars, tanks)
        // From where the camera first stands each part shows just what the picture has there.
        static readonly Dictionary<int, string> shapes = new Dictionary<int, string>
        {
            [-1] = "back 100",                                                  // the original's grid
            [5] = "back 100", [11] = "back 98", [17] = "back 102", [21] = "back 102", [29] = "back 106", [41] = "back 100",
            [13] = "back 100; ceil 52 100; left 80; block 80 140 44 101; block 268 380 28 104",       // the grey hall
            [19] = "back 100; ceil 52 100; left 80; block 80 140 44 101; block 268 380 28 104",
            [15] = "back 100; ceil 30 100; left 100; block 108 164 48 103; block 262 380 48 103",     // the tanks
            [25] = "back 99; ceil 50 104; block -60 155 50 104; block 242 380 50 104",                // the dams
            [45] = "back 99; ceil 50 104; block -60 155 50 104; block 242 380 50 104",
            [47] = "back 99; ceil 50 104; block -60 155 50 104; block 242 380 50 104",
            [49] = "back 99; ceil 50 104; block -60 155 50 104; block 242 380 50 104",
            [31] = "back 99; ceil 30 102; block -60 118 30 102; block 236 380 30 102",                // the temple
            [33] = "back 99; block -60 90 25 108; block 232 380 25 108",                              // the ice towers
            [37] = "back 98; ceil 48 98",                                                             // the tower
            [51] = "back 100; ceil 48 100; left 100; block 284 380 40 104",                           // the ruined hall
        };

        /// <summary>The backdrop's room (Ps2Gen2Battle.Room; -1 the original's picture).</summary>
        public int Shape = -1;
        int builtShape = int.MinValue;

        /// <summary>The room's floor, walls and blocks, the backdrop thrown on from the camera.</summary>
        void BuildGround()
        {
            ground = new GameObject("arena") { layer = Layer };
            ground.transform.SetParent(root.transform, false);
            ground.AddComponent<MeshFilter>();
            groundMat = new Material(arena);
            groundMat.SetMatrix("_BaseVP", cam.projectionMatrix * cam.worldToCameraMatrix);
            var mr = ground.AddComponent<MeshRenderer>();
            mr.sharedMaterial = groundMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        /// <summary>The picture's point (game pixels) on the upright plane z (room space).</summary>
        Vector3 AtDepth(float px, float py, float z)
        {
            var ray = cam.ViewportPointToRay(new Vector3(px / W, 1 - py / H, 0));
            return ray.origin + ray.direction * ((Room.z + z - ray.origin.z) / ray.direction.z) - Room;
        }

        static float Num(string text) => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Builds the room for Shape (the camera where it first stands).</summary>
        void ShapeGround()
        {
            builtShape = Shape;
            if (!shapes.TryGetValue(Shape, out var spec)) spec = shapes[-1];
            const float wide = 4000, tall = 4000, near = -400;
            float Depth(float row) => Floor(W / 2f, Mathf.Max(row, Vanish + 6), out _).z - Room.z;
            float back = Depth(WallRow), roof = tall;
            var parts = new List<string[]>();
            foreach (var part in spec.Split(';'))
            {
                var a = part.Trim().Split(' ');
                parts.Add(a);
                if (a[0] == "back") back = Depth(Num(a[1]));
            }
            foreach (var a in parts)
                if (a[0] == "ceil") roof = AtDepth(W / 2f, Num(a[1]), Depth(Num(a[2]))).y;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal)
            {
                int b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                for (int k = 0; k < 4; k++) n.Add(normal);
                t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
            }
            Quad(new Vector3(-wide, 0, near), new Vector3(-wide, 0, back), new Vector3(wide, 0, back), new Vector3(wide, 0, near), Vector3.up);
            Quad(new Vector3(-wide, 0, back), new Vector3(-wide, roof, back), new Vector3(wide, roof, back), new Vector3(wide, 0, back), Vector3.back);
            if (roof < tall)
                Quad(new Vector3(-wide, roof, near), new Vector3(wide, roof, near), new Vector3(wide, roof, back), new Vector3(-wide, roof, back), Vector3.down);
            foreach (var a in parts)
            {
                if (a[0] == "left" || a[0] == "right")
                {
                    float x = AtDepth(Num(a[1]), Vanish + 6, back).x;
                    var normal = a[0] == "left" ? Vector3.right : Vector3.left;
                    Quad(new Vector3(x, 0, near), new Vector3(x, roof, near), new Vector3(x, roof, back), new Vector3(x, 0, back), normal);
                }
                else if (a[0] == "block")
                {
                    float x0 = Num(a[1]), x1 = Num(a[2]), top = Num(a[3]), foot = Num(a[4]);
                    float z = Mathf.Min(Depth(foot), back - 1);
                    var l = AtDepth(x0, top, z); var r = AtDepth(x1, top, z);
                    float y = Mathf.Min(l.y, roof);
                    Quad(new Vector3(l.x, 0, z), new Vector3(l.x, y, z), new Vector3(r.x, y, z), new Vector3(r.x, 0, z), Vector3.back);
                    Quad(new Vector3(l.x, 0, back), new Vector3(l.x, y, back), new Vector3(l.x, y, z), new Vector3(l.x, 0, z), Vector3.left);
                    Quad(new Vector3(r.x, 0, z), new Vector3(r.x, y, z), new Vector3(r.x, y, back), new Vector3(r.x, 0, back), Vector3.right);
                    Quad(new Vector3(l.x, y, z), new Vector3(l.x, y, back), new Vector3(r.x, y, back), new Vector3(r.x, y, z), Vector3.up);
                }
            }
            var mesh = new Mesh { name = "arena " + Shape };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            var mf = ground.GetComponent<MeshFilter>();
            if (mf.sharedMesh != null) Object.Destroy(mf.sharedMesh);
            mf.sharedMesh = mesh;
        }

        /// <summary>Where the picture's point (game pixels) is on the floor, and how many units a
        /// pixel is at that depth.</summary>
        Vector3 Floor(float px, float py, out float unit)
        {
            var ray = cam.ViewportPointToRay(new Vector3(px / W, 1 - Mathf.Max(py, Vanish + 6) / H, 0));
            var p = ray.origin + ray.direction * ((Room.y - ray.origin.y) / ray.direction.y);
            unit = Vector3.Dot(p - cam.transform.position, cam.transform.forward) / Focal;
            return p;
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
                // (Gen 2 graphics: the colours of the enemy's own Gen 2 picture)
                if (!original && Ps2Gen2Battle.Place(e.id, 0, 0, 0, out _, out var ptex, out var puv))
                {
                    var g = Ps2ColourMatch.Match(tex, Ps2ColourMatch.Read(ptex, puv, 128, 128), "e_" + e.texture + "_g2");
                    if (g != null) { mat.mainTexture = g; owned.Add(g); }
                }
            }
            else Debug.LogWarning("[ps2] fight 3D: no model for " + key);
            models[key] = m = (prefab, mat);
            return m;
        }

        (GameObject prefab, Material mat) HeroModel(int ch)
        {
            string name = "p_" + (ch & 7);
            if (models.TryGetValue(name + (gen2Colours ? "g" : ""), out var m)) return m;
            var prefab = Resources.Load<GameObject>("Ps23D/" + name);
            var tex = Resources.Load<Texture2D>("Ps23D/" + name + "_c");
            var nrm = Resources.Load<Texture2D>("Ps23D/" + name + "_n");
            Material mat = null;
            if (prefab != null && tex != null)
            {
                bool bump = nrm != null;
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
                // (Gen 2 graphics: the colours of the member's Gen 2 picture, from behind)
                if (gen2Colours && Ps2Gen2Battle.PlaceMember(ch, 0, 0, 0, 0, out _, out var ptex, out var puv))
                {
                    var g = Ps2ColourMatch.Match(tex, Ps2ColourMatch.Read(ptex, puv, 128, 128), name + "_g2");
                    if (g != null) { mat.mainTexture = g; owned.Add(g); }
                }
            }
            else Debug.LogWarning("[ps2] fight 3D: no model " + name);
            models[name + (gen2Colours ? "g" : "")] = m = (prefab, mat);
            return m;
        }

        Figure HeroFigure(int index, int ch)
        {
            string key = "p_" + (ch & 7) + (gen2Colours ? "g" : "");
            var f = figures[index];
            if (f != null && f.key == key) return f;
            Drop(index);
            var (prefab, mat) = HeroModel(ch);
            if (prefab == null || mat == null) return null;
            f = new Figure { key = key, holder = new GameObject("hero " + ch) };
            f.holder.transform.SetParent(root.transform, false);
            f.body = Object.Instantiate(prefab, f.holder.transform);
            f.body.transform.localRotation = Quaternion.Euler(0, 90, 0);        // the models face -X: now away (+Z)
            foreach (var r in f.body.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
                r.gameObject.layer = Layer;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
            }
            foreach (var t in f.holder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            AnimationClip walk = null;
            var all = Resources.LoadAll<AnimationClip>("Ps23D/" + key);
            foreach (var c in all) if (c.name == "walk") walk = c;
            if (walk != null && !walk.legacy)
            {
                var animator = f.body.GetComponent<Animator>() ?? f.body.AddComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                f.graph = PlayableGraph.Create("fight " + key);
                f.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                f.output = AnimationPlayableOutput.Create(f.graph, "pose", animator);
                f.mixer = AnimationMixerPlayable.Create(f.graph, 2);
                f.output.SetSourcePlayable(f.mixer);
                foreach (var c in all) if (!c.legacy) f.clips[c.name] = AnimationClipPlayable.Create(f.graph, c);
                FindArms(f);                                                    // (before any clip: as the model was made)
                FindLimbs(f);
                Show(f, "walk", walk.length * 0.25f);                           // (the feet together)
            }
            // as it stands: feet and middle at the holder's origin
            f.holder.transform.position = Room;
            var b = BoundsOf(f.holder);
            f.size = b.size;
            f.body.transform.localPosition = -(new Vector3(b.center.x, b.min.y, b.center.z) - Room);
            figures[index] = f;
            return f;
        }

        void Drop(int index)
        {
            var f = figures[index];
            if (f == null) return;
            if (f.graph.IsValid()) f.graph.Destroy();
            Object.Destroy(f.holder);
            figures[index] = null;
        }

        static void Input(Figure f, int port, string name, float time)
        {
            var c = f.clips[name];
            if (f.inputs[port] != name)
            {
                if (f.inputs[1 - port] == name) { f.graph.Disconnect(f.mixer, 1 - port); f.inputs[1 - port] = null; }
                if (f.inputs[port] != null) f.graph.Disconnect(f.mixer, port);
                f.graph.Connect(c, 0, f.mixer, port);
                f.inputs[port] = name;
            }
            c.SetTime(Mathf.Clamp(time, 0, c.GetAnimationClip().length - 0.001f));
        }

        /// <summary>The hero in clip `name` at `time` seconds (past its end: its last pose); with
        /// `over`, that clip at `overTime` faded in over it by `w` (0 none, 1 all). arms: what the
        /// arms do with the second clip (or the only one): 1 both as the sword arm, 2 changed over.</summary>
        static void Show(Figure f, string name, float time, string over = null, float overTime = 0, float w = 1, int arms = 0)
        {
            if (over == null || over == name || !f.clips.ContainsKey(over)) { over = null; w = arms != 0 ? w : 0; }
            Input(f, 0, name, time);
            if (over != null && w > 0.001f) Input(f, 1, over, overTime);
            float mix = over != null && f.inputs[1] == over ? Mathf.Clamp01(w) : 0;
            f.mixer.SetInputWeight(0, 1 - mix);
            f.mixer.SetInputWeight(1, mix);
            f.graph.Evaluate();
            if (f.stride > 0 && f.limbs != null && f.inputs[0] == "run")
                foreach (var (bone, mid, k) in f.limbs)
                    bone.localRotation = Quaternion.SlerpUnclamped(mid, bone.localRotation, 1 + (k - 1) * f.stride * (1 - mix));
            if (arms != 0) Arms(f, arms, Mathf.Clamp01(w));
            f.playing = mix > 0.5f ? over : name;
        }

        // Tripo's slash swings one arm; the sprite brings the blade over the head in both hands.
        // So the other arm does as the sword arm does, mirrored across the body.
        static readonly string[] ArmBones = { "Shoulder", "UpperArm", "LowerArm", "Hand" };
        static void FindArms(Figure f)
        {
            var found = new List<(Transform, Transform, Quaternion, Quaternion)>();
            var all = f.body.GetComponentsInChildren<Transform>(true);
            Transform chest = null;
            foreach (var b in ArmBones)
            {
                var r = System.Array.Find(all, t => t.name == "Right_" + b);
                var l = System.Array.Find(all, t => t.name == "Left_" + b);
                if (r == null || l == null) continue;
                if (chest == null)
                {   // (the shoulders' parent: the arms mirror across it, as it turns with the swing)
                    chest = l.parent;
                    f.chest = chest;
                    f.across = chest.InverseTransformDirection(l.position - r.position).normalized;
                }
                var inv = Quaternion.Inverse(chest.rotation);
                found.Add((r, l, inv * r.rotation, inv * l.rotation));
            }
            f.arms = found.ToArray();
        }

        // Tripo's run swings the legs and arms too little for the sprite's dash: each bone's swing
        // about its mean over the clip is widened by this much
        static readonly (string bone, float k)[] Wider =
        {
            ("Left_UpperLeg", 1.6f), ("Right_UpperLeg", 1.6f), ("Left_LowerLeg", 1.2f), ("Right_LowerLeg", 1.2f),
            ("Left_UpperArm", 1.35f), ("Right_UpperArm", 1.35f), ("Left_LowerArm", 1.2f), ("Right_LowerArm", 1.2f),
        };
        static void FindLimbs(Figure f)
        {
            if (!f.clips.ContainsKey("run")) return;
            var all = f.body.GetComponentsInChildren<Transform>(true);
            var found = new List<(Transform, Quaternion, float)>();
            var sum = new List<Vector4>();
            foreach (var (name, k) in Wider)
            {
                var t = System.Array.Find(all, x => x.name == name);
                if (t != null) { found.Add((t, Quaternion.identity, k)); sum.Add(Vector4.zero); }
            }
            float len = f.clips["run"].GetAnimationClip().length;
            const int N = 24;
            for (int n = 0; n < N; n++)
            {
                Show(f, "run", len * n / N);
                for (int i = 0; i < found.Count; i++)
                {
                    var q = found[i].Item1.localRotation;
                    var v = new Vector4(q.x, q.y, q.z, q.w);
                    if (n > 0 && Vector4.Dot(v, sum[i]) < 0) v = -v;     // (the same turn, one sign)
                    sum[i] += v;
                }
            }
            for (int i = 0; i < found.Count; i++)
            {
                var m = sum[i].normalized;
                found[i] = (found[i].Item1, new Quaternion(m.x, m.y, m.z, m.w), found[i].Item3);
            }
            f.limbs = found.ToArray();
        }

        // Tripo's slash swings the left arm. The sprites hold the weapon in the right hand, and
        // Rolf's sword in both: the arms are mirrored across the chest, the right as the left
        // (mode 1), or each as the other (mode 2), by `w`.
        static void Arms(Figure f, int mode, float w)
        {
            if (f.arms == null || f.chest == null || w <= 0) return;
            var chest = f.chest.rotation;
            var inv = Quaternion.Inverse(chest);
            var n = f.across;
            Quaternion mirrored(Quaternion now, Quaternion rest, Quaternion otherRest)
            {
                var d = inv * now * Quaternion.Inverse(rest);
                var v = new Vector3(d.x, d.y, d.z);
                v = 2 * Vector3.Dot(v, n) * n - v;                           // (a turn, seen in a mirror across the chest)
                return chest * new Quaternion(v.x, v.y, v.z, d.w) * otherRest;
            }
            // (as the clip left them, before any is turned: a bone turned takes those below it along)
            var was = new (Quaternion r, Quaternion l)[f.arms.Length];
            for (int i = 0; i < was.Length; i++) was[i] = (f.arms[i].right.rotation, f.arms[i].left.rotation);
            for (int i = 0; i < was.Length; i++)                // (shoulder first)
            {
                var (r, l, rRest, lRest) = f.arms[i];
                r.rotation = Quaternion.Slerp(was[i].r, mirrored(was[i].l, lRest, rRest), w);
                if (mode == 2) l.rotation = Quaternion.Slerp(was[i].l, mirrored(was[i].r, rRest, lRest), w);
            }
        }

        // The parts of Tripo's long preset clips that the fight plays (seconds).
        static readonly Dictionary<string, (float from, float to)> Part = new Dictionary<string, (float, float)>
        {
            { "fall", (0f, 2.2f) },     // standing to lying flat
        };

        static float Along(Figure f, string name, float k)
        {
            float len = f.clips[name].GetAnimationClip().length;
            var (from, to) = Part.TryGetValue(name, out var p) ? p : (0f, len);
            return Mathf.Lerp(from, Mathf.Min(to, len), Mathf.Clamp01(k));
        }

        // An action follows the original's sprite script (AnimBattleCharacter: a picture a tick),
        // so it takes the time the sprite does and holds what the sprite holds. The figure waits
        // as it does (idle), and the action's clip fades in over that while the script shows the
        // action's pictures, eased over a few ticks where the sprite jumps.
        //   a weapon in the hand (scripts 0-7): pictures 4 to 8, each with its moment in the slash
        //     clip (seconds), by character as their sprites differ:
        //       Rolf: the blade over the head in both hands (4, 5), swinging (6), swung down (7)
        //       Nei: the claw going up (5), straight up (6), raked down (7, 8)
        //       Amy, Shir: the knife drawn back (4, 5), high (6), cut down (7)
        //       Hugh, Kain: the knife drawn back (4-6), thrust out to the side (7)
        //       Anna: the slasher drawn back (4-6), high (7), thrown down (8)
        //   a technique, an item, a slasher thrown (10, 12, 9): picture 2, a hand held up - the
        //     slash clip where the arm is up
        //   a gun (8, 11): picture 3, the gun levelled - the fire clip, from the shot
        static readonly float[][] SlashAt =
        {
            new[] { 1.9f, 2.0f, 2.08f, 2.3f, 2.3f },        // Rolf
            new[] { 1.2f, 1.65f, 1.9f, 2.3f, 2.45f },       // Nei
            new[] { 1.5f, 1.5f, 1.8f, 1.9f, 1.9f },         // Rudo
            new[] { 1.2f, 1.4f, 1.9f, 2.3f, 2.3f },         // Amy
            new[] { 1.1f, 1.25f, 1.35f, 1.55f, 1.55f },     // Hugh
            new[] { 1.0f, 1.2f, 1.4f, 1.9f, 2.3f },         // Anna
            new[] { 1.1f, 1.25f, 1.35f, 1.55f, 1.55f },     // Kain
            new[] { 1.2f, 1.4f, 1.9f, 2.3f, 2.3f },         // Shir
        };
        const float HandUp = 1.9f;          // the slash clip with the arm up

        // The guard, no clip for it - a fighting game's block (owner 2026-12-11): the elbows down
        // in front of the chest, the forearms upright, the fists before the face; turned that far by `w`.
        static void Block(Figure f, float w)
        {
            if (w <= 0.001f || f.chest == null) return;
            if (f.block == null)
            {
                var all = f.body.GetComponentsInChildren<Transform>(true);
                var found = new List<Transform>();
                foreach (var side in new[] { "Right_", "Left_" })
                    foreach (var b in new[] { "UpperArm", "LowerArm", "Hand" })
                    {
                        var t = System.Array.Find(all, x => x.name == side + b);
                        if (t != null) found.Add(t);
                    }
                f.block = found.Count == 6 ? found.ToArray() : new Transform[0];
            }
            if (f.block.Length < 6) return;
            var across = f.chest.TransformDirection(f.across).normalized;       // (right shoulder to left)
            var fwd = Vector3.Cross(Vector3.up, across); fwd.y = 0; fwd.Normalize();
            var head = f.head != null ? f.head.position : f.chest.position + Vector3.up * (f.block[0].position - f.block[1].position).magnitude;
            for (int k = 0; k < 2; k++)
            {
                Transform up = f.block[3 * k], low = f.block[3 * k + 1], hand = f.block[3 * k + 2];
                float inward = k == 0 ? 1 : -1;                                   // (the right arm comes in leftwards)
                float lu = (low.position - up.position).magnitude;
                var elbow = up.position + (fwd * 1f + Vector3.down * 0.3f + across * inward * 0.25f).normalized * lu;
                up.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(low.position - up.position, elbow - up.position), w) * up.rotation;
                var palm = head + fwd * (lu * 0.95f) + Vector3.up * (lu * 0.15f) - across * inward * lu * 0.1f;
                low.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(hand.position - low.position, palm - low.position), w) * low.rotation;
            }
        }
        const float RunFor = 0.6f;          // seconds a member runs out to strike (Ps2TestScene.Run3D)
        const float StrikeGap = 1.8f;       // a member striking stands this many of its own depths before the enemy's front (owner 0.124: closer looked too close)
        const float RunRate = 0.7f;         // the run clip played that much slower: fewer, longer strides
        const float RunPace = 1.3f;         // the walk clip played that much faster, running (no run clip)
        const float Tick = 4 / 60f;         // a picture of the party's scripts, in seconds
        const float IdleFor = 6f;           // the idle clip's kept part, played there and back

        /// <summary>The script's pictures around `st` ticks in, averaged over `ease` ticks: how far
        /// the action's own are showing (w), and their mean moment in the clip (at; -1 none).</summary>
        static (float w, float at) Scripted(byte[] script, float st, float ease, System.Func<int, float> moment)
        {
            int n = 0;
            while (n < script.Length && script[n] != 0xFF && script[n] != 0xFE) n++;
            const int Taps = 12;
            float sum = 0, hits = 0;
            for (int k = 0; k < Taps; k++)
            {
                int i = Mathf.FloorToInt(st + ((k + 0.5f) / Taps - 0.5f) * ease);
                if (i < 0 || i >= n) continue;
                while (i > 0 && script[i] >= 0xE0) i--;             // (a command: the picture before it stays)
                float m = moment(script[i]);
                if (m < 0) continue;
                sum += m; hits++;
            }
            return (hits / Taps, hits > 0 ? sum / hits : -1);
        }

        /// <summary>A hero's pose for the item: fallen, attacking (the slash, the shot or the raised
        /// hand, as the sprite's script goes), or waiting. False: it has no clip for a fall (the
        /// figure is laid down instead).</summary>
        static bool Pose(Figure f, Item it, float time, float run = 0, float runAt = 0)
        {
            if (!f.graph.IsValid()) return false;
            int who = Mathf.Clamp(it.id, 0, SlashAt.Length - 1);
            if (TestClip != null && f.clips.ContainsKey(TestClip))
            {
                Show(f, TestClip, TestTime >= 0 ? TestTime : time % f.clips[TestClip].GetAnimationClip().length,
                     arms: TestClip == "slash" ? (who == 0 ? 1 : 2) : 0);
                return true;
            }
            if (!it.fallen) f.fellAt = -1;
            if (it.fallen && f.clips.ContainsKey("fall"))
            {
                if (f.fellAt < 0) f.fellAt = time;
                if (time - f.fellAt < 1.5f) fallFrame = Time.frameCount;
                Show(f, "fall", Along(f, "fall", (time - f.fellAt) / 1.2f));
                return true;
            }
            // defending (owner 2026-12-11): standing where they stand, blocking as in a fighting
            // game (fists up before the face), eased in by `guard`
            if (it.guard > 0 && it.hurt < 0)
            {
                string still = f.clips.ContainsKey("idle") ? "idle" : "walk";
                Show(f, still, Mathf.PingPong(time + it.slot * 2.7f, 0.5f));
                Block(f, Mathf.SmoothStep(0, 1, it.guard));
                return true;
            }
            // waiting: the idle clip's kept part there and back, each member at their own moment
            string wait = f.clips.ContainsKey("idle") ? "idle" : "walk";
            float waitAt = wait == "idle" ? Mathf.PingPong(time + it.slot * 2.7f, Mathf.Min(IdleFor, f.clips["idle"].GetAnimationClip().length) - 0.05f)
                                          : f.clips["walk"].GetAnimationClip().length * 0.25f;
            // running out to strike: Tripo's run (else the walk, faster) - runAt below 0: -1 - seconds
            // run; else how far along, a stride and a half in all
            string legs = f.clips.ContainsKey("run") ? "run" : "walk";
            f.stride = 0;
            if (run > 0.01f && f.clips.ContainsKey(legs))
            {
                wait = legs;
                float len = f.clips[legs].GetAnimationClip().length;
                waitAt = runAt < 0 ? Mathf.Repeat((-1 - runAt) * (legs == "run" ? RunRate : RunPace), len) : Mathf.Repeat(runAt * 1.5f, 1) * len;
                if (legs == "run") f.stride = run;
            }
            // (hurt: no clip - Tripo's sits down; the caller rocks the figure back instead)
            if (it.hurt < 0 && it.attack >= 0 && it.script != null && it.act != 0)
            {
                if (it.slash && f.clips.ContainsKey("slash"))
                {
                    var at = SlashAt[who];
                    // The swing runs straight through, from the first of the sprite's swing pictures to
                    // the last: the clip from the first one's moment to the last one's, at one speed
                    // (the sprite holds a picture and jumps to the next; the figure does not).
                    int first = -1, last = -1, lo = 0, hi = 0;
                    for (int i = 0; i < it.script.Length && it.script[i] != 0xFF && it.script[i] != 0xFE; i++)
                    {
                        int v = it.script[i];
                        if (v < 4 || v - 4 >= at.Length) continue;
                        if (first < 0) { first = i; lo = v - 4; }
                        last = i; hi = v - 4;
                    }
                    var (w, _) = Scripted(it.script, it.st, 4f, v => v >= 4 && v - 4 < at.Length ? 0 : -1);
                    // (the blow lands at the sprite's swing command, $F4: the swing is down by then, and stays)
                    int swing = System.Array.IndexOf(it.script, (byte)0xF4);
                    if (swing > first) last = swing - 1;
                    float k = first < 0 ? 0 : Mathf.Clamp01((it.st - first) / Mathf.Max(1, last + 1 - first));
                    Show(f, wait, waitAt, "slash", Mathf.Lerp(at[lo], at[hi], k), w * (1 - run), who == 0 ? 1 : 2);
                    return true;
                }
                if (it.act == 3 && f.clips.ContainsKey("fire"))
                {
                    int shot = System.Array.IndexOf(it.script, (byte)0xF5);
                    var (w, _) = Scripted(it.script, it.st, 4f, v => v == 3 ? 0 : -1);
                    Show(f, wait, waitAt, "fire", (it.st - Mathf.Max(0, shot)) * Tick, w);
                    return true;
                }
                if (f.clips.ContainsKey("slash"))
                {   // a technique, an item, a slasher: the hand up
                    var (w, _) = Scripted(it.script, it.st, 5f, v => v == 2 ? 0 : -1);
                    Show(f, wait, waitAt, "slash", HandUp, w, 2);
                    return true;
                }
            }
            Show(f, wait, waitAt);
            return !it.fallen;
        }

        static int heroFrame = -9, fallFrame = -9;
        /// <summary>The party's figures are on the field (drawn this frame or the last).</summary>
        public static bool HeroesShown => Time.frameCount - heroFrame <= 1;
        /// <summary>One of them is going down now.</summary>
        public static bool HeroFalling => Time.frameCount - fallFrame <= 1;

        // test aids (-ps2heroclip NAME [SECONDS], -ps2heroraise PIXELS): every hero in that clip
        // (looping, or held at that time), and standing higher, clear of the boxes
        public static string TestClip;
        public static float TestTime = -1, TestRaise;
        public static float TestGuardYaw;   // (-ps2guardyaw DEGREES: one blocking turned, to see the guard from the side)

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
            Drop(slot);
            var (prefab, mat) = Model(e, original);
            if (prefab == null || mat == null) return null;
            f = new Figure { key = key, holder = new GameObject("enemy " + slot) };
            f.holder.transform.SetParent(root.transform, false);
            f.body = Object.Instantiate(prefab, f.holder.transform);
            f.body.transform.localRotation = Quaternion.Euler(0, FaceCamera, 0);
            f.renderers = f.body.GetComponentsInChildren<Renderer>();
            foreach (var r in f.renderers) { r.sharedMaterial = mat; r.gameObject.layer = Layer; }
            f.body.layer = Layer; f.holder.layer = Layer;
            f.kind = Kinds.TryGetValue(e.shape, out var kind) ? kind : Kind.Walker;
            // as it stands, 1 unit across: feet and middle at the holder's origin
            f.holder.transform.position = Room;
            var b = BoundsOf(f.holder);
            f.size = b.size;
            f.body.transform.localPosition = -(new Vector3(b.center.x, b.min.y, b.center.z) - Room);
            figures[slot] = f;
            return f;
        }

        // The enemies have no bones: the whole model moves. It does what the sprite does, which stays
        // in its place: waiting, the sprite's pictures change (legs, wings) - the model stirs a little,
        // each as its body would (a walker sways, a crawler shuffles, a flyer hovers, a hopper
        // breathes, a blob swells and settles); attacking, the sprite's picture grows, rears or
        // drops - the model takes the picture's box (taller, wider, higher, to a side) and tips at
        // the party as it grows; struck, the sprite blinks - the model is lit in that rhythm; and
        // destroyed, the sprite is gone when the blinking ends - the model dwindles away by then
        // (a machine swells, white, and is gone).
        // Owner (0.123): more than that - each body moves its own way: a walker steps, a crawler
        // scuttles, a flyer beats its wings, a hopper hops; attacking, it draws back and lunges
        // at the party (a flyer swoops, a hopper leaps, a blob stretches out), the blow landing
        // where the sprite's does; struck, it is knocked back; destroyed, it falls its own way
        // (a walker topples, a crawler and a hopper turn over, a flyer drops) before it is gone.
        public enum Kind { Walker, Crawler, Flyer, Hopper, Blob, Machine }
        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>
        {
            { "a", Kind.Crawler }, { "c", Kind.Crawler },                       // the ants; Hit Tail, Center, Scaly
            { "m", Kind.Flyer }, { "s2", Kind.Flyer }, { "b", Kind.Flyer }, { "f3", Kind.Flyer },   // Mosquito..., Spinner..., Bee..., Locust...
            { "i2", Kind.Machine },                                             // Whistle, Informer, Tracer
            { "p2", Kind.Walker }, { "c2", Kind.Walker }, { "p3", Kind.Walker },    // Poisoner..., Carrier..., Polezi...
            { "f2", Kind.Hopper },                                              // Froggy, Toader, Squat
            { "a2", Kind.Blob },                                                // Amoeba, Jelly, Slugmess
        };

        static MaterialPropertyBlock block;
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static void Flash(Figure f, float v)
        {
            if (f.renderers == null || (v <= 0 && !f.lit)) return;
            block ??= new MaterialPropertyBlock();
            f.lit = v > 0;
            block.SetColor(FlashId, new Color(v, v, v, 0));
            foreach (var r in f.renderers) r.SetPropertyBlock(f.lit ? block : null);
        }

        /// <summary>An enemy's figure for the item: where it stands (p, a pixel there u units, its
        /// size s), waiting, attacking, struck or destroyed.</summary>
        void Move(Figure f, Item it, float time, Vector3 p, float u, float s)
        {
            float ph = it.slot * 1.7f;
            float lift = Mathf.Max(0, EnemyRow - it.y);                 // (off the floor, in pixels)
            float yaw = 0, pitch = 0, roll = 0, up = 0, side = 0, fwd = 0, tall = 1, wide = 1, flash = 0;
            // waiting
            switch (f.kind)
            {
                case Kind.Walker:       // (stepping: a bob and a rock each step)
                    yaw = Mathf.Sin(time * 1.1f + ph) * 10; roll = Mathf.Sin(time * 0.9f + ph) * 2.5f + Mathf.Sin(time * 2.4f + ph) * 2.5f;
                    up = Mathf.Abs(Mathf.Sin(time * 2.4f + ph)) * 0.02f * it.h;
                    tall = 1 + Mathf.Sin(time * 1.8f + ph) * 0.012f; break;
                case Kind.Crawler:      // (scuttling: quick little runs from side to side)
                    yaw = Mathf.Sin(time * 1.3f + ph) * 9 + Mathf.Sin(time * 3.3f + ph) * 4;
                    side = Mathf.Sin(time * 0.8f + ph) * 2 + Mathf.Sin(time * 3.3f + ph) * 1.2f;
                    up = Mathf.Abs(Mathf.Sin(time * 7f + ph)) * 0.012f * it.h; break;
                case Kind.Flyer:        // (hovering on beating wings)
                    yaw = Mathf.Sin(time * 1.3f + ph) * 14; roll = Mathf.Sin(time * 1.7f + ph) * 6;
                    up = Mathf.Sin(time * 2.4f + ph) * 0.07f * it.h + Mathf.Sin(time * 18f + ph) * 0.012f * it.h;
                    wide = 1 + Mathf.Sin(time * 18f + ph) * 0.03f;
                    side = Mathf.Sin(time * 0.7f + ph) * 3; break;
                case Kind.Machine:
                    yaw = Mathf.Sin(time * 1.3f + ph) * 14; roll = Mathf.Sin(time * 1.7f + ph) * 6;
                    up = Mathf.Sin(time * 2.4f + ph) * 0.05f * it.h; side = Mathf.Sin(time * 0.7f + ph) * 3; break;
                case Kind.Hopper:       // (breathing, and now and then a hop on the spot)
                {
                    yaw = Mathf.Sin(time * 1.0f + ph) * 8; tall = 1 + Mathf.Sin(time * 2.6f + ph) * 0.04f; wide = 1 - Mathf.Sin(time * 2.6f + ph) * 0.02f;
                    float c = Mathf.Repeat(time * 0.3f + ph * 0.37f, 1);
                    if (c < 0.08f) { tall *= 1 - 0.12f * Mathf.Sin(c / 0.08f * Mathf.PI); wide *= 1 + 0.06f * Mathf.Sin(c / 0.08f * Mathf.PI); }
                    else if (c < 0.2f) { float k = (c - 0.08f) / 0.12f; up = Mathf.Sin(k * Mathf.PI) * 0.18f * it.h; tall *= 1 + 0.08f * Mathf.Sin(k * Mathf.PI); }
                    break;
                }
                case Kind.Blob:
                    yaw = Mathf.Sin(time * 0.7f + ph) * 6; tall = 1 + Mathf.Sin(time * 2.0f + ph) * 0.07f; wide = 1 - Mathf.Sin(time * 2.0f + ph) * 0.035f; break;
            }
            // its attack: the sprite's picture now against the one it waits in (how much taller and
            // wider, how far aside and up), reached smoothly where the sprite jumps
            var to = new Vector4(1, 1, 0, 0);
            if (it.attack >= 0 && it.nowW > 0 && it.nowH > 0)
                to = new Vector4(Mathf.Clamp(it.nowH / Mathf.Max(1, it.h), 0.6f, 1.6f), Mathf.Clamp(it.nowW / Mathf.Max(1, it.w), 0.6f, 1.6f),
                                 it.nowX - it.x, Mathf.Max(0, EnemyRow - it.nowY) - lift);
            f.pose = Vector4.Lerp(f.pose, to, 1 - Mathf.Exp(-Ps2Art.Dt * 16));
            // the lunge: drawn back, then at the party as the blow lands, then back to its place
            float lunge = 0, wind = 0;
            if (it.attack >= 0)
            {
                float a = it.attack, peak = it.strike > 0.1f && it.strike < 0.95f ? it.strike : 0.5f;
                float pull = peak * 0.55f;
                wind = a < pull ? Mathf.Sin(a / pull * Mathf.PI) : 0;
                lunge = a < pull ? 0 : a < peak ? Mathf.SmoothStep(0, 1, (a - pull) / Mathf.Max(0.02f, peak - pull))
                                              : 1 - Mathf.SmoothStep(0, 1, (a - peak) / Mathf.Max(0.05f, (1 - peak) * 0.8f));
                fwd += (lunge * 0.9f - wind * 0.2f) * it.h;
                pitch += lunge * 18 - wind * 14; up += wind * 0.06f * it.h;
                switch (f.kind)
                {
                    case Kind.Flyer: up -= lunge * 0.35f * it.h; fwd += lunge * 0.3f * it.h; break;            // (a swoop)
                    case Kind.Hopper: up += 4 * lunge * (1 - lunge) * 0.5f * it.h; fwd += lunge * 0.2f * it.h; // (a leap)
                                      tall *= 1 - 0.12f * wind; wide *= 1 + 0.06f * wind; break;
                    case Kind.Blob: tall *= 1 + 0.15f * wind - 0.2f * lunge; wide *= 1 + 0.15f * lunge; break; // (swell, stretch)
                    case Kind.Machine: fwd -= lunge * 0.15f * it.h; roll += lunge * 25; break;
                    case Kind.Crawler: up += lunge * 0.04f * it.h; break;
                }
            }
            {
                float grow = f.pose.x, broad = f.pose.y;
                float l = Mathf.Clamp01(Mathf.Abs(grow - 1) * 4 + Mathf.Abs(broad - 1) * 4);
                tall *= grow; wide *= Mathf.Sqrt(broad);
                side += f.pose.z; up += f.pose.w;
                pitch += Mathf.Clamp((grow - 1) * 40 + (broad - 1) * 20, -15, 18);              // (rearing: at the party)
                yaw *= 1 - l;                                                                  // (it faces them)
            }
            // struck: lit in the rhythm the sprite blinks in, shaken a little; destroyed: gone by the end
            bool gone = false;
            if (it.hurt >= 0)
            {
                float h = Mathf.Clamp01(it.hurt);
                side += Mathf.Sin(h * 42) * 1.5f * (1 - h);
                // (knocked back by the blow, and back on its feet)
                float knock = h < 0.1f ? h / 0.1f : Mathf.Max(0, 1 - (h - 0.1f) / 0.5f);
                knock = Mathf.SmoothStep(0, 1, knock);
                fwd -= knock * 0.3f * it.h; pitch -= knock * 20; up += knock * 0.05f * it.h;
                flash = 0.8f * (0.5f - 0.5f * Mathf.Cos(h * Ps2BattleView.HurtFrames / 16f * 2 * Mathf.PI));
                if (it.fallen)
                {
                    float d = Mathf.Clamp01((h - 0.45f) / 0.55f), d2 = d * d;
                    // (falling its own way over the first part, then dwindling away)
                    float fall = Mathf.SmoothStep(0, 1, Mathf.Clamp01((h - 0.3f) / 0.4f));
                    float end = Mathf.Clamp01((h - 0.6f) / 0.4f), e2 = end * end;
                    int way = it.slot % 2 == 0 ? 1 : -1;
                    if (f.kind == Kind.Machine) { tall *= 1 + 0.5f * d; wide *= 1 + 0.5f * d; flash = Mathf.Max(flash, d * 3); gone = d > 0.75f; roll += d * 40 * way; }
                    else if (f.kind == Kind.Blob) { tall *= 1 - 0.97f * d; wide *= 1 + 0.4f * d; }
                    else
                    {
                        switch (f.kind)
                        {
                            case Kind.Walker: roll += fall * 75 * way; side += fall * 0.3f * it.w * way; break;        // (topples over)
                            case Kind.Crawler: roll += fall * 160 * way; up += Mathf.Sin(fall * Mathf.PI) * 0.15f * it.h; break;  // (flips onto its back)
                            case Kind.Hopper: roll += fall * 180 * way; up += Mathf.Sin(fall * Mathf.PI) * 0.3f * it.h; break;   // (a last leap, over)
                            case Kind.Flyer: up -= fall * (lift + up); roll += fall * 100 * way; pitch += fall * 30; break;     // (drops)
                        }
                        tall *= 1 - e2; wide *= 1 - e2; flash = Mathf.Max(flash, end); gone = end > 0.97f;
                    }
                }
            }
            Flash(f, flash);
            f.holder.SetActive(!gone);
            f.holder.transform.position = p + Vector3.up * (Mathf.Max(0, lift + up) * u) + Vector3.right * (side * u) - Vector3.forward * (fwd * u);
            // (to the camera is -Z: a pitch forward leans it at the party)
            f.holder.transform.localRotation = Quaternion.Euler(-pitch, 0, roll) * Quaternion.Euler(0, yaw, 0);
            f.holder.transform.localScale = new Vector3(s * wide, s * tall, s * wide);
        }

        /// <summary>Where a member striking `it.target` stands: just before that enemy's front, in
        /// line with where the sprite strikes from (but never off to its side).</summary>
        bool StrikeAt(List<Item> items, Item it, bool original, float depth, out Vector3 at)
        {
            at = default;
            int target = it.target;
            if (target < 0)
            {   // (none aimed at - a blow that does not land: the one the sprite stands by)
                float best = float.MaxValue;
                foreach (var e in items)
                    if (!e.hero && table.ContainsKey(e.id) && Mathf.Abs(e.x - it.x) < best) { best = Mathf.Abs(e.x - it.x); target = e.slot; }
                if (target < 0) return false;
            }
            foreach (var e in items)
            {
                if (e.hero || e.slot != target || !table.TryGetValue(e.id, out var entry)) continue;
                var f = FigureFor(e.slot, entry, original);
                if (f == null) return false;
                var p = Floor(e.x, Mathf.Max(e.y, EnemyRow), out float u);
                float fw = e.w / Mathf.Max(0.001f, f.size.x), fh = e.h / Mathf.Max(0.001f, f.size.y);
                float s = Mathf.Min(Mathf.Sqrt(fw * fh), 1.35f * Mathf.Min(fw, fh)) * u;
                float half = f.size.x * s * 0.35f;
                float x = p.x + Mathf.Clamp((it.x - e.x) * u, -half, half);
                // (its front, less the member's own half depth: the blade swung forward meets it)
                at = new Vector3(x, p.y, p.z - f.size.z * s * 0.65f - depth * StrikeGap);
                return true;
            }
            return false;
        }

        /// <summary>The way the models face, about up (they face -X as they come in).</summary>
        const float FaceCamera = -90;

        /// <summary>An enemy to draw: its slot and number, where its feet are (game pixels) and the
        /// sprite's size as it waits, the same for the picture on show now (now*), how far along its
        /// attack it is (0..1, negative: not attacking), `hurt` and `fallen` (this hit destroys it).
        /// A hero: `homeX`, `homeY` its own place's feet (with `slash`: x, y are where it strikes from), `act` what it does through `attack` (Ps2Gen2Battle.MemberKind: 1 attack, 2 casting,
        /// 3 gun), `hurt` how far through being hit (0..1, negative: not), `fallen`.</summary>
        public struct Item { public int slot, id, act; public byte[] script; public float st; public float x, y, w, h, attack, hurt, strike, guard; public float nowX, nowY, nowW, nowH; public float homeX, homeY, runK; public int target; public bool hero, slash, fallen, running, stay; }

        /// <summary>The picture of `items` (null: nothing to show). `original`: the sprites' colours.
        /// `backdrop`: the fight's picture, for the floor and the wall (null: none, the models alone).</summary>
        /// <summary>A shot on its way: from a member (`from`: their place in the party) to an enemy
        /// (`to`: its slot), `k` how far along (0..1; a slasher 1..2 on its way back), `key` the
        /// action's (the muzzle is where the hand was when it went off).</summary>
        public struct Shot { public int from, to, key; public float k; public bool slasher; }

        readonly List<GameObject> shotObjects = new List<GameObject>();
        readonly Dictionary<int, Vector3> muzzles = new Dictionary<int, Vector3>();
        int muzzleKey = -1;
        Material boltMat, discMat;

        GameObject ShotObject(int i, bool disc)
        {
            while (shotObjects.Count <= i) shotObjects.Add(null);
            var go = shotObjects[i];
            if (go != null && go.name == (disc ? "disc" : "bolt")) return go;
            if (go != null) Object.Destroy(go);
            go = GameObject.CreatePrimitive(disc ? PrimitiveType.Cylinder : PrimitiveType.Capsule);
            go.name = disc ? "disc" : "bolt";
            Object.Destroy(go.GetComponent<Collider>());
            go.layer = Layer;
            go.transform.SetParent(root.transform, false);
            if (boltMat == null && lit != null)
            {
                boltMat = new Material(lit) { color = new Color(1f, 0.95f, 0.55f) };
                boltMat.SetColor("_Flash", new Color(0.9f, 0.7f, 0.15f, 0));
                discMat = new Material(lit) { color = new Color(0.8f, 0.85f, 0.95f) };
                discMat.SetColor("_Flash", new Color(0.25f, 0.25f, 0.3f, 0));
            }
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = disc ? discMat : boltMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shotObjects[i] = go;
            return go;
        }

        /// <summary>A gun's shot flies from the hand to each enemy it is aimed at; a slasher spins
        /// out to them and back. (The original shows only the hit, at the enemy.)</summary>
        void Shots(List<Shot> shots, float time)
        {
            int n = 0;
            if (shots != null)
                foreach (var sh in shots)
                {
                    var hero = sh.from >= 0 && sh.from < 4 ? figures[8 + sh.from] : null;
                    var foe = sh.to >= 0 && sh.to < 8 ? figures[sh.to] : null;
                    if (hero == null || foe == null || !hero.holder.activeSelf) continue;
                    var aim = foe.holder.transform.position + Vector3.up * (foe.size.y * foe.holder.transform.localScale.y * 0.5f);
                    if (sh.key != muzzleKey) { muzzles.Clear(); muzzleKey = sh.key; }
                    int mk = sh.from * 8 + sh.to;
                    if (!muzzles.TryGetValue(mk, out var muzzle))
                    {   // (the hand nearer the enemy, as the shot goes off)
                        muzzle = hero.holder.transform.position + Vector3.up * (hero.size.y * hero.holder.transform.localScale.y * 0.6f);
                        if (hero.arms != null && hero.arms.Length > 0)
                        {
                            var (rh, lh, _, _) = hero.arms[hero.arms.Length - 1];
                            muzzle = (rh.position - aim).sqrMagnitude < (lh.position - aim).sqrMagnitude ? rh.position : lh.position;
                        }
                        muzzles[mk] = muzzle;
                    }
                    bool back = sh.slasher && sh.k >= 1;
                    float k = Mathf.Clamp01(back ? sh.k - 1 : sh.k);
                    Vector3 a = back ? aim : muzzle, b = back ? muzzle : aim;
                    // a slasher: one blade, spinning flat; a shot: a ball of light and a trail of smaller ones
                    for (int tr = 0; tr < (sh.slasher ? 1 : 4); tr++)
                    {
                        float kk = k - tr * 0.07f;
                        if (kk < 0) break;
                        var pos = Vector3.Lerp(a, b, sh.slasher ? Mathf.SmoothStep(0, 1, kk) : kk);
                        float px = Vector3.Dot(pos - cam.transform.position, cam.transform.forward) / Focal;     // (units a pixel there)
                        var go = ShotObject(n++, sh.slasher);
                        go.SetActive(true);
                        go.transform.position = pos;
                        if (sh.slasher)
                        {   // tipped toward the camera
                            go.transform.rotation = Quaternion.Euler(-60, 0, 0) * Quaternion.Euler(0, time * 1400, 0);
                            go.transform.localScale = new Vector3(14 * px, 0.6f * px, 14 * px);
                        }
                        else go.transform.localScale = Vector3.one * (9 - tr * 2) * px;
                    }
                }
            for (int i = n; i < shotObjects.Count; i++) if (shotObjects[i] != null) shotObjects[i].SetActive(false);
        }

        public RenderTexture Draw(List<Item> items, bool original, float time, Texture backdrop, Color tint, List<Shot> shots = null)
        {
            Shader.SetGlobalFloat("_Ps2Snow", 0); Shader.SetGlobalFloat("_Ps2SnowGround", 0);   // (the map's lying snow: not on the fighters)
            if (!Load()) return null;
            gen2Colours = !original && Ps2ColourMatch.Heroes;
            if (root == null) Build();
            root.SetActive(true);
            Isolate();
            bool any = false;
            actingHero = null;
            for (int i = 0; i < figures.Length; i++)
                if (figures[i] != null) figures[i].holder.SetActive(false);
            foreach (var it in items)
            {
                if (it.hero)
                {   // a party member (slot: its place in the party, id: the character), seen from behind,
                    // in front of the enemies; h: its height
                    var hf = it.slot >= 0 && it.slot < 4 ? HeroFigure(8 + it.slot, it.id) : null;
                    if (hf == null) continue;
                    hf.holder.SetActive(true);                               // (a figure switched off takes no pose)
                    // (running out to strike and back: how much, and how far along each way)
                    float run = 0, runAt = 0;
                    if (it.slash && it.attack >= 0 && it.running)
                    {   // (before the action: run out, at a run's pace)
                        run = Mathf.SmoothStep(0, 1, it.runK / 0.08f) * (1 - Mathf.SmoothStep(0, 1, (it.runK - 0.9f) / 0.1f));
                        runAt = -1 - it.runK * RunFor;
                    }
                    else if (it.slash && it.attack >= 0)
                    {
                        float a0 = Mathf.Clamp01(it.attack), d0 = a0 < 0.5f ? a0 : 1;     // (out only: home again when it is over, as the sprite)
                        run = Mathf.SmoothStep(0, 1, d0 / 0.02f) * (1 - Mathf.SmoothStep(0, 1, (d0 - 0.16f) / 0.04f));
                        runAt = Mathf.Clamp01(d0 / 0.2f);
                    }
                    bool posed = Pose(hf, it, time, run, runAt);
                    heroFrame = Time.frameCount;
                    // The sprites are short and broad, and stand half behind the boxes; a model as tall as
                    // one looks small beside it. So it is larger, its feet lower (behind the boxes, nearer
                    // than the enemies), its head a little over where the sprite's is.
                    // (Gen 2's pictures of the party are far larger than the sprites, cut off at the waist
                    // by the boxes: the figures are as broad as those)
                    float larger = original ? 1.9f : 3.0f, sunk = original ? 0.8f : 0.87f;
                    float tall = it.h * larger;
                    var hp = Floor(it.slash ? it.homeX : it.x, (it.slash ? it.homeY : it.y) + (tall - it.h) * sunk - TestRaise, out float hu);
                    float hs = tall * hu / Mathf.Max(0.001f, hf.size.y), runYaw = 0;
                    heroHome[it.slot] = hp;
                    // A blow with a weapon in the hand: the figure runs out to the enemy it strikes, close
                    // enough for the blade to reach it, and stays till the action is over (the sprite is
                    // then back in its place, not seen going); there it is as tall as the sprite is
                    // beside the enemy in the 2D picture (Gen 2's pictures of the party half as tall again).
                    // (stay: the blow is over, and the member stays where they struck till the next page;
                    // owner 2026-12-11: no snapping back to their place)
                    if (it.slash && (it.attack >= 0 || it.stay))
                    {
                        float a = it.stay ? 1 : Mathf.Clamp01(it.attack), m = a < 0.5f ? Mathf.SmoothStep(0, 1, a / 0.2f) : 1;
                        if (it.running) m = Mathf.Lerp(it.runK, Mathf.SmoothStep(0, 1, it.runK), 0.5f);
                        float homeRow = it.homeY + (tall - it.h) * sunk - TestRaise;
                        var to = Floor(it.x, Vanish + (homeRow - Vanish) * it.h / tall, out _);
                        float there = hs;
                        float Sized(Vector3 q) => it.h * (original ? 1f : 1.5f) * Vector3.Dot(q - cam.transform.position, cam.transform.forward) / Focal / Mathf.Max(0.001f, hf.size.y);
                        if (StrikeAt(items, it, original, hf.size.z * hs, out var at))
                        {
                            there = Sized(at);
                            if (StrikeAt(items, it, original, hf.size.z * there, out at)) { to = at; there = Sized(at); }
                        }
                        else there = Sized(to);
                        // (facing the way it runs, out to the enemy)
                        var way = to - hp;
                        if (way.sqrMagnitude > 1e-4f) runYaw = Mathf.LerpAngle(0, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, run);
                        hp = Vector3.Lerp(hp, to, m);
                        hs = Mathf.Lerp(hs, there, m);
                    }
                    // (no clip for what it does: a lean)
                    float lean = it.attack >= 0 && it.act == 0 ? Mathf.Sin(it.attack * Mathf.PI) : 0;
                    if (it.hurt >= 0) lean = -1.6f * Mathf.Sin(Mathf.Clamp01(it.hurt) * Mathf.PI);   // struck: rocked back
                    hf.holder.SetActive(true);
                    hf.holder.transform.position = hp;
                    // (fallen: lying where they stood, head away)
                    if (it.guard > 0) runYaw += TestGuardYaw;
                    hf.holder.transform.localRotation = it.fallen && !posed ? Quaternion.Euler(84, 0, 0) : Quaternion.Euler(0, runYaw, 0) * Quaternion.Euler(-lean * 8, 0, 0);
                    hf.holder.transform.localScale = Vector3.one * hs;
                    if (it.attack >= 0) actingHero = hf.holder.transform.position;
                    // (standing in its place: the head over the place's middle, whichever way the pose
                    // leans - the party stands evenly spaced, as the sprites do)
                    if (hf.head == null) hf.head = System.Array.Find(hf.body.GetComponentsInChildren<Transform>(true), t => t.name == "Head");
                    if (hf.head != null && it.attack < 0 && !it.fallen)
                        hf.holder.transform.position -= new Vector3(hf.head.position.x - hp.x, 0, 0);
                    any = true;
                    continue;
                }
                var f = it.slot >= 0 && it.slot < 8 && table.TryGetValue(it.id, out var e) ? FigureFor(it.slot, e, original) : null;
                if (f == null) continue;
                // the sprite's box is the model's: as large as fits it, standing on the sprite's feet
                // (its feet above the enemies' row: it is off the floor, not further away)
                var p = Floor(it.x, Mathf.Max(it.y, EnemyRow), out float u);
                // (between fitting its width and its height: the models are seen lower down than the
                // pictures, so one as wide as the picture looks smaller than it)
                float fw = it.w / Mathf.Max(0.001f, f.size.x), fh = it.h / Mathf.Max(0.001f, f.size.y);
                float s = Mathf.Min(Mathf.Sqrt(fw * fh), 1.35f * Mathf.Min(fw, fh)) * u;
                Move(f, it, time, p, u, s);
                any = true;
            }
            if (!any) { root.SetActive(false); return null; }
            Shots(shots, time);
            if (ground != null)
            {
                ground.SetActive(backdrop != null);
                if (builtShape != Shape) ShapeGround();
                groundMat.mainTexture = backdrop;
                groundMat.SetColor("_Tint", tint);
            }
            // the shadows: as far as the back wall, whatever the map's own 3D scene set
            var q = (QualitySettings.shadows, QualitySettings.shadowDistance, QualitySettings.shadowCascades,
                     QualitySettings.shadowResolution, QualitySettings.shadowCascade2Split);
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 900;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowCascade2Split = 0.25f;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            // the swing: round a point on the floor a little in front of the enemies (they stay in
            // sight, and so does a member standing nearer)
            // (a member acting: between them and the enemies' row, so both stay in sight; the
            // point is kept through the action)
            if (Mathf.Abs(Swing) < 0.01f) swingPivot = null;
            else if (!swingPivot.HasValue)
            {
                var from = ActorSlot >= 0 && ActorSlot < 4 && heroHome[ActorSlot].HasValue ? heroHome[ActorSlot] : actingHero;
                // (between the member and the enemies where both move as far across the picture:
                // nearer the member, as far from the camera as their depths' harmonic mean)
                var foes = Floor(W / 2f, EnemyRow + 2, out _);
                float dh = 0, de = 1;
                if (from.HasValue)
                {
                    dh = Mathf.Max(1, Vector3.Dot(from.Value - cam.transform.position, cam.transform.forward));
                    de = Mathf.Max(1, Vector3.Dot(foes - cam.transform.position, cam.transform.forward));
                }
                swingPivot = (from.HasValue ? Vector3.Lerp(from.Value, foes, dh / (dh + de))
                                                  : Vector3.Lerp(Floor(W / 2f, EnemyRow + 2, out _), Floor(W / 2f, 172, out _), 0.3f)) - Room;
            }
            var pivot = swingPivot ?? Vector3.zero;
            cam.transform.localPosition = pivot + Quaternion.Euler(0, Swing, 0) * (baseCam.pos - pivot);
            cam.transform.localRotation = Quaternion.Euler(0, Swing, 0) * baseCam.rot;
            // the whole screen (View), not only the picture: as the picture's view, carried on past its edges
            float pix = 2 * cam.nearClipPlane * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) / H;     // (a game pixel on the near plane)
            // (following: the member and the enemies framed together, the view closed in on them)
            float zoom = Zoom; var mid = new Vector2(W / 2f, H / 2f);
            if (Follow > 0.001f && FollowHold && followTime >= 0) { followTime = time; float f = Mathf.SmoothStep(0, 1, Follow); zoom = Mathf.Lerp(Zoom, followZoom, f); mid = Vector2.Lerp(mid, followAt, f); }
            else if (Follow > 0.001f && Framed(pix, out var box))
            {
                float want = Mathf.Max(box.width / (FollowFill * View.width), box.height / (FollowFill * View.height));
                want = Mathf.Clamp(want, 1 / FollowMost, 1.6f);
                // (the box's middle at the screen's middle)
                var at = box.center - (View.center - new Vector2(W / 2f, H / 2f)) * want;
                float dt = followTime < 0 ? 1 : Mathf.Clamp(time - followTime, 0, 0.2f);
                float k = followTime < 0 ? 1 : 1 - Mathf.Exp(-dt * 7);
                followAt = Vector2.Lerp(followAt, at, k); followZoom = Mathf.Lerp(followZoom, want, k);
                followTime = time;
                float f = Mathf.SmoothStep(0, 1, Follow);
                zoom = Mathf.Lerp(Zoom, followZoom, f); mid = Vector2.Lerp(mid, followAt, f);
            }
            else if (Follow > 0.001f && followTime >= 0)
            {   // (none of them shown this picture, as the page turns: as it was)
                followTime = time;
                float f = Mathf.SmoothStep(0, 1, Follow);
                zoom = Mathf.Lerp(Zoom, followZoom, f); mid = Vector2.Lerp(mid, followAt, f);
            }
            else if (Follow <= 0.001f) followTime = -1;
            float L = (mid.x + (View.xMin - W / 2f) * zoom - W / 2f) * pix, R = (mid.x + (View.xMax - W / 2f) * zoom - W / 2f) * pix;
            float B = (H / 2f - (mid.y + (View.yMax - H / 2f) * zoom)) * pix, T = (H / 2f - (mid.y + (View.yMin - H / 2f) * zoom)) * pix;
            cam.projectionMatrix = Matrix4x4.Frustum(L, R, B, T, cam.nearClipPlane, cam.farClipPlane);
            float per = Mathf.Min(Scale, 2048 / Mathf.Max(1, View.width), 2048 / Mathf.Max(1, View.height));
            int tw = Mathf.Max(16, Mathf.RoundToInt(View.width * per)), th = Mathf.Max(16, Mathf.RoundToInt(View.height * per));
            Target(ref rt, tw, th, "fight 3D");
            cam.targetTexture = rt;
            cam.Render();
            shown = (cam.transform.localPosition, cam.transform.localRotation, cam.projectionMatrix);
            // the floor and walls alone, for below the boxes (where the figures go behind them)
            if (ground != null && ground.activeSelf)
            {
                Target(ref groundRt, tw, th, "fight 3D ground");
                var on = new List<GameObject>();
                foreach (Transform c in root.transform) if (c.gameObject != ground && c.gameObject.activeSelf && c != cam.transform && c != sun.transform) { on.Add(c.gameObject); c.gameObject.SetActive(false); }
                cam.targetTexture = groundRt;
                cam.Render();
                foreach (var g in on) g.SetActive(true);
            }
            cam.targetTexture = null;
            cam.ResetProjectionMatrix();
            cam.transform.localPosition = baseCam.pos; cam.transform.localRotation = baseCam.rot;
            (QualitySettings.shadows, QualitySettings.shadowDistance, QualitySettings.shadowCascades,
             QualitySettings.shadowResolution, QualitySettings.shadowCascade2Split) = q;
            return rt;
        }

        /// <summary>Where the member acting and the enemies in focus are on the picture (game pixels,
        /// the camera as placed, not closed in), with a little room round them; false if none is shown.</summary>
        bool Framed(float pix, out Rect box)
        {
            box = default;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            float near = cam.nearClipPlane;
            var w2c = cam.worldToCameraMatrix;
            int n = 0;
            void Take(Figure f)
            {
                if (f == null || f.holder == null || !f.holder.activeInHierarchy) return;
                var b = BoundsOf(f.holder);
                for (int c = 0; c < 8; c++)
                {
                    var p = w2c.MultiplyPoint(new Vector3((c & 1) != 0 ? b.max.x : b.min.x, (c & 2) != 0 ? b.max.y : b.min.y, (c & 4) != 0 ? b.max.z : b.min.z));
                    if (p.z > -1) continue;                                   // (behind the camera)
                    float u = W / 2f + p.x / -p.z * near / pix, v = H / 2f - p.y / -p.z * near / pix;
                    xMin = Mathf.Min(xMin, u); xMax = Mathf.Max(xMax, u); yMin = Mathf.Min(yMin, v); yMax = Mathf.Max(yMax, v);
                }
                n++;
            }
            if (ActorSlot >= 0 && ActorSlot < 4) Take(figures[8 + ActorSlot]);
            for (int e = 0; e < 8; e++) if ((FocusEnemies & (1 << e)) != 0) Take(figures[e]);
            if (n == 0 || xMax <= xMin) return false;
            float mx = (xMax - xMin) * 0.08f + 6, my = (yMax - yMin) * 0.08f + 6;
            box = Rect.MinMaxRect(xMin - mx, yMin - my, xMax + mx, yMax + my);
            return true;
        }

        /// <summary>What the camera takes in (game pixels of the picture, carried on past its edges).</summary>
        public Rect View = new Rect(0, 0, W, H);
        RenderTexture groundRt;
        /// <summary>The last picture's floor and walls without the figures (null: none).</summary>
        public RenderTexture Ground => ground != null && ground.activeSelf ? groundRt : null;

        static void Target(ref RenderTexture t, int w, int h, string name)
        {
            if (t != null && t.width == w && t.height == h) return;
            if (t != null) { t.Release(); Object.Destroy(t); }
            t = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, filterMode = FilterMode.Bilinear, name = name };
            t.Create();
        }

        /// <summary>How far a point of the picture (game pixels), at the enemies' depth, has moved
        /// on the screen with the camera's swing (for the flat effects drawn over the picture).</summary>
        public Vector2 Shifted(Vector2 px)
        {
            if (cam == null || Mathf.Abs(Swing) < 0.01f && Follow < 0.001f) return Vector2.zero;
            var now = (cam.transform.localPosition, cam.transform.localRotation);
            cam.transform.localPosition = baseCam.pos; cam.transform.localRotation = baseCam.rot;
            var ray = cam.ViewportPointToRay(new Vector3(px.x / W, 1 - px.y / H, 0));
            float depth = Floor(px.x, EnemyRow, out _).z;
            var p = ray.origin + ray.direction * ((depth - ray.origin.z) / ray.direction.z);
            cam.transform.localPosition = shown.pos; cam.transform.localRotation = shown.rot; cam.projectionMatrix = shown.proj;
            var v = cam.WorldToViewportPoint(p);
            cam.ResetProjectionMatrix();
            (cam.transform.localPosition, cam.transform.localRotation) = now;
            return v.z <= 0 ? Vector2.zero : new Vector2(View.x + v.x * View.width - px.x, View.y + (1 - v.y) * View.height - px.y);
        }

        /// <summary>The fight is over (or has none of these).</summary>
        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }
    }
}
