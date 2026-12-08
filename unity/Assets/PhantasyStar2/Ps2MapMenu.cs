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
// then plays on in the other graphics, Ps2TestScene.SwitchGraphics). And WARP (not in the original):
// to any town, dungeon floor or quarter of Motavia's or Dezolis's open land (Core/Ps2.Warp.cs). And MAP
// (not in the original): the automap, where the party has been on this map (Ps2Automap; AutomapWanted).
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

        /// <summary>MAP was picked: the host shows the automap (Ps2Automap) once the menu is gone.</summary>
        public bool AutomapWanted { get; private set; }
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
                top.Add("MAP", 8).Add("OPTION", 6).Add("WARP", 7);
                yield return top;
                if (picked < 0) yield break;
                if (picked == 8) { AutomapWanted = true; yield break; }
                IEnumerable<Prompt> part = picked == 0 ? ItemMenu() : picked == 1 ? TechMenu() : picked == 2 ? EquipMenu()
                                         : picked == 3 ? Status() : picked == 5 ? SaveMenu() : picked == 6 ? OptionMenu()
                                         : picked == 7 ? WarpMenu() : Order();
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

        // ---- warping (not in the original) ------------------------------------------------------

        public static readonly (string name, int map)[] Towns =
        {
            ("Paseo", MAP_PASEO), ("Arima", MAP_ARIMA), ("Oputa", MAP_OPUTA), ("Zema", MAP_ZEMA), ("Kueri", MAP_KUERI),
            ("Piata", MAP_PIATA), ("Uzo", MAP_UZO), ("Skure", MAP_SKURE_B1), ("Aukba", MAP_AUKBA), ("Zosa", MAP_ZOSA),
            ("Ryuon", MAP_RYUON),
        };

        // a dungeon: its name and floors, the way in first
        public static readonly (string name, (string floor, int map)[] floors)[] Dungeons =
        {
            ("Tube (Paseo)", new[] { ("Tube", MAP_TUBE_NEAR_PASEO) }),
            ("Darum's tube", new[] { ("Tube", MAP_DARUM_TUBE) }),
            ("Tube (locked)", new[] { ("Tube", MAP_TUBE_LOCKED_DOOR) }),
            ("Tube (Zema)", new[] { ("Tube", MAP_TUBE_NEAR_ZEMA) }),
            ("Shure", new[] { ("Ground", MAP_SHURE_GROUND_F), ("1F", MAP_SHURE_F1), ("2F", MAP_SHURE_F2), ("3F", MAP_SHURE_F3) }),
            ("Nido", new[] { ("Ground", MAP_NIDO_GROUND_F), ("1F", MAP_NIDO_F1), ("2F", MAP_NIDO_F2) }),
            ("Roron", new[] { ("Ground", MAP_RORON_GROUND_F), ("B1", MAP_RORON_B1), ("B2", MAP_RORON_B2), ("B3", MAP_RORON_B3), ("B4", MAP_RORON_B4), ("B5", MAP_RORON_B5) }),
            ("Yellow Dam", new[] { ("Ground", MAP_YELLOW_DAM_GROUND_F), ("1F", MAP_YELLOW_DAM_F1), ("2F", MAP_YELLOW_DAM_F2), ("3F", MAP_YELLOW_DAM_F3) }),
            ("Red Dam", new[] { ("Ground", MAP_RED_DAM_GROUND_F), ("1F", MAP_RED_DAM_F1), ("2F", MAP_RED_DAM_F2) }),
            ("Blue Dam", new[] { ("Ground", MAP_BLUE_DAM_GROUND_F), ("1F", MAP_BLUE_DAM_F1), ("2F", MAP_BLUE_DAM_F2), ("3F", MAP_BLUE_DAM_F3), ("4F", MAP_BLUE_DAM_F4) }),
            ("Green Dam", new[] { ("Ground", MAP_GREEN_DAM_GROUND_F), ("1F", MAP_GREEN_DAM_F1) }),
            ("Biosystems", new[] { ("Ground", MAP_BIOSYSTEMS_LAB_GROUND_F), ("B1", MAP_BIOSYSTEMS_LAB_B1), ("1F", MAP_BIOSYSTEMS_LAB_F1), ("2F", MAP_BIOSYSTEMS_LAB_F2) }),
            ("Climatrol", new[] { ("Ground", MAP_CLIMATROL_GROUND_F), ("1F", MAP_CLIMATROL_F1), ("2F", MAP_CLIMATROL_F2), ("3F", MAP_CLIMATROL_F3),
                                  ("4F", MAP_CLIMATROL_F4), ("5F", MAP_CLIMATROL_F5), ("6F", MAP_CLIMATROL_F6), ("7F", MAP_CLIMATROL_F7) }),
            ("Control Tower", new[] { ("Ground", MAP_CONTROL_TOWER_GROUND_F), ("1F", MAP_CONTROL_TOWER_F1) }),
            ("Gaira", new[] { ("Gaira", MAP_GAIRA) }),
            ("Esper Mansion", new[] { ("1F", MAP_ESPER_MANSION_F1), ("B1", MAP_ESPER_MANSION_B1) }),
            ("Sea passage", new[] { ("Passage", MAP_UNDERWATER_PASSAGE) }),
            ("Skure B2", new[] { ("B2", MAP_SKURE_B2) }),
            ("Crevice", new[] { ("Ground", MAP_CREVICE_GROUND_F), ("B1", MAP_CREVICE_B1), ("B2", MAP_CREVICE_B2) }),
            ("Naval", new[] { ("Ground", MAP_NAVAL_GROUND_F), ("1F", MAP_NAVAL_F1), ("2F", MAP_NAVAL_F2), ("3F", MAP_NAVAL_F3), ("4F", MAP_NAVAL_F4) }),
            ("Menobe", new[] { ("Ground", MAP_MENOBE_GROUND_F), ("1F", MAP_MENOBE_F1), ("2F", MAP_MENOBE_F2), ("3F", MAP_MENOBE_F3) }),
            ("Ikuto", new[] { ("Ground", MAP_IKUTO_GROUND_F), ("B1", MAP_IKUTO_B1), ("B2", MAP_IKUTO_B2), ("B3", MAP_IKUTO_B3),
                              ("B4", MAP_IKUTO_B4), ("B5", MAP_IKUTO_B5), ("B6", MAP_IKUTO_B6) }),
            ("Guaron", Floors(MAP_GUARON_GROUND_F, MAP_GUARON_F15)),
            ("Noah", new[] { ("Ground", MAP_NOAH_GROUND_F), ("1F", MAP_NOAH_F1) }),
        };

        static (string, int)[] Floors(int ground, int top)
        {
            var f = new (string, int)[top - ground + 1];
            f[0] = ("Ground", ground);
            for (int i = 1; i < f.Length; i++) f[i] = (i + "F", ground + i);
            return f;
        }

        /// <summary>A map nothing leads into (Gaira: the story takes the party there): the walkable
        /// square nearest its middle. The map, or -1.</summary>
        static int Middle(int map, out int y, out int x)
        {
            Ps2.ps2_map_size(map, out int h, out int w);
            return Ps2.ps2_map_free_spot(map, h / 2, w / 2, out y, out x) ? map : -1;
        }

        public static readonly string[] Quarters = { "North-west", "North-east", "South-west", "South-east" };

        /// <summary>WARP: a town, a dungeon's floor, or a quarter of the open land; the party goes there
        /// at once (where a way in puts it, or the walkable square nearest the quarter's middle).</summary>
        IEnumerable<Prompt> WarpMenu()
        {
            while (!close)
            {
                yield return Menu("WARP").Add("TOWN", 0).Add("DUNGEON", 1).Add("FIELD", 2);
                if (picked < 0) yield break;
                int kind = picked, map = -1, y = 0, x = 0;
                if (kind == 0)
                {
                    var m = Menu("TOWN");
                    foreach (var (name, id) in Towns) m.Add(name, id);
                    yield return m;
                    if (picked < 0) continue;
                    map = picked;
                    if (!Ps2.ps2_map_entrance(map, out y, out x)) map = Middle(map, out y, out x);
                }
                else if (kind == 1)
                {
                    var m = Menu("DUNGEON");
                    for (int i = 0; i < Dungeons.Length; i++) m.Add(Dungeons[i].name, i);
                    yield return m;
                    if (picked < 0) continue;
                    var floors = Dungeons[picked].floors;
                    if (floors.Length == 1) map = floors[0].map;
                    else
                    {
                        var f = Menu(Dungeons[picked].name.ToUpperInvariant());
                        foreach (var (floor, id) in floors) f.Add(floor, id);
                        yield return f;
                        if (picked < 0) continue;
                        map = picked;
                    }
                    if (!Ps2.ps2_map_entrance(map, out y, out x)) map = Middle(map, out y, out x);
                }
                else
                {
                    yield return Menu("FIELD").Add("Motavia", MAP_MOTA_OVERWORLD).Add("Dezolis", MAP_DEZOLIS_SKURE);
                    if (picked < 0) continue;
                    int land = picked;
                    var q = Menu(land == MAP_MOTA_OVERWORLD ? "MOTAVIA" : "DEZOLIS");
                    for (int i = 0; i < Quarters.Length; i++) q.Add(Quarters[i], i);
                    yield return q;
                    if (picked < 0) continue;
                    Ps2.ps2_map_size(land, out int h, out int w);
                    int cy = (picked >= 2 ? 3 : 1) * h / 4, cx = (picked % 2 == 1 ? 3 : 1) * w / 4;
                    map = Ps2.ps2_map_free_spot(land, cy, cx, out y, out x) ? land : -1;
                }
                if (map < 0) { Show("Nothing leads there."); continue; }
                After(Ps2.ps2_warp(g, map, y, x));
                yield break;
            }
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
                                      .Add(Ps2FrontEnd.ExploreLabel, 6).Add(Ps2FrontEnd.FpsLabel, 7);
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
                    case 7: Ps2Art.ShowFps = !Ps2Art.ShowFps; break;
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
