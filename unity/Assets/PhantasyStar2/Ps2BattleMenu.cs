// Ps2BattleMenu.cs - the battle menu and what happens in a battle, as text. No
// drawing: a view feeds it newly pressed buttons and shows Message or Options.
//
//   var battle = new Ps2BattleMenu(session, formation);   // starts the battle
//   battle.Press(pressed);                                 // once per press
//   if (battle.Done) { /* battle.Outcome; session.Mode says where the game goes */ }
//
// As in the original, every character has a standing order. FIGHT plays one round
// with those orders, ORDERS changes them, RUN tries to escape. The engine resolves
// a whole round at once; its events are queued as text pages, so the HP figures
// already show the end of the round while the pages are read.
using System;
using System.Collections.Generic;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public enum BattleOutcome { None, Won, Fled, Defeated, GameOver }

    public sealed class Ps2BattleMenu : IDisposable
    {
        enum State { Top, Strategy, Who, What, Tech, Item, TargetGroup, TargetCharacter, Over }

        readonly Ps2Session session;
        readonly Ps2Game g;
        readonly Queue<string> pages = new Queue<string>();
        readonly List<string> options = new List<string>();
        readonly List<int> values = new List<int>();          // what each option stands for
        readonly int[] charHp = new int[Ids.PS2_CHAR_COUNT];
        readonly int[] enemyHp = new int[16];
        State state;
        int who;                    // the character being given an order
        ushort command, argument;   // the order being built

        public int Formation { get; }
        public BattleOutcome Outcome { get; private set; }
        /// <summary>The battle is over and every page has been read.</summary>
        public bool Done => state == State.Over && pages.Count == 0;
        /// <summary>The fight is over (its last pages may still be up).</summary>
        public bool Over => state == State.Over;
        /// <summary>The page to show, or null when the menu is showing.</summary>
        public string Message => pages.Count > 0 ? pages.Peek() : null;
        public int PendingPages => pages.Count;
        public string Title { get; private set; }
        public IReadOnlyList<string> Options => options;
        public int Cursor { get; private set; }
        /// <summary>The value behind the highlighted option (character id, item slot, ...).</summary>
        public int CursorValue => values.Count > 0 ? values[Cursor] : 0;
        public int Rounds { get; private set; }

        /// <summary>What the battle picture shows with the current page (or, with no page, the
        /// command phase): the action to animate on its first page, and who is standing.</summary>
        public BattleShot Shot => shots.Count > 0 ? shots.Peek() : Still();
        /// <summary>Goes up each time a page is turned: the picture's animation starts again.</summary>
        public int ShotNumber { get; private set; }

        readonly Queue<BattleShot> shots = new Queue<BattleShot>();
        BattleShot next;            // the action whose first page is about to be queued

        readonly Queue<int[]> stats = new Queue<int[]>();

        /// <summary>A character's HP and TP as the page on show has them (a round's pages are
        /// queued once the rules have run: the boxes must not show its end before its blows).</summary>
        public int ShownHp(int character) => stats.Count > 0 ? stats.Peek()[2 * character] : g.chars[character].hp;
        public int ShownTp(int character) => stats.Count > 0 ? stats.Peek()[2 * character + 1] : g.chars[character].tp;

        void Page(string text)
        {
            if (pages.Count == 0) ShotNumber++;             // a page comes up: its picture starts
            pages.Enqueue(text);
            shots.Enqueue(next ?? Still());
            var st = new int[2 * Ids.PS2_CHAR_COUNT];        // the round is worked out at once: what each page's boxes show
            for (int i = 0; i < Ids.PS2_CHAR_COUNT; i++) { st[2 * i] = g.chars[i].hp; st[2 * i + 1] = g.chars[i].tp; }
            stats.Enqueue(st);
            next = null;
        }

        /// <summary>Who is standing now, with no action.</summary>
        BattleShot Still()
        {
            var s = new BattleShot();
            for (int f = 0; f < 8; f++)
                if (g.battle.fighter[8 + f].obj_id != 0 && g.battle.enemies[f].hp != 0) s.enemies |= 1 << f;
            for (int p = 0; p <= System.Math.Min((int)g.party_count_m1, 3); p++)
                if (g.chars[g.party[p]].hp != 0) s.party |= 1 << p;
            return s;
        }

        public Ps2BattleMenu(Ps2Session session, int formation)
        {
            this.session = session;
            g = session.Game;
            Formation = formation;
            bool ambush = Ps2.ps2_battle_start(g, (ushort)formation);
            Remember();
            session.Message += OnMessage;
            session.BattleActionPlayed += OnAction;
            session.BattleDeath += OnDeath;
            Page(EnemySummary() + "\nappeared!");
            if (ambush)
            {
                Page("The enemies strike first!");
                Finish(Ps2.ps2_battle_enemies_round(g));
            }
            else Top();
        }

        public void Dispose()
        {
            session.Message -= OnMessage;
            session.BattleActionPlayed -= OnAction;
            session.BattleDeath -= OnDeath;
        }

        // ---- input ---------------------------------------------------------------------

        public void Press(Buttons pressed)
        {
            if (pages.Count > 0)
            {
                if ((pressed & (Buttons.A | Buttons.B)) != 0) { pages.Dequeue(); shots.Dequeue(); stats.Dequeue(); ShotNumber++; }
                return;
            }
            if (state == State.Over || options.Count == 0) return;
            if ((pressed & Buttons.Up) != 0) Cursor = (Cursor + options.Count - 1) % options.Count;
            if ((pressed & Buttons.Down) != 0) Cursor = (Cursor + 1) % options.Count;
            if ((pressed & Buttons.A) != 0) Choose(CursorValue);
            else if ((pressed & Buttons.B) != 0) Back();
        }

        void Back()
        {
            switch (state)
            {
                case State.Strategy: Top(); break;
                case State.Who: Strategy(); break;
                case State.What: Who(); break;
                case State.Tech:
                case State.Item: What(); break;
                case State.TargetGroup:
                case State.TargetCharacter:
                    if (command == CMD_ITEM) Items();
                    else if (command == CMD_TECH) Techs();
                    else What();
                    break;
            }
        }

        void Choose(int v)
        {
            switch (state)
            {
                case State.Top:
                    if (v == 0) Fight();
                    else Strategy();
                    break;
                case State.Strategy:
                    if (v == 1) Who();
                    else Run();
                    break;
                case State.Who:
                    if (v < 0) { Top(); break; }
                    who = v;
                    What();
                    break;
                case State.What:
                    command = (ushort)v;
                    argument = 0;
                    if (command == CMD_ITEM) { if (Allowed(0)) Items(); }
                    else if (command == CMD_TECH)
                    {
                        if (Ps2.ps2_known_techs(g, (uint)who, true).Count == 0) Refused(0x1207);
                        else Techs();
                    }
                    else if (Allowed(0))
                    {
                        if (command == CMD_ATTACK && BothGroups()) TargetGroup();
                        else Give(0);
                    }
                    break;
                case State.Tech:
                    argument = (ushort)v;
                    if (Allowed(argument)) Aim(argument);          // not enough TP is refused
                    break;
                case State.Item:
                    argument = (ushort)(g.chars[who].items[v] & 0x7F);
                    ItemChosen();
                    break;
                case State.TargetGroup:
                case State.TargetCharacter:
                    Give((ushort)v);
                    break;
            }
        }

        bool Allowed(ushort arg)
        {
            ushort why = Ps2.ps2_battle_check_command(g, (uint)who, command, arg);
            if (why == 0) return true;
            Refused(why);
            return false;
        }

        void Refused(int script)
        {
            string line = Ps2Text.Raw(script) ?? "Can't do that.";
            foreach (var page in line.Replace("{char}", Name(who)).Replace("\\n", "\n").Split(new[] { "\\p" }, StringSplitOptions.None))
                Page(page);
        }

        void ItemChosen()
        {
            int tech = Ps2.ps2_battle_item_tech((byte)argument, out bool selfOnly);
            if (tech < 0 || selfOnly) { Give(0); return; }       // nothing to aim
            Aim(tech);
        }

        /// <summary>Asks for the target a technique needs, if any, then gives the order.</summary>
        void Aim(int tech)
        {
            int flags = Ps2.ps2_techs[tech & 63].flags;
            if ((flags & TECHF_ENEMY_TARGET) != 0)
            {
                if (BothGroups() && (flags & TECHF_TARGET_MASK) != 0) TargetGroup(); else Give(0);
            }
            else if ((flags & TECHF_TARGET_MASK) != 0) TargetCharacter();
            else Give(0);
        }

        void Give(ushort target)
        {
            Ps2.ps2_battle_set_command(g, (uint)who, command, argument, target);
            Who(who);
        }

        // ---- menus ---------------------------------------------------------------------

        void Menu(State next, string title)
        {
            state = next;
            Title = title;
            options.Clear();
            values.Clear();
            Cursor = 0;
        }

        void Add(string label, int value)
        {
            options.Add(label);
            values.Add(value);
        }

        void Top()
        {
            Menu(State.Top, "");
            Add("FGHT", 0);
            Add("STGY", 3);
        }

        /// <summary>STGY: the same box then offers ORDR / RUN (asm: loc_EB52, WinID_BattleOptions2).</summary>
        void Strategy()
        {
            Menu(State.Strategy, "");
            Add("ORDR", 1);
            Add("RUN", 2);
        }

        /// <summary>The two choices of the box in the middle of the bottom row (FGHT / STGY, or
        /// ORDR / RUN once STGY is chosen), and whether they are being chosen now.</summary>
        public string[] BoxLabels => state == State.Top || state == State.Over ? new[] { "FGHT", "STGY" } : new[] { "ORDR", "RUN" };
        public bool ChoosingInBox => pages.Count == 0 && (state == State.Top || state == State.Strategy);

        void Who(int highlight = -1)
        {
            Menu(State.Who, "Whose order?");
            for (int p = 0; p <= Math.Min((int)g.party_count_m1, 3); p++)
            {
                int id = g.party[p];
                if (g.chars[id].hp == 0) continue;
                if (id == highlight) Cursor = options.Count;
                Add($"{Name(id),-5} {Order(id)}", id);
            }
            Add("Done", -1);
        }

        void What()
        {
            Menu(State.What, Name(who));
            Add("ATTACK", CMD_ATTACK);
            Add("TECHNIQUE", CMD_TECH);
            Add("ITEM", CMD_ITEM);
            Add("DEFEND", CMD_DEFEND);
        }

        void Techs()
        {
            Menu(State.Tech, $"{Name(who)}: technique  (TP {g.chars[who].tp})");
            foreach (byte t in Ps2.ps2_known_techs(g, (uint)who, true))
                Add($"{Ps2.ps2_tech_name(t),-6} {Ps2.ps2_techs[t & 63].tp} TP", t);
        }

        void Items()
        {
            Menu(State.Item, Name(who) + ": which item?");
            Ps2Stats c = g.chars[who];
            for (int i = 0; i < c.item_count && i < PS2_MAX_ITEMS; i++)
                Add(Ps2.ps2_item_name(c.items[i] & 0x7F) + ((c.items[i] & 0x80) != 0 ? " (worn)" : ""), i);
        }

        void TargetGroup()
        {
            Menu(State.TargetGroup, "Which enemies?");
            for (int grp = 0; grp < 2; grp++)
                Add($"{Ps2.ps2_enemy_name(g.battle.enemy_id[grp])} x{g.battle.enemy_num[grp] + 1}",
                    grp == 0 ? 0 : g.battle.group2_start);
        }

        void TargetCharacter()
        {
            Menu(State.TargetCharacter, "On whom?");
            for (int p = 0; p <= Math.Min((int)g.party_count_m1, 3); p++)
            {
                int id = g.party[p];
                Add($"{Name(id),-5} HP {g.chars[id].hp}/{g.chars[id].max_hp}", id);
            }
        }

        bool BothGroups() => g.battle.enemy_num[0] >= 0 && g.battle.enemy_num[1] >= 0;

        string Order(int id)
        {
            Ps2BattleCmd c = g.battle.cmd[id];
            string what;
            switch (c.command)
            {
                case CMD_ATTACK: what = "attack"; break;
                case CMD_TECH: what = Ps2.ps2_tech_name(c.arg); break;
                case CMD_ITEM: what = "use " + Ps2.ps2_item_name(c.arg & 0x7F); break;
                default: what = "defend"; break;
            }
            return what;
        }

        // ---- the round -----------------------------------------------------------------

        void Fight()
        {
            Rounds++;
            Finish(Ps2.ps2_battle_round(g));
        }

        void Run()
        {
            if (Ps2.ps2_battle_try_run(g)) Finish(PS2_BATTLE_ESCAPED);
            else { Rounds++; Finish(Ps2.ps2_battle_enemies_round(g)); }
        }

        void Finish(int result)
        {
            if (result == PS2_BATTLE_CONTINUE) { Top(); return; }
            Menu(State.Over, "");
            if (result == PS2_BATTLE_WON)
            {
                Outcome = BattleOutcome.Won;
                Ps2.ps2_battle_victory(g);
            }
            else if (result == PS2_BATTLE_LOST)
            {
                Outcome = Ps2.ps2_battle_defeat(g) ? BattleOutcome.GameOver : BattleOutcome.Defeated;
            }
            else
            {
                Outcome = BattleOutcome.Fled;
                Ps2.ps2_battle_escaped(g);
            }
            Dispose();
        }

        // ---- what the engine reports ---------------------------------------------------

        public string Name(int character) => session.GetChar(character & 7).Name;

        /// <summary>An enemy slot's name, lettered when its group has more than one.</summary>
        public string EnemyName(int slot)
        {
            int group = g.battle.fighter[8 + (slot & 7)].fighter_id;
            string name = Ps2.ps2_enemy_name(g.battle.enemy_id[group == 0 ? 0 : 1]);
            int index = 0, count = 0;
            for (int s = 0; s < 8; s++)
            {
                if (g.battle.enemies[s].max_hp == 0 || g.battle.fighter[8 + s].fighter_id != group) continue;
                if (s < slot) index++;
                count++;
            }
            return count > 1 ? name + " " + (char)('A' + index) : name;
        }

        public int EnemyId(int slot) => g.battle.enemy_id[g.battle.fighter[8 + (slot & 7)].fighter_id == 0 ? 0 : 1];

        /// <summary>A slot that has held an enemy in this battle.</summary>
        public bool EnemyUsed(int slot) => g.battle.enemies[slot & 7].max_hp != 0;

        public bool EnemyAlive(int slot) => g.battle.fighter[8 + (slot & 7)].obj_id != 0 && g.battle.enemies[slot & 7].hp != 0;

        string FighterName(int f) => f < 8 ? Name(f) : EnemyName(f - 8);

        string EnemySummary()
        {
            var parts = new List<string>();
            for (int grp = 0; grp < 2; grp++)
                if (g.battle.enemy_num[grp] >= 0)
                    parts.Add($"{Ps2.ps2_enemy_name(g.battle.enemy_id[grp])} x{g.battle.enemy_num[grp] + 1}");
            return string.Join(" and ", parts);
        }

        void Remember()
        {
            for (int i = 0; i < charHp.Length; i++) charHp[i] = g.chars[i].hp;
            for (int i = 0; i < enemyHp.Length; i++) enemyHp[i] = g.battle.enemies[i].hp;
        }

        void OnMessage(int script)
        {
            foreach (var page in Ps2Text.Pages(session, script)) Page(page);
        }

        void OnDeath(int f)
        {
            // characters have the original's own line ($1206)
            if (f >= 8) Page(EnemyName(f - 8) + " is destroyed.");
        }

        void OnAction(BattleAction a)
        {
            string actor = FighterName(a.actor);
            string text;
            switch (a.Kind)
            {
                case ActionKind.Attack:
                case ActionKind.EnemyAttack: text = actor + " attacks."; break;
                case ActionKind.Technique:                       // an item can act as a technique
                    text = g.battle.command_used == CMD_ITEM
                        ? $"{actor} uses {Ps2.ps2_item_name(g.battle.item & 0x7F)}."
                        : $"{actor} uses {Ps2.ps2_tech_name(g.battle.technique)}.";
                    break;
                case ActionKind.EnemyTechnique: text = actor + " uses a technique."; break;
                case ActionKind.Defend: text = actor + " defends."; break;
                case ActionKind.LoseTurn: text = actor + " can't move."; break;
                default: text = "Nothing happens."; break;
            }
            // the picture: who stood before, who acts with what, who was hit
            var shot = new BattleShot { action = a, hasAction = true,
                                        damage = new int[] { g.battle.enemy_damage[0], g.battle.enemy_damage[1] } };
            for (int f = 0; f < 8; f++)
                if (g.battle.fighter[8 + f].obj_id != 0 && enemyHp[f] != 0) shot.enemies |= 1 << f;
            for (int p = 0; p <= System.Math.Min((int)g.party_count_m1, 3); p++)
                if (charHp[g.party[p]] != 0) shot.party |= 1 << p;
            if (a.actor < 8)
            {
                var c = g.chars[a.actor & 7];
                shot.weapon = c.equip[1] != 0 ? c.equip[1] : c.equip[2];
                if (a.Kind == ActionKind.Technique && g.battle.command_used != CMD_ITEM) shot.tech = g.battle.technique;
            }
            // the rules have been applied: what changed is this action's doing
            var changes = new List<string>();
            for (int f = 0; f < 16; f++)
            {
                int now = f < 8 ? g.chars[f].hp : g.battle.enemies[f - 8].hp;
                int was = f < 8 ? charHp[f] : enemyHp[f - 8];
                if (now == was) continue;
                if (now < was) shot.hurt |= 1 << f; else shot.healed |= 1 << f;
                if (now == 0) shot.killed |= 1 << f;
                changes.Add($"{FighterName(f)} {(now < was ? "takes " + (was - now) + " damage" : "recovers " + (now - was) + " HP")}.");
            }
            if (changes.Count == 0 && (a.Kind == ActionKind.Attack || a.Kind == ActionKind.EnemyAttack))
                changes.Add("No damage.");
            Remember();
            next = shot;
            // three lines to a page
            for (int i = 0; i < changes.Count || i == 0; i += 2)
            {
                var page = i == 0 ? text : "";
                for (int k = i; k < i + 2 && k < changes.Count; k++) page += (page.Length > 0 ? "\n" : "") + changes[k];
                Page(page);
            }
        }
    }
}

namespace PhantasyStar2
{
    /// <summary>What the battle picture shows for one page (see Ps2BattleMenu.Shot). Fighters are
    /// numbered as the engine does: 0-7 characters, 8-15 enemy slots.</summary>
    public sealed class BattleShot
    {
        public bool hasAction;
        public BattleAction action;
        public int weapon;          // the actor's weapon (item id), for its swing or shot
        public int tech = -1;       // the technique used, or -1
        public int enemies;         // enemy slots standing at the start (bit per slot)
        public int party;           // party slots standing at the start (bit per slot)
        public int hurt, healed, killed;    // fighters (bit per fighter 0-15) this action hit
        public int[] damage;        // what each enemy group's damage box shows after it (asm: Enemy_damage_1/2)
    }
}
