// Ps2Text.cs - the game's English dialogue (Resources/Ps2Text/script_en.txt) and the
// filling-in of names and numbers, so a script id from the engine becomes the line
// the player reads.
//
//   var pages = Ps2Text.Pages(game, scriptId);   // read the context when the message arrives
//
// Each page is shown until the player presses a button (the original's $C3 code).
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PhantasyStar2
{
    public static class Ps2Text
    {
        static Dictionary<int, string> lines;

        static void Load()
        {
            if (lines != null) return;
            lines = new Dictionary<int, string>();
            var asset = Resources.Load<TextAsset>("Ps2Text/script_en");
            if (asset == null) { Debug.LogWarning("[ps2] no script text in Resources/Ps2Text"); return; }
            foreach (var raw in asset.text.Split('\n'))
            {
                if (raw.Length < 6 || raw[0] == '#' || raw[4] != '\t') continue;
                lines[Convert.ToInt32(raw.Substring(0, 4), 16)] = raw.Substring(5).TrimEnd('\r');
            }
        }

        /// <summary>The raw line for a script id, with its {placeholders}; null if unknown.</summary>
        public static string Raw(int script)
        {
            Load();
            return lines.TryGetValue(script & 0xFFFF, out var s) ? s : null;
        }

        /// <summary>The line for a script id with names and numbers filled in, split into pages.</summary>
        public static List<string> Pages(Ps2Session game, int script)
        {
            var result = new List<string>();
            string raw = Raw(script);
            if (raw == null) { result.Add($"(script ${script:X4})"); return result; }
            var t = game.GetTextContext();
            var sb = new StringBuilder(raw);
            sb.Replace("{char}", Name(game, t.character));
            sb.Replace("{char2}", Name(game, t.character2));
            sb.Replace("{enemy}", Ps2.ps2_enemy_name(t.enemy));
            sb.Replace("{tech}", Ps2.ps2_tech_name(t.technique));
            sb.Replace("{item}", Ps2.ps2_item_name(t.item));
            sb.Replace("{value}", ((uint)t.value).ToString());
            sb.Replace("\\n", "\n");
            foreach (var page in sb.ToString().Split(new[] { "\\p" }, StringSplitOptions.None))
                result.Add(page);
            return result;
        }

        static string Name(Ps2Session game, int character)
        {
            var c = game.GetChar(character & 7);
            return c.Name;
        }
    }
}
