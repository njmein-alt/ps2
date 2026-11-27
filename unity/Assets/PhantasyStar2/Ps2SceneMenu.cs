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

    public sealed partial class Ps2SceneMenu : Ps2DialogueMenu
    {
        public const int SaveSlots = 4;

        readonly IPs2SaveSlots saves;
        readonly bool fromCutscene;

        public int Scene { get; private set; }
        /// <summary>The picture to show (a Ps2Art screen key): "portrait_N", "face_N", or a
        /// full-screen "lutz" / "tyler".</summary>
        public string Picture { get; private set; }

        public Ps2SceneMenu(Ps2Session session, IPs2SaveSlots saves, bool fromCutscene = false) : base(session)
        {
            this.saves = saves;
            this.fromCutscene = fromCutscene;
            Begin();
        }
    }
}
