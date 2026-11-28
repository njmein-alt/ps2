// Ps2NameMenu.cs - naming the hero when a new game starts (asm: the new-game steps of the
// scene the disassembly calls Scene_EsperMansion: script $1302, WinID_NameInput for
// character 0, script $1304). No drawing: a view shows Message, and the name window when
// Columns > 0.
using System.Collections.Generic;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public sealed class Ps2NameMenu : Ps2DialogueMenu
    {
        public Ps2NameMenu(Ps2Session session) : base(session) { Begin(); }

        protected override IEnumerable<Prompt> Script()
        {
            Say(0x1302);                                   // "What is the name of your character?"
            foreach (var p in NewName(CHAR_ROLF)) yield return p;
            Say(0x1304);                                   // "Well, then, let's begin the game!"
        }
    }
}
