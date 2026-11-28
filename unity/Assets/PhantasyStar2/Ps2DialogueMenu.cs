// Ps2DialogueMenu.cs - what the building screens and the map menu share: pages of
// text, lists of choices, and engine calls whose lines go to the pages. No drawing:
// a view feeds in newly pressed buttons and shows Message and Options.
//
// A screen is written as an iterator (Script) that stops at every choice.
using System;
using System.Collections.Generic;
using static PhantasyStar2.Consts;

namespace PhantasyStar2
{
    public abstract class Ps2DialogueMenu : IDisposable
    {
        const int PageLines = 3;

        protected sealed class Prompt
        {
            public string title = "";
            public readonly List<string> labels = new List<string>();
            public readonly List<int> values = new List<int>();
            public int back = -1;          // the value B picks
            public int columns;            // > 0: the choices are a grid this many wide (the arrows move in it)
            public int start;              // where the cursor starts
            public Prompt Add(string label, int value) { labels.Add(label); values.Add(value); return this; }
        }

        protected readonly Ps2Session session;
        protected readonly Ps2Game g;
        protected readonly Queue<string> pages = new Queue<string>();
        readonly HashSet<int> muted = new HashSet<int>();
        protected readonly List<int> heard = new List<int>();   // script ids of the last engine call
        IEnumerator<Prompt> flow;
        Prompt prompt;
        protected int picked;      // the value chosen at the last prompt

        public bool Done => flow == null && pages.Count == 0;
        /// <summary>The page showing, or null.</summary>
        public string Message => pages.Count > 0 ? pages.Peek() : null;
        public int PendingPages => pages.Count;
        /// <summary>Choices are open: at once, or once only the question's last page is left.</summary>
        public bool Choosing => prompt != null && pages.Count <= 1;
        public string Title => Choosing ? prompt.title : "";
        public IReadOnlyList<string> Options => Choosing ? prompt.labels : (IReadOnlyList<string>)Array.Empty<string>();
        public int Cursor { get; private set; }
        public int CursorValue => Choosing ? prompt.values[Cursor] : 0;
        /// <summary>The choices are a grid this many wide (0: a list).</summary>
        public int Columns => Choosing ? prompt.columns : 0;

        protected Ps2DialogueMenu(Ps2Session session)
        {
            this.session = session;
            g = session.Game;
        }

        /// <summary>Starts the conversation: call at the end of the constructor.</summary>
        protected void Begin()
        {
            session.Message += OnMessage;
            flow = Script().GetEnumerator();
            Advance();
        }

        /// <summary>The whole screen as an iterator that stops at every choice.</summary>
        protected abstract IEnumerable<Prompt> Script();

        public void Dispose()
        {
            session.Message -= OnMessage;
            session.CancelQuestion();
        }

        public void Press(Buttons pressed)
        {
            if (!Choosing)
            {
                if (pages.Count > 0 && (pressed & (Buttons.A | Buttons.B)) != 0) pages.Dequeue();
                return;
            }
            int n = prompt.labels.Count, w = prompt.columns;
            if (w > 0)
            {
                if ((pressed & Buttons.Left) != 0) Cursor = (Cursor + n - 1) % n;
                if ((pressed & Buttons.Right) != 0) Cursor = (Cursor + 1) % n;
                if ((pressed & Buttons.Up) != 0) Cursor = Cursor >= w ? Cursor - w : Math.Min(n - 1, Cursor + (n - 1) / w * w);
                if ((pressed & Buttons.Down) != 0) Cursor = Cursor + w < n ? Cursor + w : Cursor % w;
            }
            else
            {
                if ((pressed & Buttons.Up) != 0) Cursor = (Cursor + n - 1) % n;
                if ((pressed & Buttons.Down) != 0) Cursor = (Cursor + 1) % n;
            }
            if ((pressed & (Buttons.A | Buttons.B)) == 0) return;
            picked = (pressed & Buttons.A) != 0 ? prompt.values[Cursor] : prompt.back;
            pages.Clear();                 // the question has been read
            prompt = null;
            Advance();
        }

        void Advance()
        {
            Cursor = 0;
            if (flow.MoveNext())
            {
                prompt = flow.Current;
                Cursor = Math.Min(prompt.start, Math.Max(0, prompt.labels.Count - 1));
                return;
            }
            flow = null;
            prompt = null;
            session.Message -= OnMessage;
        }

        // ---- text ------------------------------------------------------------------------

        void OnMessage(int script)
        {
            heard.Add(script);
            if (muted.Contains(script)) return;
            foreach (var page in Ps2Text.Pages(session, script)) Show(page);
        }

        /// <summary>Queues text, at most three lines to a page.</summary>
        protected void Show(string text)
        {
            var lines = new List<string>();
            foreach (var line in text.Split('\n'))
                if (line.Trim().Length > 0) lines.Add(line.Trim());
            for (int i = 0; i < lines.Count; i += PageLines)
                pages.Enqueue(string.Join("\n", lines.GetRange(i, Math.Min(PageLines, lines.Count - i))));
        }

        /// <summary>Shows a script line that the host, not the engine, is responsible for.
        /// Each {char} takes the next name given; {item} and {value} take theirs.</summary>
        protected void Say(int script, int value = 0, int item = 0, params int[] characters)
        {
            string raw = Ps2Text.Raw(script);
            if (raw == null) { Show($"(script ${script:X4})"); return; }
            int next = 0;
            int at;
            while ((at = raw.IndexOf("{char}", StringComparison.Ordinal)) >= 0)
            {
                string name = characters.Length > 0 ? Name(characters[Math.Min(next++, characters.Length - 1)]) : "";
                raw = raw.Substring(0, at) + name + raw.Substring(at + 6);
            }
            raw = raw.Replace("{item}", Ps2.ps2_item_name(item & 0x7F)).Replace("{value}", value.ToString()).Replace("\\n", "\n");
            foreach (var page in raw.Split(new[] { "\\p" }, StringSplitOptions.None)) Show(page);
        }

        /// <summary>Runs an engine call, leaving out the lines listed (already shown, or not wanted).</summary>
        protected T Call<T>(Func<T> call, params int[] mute)
        {
            heard.Clear();
            muted.Clear();
            foreach (int m in mute) muted.Add(m);
            try { return call(); }
            finally { muted.Clear(); }
        }

        protected void Call(Action call, params int[] mute) => Call(() => { call(); return 0; }, mute);

        // ---- choices ---------------------------------------------------------------------

        protected static Prompt Menu(string title = "") => new Prompt { title = title };

        protected static Prompt YesNo()
        {
            var p = Menu().Add("YES", 1).Add("NO", 0);
            p.back = 0;
            return p;
        }

        protected string Name(int character) => session.GetChar(character & 7).Name;

        // ---- a new name (asm: Win_NameInput) ------------------------------------------------

        public const string NameLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ ";
        const int NameAdvance = 100, NameRubOut = 101, NameEnd = 102;

        /// <summary>The letter grid of the original's name window (A-I, J-R, S-Z, then ADV, RUB,
        /// END): a letter goes where the cursor is and moves it on, ADV moves on, RUB (or B)
        /// rubs out the last letter (with none left it leaves), END keeps the name - or the old
        /// one, if nothing was put in.
        /// The title shows the name so far, "?" where the next letter goes.</summary>
        protected IEnumerable<Prompt> NewName(int character)
        {
            foreach (var p in NameWindow()) yield return p;
            if (enteredName == null) yield break;                 // nothing put in: the name stays
            for (int i = 0; i < PS2_NAME_LEN; i++)
                g.names[character & 7][i] = (byte)(i < enteredName.Length && enteredName[i] != ' ' ? enteredName[i] : 0);
            Ps2.ps2_set_char_names(g);
        }

        /// <summary>What the last name window gave, or null if nothing was put in.</summary>
        protected string enteredName;

        /// <summary>The name window by itself: the result in enteredName.</summary>
        protected IEnumerable<Prompt> NameWindow()
        {
            enteredName = null;
            var name = new char[PS2_NAME_LEN];
            for (int i = 0; i < name.Length; i++) name[i] = ' ';
            int at = 0, last = 0;
            while (true)
            {
                var shown = new System.Text.StringBuilder();
                for (int i = 0; i < name.Length; i++) shown.Append(i == at ? '?' : name[i]);
                var p = Menu(shown.ToString());
                p.columns = 9;
                for (int i = 0; i < NameLetters.Length; i++) p.Add(NameLetters[i].ToString(), NameLetters[i]);
                p.Add("ADV", NameAdvance).Add("RUB", NameRubOut).Add("END", NameEnd);
                p.back = NameRubOut;
                p.start = last;                    // the cursor stays where it was
                yield return p;
                last = Math.Max(0, p.values.IndexOf(picked));
                if (picked == NameEnd) break;
                if (picked == NameRubOut && new string(name).Trim().Length == 0) break;   // nothing to rub out: leave, name kept
                if (picked == NameAdvance) at = Math.Min(at + 1, name.Length - 1);
                else if (picked == NameRubOut) { if (name[at] == ' ' && at > 0) at--; name[at] = ' '; }
                else { name[at] = (char)picked; at = Math.Min(at + 1, name.Length - 1); }
            }
            if (new string(name).Trim().Length > 0) enteredName = new string(name);
        }

        /// <summary>The party, with a note per member.</summary>
        protected Prompt Members(Func<Ps2Stats, string> note = null)
        {
            var p = Menu();
            for (int i = 0; i <= Math.Min((int)g.party_count_m1, 3); i++)
            {
                int id = g.party[i];
                p.Add(note == null ? Name(id) : $"{Name(id),-5} {note(g.chars[id])}", id);
            }
            return p;
        }

        protected Prompt Items(int character)
        {
            var p = Menu(Name(character));
            Ps2Stats c = g.chars[character];
            for (int i = 0; i < c.item_count && i < PS2_MAX_ITEMS; i++)
                p.Add(Ps2.ps2_item_name(c.items[i] & 0x7F) + ((c.items[i] & 0x80) != 0 ? " (worn)" : ""), i);
            return p;
        }

        /// <summary>An engine call that asks YES/NO along the way: the player answers each.
        /// Afterwards the call's return value is session.Result.</summary>
        protected IEnumerable<Prompt> Asking(Func<int> call)
        {
            heard.Clear();
            bool done = session.Run(call);
            while (!done)
            {
                yield return YesNo();
                done = session.Answer(picked != 0);
            }
        }
    }
}
