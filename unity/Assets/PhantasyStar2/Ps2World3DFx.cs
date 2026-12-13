// The 3D mode's effects that Unity's built-in renderer offers without more packages (not in the
// original): glints twinkling on the water (river, sea, pools), rings spreading on it and spray
// rising where it meets the land, motes of dust drifting in the
// dungeons' light, snow falling over the Dezolis overworld, clouds drifting over it and the Dezolis
// dungeons (in place of the original's dotted cloud layer, the front strip over the people), a haze over the far land of the open maps (Unity's own linear fog), and darker
// shadows indoors.
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        ParticleSystem glints, dust, snow, rings, spray, clouds, kicks;
        float snowRate = 900;                                // flakes a second (the light snowfall: LightSnow)
        public static float LightSnow = 320;                 // owner 2026-12-09: light snow where the ground is snowy and none fell (-ps2lightsnow); 2026-12-13 more (was 80)
        bool[] snowGround;                                   // the blocks whose ground is snow (rows top down; null: snowGroundAll)
        int snowGroundAcross, snowGroundDown;
        bool snowGroundAll;
        public static float SnowLie = 0.5f;                  // owner 2026-12-09: snow lying on roofs, trees, walls (Ps2Snow.cginc; -ps2snowlie)
        public static float SnowLieGround = 0.2f;            // and on the bare ground (paving, rails) (-ps2snowground)
        public static float SnowBuild = 60;                  // owner 2026-12-09: it builds up from nothing on each map, this many seconds to full (-ps2snowbuild)
        public static float PeopleSnowBuild = 20;            // and on people standing still, falling off as they walk (-ps2peoplesnow)
        float snowAge;                                       // seconds the snow has been lying on this map
        public static bool SnowKicks = true;                 // owner 2026-12-09: puffs of snow at walkers' feet (-ps2snowkicks)
        byte[] shoreMap;                                     // how far each water spot is from land (ShoreTexture), rows bottom up
        int shoreW, shoreH;
        float ringDue, sprayDue;
        bool snowOn;
        float snowDue, cloudDue;
        bool cloudsOn;
        bool cloudsThick;                                    // (Uzo: its haze rows cover the whole 2D view, so more and thicker, lower)
        byte[] waterMask;                                    // the ground textures' mask (rows bottom up), if the map has water
        float[] waterWet;
        int waterW, waterH;
        bool dustOn, hazeOn;
        bool waterAround;                                    // the land round the map (its edge block over and over) is water
        Color hazeColour;
        float glintDue, dustDue;
        Light sunLight;

        /// <summary>Glints and dust given out on the map built last (for the checks).</summary>
        public int GlintsGiven { get; private set; }
        public int DustGiven { get; private set; }

        // `kind`: 0 a soft dot facing the camera, 1 a glint lying on the water, 2 a ring lying on it and spreading,
        // 3 a puff of cloud (lumpy, soft edged; stretched across as it is given out)
        ParticleSystem Particles(string name, int most, float fade, int kind)
        {
            var sh = Resources.Load<Shader>("Ps23D/Ps2Particle");
            if (sh == null || !sh.isSupported) return null;
            const int S = 32;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float r = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 15.5f;
                    float a = Mathf.Clamp01(1 - r); a = a * a;
                    if (kind == 2) a = Mathf.Clamp01(1 - Mathf.Abs(r - 0.82f) / 0.13f);
                    if (kind == 3)
                    {   // a few round lumps, thinner to the edge
                        a = 0;
                        foreach (var (cx, cy, cr) in new[] { (15.5f, 14f, 9f), (9f, 17f, 6.5f), (22f, 17.5f, 6.5f), (13f, 10f, 5.5f), (19f, 11f, 5f) })
                        {
                            float q = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / cr;
                            a = Mathf.Max(a, Mathf.Clamp01(1 - q));
                        }
                        a = Mathf.SmoothStep(0, 1, a) * Mathf.Clamp01(1 - r);
                    }
                    if (kind == 1)
                    {   // a glint: a small bright middle with four thin rays
                        float ax = Mathf.Abs(x - 15.5f) / 15.5f, ay = Mathf.Abs(y - 15.5f) / 15.5f;
                        float ray = Mathf.Max(Mathf.Clamp01(1 - ax) * Mathf.Clamp01(1 - ay * 9), Mathf.Clamp01(1 - ay) * Mathf.Clamp01(1 - ax * 9));
                        a = Mathf.Max(Mathf.Clamp01(1 - r * 2.5f), ray * ray);
                    }
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0; main.maxParticles = most; main.gravityModifier = 0;
            if (kind == 3) main.startSize3D = true;
            var em = ps.emission; em.enabled = false;         // (given out by hand: Emit)
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, fade), new GradientAlphaKey(1, 1 - fade), new GradientAlphaKey(0, 1) });
            col.color = g;
            if (kind == 2)
            {
                var grow = ps.sizeOverLifetime; grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.15f, 1, 1));
            }
            var r2 = go.GetComponent<ParticleSystemRenderer>();
            r2.sharedMaterial = new Material(sh) { mainTexture = tex };
            r2.enabled = true;
            // (the glints lie on the water: facing the camera they would dip under it)
            r2.renderMode = kind == 1 || kind == 2 ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r2.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>The effects for the map just built: `mask` its ground textures' mask (w x h, slot +
        /// 1), `wet` which slots are water (or null: no ground textures).</summary>
        void FxBuild(Ps2Game g, byte[] mask, int w, int h, float[] wet, bool dungeon, bool snowing, bool cloudy = false)
        {
            if (glints == null) glints = Particles("glints", 600, 0.3f, 1);
            if (dust == null) dust = Particles("dust", 300, 0.25f, 0);
            if (rings == null) rings = Particles("rings", 200, 0.15f, 2);
            if (spray == null) spray = Particles("spray", 400, 0.2f, 0);
            if (rings != null) rings.Clear();
            if (spray != null) spray.Clear();
            shoreMap = null;
            if (glints != null) glints.Clear();
            if (dust != null) dust.Clear();
            if (snow == null)
            {
                snow = Particles("snow", 4000, 0.1f, 0);
                if (snow != null) snow.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            if (snow != null) snow.Clear();
            snowOn = snowing; snowRate = 900; snowAge = 0;   // (a new place: the lying snow starts again; owner 2026-12-13: more, was 260)
            if (clouds == null)
            {
                clouds = Particles("clouds", 1000, 0.3f, 3);   // (Uzo's thick haze: some 700 at once)
                if (clouds != null) clouds.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            if (clouds != null) clouds.Clear();
            cloudsOn = cloudy;
            cloudsThick = cloudy && g.map == Ids.MAP_UZO;
            cloudDue = cloudsThick ? 330 : 70;                // (some there from the start)
            GlintsGiven = DustGiven = 0;
            waterMask = null; waterAround = false;
            if (mask != null && wet != null) { waterMask = mask; waterWet = wet; waterW = w; waterH = h; }
            dustOn = dungeon;
            hazeOn = g.map == Ids.MAP_MOTA_OVERWORLD || g.map == Ids.MAP_DEZOLIS_SKURE;
            hazeColour = g.map == Ids.MAP_DEZOLIS_SKURE ? new Color(0.86f, 0.92f, 1f) : new Color(0.70f, 0.82f, 0.96f);
            if (sunLight != null) sunLight.shadowStrength = dungeon ? 0.78f : 0.55f;   // (indoors: the walls' and pipes' shadows plainer)
        }

        /// <summary>The snow for a Gen 2 painted field (BuildField): light snowfall where its ground is snow
        /// (Dezolis), none elsewhere (before, the last map's snow and clouds carried on).</summary>
        void FxField(int map)
        {
            if (snow == null)
            {
                snow = Particles("snow", 4000, 0.1f, 0);
                if (snow != null) snow.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            if (snow != null) snow.Clear();
            if (clouds != null) clouds.Clear();
            cloudsOn = false;
            bool snowy = map == Ids.MAP_DEZOLIS_SKURE || map >= Ids.MAP_AUKBA && map <= Ids.MAP_RYUON;
            snowOn = snowy; snowRate = LightSnow; snowAge = 0;
            snowGround = null; snowGroundAll = snowy;
        }

        /// <summary>Is the ground at (px) snow (the puffs at walkers' feet)?</summary>
        bool SnowUnder(float px, float py)
        {
            if (snowGroundAll) return true;
            if (snowGround == null) return false;
            int bx = (int)(px / 32), by = (int)(py / 32);
            return bx >= 0 && by >= 0 && bx < snowGroundAcross && by < snowGroundDown && snowGround[by * snowGroundAcross + bx];
        }

        /// <summary>Puffs of snow kicked up by a walker that went `moved` blocks to (px), facing `yaw`.</summary>
        void SnowKick(float px, float py, float moved, float yaw, float size, ref float due)
        {
            if (!SnowKicks || moved <= 0 || !SnowUnder(px, py)) return;
            if (kicks == null)
            {
                kicks = Particles("snow kicks", 400, 0.15f, 0);
                if (kicks == null) return;
                kicks.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                var grow = kicks.sizeOverLifetime; grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.5f, 1, 1.6f));
                var main = kicks.main; main.gravityModifier = 0.35f;
            }
            due += moved * 14;                                // about 14 puffs a block walked
            var back = Quaternion.Euler(0, yaw, 0) * Vector3.back;
            for (; due >= 1; due--)
            {
                var e = new ParticleSystem.EmitParams
                {
                    position = At(px, py, 0.03f) + new Vector3(Random.Range(-0.08f, 0.08f), 0, Random.Range(-0.08f, 0.08f)) * size,
                    startLifetime = Random.Range(0.35f, 0.7f),
                    startSize = Random.Range(0.09f, 0.18f) * size,
                    startColor = new Color(0.80f, 0.86f, 0.96f, Random.Range(0.6f, 0.9f)),   // (blue-grey like the flakes: plain white is lost on the snow)
                    velocity = (back * Random.Range(0.25f, 0.55f) + new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.35f, 0.7f), Random.Range(-0.2f, 0.2f))) * size,
                };
                kicks.Emit(e, 1);
            }
        }

        bool Water(float px, float py)
        {
            int x = (int)px, y = (int)py;
            if (px < 0 || py < 0 || x >= waterW || y >= waterH) return waterAround;
            int v = waterMask[(waterH - 1 - y) * waterW + x];
            return v > 0 && v < 128 && v - 1 < waterWet.Length && waterWet[v - 1] > 0;
        }

        /// <summary>How far a water spot is from land, px (16: far, or not known).</summary>
        float Shore(float px, float py)
        {
            if (shoreMap == null) return 16;
            int x = (int)px >> 1, y = (int)py >> 1;
            if (px < 0 || py < 0 || x >= shoreW || y >= shoreH) return waterAround ? 16 : 0;
            return shoreMap[(shoreH - 1 - y) * shoreW + x] / 16f;
        }

        /// <summary>The effects each frame, for a camera `d` units from `look`.</summary>
        void FxFrame(Vector3 look, float d)
        {
            snowAge += Mathf.Min(Time.deltaTime, 0.1f);
            float built = SnowBuild <= 0 ? 1 : Mathf.Clamp01(snowAge / SnowBuild);
            Shader.SetGlobalFloat("_Ps2Snow", snowOn ? SnowLie * built : 0);
            Shader.SetGlobalFloat("_Ps2SnowGround", snowOn ? SnowLieGround * built : 0);
            RenderSettings.fog = hazeOn;
            if (hazeOn)
            {   // the far land (the top of the view, about 1.5 d away) pales into the sky's colour
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = hazeColour;
                RenderSettings.fogStartDistance = d * 0.85f;          // (owner 2026-12-13: more haze, was 1.02 and 2.4)
                RenderSettings.fogEndDistance = d * 2.0f;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.1f), reach = d * 0.75f;
            if (glints != null && waterMask != null)
            {
                glintDue += dt * 160;                             // tries a second: those that land on water twinkle
                for (; glintDue >= 1; glintDue--)
                {
                    float px = look.x * 32 + Random.Range(-reach, reach) * 32, py = -look.z * 32 + Random.Range(-reach, reach) * 32;
                    if (!Water(px, py) || Shore(px, py) < 2) continue;   // (open water: not a speck of its colour in a pipe)
                    var e = new ParticleSystem.EmitParams
                    {
                        position = At(px, py, 0.06f),
                        startLifetime = Random.Range(0.4f, 1.0f),
                        startSize = d * Random.Range(0.012f, 0.03f),
                        startColor = new Color(1f, 1f, 1f, Random.Range(0.6f, 1f)),
                        rotation = Random.Range(0f, 90f),
                        velocity = Vector3.zero,
                    };
                    glints.Emit(e, 1);
                    GlintsGiven++;
                }
            }
            if (rings != null && waterMask != null)
            {   // rings spreading on the water here and there
                ringDue += dt * 30;
                for (; ringDue >= 1; ringDue--)
                {
                    float px = look.x * 32 + Random.Range(-reach, reach) * 32, py = -look.z * 32 + Random.Range(-reach, reach) * 32;
                    if (!Water(px, py) || Shore(px, py) < 3) continue;
                    var e = new ParticleSystem.EmitParams
                    {
                        position = At(px, py, 0.05f),
                        startLifetime = Random.Range(1.4f, 2.4f),
                        startSize = d * Random.Range(0.03f, 0.06f),
                        startColor = new Color(1f, 1f, 1f, Random.Range(0.25f, 0.45f)),
                        velocity = Vector3.zero,
                    };
                    rings.Emit(e, 1);
                }
            }
            if (spray != null && waterMask != null && shoreMap != null)
            {   // spray rising where the water meets the land
                sprayDue += dt * 500;
                for (; sprayDue >= 1; sprayDue--)
                {
                    float px = look.x * 32 + Random.Range(-reach, reach) * 32, py = -look.z * 32 + Random.Range(-reach, reach) * 32;
                    if (!Water(px, py) || Shore(px, py) > 2.5f) continue;
                    // (open water beside it: not a speck of the water's colour in a pipe or a wall)
                    if (Shore(px - 10, py) < 6 && Shore(px + 10, py) < 6 && Shore(px, py - 10) < 6 && Shore(px, py + 10) < 6) continue;
                    var e = new ParticleSystem.EmitParams
                    {
                        position = At(px, py, 0.05f),
                        startLifetime = Random.Range(0.6f, 1.2f),
                        startSize = d * Random.Range(0.008f, 0.018f),
                        startColor = new Color(1f, 1f, 1f, Random.Range(0.25f, 0.5f)),
                        velocity = new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(0.12f, 0.3f), Random.Range(-0.08f, 0.08f)),
                    };
                    spray.Emit(e, 1);
                }
            }
            if (snow != null && snowOn)
            {   // snow falling through the view, each flake down to the ground
                snowDue += dt * snowRate;
                for (; snowDue >= 1; snowDue--)
                {
                    float high = Random.Range(0.4f, d * 0.45f), fall = Random.Range(0.9f, 1.6f) * d / 13f;
                    var e = new ParticleSystem.EmitParams
                    {
                        position = look + new Vector3(Random.Range(-reach, reach) * 1.3f, high, Random.Range(-reach, reach) * 1.3f),
                        startLifetime = high / fall,
                        startSize = d * Random.Range(0.008f, 0.02f),          // (owner 2026-12-13: easier to see, was 0.005-0.012)
                        startColor = new Color(0.74f, 0.82f, 0.95f, Random.Range(0.6f, 0.95f)),   // (blue-grey: it shows on the white ground and on the dark)
                        velocity = new Vector3(-0.35f * fall + Random.Range(-0.1f, 0.1f), -fall, Random.Range(-0.1f, 0.1f)),
                    };
                    snow.Emit(e, 1);
                }
            }
            if (clouds != null && cloudsOn)
            {   // clouds drifting across above the party, as the original's dotted cloud rows slide over the view
                cloudDue += dt * (cloudsThick ? 30f : 7f);   // (owner 2026-12-13: more, was 20 and 3)
                for (; cloudDue >= 1; cloudDue--)
                {
                    float wide = d * Random.Range(0.22f, 0.42f) * (cloudsThick ? 1.4f : 1f), life = Random.Range(14f, 22f), drift = d * Random.Range(0.012f, 0.022f);
                    var e = new ParticleSystem.EmitParams
                    {
                        position = look + new Vector3(Random.Range(-reach, reach) * 1.4f, cloudsThick ? Random.Range(d * 0.05f, d * 0.18f) : Random.Range(d * 0.12f, d * 0.3f), Random.Range(-reach, reach) * 1.2f),
                        startLifetime = life,
                        startSize3D = new Vector3(wide, wide * Random.Range(0.2f, 0.3f), 1),
                        startColor = new Color(0.96f, 0.93f, 0.88f, cloudsThick ? Random.Range(0.8f, 1f) : Random.Range(0.6f, 0.85f)),   // (the original's rows: white, browned at the edge)
                        velocity = new Vector3(-drift, 0, Random.Range(-0.02f, 0.02f)),
                    };
                    clouds.Emit(e, 1);
                }
            }
            if (dust != null && dustOn)
            {
                dustDue += dt * 14;
                for (; dustDue >= 1; dustDue--)
                {
                    var e = new ParticleSystem.EmitParams
                    {
                        position = look + new Vector3(Random.Range(-reach, reach), Random.Range(0.3f, 2.2f), Random.Range(-reach, reach)),
                        startLifetime = Random.Range(4f, 8f),
                        startSize = d * Random.Range(0.005f, 0.011f),
                        startColor = new Color(1f, 0.96f, 0.85f, Random.Range(0.3f, 0.6f)),
                        velocity = new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.03f, 0.06f), Random.Range(-0.12f, 0.12f)),
                    };
                    dust.Emit(e, 1);
                    DustGiven++;
                }
            }
        }
    }
}
