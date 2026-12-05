// A test aid (-ps2gallery FOLDER): every 3D-mode model (Resources/Ps23D/*.glb) drawn alone with the
// game's own shaders and textures, from the game's view and from the side, each to FOLDER/NAME.png
// (two views side by side); then the game quits. For reviewing the models' and textures' quality.
using System.Collections;
using System.IO;
using UnityEngine;

namespace PhantasyStar2
{
    public sealed class Ps2ModelGallery : MonoBehaviour
    {
        public string folder;

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            var lit = Resources.Load<Shader>("Ps23D/Ps2Lit");
            var bump = Resources.Load<Shader>("Ps23D/Ps2LitBump");
            const int Size = 640;
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var camGo = new GameObject("gallery camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.32f, 0.33f, 0.36f);
            cam.fieldOfView = 30;
            cam.targetTexture = rt;
            cam.enabled = false;
            cam.cullingMask = 1 << 30;
            var sun = new GameObject("gallery sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            sun.shadows = LightShadows.Soft;
            sun.intensity = 0.7f;
            sun.cullingMask = 1 << 30;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.layer = 30;
            floor.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = new Color(0.3f, 0.31f, 0.33f) };
            var sheet = new Texture2D(Size * 2, Size, TextureFormat.RGB24, false);
            foreach (var prefab in Resources.LoadAll<GameObject>("Ps23D"))
            {
                string name = prefab.name;
                var tex = Resources.Load<Texture2D>("Ps23D/" + name + "_c");
                var nrm = Resources.Load<Texture2D>("Ps23D/" + name + "_n");
                var mat = new Material(nrm != null && bump != null ? bump : lit) { mainTexture = tex };
                if (nrm != null && bump != null)
                {
                    mat.SetTexture("_BumpMap", nrm);
                    foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                    {
                        var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                        if (mesh != null && mesh.isReadable && !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)) mesh.RecalculateTangents();
                    }
                }
                var go = Instantiate(prefab);
                int triangles = 0;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = mat;
                    r.gameObject.layer = 30;
                    var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh != null) triangles += (int)(mesh.GetIndexCount(0) / 3);
                    if (r is SkinnedMeshRenderer s2) s2.updateWhenOffscreen = true;
                }
                yield return null;
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) { Destroy(go); continue; }
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float big = Mathf.Max(b.size.x, b.size.y, b.size.z, 0.001f);
                go.transform.localScale *= 1f / big;
                go.transform.position -= (new Vector3(b.center.x, b.min.y, b.center.z)) / big;
                var mid = new Vector3(0, b.size.y / big / 2, 0);
                for (int view = 0; view < 2; view++)
                {
                    // the game's view (down at 42 degrees from the south), then low from the north-west (the Tripo models' fronts)
                    var dir = Quaternion.Euler(view == 0 ? 42 : 12, view == 0 ? 0 : 140, 0) * Vector3.forward;
                    cam.transform.position = mid - dir * 3.4f;
                    cam.transform.rotation = Quaternion.LookRotation(dir);
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, Size, Size), view * Size, 0);
                    RenderTexture.active = null;
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), sheet.EncodeToPNG());
                Debug.Log($"[ps2] gallery {name}: {triangles} triangles, texture {(tex != null ? tex.width + "x" + tex.height : "none")}, normal map {(nrm != null ? nrm.width + "x" + nrm.height : "none")}");
                Destroy(go);
                Destroy(mat);
                yield return null;
            }
            Application.Quit();
        }
    }
}
