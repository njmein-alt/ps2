// Ps2SceneMenu.cs - the screens inside buildings (shops, hospital, Rolf's house and
// the rest), as text and choices. No drawing: a view feeds it newly pressed buttons
// and shows Message and Options. The buildings themselves are in
// Ps2SceneMenu.Buildings.cs.
//
//   var scene = new Ps2SceneMenu(session, saves, fromCutscene);  // session.Mode is Scene
//   scene.Press(pressed);                                         // once per press
//   if (scene.Done) { /* session.Mode says where the game goes; then BeginMap */ }
//
// Each building is written as an iterator that stops at every choice. The rules and
// most of the lines are the engine's; the lines the original shows around the
// player's choices come from the same script (Say).
using System;
using System.Collections.Generic;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    /// <summary>Where saved games go (1024-byte images in the cartridge's format).</summary>
    public interface IPs2SaveSlots
    {
        /// <summary>The saved image in a slot (0-3), or null if the slot is empty.</summary>
        byte[] Read(int slot);
        void Write(int slot, byte[] image);
    }

    /// <summary>Save slots kept in memory (tests, or a host that saves them itself).</summary>
    public sealed class Ps2MemorySaves : IPs2SaveSlots
    {
        readonly byte[][] slots = new byte[Ps2SceneMenu.SaveSlots][];
        public byte[] Read(int slot) => slots[slot] == null ? null : (byte[])slots[slot].Clone();
        public void Write(int slot, byte[] image) => slots[slot] = (byte[])image.Clone();
    }

    public sealed partial class Ps2SceneMenu : IDisposable
    {
        public const int SaveSlots = 4;
        const int PageLines = 3;

        sealed class Prompt
        {
            public string title = "";
            public readonly List<string> labels = new List<string>();
            public readonly List<int> values = new List<int>();
            public int back = -1;          // the value B picks
            public Prompt Add(string label, int value) { labels.Add(label); values.Add(value); return this; }
        }

        readonly Ps2Session session;
        readonly Ps2Game g;
        readonly IPs2SaveSlots saves;
        readonly bool fromCutscene;
        readonly Queue<string> pages = new Queue<string>();
        readonly HashSet<int> muted = new HashSet<int>();
        readonly List<int> heard = new List<int>();       // script ids of the last engine call
        IEnumerator<Prompt> flow;
        Prompt prompt;
        int picked;                // the value chosen at the last prompt

        public int Scene { get; private set; }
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

        public Ps2SceneMenu(Ps2Session session, IPs2SaveSlots saves, bool fromCutscene = false)
        {
            this.session = session;
            g = session.Game;
            this.saves = saves;
            this.fromCutscene = fromCutscene;
            session.Message += OnMessage;
            flow = Visit().GetEnumerator();
            Advance();
        }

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
            int n = prompt.labels.Count;
            if ((pressed & Buttons.Up) != 0) Cursor = (Cursor + n - 1) % n;
            if ((pressed & Buttons.Down) != 0) Cursor = (Cursor + 1) % n;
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
        void Show(string text)
        {
            var lines = new List<string>();
            foreach (var line in text.Split('\n'))
                if (line.Trim().Length > 0) lines.Add(line.Trim());
            for (int i = 0; i < lines.Count; i += PageLines)
                pages.Enqueue(string.Join("\n", lines.GetRange(i, Math.Min(PageLines, lines.Count - i))));
        }

        /// <summary>Shows a script line that the host, not the engine, is responsible for.
        /// Each {char} takes the next name given; {item} and {value} take theirs.</summary>
        void Say(int script, int value = 0, int item = 0, params int[] characters)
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
        T Call<T>(Func<T> call, params int[] mute)
        {
            heard.Clear();
            muted.Clear();
            foreach (int m in mute) muted.Add(m);
            try { return call(); }
            finally { muted.Clear(); }
        }

        void Call(Action call, params int[] mute) => Call(() => { call(); return 0; }, mute);

        // ---- choices ---------------------------------------------------------------------

        static Prompt Menu(string title = "") => new Prompt { title = title };

        static Prompt YesNo()
        {
            var p = Menu().Add("YES", 1).Add("NO", 0);
            p.back = 0;
            return p;
        }

        string Name(int character) => session.GetChar(character & 7).Name;

        /// <summary>The party, with a note per member.</summary>
        Prompt Members(Func<Ps2Stats, string> note = null)
        {
            var p = Menu();
            for (int i = 0; i <= g.party_count_m1; i++)
            {
                int id = g.party[i];
                p.Add(note == null ? Name(id) : $"{Name(id),-5} {note(g.chars[id])}", id);
            }
            return p;
        }

        Prompt Items(int character)
        {
            var p = Menu(Name(character));
            Ps2Stats c = g.chars[character];
            for (int i = 0; i < c.item_count && i < PS2_MAX_ITEMS; i++)
                p.Add(Ps2.ps2_item_name(c.items[i] & 0x7F) + ((c.items[i] & 0x80) != 0 ? " (worn)" : ""), i);
            return p;
        }

        /// <summary>An engine call that asks YES/NO along the way: the player answers each.
        /// Afterwards the call's return value is session.Result.</summary>
        IEnumerable<Prompt> Asking(Func<int> call)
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
