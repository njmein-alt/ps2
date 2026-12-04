// Ps2MapMenu.cs - the menu on the map: items, techniques, equipment, status and the
// party's order. The rules are the engine's (Core/Ps2.Field.cs).
//
//   if (Ps2MapMenu.CanOpen(session)) menu = new Ps2MapMenu(session, saves);
//   menu.Press(pressed);                       // once per press
//   if (menu.Done) { /* go on calling MapFrame; it reports a map change */ }
//
// The game waits while the menu is open. Something used from it can move the party
// (MapFrame then reports MapChanged), start a walk on the map (a cutscene), or open
// a scene (session.Mode, as with the Visiphone).
//
// Given the save slots, the menu also offers SAVE (not in the original, where only a town's
// Data Memory saves): the game is saved where the party stands, in the same slots. And OPTION
// (not in the original): the title menu's switches - smooth animation, the graphics, fill screen,
// speed walk, 3D - during the game; the graphics and 3D switches close the menu (GraphicsSwitched: the host
// then plays on in the other graphics, Ps2TestScene.SwitchGraphics).
using System.Collections.Generic;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public sealed class Ps2MapMenu : Ps2DialogueMenu
    {
        bool close;       // something happened that ends the menu

        /// <summary>OPTION switched the graphics: the host should reload the map in them.</summary>
        public bool GraphicsSwitched { get; private set; }
        readonly IPs2SaveSlots saves;

        public Ps2MapMenu(Ps2Session session, IPs2SaveSlots saves = null) : base(session)
        {
            this.saves = saves;
            Begin();
        }

        /// <summary>The original opens its menu only while the party stands still and nothing
        /// else is going on.</summary>
        public static bool CanOpen(Ps2Session session)
        {
            Ps2Game g = session.Game;
            Ps2MapObj leader = g.party_objs[0];
            return session.Mode == GameMode.Map && !session.WaitingForAnswer && g.cutscene_flag == 0 &&
                   g.screen_changed == 0 && !g.interaction_pending && leader.x_step == 0 && leader.y_step == 0;
        }

        protected override IEnumerable<Prompt> Script()
        {
            while (!close)
            {
                // the original's menu (PlaneMap_WinPlayerMenu): B closes it
                var top = Menu($"MESETA {g.money}").Add("ITEM", 0).Add("STATE", 4).Add("TECH", 1)
                                                   .Add("STRNG", 3).Add("EQP", 2);
                if (saves != null) top.Add("SAVE", 5);
                top.Add("OPTION", 6);
                yield return top;
                if (picked < 0) yield break;
                IEnumerable<Prompt> part = picked == 0 ? ItemMenu() : picked == 1 ? TechMenu() : picked == 2 ? EquipMenu()
                                         : picked == 3 ? Status() : picked == 5 ? SaveMenu() : picked == 6 ? OptionMenu() : Order();
                foreach (var p in part) yield return p;
            }
        }

        /// <summary>What the party's leader is facing: chests, doors and event spots.</summary>
        Ps2Facing Facing()
        {
            var f = new Ps2Facing();
            Ps2.ps2_get_leader_facing(g, f);
            return f;
        }

        void After(int result)
        {
            if (result == PS2_FIELD_MAP_CHANGED || result == PS2_FIELD_CUTSCENE || result == PS2_FIELD_SCENE)
                close = true;
        }

        // ---- saving anywhere -----------------------------------------------------------------

        /// <summary>Saves where the party stands, in a Data Memory slot. The town the Telepipe
        /// returns to stays the last Data Memory's.</summary>
        IEnumerable<Prompt> SaveMenu()
        {
            int slot;
            while (true)
            {
                Say(0x0305);                                     // "Which file?"
                var slots = Menu();
                for (int s = 0; s < Ps2SceneMenu.SaveSlots; s++)
                {
                    var image = saves.Read(s);
                    string label = image == null ? "empty" : Ps2.ps2_save_name(image);
                    slots.Add($"{s + 1}  {(label.Length > 0 ? label : "used")}", s);
                }
                yield return slots;
                if (picked < 0) yield break;
                slot = picked;
                if (saves.Read(slot) == null) break;
                Say(0x0306);                                     // erase it?
                yield return YesNo();
                if (picked != 0) break;
            }
            Ps2.ps2_save_here(g, out var saved);
            saves.Write(slot, saved);
            Say(0x0308);                                         // saved
        }

        // ---- options (not in the original) ------------------------------------------------------

        IEnumerable<Prompt> OptionMenu()
        {
            int at = 0;
            while (!close)
            {
                var m = Menu("OPTION").Add(Ps2FrontEnd.SmoothLabel, 0).Add(Ps2FrontEnd.GraphicsLabel, 1)
                                      .Add(Ps2FrontEnd.ThreeDLabel, 2).Add(Ps2FrontEnd.FillLabel, 3).Add(Ps2FrontEnd.WalkLabel, 4)
                                      .Add(Ps2FrontEnd.MusicLabel, 5)
                                      .Add(Ps2FrontEnd.ExploreLabel, 6);
                m.start = at;                          // the cursor stays on the line switched
                yield return m;
                if (picked < 0) yield break;
                at = picked;
                switch (picked)
                {
                    case 0: Ps2Art.Tweening = !Ps2Art.Tweening; break;
                    case 1: Ps2Art.NextGraphics(); GraphicsSwitched = true; close = true; break;
                    case 3: Ps2Art.FillScreen = !Ps2Art.FillScreen; break;
                    case 4: Ps2Art.SpeedWalk = !Ps2Art.SpeedWalk; break;
                    case 6: Ps2Art.Explore = !Ps2Art.Explore; break;
                    case 5: Ps2Art.NextMusic(); break;                  // (what plays changes over at once)
                    case 2: Ps2Art.ThreeD = !Ps2Art.ThreeD; GraphicsSwitched = true; close = true; break;   // (the towns' maps change with it)
                }
            }
        }

        // ---- items -------------------------------------------------------------------------

        IEnumerable<Prompt> ItemMenu()
        {
            while (!close)
            {
                var who = Members(c => $"{c.item_count} items");
                who.title = "Whose items?";
                yield return who;
                if (picked < 0) yield break;
                int owner = picked;
                if (g.chars[owner].item_count == 0) { Say(0x0023, 0, 0, owner); continue; }
                yield return Items(owner);
                if (picked < 0) continue;
                uint slot = (uint)picked;
                byte item = (byte)(g.chars[owner].items[slot] & 0x7F);

                var action = Menu(Ps2.ps2_item_name(item)).Add("USE", 0).Add("GIVE", 1).Add("DROP", 2).Add("BACK", -1);
                yield return action;
                if (picked < 0) continue;
                if (picked == 0)
                {
                    uint target = (uint)owner;
                    if (HealsOne(item) && g.chars[owner].hp != 0)
                    {
                        var on = Members(c => $"HP {c.hp}/{c.max_hp}");
                        on.title = "On whom?";
                        yield return on;
                        if (picked < 0) continue;
                        target = (uint)picked;
                    }
                    After(Call(() => Ps2.ps2_field_use_item(g, (uint)owner, slot, target, Facing())));
                }
                else if (picked == 1)
                {
                    var to = Members(c => $"{c.item_count}/16 items");
                    to.title = "Give to whom?";
                    yield return to;
                    if (picked < 0) continue;
                    uint receiver = (uint)picked;
                    Call(() => Ps2.ps2_field_give_item(g, (uint)owner, slot, receiver));
                }
                else
                {
                    bool asks = g.chars[owner].hp != 0 && (Ps2.ps2_items[item].flags & ITEMF_SELLABLE) != 0;
                    bool yes = false;
                    if (asks)
                    {
                        Say(0x000C, 0, item, owner);             // really drop it?
                        yield return YesNo();
                        yes = picked != 0;
                    }
                    Call(() => Ps2.ps2_field_drop_item(g, (uint)owner, slot, yes), 0x000C);
                }
            }
        }

        static bool HealsOne(byte item) =>
            item == ITEM_MONOMATE || item == ITEM_DIMATE || item == ITEM_TRIMATE || item == ITEM_ANTIDOTE || item == ITEM_MOON_DEW;

        // ---- techniques ---------------------------------------------------------------------

        IEnumerable<Prompt> TechMenu()
        {
            while (!close)
            {
                var who = Members(c => $"TP {c.tp}/{c.max_tp}");
                who.title = "Who casts?";
                yield return who;
                if (picked < 0) yield break;
                uint caster = (uint)picked;
                List<byte> known = Ps2.ps2_known_techs(g, caster, false);
                if (g.chars[caster].hp == 0 || known.Count == 0)
                {
                    Call(() => Ps2.ps2_field_use_tech(g, caster, 0, caster, null));   // dead, or none to use
                    continue;
                }
                var list = Menu($"{Name((int)caster)}  TP {g.chars[caster].tp}");
                foreach (byte t in known) list.Add($"{Ps2.ps2_tech_name(t),-6} {Ps2.ps2_techs[t & 63].tp} TP", t);
                yield return list;
                if (picked < 0) continue;
                byte tech = (byte)picked;
                uint target = caster;
                bool one = tech == TECH_RES || tech == TECH_GIRES || tech == TECH_NARES || tech == TECH_REVER ||
                           tech == TECH_SAK || tech == TECH_ANTI;
                if (one && g.chars[caster].tp >= Ps2.ps2_techs[tech & 63].tp)
                {
                    var on = Members(c => $"HP {c.hp}/{c.max_hp}");
                    on.title = "On whom?";
                    yield return on;
                    if (picked < 0) continue;
                    target = (uint)picked;
                }
                g.battle.technique = tech;                       // names the technique in the messages
                After(Call(() => Ps2.ps2_field_use_tech(g, caster, tech, target, Facing())));
            }
        }

        // ---- equipment ----------------------------------------------------------------------

        IEnumerable<Prompt> EquipMenu()
        {
            while (!close)
            {
                var who = Members(c => $"ATK {c.attack_mod}  DEF {c.defense}");
                who.title = "Equip whom?";
                yield return who;
                if (picked < 0) yield break;
                uint ch = (uint)picked;
                while (true)
                {
                    if (g.chars[ch].hp == 0 || g.chars[ch].item_count == 0)
                    {
                        Call(() => Ps2.ps2_field_equip(g, ch, 0, EQ_RIGHT));           // says why not
                        break;
                    }
                    var items = Items((int)ch);
                    items.title = $"{Name((int)ch)}  ATK {g.chars[ch].attack_mod}  DEF {g.chars[ch].defense}";
                    yield return items;
                    if (picked < 0) break;
                    uint slot = (uint)picked;
                    byte raw = g.chars[ch].items[slot];
                    uint hand = EQ_RIGHT;
                    if ((raw & 0x80) == 0 && Ps2.ps2_field_can_equip(g, ch, slot) == 0 &&
                        (Ps2.ps2_items[raw & 0x7F].flags & ITEMF_SLOT_MASK) == SLOT_ONE_HAND)
                    {
                        yield return Menu("Which hand?").Add("RIGHT", EQ_RIGHT).Add("LEFT", EQ_LEFT);
                        if (picked < 0) continue;
                        hand = (uint)picked;
                    }
                    Call(() => Ps2.ps2_field_equip(g, ch, slot, hand));
                }
            }
        }

        // ---- status and order --------------------------------------------------------------

        static readonly string[] slot_names = { "Head", "Right hand", "Left hand", "Body", "Legs" };

        IEnumerable<Prompt> Status()
        {
            while (true)
            {
                var who = Members(c => $"L{c.level}  HP {c.hp}/{c.max_hp}  TP {c.tp}/{c.max_tp}");
                who.title = "Whose status?";
                yield return who;
                if (picked < 0) yield break;
                int id = picked;
                Ps2Stats c = g.chars[id];
                string state = c.hp == 0 ? "dead" : (c.status & ST_POISON) != 0 ? "poisoned" : "well";
                Show($"{Name(id)}  level {c.level}  ({state})\nHP {c.hp}/{c.max_hp}   TP {c.tp}/{c.max_tp}\nEXP {c.exp}");
                Show($"Strength {c.strength}   Mental {c.mental}\nAgility {c.agility}   Luck {c.luck}\nDexterity {c.dexterity}");
                string gear = "";
                for (int s = 0; s < EQ_COUNT; s++)
                    gear += $"{slot_names[s]}: {(c.equip[s] == 0 ? "-" : Ps2.ps2_item_name(c.equip[s] & 0x7F))}\n";
                Show($"Attack {c.attack_mod}   Defense {c.defense}\n{gear}");
                var techs = new List<string>();
                foreach (byte t in Ps2.ps2_known_techs(g, (uint)id, true)) techs.Add(Ps2.ps2_tech_name(t));
                if (techs.Count > 0)
                {
                    string text = "Battle techniques:";
                    for (int i = 0; i < techs.Count; i += 4)
                        text += "\n" + string.Join("  ", techs.GetRange(i, System.Math.Min(4, techs.Count - i)));
                    Show(text);
                }
            }
        }

        IEnumerable<Prompt> Order()
        {
            int size = System.Math.Min(g.party_count_m1 + 1, 4);
            var order = new List<ushort>();
            if (size == 1)
            {
                Call(() => Ps2.ps2_field_reorder_party(g, new ushort[] { g.party[0] }));
                yield break;
            }
            while (order.Count < size)
            {
                var p = Menu($"Who goes {(order.Count == 0 ? "first" : "next")}?");
                for (int i = 0; i < size; i++)
                    if (!order.Contains(g.party[i])) p.Add(Name(g.party[i]), g.party[i]);
                yield return p;
                if (picked < 0) yield break;
                order.Add((ushort)picked);
            }
            Call(() => Ps2.ps2_field_reorder_party(g, order.ToArray()));
        }
    }
}
