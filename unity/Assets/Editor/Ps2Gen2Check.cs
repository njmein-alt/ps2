// Ps2Gen2Check.cs - plays the Gen 2 mode's own maps (Core/Ps2.Gen2.cs) in the Game view:
// Paseo on gen2's layout - standing, walking, a shop door, leaving it, a town gate - with
// screenshots and a log.
//
//   Unity -projectPath unity -executeMethod PhantasyStar2.EditorTools.Ps2Gen2Check.Run -ps2shots <folder>
//
// (Not batch mode: the Game view has to draw for the screenshots.)
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    [InitializeOnLoad]
    public static class Ps2Gen2Check
    {
        const string KeyDir = "ps2gen2check.dir";
        static double t0 = -1, until;
        static int phase, town = 5;
        static Buttons held;
        static readonly StringBuilder log = new StringBuilder();

        static Ps2Gen2Check()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(KeyDir, ""))) return;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            string dir = Path.GetFullPath("Gen2Check");
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-ps2shots") dir = a[i + 1];
            Ps2Art.Gen2 = true;
            Directory.CreateDirectory(dir);
            SessionState.SetString(KeyDir, dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Ps2Test.unity");
            var gv = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            gv.maximized = true;
            gv.Focus();
            EditorApplication.EnterPlaymode();
        }

        static void Note(string s) { log.Append(s).Append('\n'); Debug.Log("[ps2 gen2] " + s); }

        static string Where(Ps2TestScene s)
        {
            var g = s.Session.Game;
            s.Session.GetActor(0, out var lead);
            string scene = s.SceneMenu == null ? "" : $", scene {s.SceneMenu.Scene} '{s.SceneMenu.Message?.Replace('\n', ' ')}'";
            return $"mode {s.Session.Mode}, map {g.map}, gen2 {(g.gen2 != null ? g.gen2.gen2 : -1)}, leader ({lead.x},{lead.y}){scene}";
        }

        static void Shot(string dir, string name) => ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));

        static void Tick()
        {
            string dir = SessionState.GetString(KeyDir, "");
            if (!EditorApplication.isPlaying) return;
            var s = UnityEngine.Object.FindFirstObjectByType<Ps2TestScene>();
            if (s == null || s.Session == null) return;
            if (t0 < 0) t0 = EditorApplication.timeSinceStartup;
            double t = EditorApplication.timeSinceStartup - t0;
            Buttons press = Buttons.None;

            if (phase == 0 && t > 3) { s.PlayMap(Ids.MAP_PASEO, 0x120, 0x2D0); phase = 1; until = t + 2; }           // a new game's place
            else if (phase == 1 && t > until) { Note("start: " + Where(s)); Shot(dir, "g2-1-start.png"); phase = 2; until = t + 3; }
            else if (phase == 2) { held = t < until - 1.5 ? Buttons.Down : Buttons.Left; if (t > until) { held = 0; Note("walked: " + Where(s)); Shot(dir, "g2-2-walk.png"); phase = 3; until = t + 1; } }
            else if (phase == 3 && t > until) { s.PlayMap(Ids.MAP_PASEO, 96, 928); phase = 4; until = t + 1.5; }     // before the weapon store
            else if (phase == 4 && t > until) { Note("before the store: " + Where(s)); Shot(dir, "g2-3-door.png"); phase = 5; until = t + 4; }
            else if (phase == 5) { held = Buttons.Up; if (s.SceneMenu != null || t > until) { held = 0; Note("walked up: " + Where(s)); phase = 6; until = t + 1.5; } }
            else if (phase == 6 && t > until) { Shot(dir, "g2-4-store.png"); phase = 7; until = t + 1; }
            else if (phase == 7 && t > until)
            {
                if (s.SceneMenu != null || s.PendingMessages > 0) { press = Buttons.B; until = t + 0.6; }
                else { Note("left the store: " + Where(s)); phase = 8; until = t + 1.5; }
            }
            else if (phase == 8 && t > until) { Shot(dir, "g2-5-out.png"); phase = 9; until = t + 1; }
            else if (phase == 9 && t > until) { s.PlayMap(Ids.MAP_PASEO, 144, 32); phase = 10; until = t + 4; }       // by the west gate
            else if (phase == 10) { held = Buttons.Left; if (s.Session.Game.map != Ids.MAP_PASEO || t > until) { held = 0; Note("west gate: " + Where(s)); phase = 11; until = t + 2; } }
            else if (phase == 11 && t > until) { Shot(dir, "g2-6-gate.png"); phase = 12; until = t + 1; }
            // the other towns, each where the overworld puts the party: a look and a walk
            else if (phase == 12 && t > until)
            {
                if (town > 12) { phase = 20; until = t + 0.5; }
                else
                {
                    int y = 0x100, x = 0x100;
                    byte[] tr = Ps2.ps2_map_transitions;
                    for (int from = 3; from >= 0; from--)                // from an overworld (maps 0-3)
                        for (int k = Ps2.ps2_maps[from].transitions; k + 5 < tr.Length && tr[k] != 0xFF; k += 6)
                            if (tr[k + 2] == 0 && tr[k + 3] == town) { y = tr[k + 4] << 4; x = tr[k + 5] << 4; }
                    s.PlayMap(town, y, x); phase = 13; until = t + 1.5;
                }
            }
            else if (phase == 13 && t > until) { Note($"town {town}: " + Where(s)); Shot(dir, $"g2-town-{town}.png"); phase = 14; until = t + 2; }
            else if (phase == 14) { held = Buttons.Up; if (t > until) { held = 0; Note($"town {town} walked: " + Where(s)); town++; phase = 12; until = t + 0.5; } }
            else if (phase == 20 && t > until)
            {
                File.WriteAllText(Path.Combine(dir, "gen2check.txt"), log.ToString());
                SessionState.EraseString(KeyDir);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
                return;
            }
            Buttons h = held | press;
            s.scriptedInput = () => h;
        }
    }
}
