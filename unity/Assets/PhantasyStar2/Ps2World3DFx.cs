// The 3D mode's effects that Unity's built-in renderer offers without more packages (not in the
// original): glints twinkling on the water (river, sea, pools), motes of dust drifting in the
// dungeons' light, snow falling over the Dezolis overworld (in place of the original's dotted
// snowstorm layer), a haze over the far land of the open maps (Unity's own linear fog), and darker
// shadows indoors.
using UnityEngine;

namespace PhantasyStar2
{
    public sealed partial class Ps2World3D
    {
        ParticleSystem glints, dust, snow;
        bool snowOn;
        float snowDue;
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

        ParticleSystem Particles(string name, int most, float fade, bool lying)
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
                    if (lying)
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
            var em = ps.emission; em.enabled = false;         // (given out by hand: Emit)
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, fade), new GradientAlphaKey(1, 1 - fade), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r2 = go.GetComponent<ParticleSystemRenderer>();
            r2.sharedMaterial = new Material(sh) { mainTexture = tex };
            r2.enabled = true;
            // (the glints lie on the water: facing the camera they would dip under it)
            r2.renderMode = lying ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r2.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>The effects for the map just built: `mask` its ground textures' mask (w x h, slot +
        /// 1), `wet` which slots are water (or null: no ground textures).</summary>
        void FxBuild(Ps2Game g, byte[] mask, int w, int h, float[] wet, bool dungeon, bool snowing)
        {
            if (glints == null) glints = Particles("glints", 600, 0.3f, true);
            if (dust == null) dust = Particles("dust", 300, 0.25f, false);
            if (glints != null) glints.Clear();
            if (dust != null) dust.Clear();
            if (snow == null)
            {
                snow = Particles("snow", 1500, 0.1f, false);
                if (snow != null) snow.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            if (snow != null) snow.Clear();
            snowOn = snowing;
            GlintsGiven = DustGiven = 0;
            waterMask = null; waterAround = false;
            if (mask != null && wet != null) { waterMask = mask; waterWet = wet; waterW = w; waterH = h; }
            dustOn = dungeon;
            hazeOn = g.map == Ids.MAP_MOTA_OVERWORLD || g.map == Ids.MAP_DEZOLIS_SKURE;
            hazeColour = g.map == Ids.MAP_DEZOLIS_SKURE ? new Color(0.86f, 0.92f, 1f) : new Color(0.70f, 0.82f, 0.96f);
            if (sunLight != null) sunLight.shadowStrength = dungeon ? 0.78f : 0.55f;   // (indoors: the walls' and pipes' shadows plainer)
        }

        bool Water(float px, float py)
        {
            int x = (int)px, y = (int)py;
            if (px < 0 || py < 0 || x >= waterW || y >= waterH) return waterAround;
            int v = waterMask[(waterH - 1 - y) * waterW + x];
            return v > 0 && v < 128 && v - 1 < waterWet.Length && waterWet[v - 1] > 0;
        }

        /// <summary>The effects each frame, for a camera `d` units from `look`.</summary>
        void FxFrame(Vector3 look, float d)
        {
            RenderSettings.fog = hazeOn;
            if (hazeOn)
            {   // the far land (the top of the view, about 1.5 d away) pales into the sky's colour
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = hazeColour;
                RenderSettings.fogStartDistance = d * 1.02f;
                RenderSettings.fogEndDistance = d * 2.4f;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.1f), reach = d * 0.75f;
            if (glints != null && waterMask != null)
            {
                glintDue += dt * 160;                             // tries a second: those that land on water twinkle
                for (; glintDue >= 1; glintDue--)
                {
                    float px = look.x * 32 + Random.Range(-reach, reach) * 32, py = -look.z * 32 + Random.Range(-reach, reach) * 32;
                    if (!Water(px, py)) continue;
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
            if (snow != null && snowOn)
            {   // snow falling through the view, each flake down to the ground
                snowDue += dt * 260;
                for (; snowDue >= 1; snowDue--)
                {
                    float high = Random.Range(0.4f, d * 0.45f), fall = Random.Range(0.9f, 1.6f) * d / 13f;
                    var e = new ParticleSystem.EmitParams
                    {
                        position = look + new Vector3(Random.Range(-reach, reach) * 1.3f, high, Random.Range(-reach, reach) * 1.3f),
                        startLifetime = high / fall,
                        startSize = d * Random.Range(0.005f, 0.012f),
                        startColor = new Color(0.74f, 0.82f, 0.95f, Random.Range(0.6f, 0.95f)),   // (blue-grey: it shows on the white ground and on the dark)
                        velocity = new Vector3(-0.35f * fall + Random.Range(-0.1f, 0.1f), -fall, Random.Range(-0.1f, 0.1f)),
                    };
                    snow.Emit(e, 1);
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
