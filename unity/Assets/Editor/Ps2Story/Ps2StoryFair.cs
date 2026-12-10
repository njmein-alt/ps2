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
        static int easyStreak, bossLogs;                      // fights in a row that cost the party little
        static int hpBeforeFight;

        const int MaxLevel = 50;                    // the game's highest level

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
            grindTo = Math.Min(MaxLevel, Math.Max(grindTo, MinLevel() + 1));
        }

        /// <summary>In a dungeon (not a town, not the open land): pressing on, the party heals
        /// with mates and RES on the way and turns back only when low. Near town it heals
        /// early and often, as the reference player does, and sets out healed.</summary>
        static bool InDungeon() => !InTown(g.map) && g.map != MAP_MOTA_OVERWORLD && g.map != MAP_DEZOLIS_SKURE;
        static int Low() => InDungeon() ? 35 : 60;           // percent of one member's HP
        static int Total() => InDungeon() ? 50 : 85;         // percent of the party's HP

        /// <summary>A living member hurt or poisoned, or a healer short of TP for two
        /// NASARs: a hospital helps.</summary>
        static bool HurtAlive()
        {
            int hp = 0, max = 0;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var c = g.chars[g.party[p]];
                if (c.hp == 0) continue;
                if (ps2_known_techs(g, g.party[p], true).Contains((byte)TECH_NASAR) && c.tp < 2 * ps2_techs[TECH_NASAR].tp) return true;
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
            grindTo = Math.Min(MaxLevel, Math.Max(grindTo, MinLevel() + 2));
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
            // on Dezolis the people understand only a Rolf in the Magic Cap: he puts it on to go
            // in (and the best helmet back on afterwards, with the rest of the gear)
            if (ps2_dezolis_without_cap(g))
            {
                var r = g.chars[CHAR_ROLF];
                for (int i = 0; i < r.item_count && i < 16; i++)
                {
                    int item = r.items[i] & 0x7F;
                    if (item != ITEM_MAGIC_CAP && item != ITEM_MOGIC_CAP) continue;
                    ps2_field_equip(g, CHAR_ROLF, (uint)i, EQ_HEAD);
                    break;
                }
            }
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
                        bool outgrown = (item == ITEM_MONOMATE && MinLevel() >= 30) || (item == ITEM_DIMATE && MinLevel() >= 40);
                        if (story || (Array.IndexOf(supplies, item) >= 0 && !outgrown)) continue;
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
                case EQ_RIGHT:                                      // the weapon hand: attack counts double
                {
                    int Worth(int atk, int def) => 2 * atk + def;
                    int now = Worth(Atk(EQ_RIGHT), Def(EQ_RIGHT)) + (twoHanded ? 0 : Worth(Atk(EQ_LEFT), Def(EQ_LEFT)));
                    // the Nei weapons first, as the guides say (the Neishot hits every enemy; a
                    // knife and shield add up to more by the numbers but deal a fifth of its damage)
                    if (d.attack > Atk(EQ_RIGHT) && ps2_item_name(item).StartsWith("NEI") && (kind == SLOT_TWO_HAND || kind == SLOT_ONE_HAND))
                        return 1000;
                    if (ps2_item_name((byte)(c.equip[EQ_RIGHT] & 0x7F)).StartsWith("NEI")) return 0;
                    if (kind == SLOT_TWO_HAND) return Worth(d.attack, d.defense) - now;
                    if (kind == SLOT_ONE_HAND && d.attack > 0)
                        return Worth(d.attack, d.defense) - Worth(Atk(EQ_RIGHT), Def(EQ_RIGHT)) - (twoHanded ? Worth(0, 0) : 0);
                    return 0;
                }
                case EQ_LEFT:                                       // a shield, beside a one-handed weapon
                    if (twoHanded || kind != SLOT_ONE_HAND || d.attack > 0) return 0;
                    return d.defense - Def(EQ_LEFT) - Atk(EQ_LEFT);
                case EQ_HEAD: return kind == SLOT_HEAD ? d.defense - Def(EQ_HEAD) : 0;
                case EQ_BODY: return kind == SLOT_BODY ? d.defense - Def(EQ_BODY) : 0;
                case EQ_LEGS: return kind == SLOT_FEET ? d.defense - Def(EQ_LEGS) + 1 - (c.equip[EQ_LEGS] != 0 ? 1 : 0) : 0;
            }
            return 0;
        }

        /// <summary>Wears the best gear anyone carries (found in chests, like the Nei gear, or
        /// bought), handing it over first if it is in someone else's bag, as with GIVE and EQP.</summary>
        static void EquipBest()
        {
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                uint who = g.party[p];
                var c = g.chars[who];
                if (c.hp == 0) continue;
                foreach (int slot in new[] { EQ_RIGHT, EQ_LEFT, EQ_BODY, EQ_HEAD, EQ_LEGS })
                {
                    uint fromWho = 0xFF; int fromAt = -1, bestGain = 0;
                    for (int q = 0; q <= g.party_count_m1 && q < 4; q++)
                    {
                        uint holder = g.party[q];
                        var h = g.chars[holder];
                        for (int i = 0; i < h.item_count && i < 16; i++)
                        {
                            if ((h.items[i] & 0x80) != 0) continue;                 // worn by its holder
                            byte item = (byte)(h.items[i] & 0x7F);
                            if ((ps2_items[item].equip_mask & (1 << (int)who)) == 0) continue;
                            int gain = Gain(c, item, slot);
                            if (gain > bestGain) { bestGain = gain; fromWho = holder; fromAt = i; }
                        }
                    }
                    if (fromAt < 0) continue;
                    byte chosen = (byte)(g.chars[fromWho].items[fromAt] & 0x7F);
                    int at = fromAt;
                    if (fromWho != who)
                    {
                        if (c.item_count >= 16 || g.chars[fromWho].hp == 0) continue;
                        ps2_field_give_item(g, fromWho, (uint)fromAt, who);
                        at = -1;
                        for (int i = c.item_count - 1; i >= 0 && at < 0; i--) if (c.items[i] == chosen) at = i;
                        if (at < 0) continue;
                    }
                    if (ps2_field_equip(g, who, (uint)at, (uint)slot) == PS2_FIELD_USED)
                        Note($"  {game.GetChar((int)who).Name} wears {ps2_item_name(chosen)}");
                }
            }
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
            ushort refused = ps2_shop_enter(g, PS2_SHOP_ITEMS);
            var stock = new List<byte>(StoreStock());
            var bags = new List<string>();
            for (int q = 0; q <= Math.Min((int)g.party_count_m1, 3); q++) bags.Add(g.chars[g.party[q]].item_count.ToString());
            Note($"  item shop {g.scene_param[1]} on map {g.map}: refused {refused:X4}, sells [{string.Join(",", stock.ConvertAll(i => ps2_item_name(i)))}], money {g.money}, bags {string.Join("/", bags)}, Trimates {Count(ITEM_TRIMATE)}");
            if (refused != 0) return;
            void Buy(int item, int want)
            {
                if (!stock.Contains((byte)item)) return;
                while (Count(item) < want && ps2_shop_price(g, (byte)item) + Reserve() <= g.money)
                {
                    // to whoever holds fewest of it, so that one cursed member does not hold them all
                    int p = -1, fewest = int.MaxValue;
                    for (int q = 0; q <= Math.Min((int)g.party_count_m1, 3); q++)
                    {
                        var c = g.chars[g.party[q]];
                        if (c.item_count >= 12) continue;
                        int have = 0;
                        for (int i = 0; i < c.item_count && i < 16; i++) if ((c.items[i] & 0x7F) == item) have++;
                        if (have < fewest || (have == fewest && c.item_count < g.chars[g.party[p]].item_count)) { fewest = have; p = q; }
                    }
                    if (p < 0) return;
                    int result = ps2_shop_buy(g, PS2_SHOP_ITEMS, (byte)item, g.party[p], false);
                    if (result != PS2_SHOP_OK) { Note($"    buying {ps2_item_name(item)}: {result}"); return; }
                    purchases++;
                }
            }
            Buy(ITEM_ESCAPIPE, 2);
            Buy(ITEM_TELEPIPE, 2);
            // the small mates only while they still matter: bag room goes to Trimates later
            Buy(ITEM_TRIMATE, 8);
            Buy(ITEM_DIMATE, MinLevel() < 35 ? 6 : 0);
            Buy(ITEM_MONOMATE, MinLevel() < 20 ? 6 : 0);
            Buy(ITEM_ANTIDOTE, 1);
            Buy(ITEM_STAR_MIST, 8);                                 // the whole party healed in a fight
            Buy(ITEM_MOON_DEW, 3);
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
        static void FieldHeal(int upTo = 70)
        {
            // the fallen first: REVER (or a Moon Dew)
            for (int d = 0; d <= g.party_count_m1 && d < 4; d++)
            {
                uint dead = g.party[d];
                if (g.chars[dead].hp != 0) continue;
                bool revived = false;
                for (int p = 0; p <= g.party_count_m1 && p < 4 && !revived; p++)
                {
                    uint who = g.party[p];
                    if (g.chars[who].hp == 0) continue;
                    if (ps2_known_techs(g, who, false).Contains((byte)TECH_REVER) && g.chars[who].tp >= ps2_techs[TECH_REVER].tp)
                        revived = ps2_field_use_tech(g, who, TECH_REVER, dead, new Ps2Facing()) != PS2_FIELD_NO_EFFECT;
                    if (!revived) revived = Use(who, ITEM_MOON_DEW, dead);
                }
                if (revived) Note($"  revived {game.GetChar((int)dead).Name} in the field");
            }
            for (int round = 0; round < 24; round++)
            {
                uint worst = 0xFF; int worstShare = 100;
                for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
                {
                    var c = g.chars[g.party[p]];
                    if (c.hp == 0) continue;
                    int share = (c.status & ST_POISON) != 0 ? -1 : c.hp * 100 / Math.Max(1, (int)c.max_hp);
                    if (share < worstShare) { worstShare = share; worst = g.party[p]; }
                }
                if (worst == 0xFF || worstShare >= upTo) return;
                bool done = false;
                if (worstShare < 0)
                {
                    for (int p = 0; p <= g.party_count_m1 && p < 4 && !done; p++)
                        done = Use(g.party[p], ITEM_ANTIDOTE, worst);
                    if (!done) return;                              // poisoned: only a hospital helps now
                    continue;
                }
                foreach (int item in new[] { ITEM_MONOMATE, ITEM_DIMATE })      // Trimates are kept for the fights
                    for (int p = 0; p <= g.party_count_m1 && p < 4 && !done; p++)
                        if (g.chars[g.party[p]].hp != 0) done = Use(g.party[p], item, worst);
                for (int p = 0; p <= g.party_count_m1 && p < 4 && !done; p++)
                {
                    uint healer = g.party[p];
                    if (g.chars[healer].hp == 0) continue;
                    var known = ps2_known_techs(g, healer, false);
                    foreach (byte t in new[] { (byte)TECH_GIRES, (byte)TECH_RES })
                        if (!done && known.Contains(t) && g.chars[healer].tp >= ps2_techs[t].tp)
                            done = ps2_field_use_tech(g, healer, t, worst, new Ps2Facing()) != PS2_FIELD_NO_EFFECT;
                }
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
            EquipBest();                                            // anything better found on the way
            if (InTown(g.map) && !Hurt()) Save();
            grindTo = Math.Min(MaxLevel, Math.Max(grindTo, StoryLevel()));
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
            // short of Trimates for the fights ahead: to the nearest item shop (now and then)
            if (Count(ITEM_TRIMATE) < 6 && g.money > 5000 && ++restockClock >= 50)
            {
                restockClock = 0;
                Building shop = null; int shopLength = int.MaxValue;
                foreach (var kv in reach.buildings)
                {
                    var b = kv.Value;
                    if (b.scene != SCENE_ITEM_STORE || !reach.steps.TryGetValue(b.fromKey, out var st) || st.length >= shopLength) continue;
                    // only a shop that sells them (the key ends with the shop's stock list number)
                    string[] parts = kv.Key.Split(' ');
                    if (!int.TryParse(parts[parts.Length - 1], out int stock) ||
                        Array.IndexOf(ps2_store_items[stock % PS2_STORE_COUNT], (byte)ITEM_TRIMATE) < 0) continue;
                    shopLength = st.length; shop = b;
                }
                if (shop != null)
                {
                    Note($"  to the item shop on map {shop.map}, {shopLength} steps: {Count(ITEM_TRIMATE)} Trimates");
                    if (!Walk(Path(reach, shop.fromKey), out _)) return true;
                    for (int f = 0; f < 40 && game.Mode == GameMode.Map; f++)
                    {
                        After(game.MapFrame(button[shop.dir], Buttons.None, false));
                        frames++;
                        if (game.WaitingForAnswer || g.screen_changed != 0) break;
                    }
                    Settle("at the item shop");
                    return true;
                }
            }
            return false;
        }

        static int restockClock = 49;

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

        /// <summary>Orders for the round, as a player gives them with STGY/ORDR. The strongest
        /// hitter always fights; the others heal when needed: a Star Mist (NASAR) when the party
        /// is low, a Moon Dew for the fallen, else a healing technique or a Trimate for the worst
        /// hurt. A technique or item order turns back into an attack once used (the engine).</summary>
        static void BattleOrders(bool boss)
        {
            int alive = 0, low = 0, hp = 0, max = 0; uint worst = 0xFF, dead = 0xFF; int worstShare = 100;
            uint hitter = 0xFF; int bestAttack = -1;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                uint who = g.party[p];
                var c = g.chars[who];
                max += c.max_hp;
                if (c.hp == 0) { dead = who; continue; }
                alive++; hp += c.hp;
                int share = c.hp * 100 / Math.Max(1, (int)c.max_hp);
                if (share < 50) low++;
                if (share < worstShare) { worstShare = share; worst = who; }
                if (c.attack_mod > bestAttack) { bestAttack = c.attack_mod; hitter = who; }
            }
            if (alive == 0) return;
            // a boss's blow can take a quarter of everyone's HP: heal the whole party early, with
            // two healers, so that a curse on one does not leave the party unhealed
            // (in ordinary fights later, so that TP and Trimates last until the bosses)
            bool partyLow = boss ? hp * 100 < max * 75 || low >= 1 : hp * 100 < max * 50 || low >= 2;
            int healers = partyLow ? 2 : 1;
            bool twice = partyLow;
            var busy = new HashSet<uint> { hitter };
            bool Order(ushort cmd, byte arg, uint target)
            {
                for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
                {
                    uint who = g.party[p];
                    if (busy.Contains(who) || g.chars[who].hp == 0) continue;
                    if (!CanAct(g.chars[who])) continue;                // cursed or paralysed: may not act
                    if (cmd == CMD_ITEM && !Holds(who, arg)) continue;
                    if (cmd == CMD_TECH && (!ps2_known_techs(g, who, true).Contains(arg) || ps2_battle_check_command(g, who, CMD_TECH, arg) != 0)) continue;
                    ps2_battle_set_command(g, who, cmd, arg, (ushort)target);
                    busy.Add(who);
                    return true;
                }
                return false;
            }
            bool Heal(uint target, bool all)
            {
                if (all && (Order(CMD_ITEM, ITEM_STAR_MIST, target) || Order(CMD_TECH, TECH_NASAR, target) || Order(CMD_TECH, TECH_GISAR, target))) return true;
                if (!boss)                                          // Trimates are for the bosses
                    return Order(CMD_TECH, TECH_GIRES, target) || Order(CMD_ITEM, ITEM_DIMATE, target) || Order(CMD_TECH, TECH_RES, target);
                // nobody else can heal everyone: the hitter does, if he holds a Star Mist
                if (all && busy.Remove(hitter) && Order(CMD_ITEM, ITEM_STAR_MIST, target)) return true;
                busy.Add(hitter);
                return Order(CMD_TECH, TECH_NARES, target) || Order(CMD_ITEM, ITEM_TRIMATE, target) ||
                       Order(CMD_TECH, TECH_GIRES, target) || Order(CMD_ITEM, ITEM_DIMATE, target) || Order(CMD_TECH, TECH_RES, target);
            }
            for (int n = 0; n < healers; n++)
            {
                if (dead != 0xFF && (Order(CMD_ITEM, ITEM_MOON_DEW, dead) || Order(CMD_TECH, TECH_REVER, dead))) { dead = 0xFF; continue; }
                if (partyLow)
                {
                    // the whole party at once if anyone can; else one by one, worst first, with
                    // Trimates and Dimates (no shop sells Star Mists)
                    if (Heal(worst, true)) { partyLow = twice && n == 0; continue; }
                    foreach (uint target in WorstFirst()) if (g.chars[target].hp * 100 < g.chars[target].max_hp * 75) Heal(target, false);
                    // nobody else free to heal (Dark Force's curse): the hitter heals the worst
                    if (busy.Count == 1 && busy.Remove(hitter) && !Heal(worst, false)) busy.Add(hitter);
                    break;
                }
                if (worstShare < 50) { if (!Heal(worst, false)) break; worstShare = 100; continue; }
            }
            if (!boss) return;
            busy.Remove(hitter);                                    // the hitter too may use a technique now
            // a boss: whoever is not healing uses their strongest attack technique (MEGID first);
            // the party's healers keep their TP for healing
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                uint who = g.party[p];
                var c = g.chars[who];
                if (busy.Contains(who) || c.hp == 0) continue;
                var known = ps2_known_techs(g, who, true);
                if (known.Contains((byte)TECH_NASAR) || known.Contains((byte)TECH_GISAR)) continue;
                byte best = 0; int bestPower = 50;
                foreach (byte tech in known)
                {
                    var d = ps2_techs[tech & 63];
                    if ((d.flags & TECHF_ENEMY_TARGET) == 0 || ps2_battle_check_command(g, who, CMD_TECH, tech) != 0) continue;
                    // Megid (400 to every enemy) halves everyone else's HP: only with the others
                    // healthy and a whole-party heal (Nasar, Gisar or a Star Mist) ready after it
                    if (tech == TECH_MEGID && !MegidSafe(who)) continue;
                    if (tech == TECH_MEGID) { best = tech; break; }
                    int power = d.power == 255 ? 0 : d.power;
                    if (power > bestPower) { bestPower = power; best = tech; }
                }
                if (best != 0) ps2_battle_set_command(g, who, CMD_TECH, best, g.battle.cmd[who & 7].target);
            }
        }

        static bool MegidSafe(uint caster)
        {
            bool healer = false;
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                uint who = g.party[p];
                var c = g.chars[who];
                if (who == caster || c.hp == 0) continue;
                if (c.hp * 100 < c.max_hp * 70) return false;
                if (!CanAct(c)) continue;
                if (Holds(who, ITEM_STAR_MIST)) healer = true;
                foreach (byte t in new[] { (byte)TECH_NASAR, (byte)TECH_GISAR })
                    if (ps2_known_techs(g, who, true).Contains(t) && ps2_battle_check_command(g, who, CMD_TECH, t) == 0) healer = true;
            }
            return healer;
        }

        /// <summary>Whether a member acts this round (engine: char turn, loc_1C5E). Paralysis
        /// costs turns; Dark Force's curse costs turns only while its kind is 1-3 (kinds 4-6
        /// clear after one turn, kind 0 lets the member act).</summary>
        static bool CanAct(Ps2Stats c)
        {
            if (c.paralyze == 0) return (c.status & ST_ASLEEP) == 0;
            if ((c.paralyze & PAR_CURSE) == 0) return false;
            return (c.paralyze & 7) == 0;
        }

        static List<uint> WorstFirst()
        {
            var list = new List<uint>();
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++) if (g.chars[g.party[p]].hp != 0) list.Add(g.party[p]);
            list.Sort((a, b) => (g.chars[a].hp * 1000 / Math.Max(1, (int)g.chars[a].max_hp)).CompareTo(g.chars[b].hp * 1000 / Math.Max(1, (int)g.chars[b].max_hp)));
            return list;
        }

        /// <summary>Fit for a boss: everyone up, the party nearly full, the healers' TP ready.</summary>
        static bool Ready()
        {
            if (AnyDead() || Count(ITEM_TRIMATE) < 6) return false;    // Trimates: healing when the healer is cursed
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                var c = g.chars[g.party[p]];
                if (ps2_known_techs(g, g.party[p], true).Contains((byte)TECH_NASAR) && c.tp < ps2_techs[TECH_NASAR].tp) return false;
            }
            return PartyHp() * 100 >= PartyMaxHp() * 90;
        }

        /// <summary>Back to town (the last Data Memory's) with a Telepipe.</summary>
        static bool Telepipe()
        {
            for (int p = 0; p <= g.party_count_m1 && p < 4; p++)
            {
                uint who = g.party[p];
                var c = g.chars[who];
                if (c.hp == 0) continue;
                for (int i = 0; i < c.item_count && i < 16; i++)
                    if ((c.items[i] & 0x7F) == ITEM_TELEPIPE)
                    {
                        g.inventory_offset = (ushort)i;
                        int before = g.map;
                        if (ps2_field_use_item(g, who, (uint)i, who, new Ps2Facing()) != PS2_FIELD_MAP_CHANGED) return false;
                        Note($"  used TELEPIPE on map {before}");
                        Settle("after the Telepipe");
                        return true;
                    }
            }
            return false;
        }

        /// <summary>Before a story spot in Noah (where the last bosses wait): ready, or made
        /// ready in the field, or back to town to heal.</summary>
        static bool NotReadyForBoss()
        {
            if (Ready()) return false;
            FieldHeal(92);
            if (Ready()) return false;
            if (Telepipe()) return true;
            return Escape();
        }

        static bool Holds(uint who, int item)
        {
            var c = g.chars[who];
            for (int i = 0; i < c.item_count && i < 16; i++) if ((c.items[i] & 0x7F) == item) return true;
            return false;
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
            if (System.IO.File.Exists(level) && int.TryParse(System.IO.File.ReadAllText(level), out int to)) grindTo = Math.Min(MaxLevel, to);
            Note($"resumed from the last save: map {g.map}, {Levels()}, training to {grindTo}");
        }

        static void FairReport()
        {
            Note($"fair play: {fairLosses} lost fights (loaded the save), {heals} hospital heals, {revives} revived, {purchases} things bought, {grindWalks} training walks");
            Note($"party: {Levels()}; money {g.money}");
        }
    }
}
