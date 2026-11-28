// Ps2TweenJobs.cs - lists every pair of sprite frames that can follow each other, for
// ps2cs/tools/gen_tweens.py to make the in-between frames of (Ps2Art "in-between frames").
//
//   Unity -batchmode -quit -projectPath unity -executeMethod PhantasyStar2.EditorTools.Ps2TweenJobs.Run -ps2out <file>
//
// Each line: sheet cellA cellB dx dy - where cell B goes, from cell A's top-left.
//  - battle: from the animation scripts (Ps2BattleView.TweenPairs);
//  - map: the walking frames, three to a facing (party and people); turning is not blended.
//    Sheets of other things (doors, chests, water, explosions) go round their frames in order.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2TweenJobs
    {
        public static void Run()
        {
            string outFile = null;
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-ps2out") outFile = a[i + 1];
            try
            {
                var lines = new List<string> { "# sheet a b dx dy (Ps2TweenJobs)" };
                foreach (var p in Ps2BattleView.TweenPairs()) lines.Add($"{p.sheet} {p.a} {p.b} {p.dx} {p.dy}");
                int battle = lines.Count - 1;
                foreach (var key in Ps2Art.MapSheetKeys())
                {
                    var s = Ps2Art.Sheet(key);
                    if (s == null || s.frames < 2) continue;
                    if (s.frames % 12 == 0)
                    {
                        // facings of three frames each (the party sheet: 12 to a character)
                        for (int g = 0; g + 3 <= s.frames; g += 3)
                            for (int x = 0; x < 3; x++)
                                for (int y = 0; y < 3; y++)
                                    if (x != y) lines.Add($"{key} {g + x} {g + y} 0 0");
                    }
                    else
                        for (int f = 0; f < s.frames; f++) lines.Add($"{key} {f} {(f + 1) % s.frames} 0 0");
                }
                File.WriteAllLines(outFile ?? "tween_jobs.txt", lines);
                Debug.Log($"[ps2] tween jobs: {battle} battle, {lines.Count - 1 - battle} map -> {outFile}");
            }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
