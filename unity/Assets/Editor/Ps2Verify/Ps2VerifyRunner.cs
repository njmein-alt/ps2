// Ps2VerifyRunner.cs - runs the ported test program and the C-comparison traces inside Unity.
//
// Menu: PS2 > Verify (tests only; result in the Console).
// Batch mode, used by ps2cs/verify.ps1:
//   Unity -batchmode -quit -projectPath unity -executeMethod PhantasyStar2.EditorTools.Ps2VerifyRunner.Batch
//         -ps2out <folder> -ps2jobs "map 1 3000;battle 1;misc 1 4000"
// Writes <folder>/tests.txt and one <folder>/<job with _ for spaces>.txt per trace job.
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2VerifyRunner
    {
        static string RunTests()
        {
            var sw = new StringWriter();
            sw.NewLine = "\n";
            TextWriter old = Console.Out;
            Console.SetOut(sw);
            try { Ps2TestProgram.Main(); }
            catch (Exception e) { sw.Write("EXCEPTION " + e + "\n"); }
            finally { Console.SetOut(old); }
            return sw.ToString();
        }

        [MenuItem("PS2/Verify")]
        public static void Menu()
        {
            string r = RunTests();
            string[] lines = r.TrimEnd('\n').Split('\n');
            Debug.Log("[ps2] " + lines[lines.Length - 1] + "\n" + r);
        }

        public static void Batch()
        {
            string[] args = Environment.GetCommandLineArgs();
            string outDir = null, jobs = "";
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-ps2out") outDir = args[i + 1];
                if (args[i] == "-ps2jobs") jobs = args[i + 1];
            }
            if (outDir == null) { Debug.LogError("[ps2] -ps2out missing"); EditorApplication.Exit(2); return; }
            Directory.CreateDirectory(outDir);
            Ps2Art.Gen2 = false;            // the checks are of the original's graphics (a check run may have left Gen 2 on)
            var utf8 = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(outDir, "tests.txt"), RunTests(), utf8);
            string choices;
            try { choices = Ps2ChoiceCheck.RunAll(); }
            catch (Exception e) { choices = "EXCEPTION " + e + "\n"; }
            File.WriteAllText(Path.Combine(outDir, "choices.txt"), choices, utf8);
            string battles;
            try { battles = Ps2BattleCheck.RunAll(); }
            catch (Exception e) { battles = "EXCEPTION " + e + "\n"; }
            File.WriteAllText(Path.Combine(outDir, "battlemenu.txt"), battles, utf8);
            string scenes;
            try { scenes = Ps2SceneCheck.RunAll(); }
            catch (Exception e) { scenes = "EXCEPTION " + e + "\n"; }
            File.WriteAllText(Path.Combine(outDir, "scenes.txt"), scenes, utf8);
            string menus;
            try { menus = Ps2MapMenuCheck.RunAll(); }
            catch (Exception e) { menus = "EXCEPTION " + e + "\n"; }
            File.WriteAllText(Path.Combine(outDir, "mapmenu.txt"), menus, utf8);
            foreach (string job in jobs.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string j = job.Trim();
                using (var w = new StreamWriter(Path.Combine(outDir, j.Replace(' ', '_') + ".txt"), false, utf8))
                {
                    w.NewLine = "\n";
                    try { Ps2Trace.Trace.Run(j.Split(' '), w); }
                    catch (Exception e) { w.Write("EXCEPTION " + e + "\n"); }
                }
            }
            Debug.Log("[ps2] verify done: " + outDir);
        }
    }
}
