// Ps2OpeningCheck.cs - plays the original's opening on the engine, without a scene: from a new
// game, the walk to the Central Tower (cutscene 0), the Governor, the walk home (cutscene 1)
// and Rolf's house, and logs where it goes.
//
//   Unity -batchmode -quit -projectPath unity -executeMethod PhantasyStar2.EditorTools.Ps2OpeningCheck.Run -ps2shots <folder>
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2OpeningCheck
    {
        public static void Run()
        {
            string dir = ".";
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-ps2shots") dir = a[i + 1];
            var log = new StringBuilder();
            try { Play(log); }
            catch (Exception e) { log.AppendLine("EXCEPTION " + e); }
            File.WriteAllText(Path.Combine(dir, "opening.txt"), log.ToString());
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        static void Play(StringBuilder log)
        {
            var s = new Ps2Session(0x2A6D365A);
            s.Message += id =>
            {
                string text = (Ps2Text.Raw(id) ?? "").Replace("\\n", " ");
                log.AppendLine($"  message {id:X4}: {text.Substring(0, Math.Min(60, text.Length))}");
            };
            Ps2.ps2_start_opening(s.Game);
            s.BeginMap();
            Where(log, s, "start");
            for (int step = 0; step < 6; step++)
            {
                if (s.Mode == GameMode.Map)
                {
                    int f;
                    for (f = 0; f < 3000; f++)
                    {
                        var fl = s.MapFrame(Buttons.None, Buttons.None, false);
                        if (s.Mode != GameMode.Map || (fl & FrameFlags.MapChanged) != 0)
                        {
                            log.AppendLine($"after {f} frames: flags {fl}");
                            if ((fl & FrameFlags.MapChanged) != 0 && s.Mode == GameMode.Map) s.BeginMap();
                            break;
                        }
                    }
                    Where(log, s, "map walk");
                    if (f == 3000) break;
                }
                else if (s.Mode == GameMode.Scene)
                {
                    var m = new Ps2SceneMenu(s, new Ps2MemorySaves(), true);
                    for (int n = 0; n < 500 && !m.Done; n++) { if (m.Message != null) log.AppendLine("  page: " + m.Message.Replace('\n', ' ')); m.Press(Buttons.A); }
                    m.Dispose();
                    Where(log, s, $"scene {m.Scene} done");
                    if (s.Mode == GameMode.Map) s.BeginMap();
                }
                else break;
            }
        }

        static void Where(StringBuilder log, Ps2Session s, string what)
        {
            Ps2.ps2_get_position(s.Game, out int map, out int y, out int x);
            var g = s.Game;
            log.AppendLine($"{what}: mode {s.Mode}, map {map} ({x:X},{y:X}), scene {g.scene}, cutscene flag {g.cutscene_flag} index {g.cutscene_index}, party {g.party_count_m1 + 1}, joined {g.party_joined}");
        }
    }
}
