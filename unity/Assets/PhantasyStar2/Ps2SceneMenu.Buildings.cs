// Ps2SceneMenu.Buildings.cs - what happens in each building and story scene.
//
// Prices, purchases and story changes are the engine's (Core/Ps2.Services.cs and
// Ps2.Scenes.cs). What is decided here is the order of questions around them.
using System;
using System.Collections.Generic;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public sealed partial class Ps2SceneMenu
    {
        const int F_NEI_DEAD = 0x36, F_CLIMATROL = 0x37, F_SPACESHIP = 0x3F, F_EVENT_CLIMATROL = FLAGS_EVENT + 0x27;

        static readonly string[] town_names =
            { "PASEO", "ARIMA", "OPUTA", "ZEMA", "KUERI", "PIATA", "AUKBA", "ZOSA", "RYUON" };

        /// <summary>The scene the game is in, and any it leads to.</summary>
        protected override IEnumerable<Prompt> Script()
        {
            for (int hops = 0; hops < 4; hops++)
            {
                Scene = g.scene;
                g.screen_changed = 0;
                Picture = Scene == SCENE_ESPER_MANSION ? "lutz" : Scene == SCENE_TYLER_SPACESHIP ? "tyler"
                        : Scene == SCENE_ROLF_HOUSE || Scene == SCENE_ROLF_HOUSE_START ? "face_0" : "portrait_" + g.portrait;
                foreach (var p in Building(Scene)) yield return p;
                // a scene can send the party straight on to another one
                if (g.game_mode != GAMEMODE_SCENE || g.screen_changed == 0 || g.scene == Scene) break;
            }
            if (g.game_mode == GAMEMODE_SCENE) g.game_mode = GAMEMODE_MAP;
            g.screen_changed = 0;
        }

        IEnumerable<Prompt> Building(int scene)
        {
            switch (scene)
            {
                case SCENE_ROLF_HOUSE_START: Picture = "face_1"; Call(() => Ps2.ps2_rolf_house_start(g)); return Array.Empty<Prompt>();
                case SCENE_ROLF_HOUSE: return RolfHouse();
                case SCENE_DATA_MEMORY: return DataMemory();
                case SCENE_CLONE_LABS: return CloneLab();
                case SCENE_HOSPITAL: return Hospital();
                case SCENE_WEAPON_STORE: return Shop(PS2_SHOP_WEAPONS);
                case SCENE_ARMOR_STORE: return Shop(PS2_SHOP_ARMOR);
                case SCENE_ITEM_STORE: return Shop(PS2_SHOP_ITEMS);
                case SCENE_CENTRAL_TOWER_OUTSIDE: return CentralTower();
                case SCENE_CENTRAL_TOWER_ROOM: return StorageRoom();
                case SCENE_LIBRARY: return Library();
                case SCENE_CENTRAL_TOWER_ROOF: return Asking(() => Ps2.ps2_roof(g) ? 1 : 0);
                case SCENE_USTVESTIA_HOUSE: return Musician();
                case SCENE_INVENTOR_HOUSE: return Asking(() => { Ps2.ps2_inventor(g); return 0; });
                case SCENE_CENTRAL_TOWER_GOVERNOR: Call(() => { Ps2.ps2_governor(g); }); LeaveForCutscene(); return Array.Empty<Prompt>();
                case SCENE_TELEPORT_STATION: return Teleport();
                case SCENE_GAIRA_CONTROL_PANEL: Call(() => Ps2.ps2_gaira_control_panel(g)); return Array.Empty<Prompt>();
                case SCENE_TYLER_SPACESHIP: Call(() => Ps2.ps2_tyler_spaceship(g)); return Array.Empty<Prompt>();
                case SCENE_ESPER_MANSION: return Asking(() => Ps2.ps2_esper_mansion(g));
                default: Show($"(unknown scene {scene})"); return Array.Empty<Prompt>();
            }
        }

        /// <summary>The Governor's first mission continues as a walk on the map.</summary>
        void LeaveForCutscene()
        {
            if (g.cutscene_flag != 0) g.game_mode = GAMEMODE_MAP;
        }

        // ---- shops -----------------------------------------------------------------------

        IEnumerable<Prompt> Shop(int kind)
        {
            if (Call(() => Ps2.ps2_shop_enter(g, kind)) != 0) yield break;   // they can't understand you
            if (kind == PS2_SHOP_ITEMS)
            {
                while (true)
                {
                    yield return Menu().Add("BUY", 0).Add("SELL", 1).Add("LEAVE", -1);
                    if (picked < 0) break;
                    foreach (var p in picked == 0 ? Buy(kind) : Sell()) yield return p;
                }
            }
            else foreach (var p in Buy(kind)) yield return p;
            Call(() => Ps2.ps2_shop_leave(g, kind));
        }

        IEnumerable<Prompt> Buy(int kind)
        {
            int @base = kind == PS2_SHOP_WEAPONS ? 0x0600 : kind == PS2_SHOP_ARMOR ? 0x0700 : 0x0800;
            if (kind == PS2_SHOP_ITEMS) Say(0x0806);
            while (true)
            {
                var stock = Menu($"MESETA {g.money}");
                foreach (byte item in Ps2.ps2_store_items[g.scene_param[1] % PS2_STORE_COUNT])
                    if (item != 0) stock.Add($"{Ps2.ps2_item_name(item),-10} {Ps2.ps2_shop_price(g, item)}", item);
                stock.Add("DONE", -1);
                yield return stock;
                if (picked < 0) yield break;
                byte chosen = (byte)picked;

                Say(kind == PS2_SHOP_ITEMS ? 0x0808 : @base + 2, item: chosen);
                yield return Members(c => $"{c.item_count}/16 items");
                if (picked < 0) continue;
                int who = picked;

                bool anyway = true;
                if (kind != PS2_SHOP_ITEMS && g.chars[who].item_count < 16 &&
                    (Ps2.ps2_items[chosen].equip_mask & (1 << who)) == 0)
                {
                    Say(@base + 3);                              // you can't use that - sure?
                    yield return YesNo();
                    anyway = picked != 0;
                }
                Call(() => Ps2.ps2_shop_buy(g, kind, chosen, (uint)who, anyway), @base + 3);
            }
        }

        IEnumerable<Prompt> Sell()
        {
            while (true)
            {
                Say(0x0802);
                yield return Members(c => $"{c.item_count} items");
                if (picked < 0) yield break;
                int who = picked;
                if (g.chars[who].item_count == 0) { Call(() => Ps2.ps2_shop_sell(g, (uint)who, 0, false)); continue; }

                Say(0x0804);
                yield return Items(who);
                if (picked < 0) continue;
                uint slot = (uint)picked;
                // the offer: the engine's "never mind" line is for after a NO, so it is left out here
                uint price = Call(() => Ps2.ps2_shop_sell(g, (uint)who, slot, false), 0x080B);
                if (price == 0) continue;
                yield return YesNo();
                if (picked != 0) Call(() => Ps2.ps2_shop_sell(g, (uint)who, slot, true), 0x0803);
                else Say(0x080B);
            }
        }

        // ---- hospital, clone lab -----------------------------------------------------------

        IEnumerable<Prompt> Hospital()
        {
            Say(0x0501);
            while (true)
            {
                yield return Menu($"MESETA {g.money}").Add("HEAL", 0).Add("CURE POISON", 1).Add("LEAVE", -1);
                if (picked < 0) break;
                ushort rate = g.scene_param[0];
                if (picked == 0)
                {
                    uint price = Ps2.ps2_hospital_heal_price(g, rate);
                    if (price != 0)
                    {
                        Say(0x0503, (int)price);
                        yield return YesNo();
                        if (picked == 0) { Say(0x050A); continue; }
                    }
                    Call(() => Ps2.ps2_hospital_heal(g, rate));
                }
                else
                {
                    Say(0x0507);
                    yield return Members(c => c.hp == 0 ? "dead" : (c.status & ST_POISON) != 0 ? "poisoned" : "well");
                    if (picked < 0) continue;
                    uint who = (uint)picked;
                    Call(() => Ps2.ps2_hospital_cure(g, who));
                }
            }
            Say(0x0506);
        }

        IEnumerable<Prompt> CloneLab()
        {
            if (fromCutscene && g.flags[F_EVENT_CLIMATROL] != 0 && !InParty(CHAR_NEI))
            {
                Call(() => Ps2.ps2_clone_lab_after_nei(g));      // straight after Nei's death
                yield break;
            }
            Say(0x0401);
            while (true)
            {
                var p = Members(c => c.hp == 0 ? "dead" : "alive").Add("LEAVE", -1);
                p.title = $"MESETA {g.money}";
                yield return p;
                if (picked < 0) break;
                uint who = (uint)picked;
                uint price = Ps2.ps2_clone_lab_price(g, who);
                if (price != 0)
                {
                    Say(0x0403, (int)price);
                    yield return YesNo();
                    if (picked == 0) { Say(0x0405); continue; }
                }
                Call(() => Ps2.ps2_clone_lab_revive(g, who), 0x0403);
            }
        }

        bool InParty(int character)
        {
            for (int i = 0; i <= Math.Min((int)g.party_count_m1, 3); i++)
                if (g.party[i] == character) return true;
            return false;
        }

        // ---- data memory, teleport ---------------------------------------------------------

        IEnumerable<Prompt> DataMemory()
        {
            Say(0x0301);
            for (int i = 0; i <= Math.Min((int)g.party_count_m1, 3); i++)
            {
                int id = g.party[i];
                if (Ps2.ps2_exp_to_next_level(g, (uint)id, out uint need)) Say(0x0302, (int)need, 0, id);
                else Say(0x030D, 0, 0, id);
            }
            Say(0x0303);
            yield return YesNo();
            if (picked == 0) { Say(0x030A); yield break; }

            int slot;
            while (true)
            {
                Say(0x0305);
                var slots = Menu();
                for (int s = 0; s < SaveSlots; s++)
                {
                    var saved = saves.Read(s);
                    string label = saved == null ? "empty" : Ps2.ps2_save_name(saved);
                    slots.Add($"{s + 1}  {(label.Length > 0 ? label : "used")}", s);
                }
                yield return slots;
                if (picked < 0) { Say(0x030A); yield break; }
                slot = picked;
                if (saves.Read(slot) == null) break;
                Say(0x0306);                                     // erase it?
                yield return YesNo();
                if (picked != 0) break;
            }
            // a name for the file (asm: $0307, WinID_NameInput); none: the old file's name stays
            Say(0x0307);
            foreach (var p in NameWindow()) yield return p;
            Ps2.ps2_set_save_name(g, enteredName ?? Ps2.ps2_save_name(saves.Read(slot)));
            Ps2.ps2_data_memory_mark(g, g.scene_param[1]);
            var image = new byte[PS2_SAVE_SIZE];
            Ps2.ps2_save_to(g, image);
            saves.Write(slot, image);
            Say(0x0308);
        }

        IEnumerable<Prompt> Teleport()
        {
            Say(0x0C01);
            if (Ps2.ps2_dezolis_without_cap(g)) { Say(0x0810); yield break; }
            if (!Ps2.ps2_teleport_available(g)) { Say(0x0C06); yield break; }
            int price = (int)Ps2.ps2_dezolis_price(g, 60);
            Say(0x0C03, price);
            var towns = Menu($"MESETA {g.money}");
            for (int i = 0; i < 12; i++)
            {
                int town = g.flags[FLAGS_TOWN + i];
                if (town == 0 || town == g.map) continue;
                int name = town - MAP_PASEO;
                towns.Add(name >= 0 && name < town_names.Length ? town_names[name] : "SKURE", town);
            }
            towns.Add("LEAVE", -1);
            yield return towns;
            if (picked < 0) { Say(0x0C04); yield break; }
            byte destination = (byte)picked;
            Say(0x0C05, price);
            yield return YesNo();
            if (picked == 0) { Say(0x0C06); yield break; }
            if (Call(() => Ps2.ps2_teleport(g, destination)) == PS2_SHOP_OK)
                g.game_mode = GAMEMODE_MAP;
        }

        // ---- Rolf's house ------------------------------------------------------------------

        // the lines each companion introduces themself with, by character id
        static readonly int[][] introductions =
        {
            null, null, new[] { 0x091C }, new[] { 0x091E }, new[] { 0x091F }, new[] { 0x0921 }, new[] { 0x0923 }, new[] { 0x0925 },
        };

        IEnumerable<Prompt> RolfHouse()
        {
            if (g.party_joined == 0)
            {
                // Nobody has joined yet. The story gets here through the Governor, whose first
                // mission plays the start scene; the engine's new game skips that opening, so
                // the first arrival home plays it (Nei joins).
                Picture = "face_1";
                Call(() => Ps2.ps2_rolf_house_start(g));
                yield break;
            }
            // the lines that name several companions are filled in here, one name each
            int what = Call(() => Ps2.ps2_rolf_house_visit(g), 0x092A, 0x092B, 0x092C, 0x092D);
            if (what == PS2_HOUSE_NEW_MEMBER)
            {
                int id = g.party_joined & 7;
                Picture = "face_" + id;
                if (introductions[id] != null)
                    foreach (int line in introductions[id]) Say(line, 0, 0, CHAR_ROLF);
                // a new name? (asm: Scene_RolfHouse, WinID_YesNo3, then WinID_NameInput)
                yield return YesNo();
                if (picked == 0) { Say(0x0913); yield break; }          // "Your name fits you well!"
                if (id == CHAR_SHIR) { Say(0x0919); yield break; }      // Shir keeps hers
                Say(0x0900 | new byte[] { 0x16, 0x17, 0x17, 0x17, 0x18, 0x19 }[Math.Max(0, id - 2)]);
                foreach (var p in NewName(id)) yield return p;
                Say(0x091A, 0, 0, id);                                   // "I will call you {char}!"
                yield break;
            }
            if (what == PS2_HOUSE_SHIR_RETURNS) Picture = "face_7";
            if (what != PS2_HOUSE_NOTHING_NEW) yield break;

            var companions = new List<int>();
            for (int i = 1; i <= Math.Min((int)g.party_count_m1, 3); i++) companions.Add(g.party[i]);
            int status = heard.Find(id => id >= 0x092A && id <= 0x092D);
            if (status != 0)
            {
                // move the roster line to where the engine sent it: before "any changes?"
                var asked = new List<string>(pages);
                pages.Clear();
                int tail = Math.Min(1, asked.Count);
                for (int i = 0; i < asked.Count - tail; i++) pages.Enqueue(asked[i]);
                Say(status, 0, 0, companions.Count > 0 ? companions.ToArray() : new[] { CHAR_ROLF });
                for (int i = asked.Count - tail; i < asked.Count; i++) pages.Enqueue(asked[i]);
            }
            yield return Menu().Add("REGROUP", 0).Add("LEAVE", -1);
            if (picked < 0) yield break;
            foreach (var p in Regroup()) yield return p;
        }

        IEnumerable<Prompt> Regroup()
        {
            if (g.party_joined <= 1) { Say(0x0929); yield break; }
            bool neiStays = g.flags[F_EVENT_CLIMATROL] == 0;   // Nei is always along until Climatrol
            int room = neiStays ? 2 : 3;
            var chosen = new List<ushort>();
            Say(0x0910);
            while (chosen.Count < room)
            {
                var p = Menu($"chosen {chosen.Count} of {room}");
                for (int id = 2; id <= g.party_joined && id < PS2_CHAR_COUNT; id++)
                {
                    bool away = id == CHAR_SHIR && g.party_join_next > g.party_joined && !InParty(CHAR_SHIR);
                    if (!away && !chosen.Contains((ushort)id)) p.Add(Name(id), id);
                }
                if (p.labels.Count == 0) break;
                p.Add("DONE", -1);
                yield return p;
                if (picked < 0) break;
                chosen.Add((ushort)picked);
                Say(0x0911, 0, 0, picked);
            }
            if (chosen.Count == 0) yield break;                  // leave the party as it is
            pages.Clear();
            Ps2.ps2_rolf_house_reorganize(g, chosen.ToArray(), (uint)chosen.Count);
            Show("Well, let's get going!");
        }

        // ---- Central Tower -----------------------------------------------------------------

        IEnumerable<Prompt> CentralTower()
        {
            bool recorder = g.chars[CHAR_ROLF].hp != 0 && Ps2.ps2_find_party_item(g, ITEM_RECORDER) == 0;
            bool flood = g.flags[F_NEI_DEAD] == 0 && g.flags[F_CLIMATROL] == 1;
            if (recorder || flood)
            {
                Call(() => Ps2.ps2_central_tower_outside(g, 0));  // straight to the Governor
                yield break;
            }
            Say(0x0D01);
            var p = Menu().Add("STORAGE ROOM", 0).Add("LIBRARY", 1);
            if (g.flags[F_SPACESHIP] != 0) p.Add("ROOF", 2);
            p.Add("LEAVE", -1);
            yield return p;
            if (picked < 0) yield break;
            uint choice = (uint)picked;
            Call(() => Ps2.ps2_central_tower_outside(g, choice), 0x0D01);
        }

        IEnumerable<Prompt> StorageRoom()
        {
            Say(0x0E01);
            while (true)
            {
                yield return Menu($"stored {g.storage_count}/16").Add("LEAVE AN ITEM", 0).Add("TAKE BACK", 1).Add("GO", -1);
                if (picked < 0) break;
                if (picked == 0)
                {
                    Say(0x0E02);
                    yield return Members(c => $"{c.item_count} items");
                    if (picked < 0) continue;
                    uint who = (uint)picked;
                    if (g.chars[who].item_count == 0) { Call(() => Ps2.ps2_storage_deposit(g, who, 0)); continue; }
                    Say(0x0E03);
                    yield return Items((int)who);
                    if (picked < 0) continue;
                    uint slot = (uint)picked;
                    Call(() => Ps2.ps2_storage_deposit(g, who, slot), 0x0E03);
                }
                else
                {
                    if (g.storage_count == 0) { Call(() => Ps2.ps2_storage_withdraw(g, 0, 0)); continue; }
                    Say(0x0E09);
                    var kept = Menu();
                    for (int i = 0; i < g.storage_count && i < 16; i++) kept.Add(Ps2.ps2_item_name(g.storage[i] & 0x7F), i);
                    yield return kept;
                    if (picked < 0) continue;
                    uint slot = (uint)picked;
                    Say(0x0E0D);
                    yield return Members(c => $"{c.item_count}/16 items");
                    if (picked < 0) continue;
                    uint who = (uint)picked;
                    Call(() => Ps2.ps2_storage_withdraw(g, slot, who), 0x0E09);
                }
            }
            Call(() => Ps2.ps2_storage_leave(g));
        }

        IEnumerable<Prompt> Library()
        {
            if (Call(() => Ps2.ps2_library_enter(g))) yield break;     // the recorder is analysed
            string[] topics = { "HISTORY", "BIOSYSTEMS", "CLIMATROL", "DAM", "MOTHRBRAIN" };   // the original's labels (PlaneMap_WinLibraryOptions)
            while (true)
            {
                var p = Menu();
                for (int i = 0; i < topics.Length; i++) p.Add(topics[i], i);
                p.Add("LEAVE", -1);
                yield return p;
                if (picked < 0) break;
                uint topic = (uint)picked;
                Call(() => Ps2.ps2_library_read(g, topic));
            }
            Say(0x1002);
        }

        // ---- the musician --------------------------------------------------------------------

        IEnumerable<Prompt> Musician()
        {
            foreach (var p in Asking(() => Ps2.ps2_ustvestia_talk(g) ? 1 : 0)) yield return p;
            if (session.Result == 0)
            {
                if (!heard.Contains(0x0A02)) yield break;        // sent away
                var songs = Menu();
                for (int i = 0; i < Ps2.ps2_ustvestia_songs.Length; i++)
                    if (Ps2.ps2_ustvestia_song_available(g, (uint)i)) songs.Add($"SONG {i + 1}", i);
                songs.Add("LEAVE", -1);
                yield return songs;
                if (picked >= 0) Ps2.ps2_hook_sound(g, Ps2.ps2_ustvestia_songs[picked][0]);
                yield break;
            }
            yield return Members();
            if (picked < 0) yield break;
            uint who = (uint)picked;
            foreach (var p in Asking(() => Ps2.ps2_ustvestia_lesson(g, who))) yield return p;
        }
    }
}
