// Ps2ChoiceCheck.cs - checks the waiting YES/NO (Ps2Transaction):
//   1. Ps2Game.CopyFrom copies every field (checked by reflection, so a field added
//      later and forgotten in CopyFrom fails here).
//   2. For every question in the engine and every combination of answers, pausing for
//      each answer gives the same state and the same sounds and messages as the engine
//      answering at once (which is what was compared with the C version), and nothing
//      changes while a question waits.
//
// Menu: PS2 > Choice Check. Also run by ps2cs/verify.ps1.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using static PhantasyStar2.Ps2;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2ChoiceCheck
    {
        // ---- 1. the state copy ---------------------------------------------------------

        static uint noise = 12345;
        static uint Next() { noise = noise * 1664525u + 1013904223u; return noise >> 8; }

        static object RandomValue(Type t)
        {
            uint r = Next();
            if (t == typeof(bool)) return (r & 1) != 0;
            if (t == typeof(byte)) return (byte)r;
            if (t == typeof(sbyte)) return unchecked((sbyte)r);
            if (t == typeof(short)) return unchecked((short)r);
            if (t == typeof(ushort)) return (ushort)r;
            if (t == typeof(int)) return (int)r;
            if (t == typeof(uint)) return r;
            return null;
        }

        static IEnumerable<FieldInfo> Fields(Type t) =>
            t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        static void Scramble(object o)
        {
            if (o is Array a)
            {
                for (int i = 0; i < a.Length; i++)
                {
                    object v = RandomValue(a.GetType().GetElementType());
                    if (v != null) a.SetValue(v, i); else Scramble(a.GetValue(i));
                }
                return;
            }
            foreach (var f in Fields(o.GetType()))
            {
                if (f.FieldType == typeof(Ps2Callbacks) || f.FieldType == typeof(Ps2Gen2Field)) continue;   // host links, not game state
                object v = RandomValue(f.FieldType);
                if (v != null) f.SetValue(o, v);
                else if (f.FieldType.IsPrimitive) throw new Exception("unhandled field type " + f.FieldType);
                else Scramble(f.GetValue(o));
            }
        }

        static string Difference(object a, object b, string path)
        {
            if (a.GetType().IsPrimitive) return a.Equals(b) ? null : path;
            if (a is IList la)
            {
                var lb = (IList)b;
                for (int i = 0; i < la.Count; i++)
                {
                    var d = Difference(la[i], lb[i], path + "[" + i + "]");
                    if (d != null) return d;
                }
                return null;
            }
            foreach (var f in Fields(a.GetType()))
            {
                if (f.FieldType == typeof(Ps2Callbacks) || f.FieldType == typeof(Ps2Gen2Field)) continue;   // host links, not game state
                var d = Difference(f.GetValue(a), f.GetValue(b), path + "." + f.Name);
                if (d != null) return d;
            }
            return null;
        }

        // ---- 2. the questions ----------------------------------------------------------

        sealed class Scenario
        {
            public string name;
            public Action<Ps2Session> setup;
            public Func<Ps2Session, int> call;      // run through Run()
            public bool mapFrame;                   // or through MapFrame()
        }

        static Scenario S(string name, Func<Ps2Game, int> call, Action<Ps2Game> setup = null) => new Scenario
        {
            name = name,
            setup = s => setup?.Invoke(s.Game),
            call = s => call(s.Game),
        };

        static List<Scenario> Scenarios()
        {
            var list = new List<Scenario>
            {
                S("healer", g => ps2_talk(g, 0x85)),
                S("dungeon piano", g => ps2_run_event(g, 0x07)),
                S("Neifirst", g => ps2_run_event(g, 0x25)),
                S("Mother Brain", g => ps2_run_event(g, 0x37)),
                S("Earthmen", g => ps2_run_event(g, 0x3A)),
                S("roof", g => ps2_roof(g) ? 1 : 0),
                S("music lesson", g => ps2_ustvestia_lesson(g, 0), g => g.money = 100000),
                S("music lesson, no money", g => ps2_ustvestia_lesson(g, 0), g => g.money = 0),
                S("musician", g => ps2_ustvestia_talk(g) ? 1 : 0),
                S("inventor, no leaf", g => { ps2_inventor(g); return 0; }),
                S("inventor, leaf", g => { ps2_inventor(g); return 0; }, g => ps2_add_item(g, 0, ITEM_MRURA_LEAF)),
                S("Lutz", g => ps2_esper_mansion(g), g =>
                {
                    g.flags[0x44] = 1;                       // event flag: Nei's equipment handed in
                    ps2_add_item(g, 0, ITEM_NEI_SWORD);      // and the party carries the Nei Sword
                }),
            };
            // the same question reached from inside a map frame (a pending map event)
            list.Add(new Scenario
            {
                name = "map frame: dungeon piano",
                mapFrame = true,
                setup = s => { s.BeginMap(); s.Game.interaction_pending = true; s.Game.interaction_type = 0x0007; },
            });
            return list;
        }

        sealed class OutOfAnswers : Exception { }

        static Ps2Session Start(Scenario sc, StringBuilder log)
        {
            var s = new Ps2Session(0x2A6D365A);
            sc.setup(s);
            s.Sound += id => log.Append('s').Append(id).Append(' ');
            s.Message += id =>
            {
                var t = s.GetTextContext();
                log.Append('m').Append(id.ToString("X4")).Append('/').Append(t.character).Append('/').Append(t.item)
                   .Append('/').Append(t.value).Append(' ');
            };
            return s;
        }

        /// <summary>The engine answering at once. Null if it needs more answers than given.</summary>
        static string Direct(Scenario sc, List<bool> answers)
        {
            var log = new StringBuilder();
            var s = Start(sc, log);
            int n = 0;
            s.Game.cb.yes_no = () =>
            {
                if (n >= answers.Count) throw new OutOfAnswers();
                log.Append(answers[n] ? "YES " : "NO ");
                return answers[n++];
            };
            try
            {
                int result = sc.mapFrame ? ps2_map_frame(s.Game, 0, 0, 0) : sc.call(s);
                return $"{log}= {result} {Ps2Trace.StateHash.state_hash(s.Game):x8}";
            }
            catch (OutOfAnswers) { return null; }
        }

        /// <summary>The same through the session, pausing at each question.</summary>
        static string Paused(Scenario sc, List<bool> answers, List<string> problems)
        {
            var log = new StringBuilder();
            var s = Start(sc, log);
            uint before = Ps2Trace.StateHash.state_hash(s.Game);
            bool done;
            if (sc.mapFrame)
            {
                s.MapFrame(Buttons.None, Buttons.None, false);
                done = !s.WaitingForAnswer;
            }
            else done = s.Run(() => sc.call(s));
            var marked = new StringBuilder();       // the log with the answers in their places
            int taken = 0;
            foreach (bool a in answers)
            {
                if (done) { problems.Add(sc.name + ": finished before all answers were used"); break; }
                if (Ps2Trace.StateHash.state_hash(s.Game) != before) problems.Add(sc.name + ": state changed while waiting");
                marked.Append(log.ToString(taken, log.Length - taken)).Append(a ? "YES " : "NO ");
                taken = log.Length;
                done = s.Answer(a);
            }
            if (!done) { problems.Add(sc.name + ": still waiting after all answers"); return null; }
            marked.Append(log.ToString(taken, log.Length - taken));
            return $"{marked}= {s.Result} {Ps2Trace.StateHash.state_hash(s.Game):x8}";
        }

        public static string RunAll()
        {
            var report = new StringBuilder();
            var problems = new List<string>();

            noise = 12345;
            var a = new Ps2Game();
            var b = new Ps2Game();
            Scramble(a);
            b.CopyFrom(a);
            var diff = Difference(a, b, "game");
            if (diff != null) problems.Add("CopyFrom misses " + diff);

            int paths = 0;
            foreach (var sc in Scenarios())
            {
                int mine = 0, deepest = 0;
                var todo = new Stack<List<bool>>();
                todo.Push(new List<bool>());
                while (todo.Count > 0)
                {
                    var answers = todo.Pop();
                    string want = Direct(sc, answers);
                    if (want == null)
                    {
                        if (answers.Count > 8) { problems.Add(sc.name + ": more than 8 questions"); continue; }
                        todo.Push(new List<bool>(answers) { false });
                        todo.Push(new List<bool>(answers) { true });
                        continue;
                    }
                    mine++;
                    deepest = Math.Max(deepest, answers.Count);
                    string got = Paused(sc, answers, problems);
                    if (got != want) problems.Add($"{sc.name}: differs\n   at once: {want}\n   paused : {got}");
                }
                if (deepest == 0) problems.Add(sc.name + ": never asked a question");
                report.Append($"{sc.name}: {mine} answer paths, up to {deepest} questions\n");
                paths += mine;
            }

            foreach (var p in problems) report.Append("FAIL ").Append(p).Append('\n');
            report.Append($"choice check: {paths} paths, {problems.Count} failures\n");
            return report.ToString();
        }

        [MenuItem("PS2/Choice Check")]
        public static void Menu() => Debug.Log("[ps2]\n" + RunAll());
    }
}
