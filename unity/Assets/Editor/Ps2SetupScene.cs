// Creates Assets/Scenes/Ps2Test.unity: a camera plus one GameObject with Ps2TestScene.
// Menu: PS2 > Create Test Scene, or batch mode: -executeMethod PhantasyStar2.EditorTools.Ps2SetupScene.Create
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2SetupScene
    {
        const string ScenePath = "Assets/Scenes/Ps2Test.unity";

        [MenuItem("PS2/Create Test Scene")]
        public static void Create()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }
            new GameObject("Ps2Test").AddComponent<Ps2TestScene>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[ps2] wrote " + ScenePath);
        }
    }
}
