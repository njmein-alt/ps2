// Ps2StoryFair.cs - the story run without cheats (ps2cs/story.ps1 -Fair).
//
// The party plays as the reference play-through does: no changed stats, no free money, no
// revived members. It looks after itself the way a player would: heals at hospitals (and with
// items and RES on the way), revives the dead at clone labs, buys the best gear it can afford and
// wears it, carries mates and Escapipes, runs from fights that go badly, and saves (a copy of
// the game) after each full heal in town. A lost fight loads that save, and the party then trains
// two levels above where it was before trying again.

using System;
using System.Collections.Generic;
using static PhantasyStar2.Ps2;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2.EditorTools
{
    public static partial class Ps2StoryRun
    {
        static bool fair, resume;
        static string fairOut;                      // the run's folder: fair-save.bin is the last save
        static Ps2Game saved;                       // the last save (the Data Memory beside each hospital)
        static int grindTo;                         // the party trains up to this level before going on
        static int fairLosses, heals, revives, purchases, grindWalks;
        static long brokeAt = -1;                   // money when a hospital or lab turned the party away
        static int fledSinceSave, idleErrands;
        static int easyStreak;                      // fights in a row that cost the party little
        static int hpBeforeFight;

        static int MinLevel()
        {
            int min = int.MaxValue;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++) min = Math.Min(min, g.chars[g.party[p]].level);
            return min == int.MaxValue ? 0 : min;
        }

        static bool AnyDead()
        {
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++) if (g.chars[g.party[p]].hp == 0) return true;
            return false;
        }

        /// <summary>Hurt enough that a player would heal before going on.</summary>
        static bool Hurt()
        {
            int hp = 0, max = 0;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var c = g.chars[g.party[p]];
                if (c.hp == 0 || (c.status & ST_POISON) != 0) return true;
                if (c.hp * 100 < c.max_hp * Low()) return true;
                hp += c.hp; max += c.max_hp;
            }
            return hp * 100 < max * Total();
        }

        /// <summary>A fight going badly: someone near death, or two down.</summary>
        static bool Losing()
        {
            int down = 0;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var c = g.chars[g.party[p]];
                if (c.hp == 0) down++;
                else if (c.hp * 3 < c.max_hp) return true;
            }
            return down >= 2 || (down == 1 && g.party_count_m1 == 0);
        }

        /// <summary>Below the level for this point of the story: only towns, and training
        /// beside them (the reference player fights near each town before going on).</summary>
        // or the fights here are easy now; and only where a town is within reach (not in the
        // Gaira prison, where the only way on is the story)
        static bool TownOnly() => fair && townInReach && MinLevel() < grindTo && easyStreak < 40;
        static bool townInReach;

        /// <summary>A fight the party had to run from: three since the last save mean it is
        /// too weak for where it is.</summary>
        static void Fled()
        {
            if (++fledSinceSave < 3) return;
            fledSinceSave = 0;
            grindTo = Math.Max(grindTo, MinLevel() + 1);
        }

        /// <summary>In a dungeon (not a town, not the open land): pressing on, the party heals
        /// with mates and RES on the way and turns back only when low. Near town it heals
        /// early and often, as the reference player does, and sets out healed.</summary>
        static bool InDungeon() => !InTown(g.map) && g.map != MAP_MOTA_OVERWORLD && g.map != MAP_DEZOLIS_SKURE;
        static int Low() => InDungeon() ? 35 : 60;           // percent of one member's HP
        static int Total() => InDungeon() ? 50 : 85;         // percent of the party's HP

        /// <summary>A living member hurt or poisoned: a hospital helps.</summary>
        static bool HurtAlive()
        {
            int hp = 0, max = 0;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var c = g.chars[g.party[p]];
                if (c.hp == 0) continue;
                if ((c.status & ST_POISON) != 0 || c.hp * 100 < c.max_hp * Low()) return true;
                hp += c.hp; max += c.max_hp;
            }
            return max > 0 && hp * 100 < max * Total();
        }

        static void Save()
        {
            if (AnyDead()) return;
            fledSinceSave = 0;
            saved ??= new Ps2Game();
            saved.CopyFrom(g);
            // on disk too, so a later run can go on from here (story.ps1 -Fair -Resume)
            if (fairOut != null)
            {
                var image = new byte[PS2_SAVE_SIZE];
                ps2_save_image(saved, image);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(fairOut, "fair-save.bin"), image);
                System.IO.File.WriteAllText(System.IO.Path.Combine(fairOut, "fair-save.txt"), $"{grindTo}");
            }
        }

        /// <summary>After a lost fight: back to the last save, then train harder.</summary>
        static bool forgetTries;                    // after a load: what was tried is worth trying again

        static void LoadSave(string why)
        {
            fairLosses++;
            forgetTries = true;
            g.CopyFrom(saved);
            g.game_mode = GAMEMODE_MAP;
            grindTo = Math.Max(grindTo, MinLevel() + 2);
            // a player loads a moment later or sooner: the dice do not repeat the same loss
            for (int n = wander.Next(1, 64); n > 0; n--) ps2_rng(g);
            Note($"  {why}: loaded the last save (map {g.map}, levels {Levels()}); training to level {grindTo}");
            game.BeginMap();
        }

        static string Levels()
        {
            var s = new List<string>();
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var c = g.chars[g.party[p]];
                s.Add($"{game.GetChar(g.party[p]).Name} {c.level} ({c.hp}/{c.max_hp})");
            }
            return string.Join(", ", s);
        }

        // ---- in town --------------------------------------------------------------------------

        /// <summary>What a player does in each building before leaving it.</summary>
        static void FairScene(int scene)
        {
            switch (scene)
            {
                case SCENE_HOSPITAL:
                {
                    uint money = g.money;
                    ps2_hospital_heal(g, g.scene_param[0]);
                    for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
                        if ((g.chars[g.party[p]].status & ST_POISON) != 0) ps2_hospital_cure(g, g.party[p]);
                    if (money != g.money) heals++;
                    if (Hurt() && !AnyDead()) brokeAt = g.money;
                    Save();
                    break;
                }
                case SCENE_CLONE_LABS:
                    for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
                    {
                        uint who = g.party[p];
                        if (g.chars[who].hp != 0) continue;
                        ps2_clone_lab_revive(g, who);
                        if (g.chars[who].hp != 0) revives++; else brokeAt = g.money;
                    }
                    break;
                case SCENE_WEAPON_STORE: Outfit(PS2_SHOP_WEAPONS); break;
                case SCENE_ARMOR_STORE: Outfit(PS2_SHOP_ARMOR); break;
                case SCENE_ITEM_STORE: Stock(); break;
            }
        }

        static readonly int[] supplies = { ITEM_ESCAPIPE, ITEM_TELEPIPE, ITEM_MONOMATE, ITEM_DIMATE, ITEM_TRIMATE,
                                           ITEM_ANTIDOTE, ITEM_STAR_MIST, ITEM_MOON_DEW };

        /// <summary>Room in the bags, as a player makes it: old gear nobody wears goes first;
        /// mates, pipes and story things stay.</summary>
        static void MakeRoomFair()
        {
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                uint who = g.party[p];
                var c = g.chars[who];
                for (int pass = 0; pass < 2; pass++)
                    for (int slot = c.item_count - 1; slot >= 0 && c.item_count > 10; slot--)
                    {
                        int item = c.items[slot] & 0x7F;
                        if ((c.items[slot] & 0x80) != 0) continue;                         // worn
                        bool story = (ps2_items[item].flags & ITEMF_SELLABLE) == 0 || Array.IndexOf(tools, item) >= 0 ||
                                     item == ITEM_LETTER || item == ITEM_MRURA_LEAF || ps2_item_name(item).StartsWith("NEI");
                        if (story || Array.IndexOf(supplies, item) >= 0) continue;
                        bool gear = ps2_items[item].equip_mask != 0;
                        if (pass == 0 && !gear) continue;                                  // old gear first
                        ps2_remove_item(g, who, (uint)slot);
                    }
            }
        }

        static IEnumerable<byte> StoreStock()
        {
            foreach (byte item in ps2_store_items[g.scene_param[1] % PS2_STORE_COUNT])
                if (item != 0) yield return item;
        }

        // what to keep for the hospital: about one heal of the whole party
        static uint Reserve() => Math.Min(g.money / 5, 300u);

        /// <summary>Buys and wears whatever in this shop beats what each member has on.</summary>
        static void Outfit(int kind)
        {
            if (ps2_shop_enter(g, kind) != 0) return;               // Dezolis without the Magic Cap
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                uint who = g.party[p];
                var c = g.chars[who];
                foreach (int slot in new[] { EQ_RIGHT, EQ_LEFT, EQ_BODY, EQ_HEAD, EQ_LEGS })
                {
                    byte best = 0; int bestGain = 0;
                    foreach (byte item in StoreStock())
                    {
                        var d = ps2_items[item];
                        if ((d.equip_mask & (1 << (int)who)) == 0) continue;
                        if (ps2_shop_price(g, item) + Reserve() > g.money) continue;
                        int gain = Gain(c, item, slot);
                        if (gain > bestGain) { bestGain = gain; best = item; }
                    }
                    if (best == 0 || c.item_count >= 16) continue;
                    if (ps2_shop_buy(g, kind, best, who, false) != PS2_SHOP_OK) continue;
                    purchases++;
                    int at = -1;
                    for (int i = c.item_count - 1; i >= 0 && at < 0; i--) if (c.items[i] == best) at = i;
                    if (at >= 0) ps2_field_equip(g, who, (uint)at, (uint)slot);
                    Note($"  bought and wore {ps2_item_name(best)} for {game.GetChar((int)who).Name} ({g.money} left)");
                }
            }
            ps2_shop_leave(g, kind);
        }

        /// <summary>How much better `item` in `slot` is than what is there now (0: not better or
        /// not for that slot).</summary>
        static int Gain(Ps2Stats c, byte item, int slot)
        {
            var d = ps2_items[item];
            int kind = d.flags & ITEMF_SLOT_MASK;
            int Atk(int s) => ps2_items[c.equip[s] & 0x7F].attack;
            int Def(int s) => ps2_items[c.equip[s] & 0x7F].defense;
            bool twoHanded = (ps2_items[c.equip[EQ_RIGHT] & 0x7F].flags & ITEMF_SLOT_MASK) == SLOT_TWO_HAND;
            switch (slot)
            {
                case EQ_RIGHT:                                      // the weapon hand
                    if (kind == SLOT_TWO_HAND) return d.attack - Atk(EQ_RIGHT) - (twoHanded ? 0 : Def(EQ_LEFT));
                    if (kind == SLOT_ONE_HAND && d.attack > 0) return d.attack - Atk(EQ_RIGHT);
                    return 0;
                case EQ_LEFT:                                       // a shield, beside a one-handed weapon
                    if (twoHanded || kind != SLOT_ONE_HAND || d.attack > 0) return 0;
                    return d.defense - Def(EQ_LEFT) - Atk(EQ_LEFT);
                case EQ_HEAD: return kind == SLOT_HEAD ? d.defense - Def(EQ_HEAD) : 0;
                case EQ_BODY: return kind == SLOT_BODY ? d.defense - Def(EQ_BODY) : 0;
                case EQ_LEGS: return kind == SLOT_FEET ? d.defense - Def(EQ_LEGS) + 1 - (c.equip[EQ_LEGS] != 0 ? 1 : 0) : 0;
            }
            return 0;
        }

        static int Count(int item)
        {
            int n = 0;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var c = g.chars[g.party[p]];
                for (int i = 0; i < c.item_count && i < 16; i++) if ((c.items[i] & 0x7F) == item) n++;
            }
            return n;
        }

        /// <summary>Mates for the road, an Antidote and Escapipes, as money allows.</summary>
        static void Stock()
        {
            if (ps2_shop_enter(g, PS2_SHOP_ITEMS) != 0) return;
            var stock = new List<byte>(StoreStock());
            void Buy(int item, int want)
            {
                if (!stock.Contains((byte)item)) return;
                while (Count(item) < want && ps2_shop_price(g, (byte)item) + Reserve() <= g.money)
                {
                    int p = 0;
                    while (p <= Math.Min((int)g.party_count_m1, 3) && g.chars[g.party[p]].item_count >= 12) p++;
                    if (p > Math.Min((int)g.party_count_m1, 3)) return;
                    if (ps2_shop_buy(g, PS2_SHOP_ITEMS, (byte)item, g.party[p], false) != PS2_SHOP_OK) return;
                    purchases++;
                }
            }
            Buy(ITEM_ESCAPIPE, 2);
            Buy(ITEM_TRIMATE, 4);
            Buy(ITEM_DIMATE, 6);
            Buy(ITEM_MONOMATE, 6);
            Buy(ITEM_ANTIDOTE, 1);
            ps2_shop_leave(g, PS2_SHOP_ITEMS);
        }

        // ---- on the road ----------------------------------------------------------------------

        static bool Use(uint who, int item, uint target)
        {
            var c = g.chars[who];
            for (int i = 0; i < c.item_count && i < 16; i++)
                if ((c.items[i] & 0x7F) == item)
                {
                    g.inventory_offset = (ushort)i;
                    return ps2_field_use_item(g, who, (uint)i, target, new Ps2Facing()) != PS2_FIELD_NO_EFFECT;
                }
            return false;
        }

        /// <summary>Heals the worst hurt with RES (GIRES), then mates and Antidotes.</summary>
        static void FieldHeal()
        {
            for (int round = 0; round < 12; round++)
            {
                uint worst = 0xFF; int worstShare = 100;
                for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
                {
                    var c = g.chars[g.party[p]];
                    if (c.hp == 0) continue;
                    int share = (c.status & ST_POISON) != 0 ? -1 : c.hp * 100 / Math.Max(1, (int)c.max_hp);
                    if (share < worstShare) { worstShare = share; worst = g.party[p]; }
                }
                if (worst == 0xFF || worstShare >= 70) return;
                bool done = false;
                if (worstShare < 0)
                {
                    for (int p = 0; p <= g.party_count_m1 && p < 4 && !done; p++)
                        done = Use(g.party[p], ITEM_ANTIDOTE, worst);
                    if (!done) return;                              // poisoned: only a hospital helps now
                    continue;
                }
                for (int p = 0; p <= g.party_count_m1 && p < 4 && !done; p++)
                {
                    uint healer = g.party[p];
                    if (g.chars[healer].hp == 0) continue;
                    var known = ps2_known_techs(g, healer, false);
                    foreach (byte t in new[] { (byte)TECH_GIRES, (byte)TECH_RES })
                        if (!done && known.Contains(t) && g.chars[healer].tp >= ps2_techs[t].tp)
                            done = ps2_field_use_tech(g, healer, t, worst, new Ps2Facing()) != PS2_FIELD_NO_EFFECT;
                }
                foreach (int item in new[] { ITEM_MONOMATE, ITEM_DIMATE, ITEM_TRIMATE })
                    for (int p = 0; p <= g.party_count_m1 && p < 4 && !done; p++)
                        if (g.chars[g.party[p]].hp != 0) done = Use(g.party[p], item, worst);
                if (!done) return;
            }
        }

        /// <summary>One errand a player would run before going on: heal, revive, train. True if
        /// it did something (the caller plans again).</summary>
        static bool InTown(int map) => (ps2_maps[map % PS2_MAP_COUNT].tileset & 0x0F) == 2;

        /// <summary>The level a player is at by this point of the story: the reference play-through
        /// meets Dark Force at about 27, near the end of the story flags.</summary>
        static int StoryLevel()
        {
            int set = 0;
            for (int i = FLAGS_EVENT + 2; i < FLAGS_EVENT + 0x70; i++) if (g.flags[i] != 0) set++;
            return 4 + set * 2 / 3;
        }

        static bool FairTurn(Reach reach)
        {
            // saving at the Data Memory whenever the party is in town and well
            if (InTown(g.map) && !Hurt()) Save();
            grindTo = Math.Max(grindTo, StoryLevel());
            if (Hurt() || InDungeon()) FieldHeal();                 // in a dungeon: top up as it goes
            // the dead go to a clone lab, the hurt to a hospital; an errand that changes nothing
            // three times running is given up until money comes in
            bool broke = brokeAt >= 0 && g.money <= brokeAt;
            if (!broke && (AnyDead() || HurtAlive()))
            {
                Building best = null; int bestLength = int.MaxValue;
                foreach (var b in reach.buildings.Values)
                {
                    bool wanted = (b.scene == SCENE_CLONE_LABS && AnyDead()) || (b.scene == SCENE_HOSPITAL && HurtAlive());
                    if (!wanted || !reach.steps.TryGetValue(b.fromKey, out var st)) continue;
                    if (st.length < bestLength) { bestLength = st.length; best = b; }
                }
                if (best != null)
                {
                    string before = Levels() + g.money;
                    Note($"  {(best.scene == SCENE_CLONE_LABS ? "to the clone lab" : "to the hospital")} on map {best.map}, {bestLength} steps: {Levels()}");
                    if (!Walk(Path(reach, best.fromKey), out _)) return true;
                    for (int f = 0; f < 40 && game.Mode == GameMode.Map; f++)
                    {
                        After(game.MapFrame(button[best.dir], Buttons.None, false));
                        frames++;
                        if (game.WaitingForAnswer || g.screen_changed != 0) break;
                    }
                    Settle("at the hospital");
                    if (Levels() + g.money == before && ++idleErrands >= 3) { brokeAt = g.money; idleErrands = 0; Note("  the errand changes nothing: given up until money comes in"); }
                    else if (Levels() + g.money != before) idleErrands = 0;
                    return true;
                }
                // in a dungeon with no way to a hospital in sight: out with an Escapipe
                if (g.map >= MAP_ESPER_MANSION_B1 && Count(ITEM_ESCAPIPE) > 0 && Escape()) return true;
            }
            return false;
        }

        static readonly System.Random wander = new System.Random(7);

        /// <summary>Walks to and fro outside town until a fight comes: training.</summary>
        static bool Grind(Reach reach)
        {
            // close to the nearest way out of town, so the hospital stays near
            int edge = int.MaxValue;
            foreach (var st in reach.steps.Values)
                if (!st.to.ride && !InTown(st.to.map)) edge = Math.Min(edge, st.length);
            var spots = new List<int>();
            foreach (var kv in reach.steps)
            {
                var n = kv.Value.to;
                if (n.ride || InTown(n.map)) continue;              // towns have no fights
                // further out while the fights stay easy, where they give more experience
                int reach2 = edge + 10 + Math.Min(easyStreak, 12) * 6;
                if (kv.Value.length < edge + 2 || kv.Value.length > reach2) continue;
                spots.Add(kv.Key);
            }
            if (spots.Count == 0) return false;
            grindWalks++;
            Walk(Path(reach, spots[wander.Next(spots.Count)]), out _);
            if (grindWalks % 200 == 0) Note($"  training: {grindWalks} walks, levels {Levels()}, aiming for {grindTo}, {easyStreak} easy fights in a row");
            return true;
        }

        static string EnemiesLeft(Ps2BattleMenu menu)
        {
            var s = new List<string>();
            for (int e = 0; e < 8; e++)
                if (menu.EnemyUsed(e) && menu.EnemyAlive(e)) s.Add($"{menu.EnemyName(e)} {g.battle.enemies[e].hp}");
            return string.Join(", ", s);
        }

        /// <summary>Orders for the round, as a player gives them with STGY/ORDR: whoever can
        /// heal heals the worst hurt (or the whole party when two or more are low); everyone
        /// else fights. A technique order turns back into an attack once used (the engine).</summary>
        static void BattleOrders()
        {
            int hurt = 0; uint worst = 0xFF; int worstShare = 100;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var c = g.chars[g.party[p]];
                if (c.hp == 0) continue;
                int share = c.hp * 100 / Math.Max(1, (int)c.max_hp);
                if (share < 50) hurt++;
                if (share < worstShare) { worstShare = share; worst = g.party[p]; }
            }
            if (worst == 0xFF || worstShare >= 50) return;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                uint who = g.party[p];
                var c = g.chars[who];
                if (c.hp == 0) continue;
                var known = ps2_known_techs(g, who, true);
                byte[] wanted = hurt >= 2 ? new[] { (byte)TECH_NASAR, (byte)TECH_GISAR, (byte)TECH_SAR, (byte)TECH_GIRES, (byte)TECH_RES }
                                          : new[] { (byte)TECH_NARES, (byte)TECH_GIRES, (byte)TECH_RES };
                foreach (byte tech in wanted)
                {
                    if (!known.Contains(tech) || ps2_battle_check_command(g, who, CMD_TECH, tech) != 0) continue;
                    ps2_battle_set_command(g, who, CMD_TECH, tech, (ushort)worst);
                    return;                                         // one healer a round
                }
            }
        }

        static int PartyHp()
        {
            int hp = 0;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++) hp += g.chars[g.party[p]].hp;
            return hp;
        }

        static int PartyMaxHp()
        {
            int hp = 0;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++) hp += g.chars[g.party[p]].max_hp;
            return Math.Max(1, hp);
        }

        /// <summary>How the fight went: easy (under a tenth of the party's HP) or not.</summary>
        static void FightCost(BattleOutcome outcome)
        {
            int lost = hpBeforeFight - PartyHp();
            if (outcome == BattleOutcome.Won && !AnyDead() && lost * 10 < PartyMaxHp()) easyStreak++;
            else easyStreak = 0;
        }

        /// <summary>Goes on from the last run's save, if there is one.</summary>
        static void Resume()
        {
            string file = System.IO.Path.Combine(fairOut, "fair-save.bin");
            if (!resume || !System.IO.File.Exists(file)) return;
            var image = System.IO.File.ReadAllBytes(file);
            if (ps2_load_from(g, image) == 0) { Note("resume: the save does not load"); return; }
            g.game_mode = GAMEMODE_MAP;
            game.BeginMap();
            string level = System.IO.Path.Combine(fairOut, "fair-save.txt");
            if (System.IO.File.Exists(level) && int.TryParse(System.IO.File.ReadAllText(level), out int to)) grindTo = to;
            Note($"resumed from the last save: map {g.map}, {Levels()}, training to {grindTo}");
        }

        static void FairReport()
        {
            Note($"fair play: {fairLosses} lost fights (loaded the save), {heals} hospital heals, {revives} revived, {purchases} things bought, {grindWalks} training walks");
            Note($"party: {Levels()}; money {g.money}");
        }
    }
}
