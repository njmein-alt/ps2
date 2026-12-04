// Ps2Post.cs - the 3D mode's camera effects (Resources/Ps23D/Ps2Post.shader): bloom, the
// highlights rolled off, a little more colour and a light vignette, over the 3D picture only (the
// game's own 2D and the controls are drawn after it).
using UnityEngine;

namespace PhantasyStar2
{
    [RequireComponent(typeof(Camera))]
    public sealed class Ps2Post : MonoBehaviour
    {
        public float threshold = 0.85f, intensity = 0.55f, saturation = 1.08f, vignette = 0.28f;
        const int Steps = 4;                                    // the blur's halvings after the first quarter
        Material mat;
        readonly RenderTexture[] chain = new RenderTexture[Steps + 1];

        void OnEnable()
        {
            var sh = Resources.Load<Shader>("Ps23D/Ps2Post");
            if (sh == null || !sh.isSupported) { enabled = false; return; }
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }

        void OnDisable() { if (mat != null) Destroy(mat); mat = null; }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            mat.SetFloat("_Threshold", threshold);
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Vignette", vignette);
            int w = Mathf.Max(1, src.width / 4), h = Mathf.Max(1, src.height / 4);
            var fmt = src.format;
            int n = 0;
            chain[0] = RenderTexture.GetTemporary(w, h, 0, fmt);
            Graphics.Blit(src, chain[0], mat, 0);
            for (int i = 1; i <= Steps; i++)
            {
                w /= 2; h /= 2;
                if (w < 2 || h < 2) break;
                chain[i] = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(chain[i - 1], chain[i], mat, 1);
                n = i;
            }
            for (int i = n; i > 0; i--)
            {
                Graphics.Blit(chain[i], chain[i - 1], mat, 2);
                RenderTexture.ReleaseTemporary(chain[i]);
                chain[i] = null;
            }
            mat.SetTexture("_Bloom", chain[0]);
            Graphics.Blit(src, dst, mat, 3);
            RenderTexture.ReleaseTemporary(chain[0]);
            chain[0] = null;
        }
    }
}
