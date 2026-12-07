using System;
// Ps2BattleView.cs - the battle picture: who stands where, and the animation of each action,
// played from the original's animation scripts (BattleAnims.cs, from ps2.asm) over the repo's
// battle art (Ps2Art sheets "bparty_N", "ebody_ID", "efx_ID", "fx_NAME").
//
// The engine applies a whole action at once; the picture plays it afterwards, page by page
// (Ps2BattleMenu.Shot). Timing follows the original (asm: Battle_AnimateSprites):
//  - one script byte per tick; a tick is 4 frames for party bodies, 2 for weapon and technique
//    effects, 3 for hit effects, the enemy's delay + 1 for enemy bodies, 2 for enemy effects;
//  - 1..$7F shows mapping frame v-1, 0 hides, $FF ends (or loops an idle), $FE deletes an
//    effect, $FD hits the target, $F3/$F4/$F5 start the technique/swing/shot, $F0/$EF the
//    enemy's attack/technique effect, $FB/$F9/$FC/$FA put hit effects on the targets;
//  - a hit blinks the target for 48 frames (the party: hidden but 1 frame in 16, the backdrop
//    flashing red); a killed enemy disappears when its blinking ends.
//
// Positions: party slots and enemy x from the original's tables. What the repo's art lost (the
// origin of enemy and effect frames) is approximated: enemies stand on their feet at the
// original's floor line, effects are centred on the middle of the original frame's pieces.
using System.Collections.Generic;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public struct BattleSprite
    {
        public string sheet;
        public int frame;
        public int x, y;            // screen position of the anchor
        public BattleAnchor anchor;
        public int next, tween;     // on the way to cell `next`: step `tween` of Ps2Art.TweenSteps (0: not)
        public int enemy;           // an enemy's body: its slot + 1 (0: anything else)
        public int member;          // a party member's body: the character + 1 (0: anything else)
        public bool techFx;         // part of a technique's effect
    }

    public enum BattleAnchor { PartyOrigin, Feet, Middle, TopLeft }

    public sealed class Ps2BattleView
    {
        // asm: Battle_CharCoordinates - bottom centre of each party slot
        static readonly int[] slotX = { 128, 192, 72, 248 }, slotY = { 168, 168, 176, 176 };
        public const int EnemyFloor = 120;          // y $F8 - $80
        const int HitFrames = 48;

        readonly List<BattleSprite> sprites = new List<BattleSprite>();
        public IReadOnlyList<BattleSprite> Sprites => sprites;
        /// <summary>The enemies' bodies left out of Sprites for this frame's blink while they are hit
        /// (the 3D mode's figures stay, and flinch instead).</summary>
        public readonly List<BattleSprite> Blinked = new List<BattleSprite>();
        /// <summary>The enemy slots being hit now, and those of them this hit destroys (a bit a slot).</summary>
        public int EnemyHurt { get; private set; }
        public int EnemyKilled { get; private set; }
        /// <summary>The backdrop flashes red while the party takes damage.</summary>
        public bool RedFlash { get; private set; }
        /// <summary>The party members being hit now (a bit a character), for the 3D mode's figures.</summary>
        public int PartyHurt { get; private set; }
        public const int HurtFrames = HitFrames;
        /// <summary>The animation of this page has played out.</summary>
        public bool Finished { get; private set; }
        /// <summary>The action's hit has happened (the damage boxes show it from then on).</summary>
        public bool HitLanded { get; private set; }
        /// <summary>For checks: the timeline last worked out.</summary>
        public string Info { get; private set; } = "";
        /// <summary>The page's actor (fighter number, -1 none), when its own animation ends, when
        /// the hit lands (frames from the page's start), and whether it uses a technique.</summary>
        public int Actor { get; private set; } = -1;
        public int ActorEnd { get; private set; }
        public int HitAt { get; private set; } = -1;
        public bool ActorTechnique { get; private set; }
        /// <summary>The actor's animation (the party's act.anim; -1 none).</summary>
        public int ActorAnim { get; private set; } = -1;
        /// <summary>The actor's sprite script (a picture a tick of ActorTick frames; null none).</summary>
        public byte[] ActorScript { get; private set; }
        public int ActorTick { get; private set; } = 4;
        /// <summary>The technique of the page (0 none), when its effect starts and the effects end,
        /// and the fighters it lands on (0-7 the party's characters, 8-15 the enemies).</summary>
        public int Tech { get; private set; }
        public int TechStart { get; private set; } = -1;
        public int EffectsEnd { get; private set; }
        public readonly List<int> TechTargets = new List<int>();
        /// <summary>Where a party slot stands (the bottom middle of its sprite).</summary>
        public static (int x, int y) PartySpot(int slot) => (slotX[slot & 3], slotY[slot & 3]);
        // techniques that help the party (Shift, Brose, Conte, Shu, Sashu, Ner, Saner, Res ... Nasar, Anti, Rever)
        static readonly int[] SupportTechs = { 0x0D, 0x10, 0x11, 0x22, 0x23, 0x25, 0x26, 0x27, 0x28, 0x29, 0x2A, 0x2B, 0x2C, 0x2F, 0x30 };

        /// <summary>Screen x of each enemy slot (asm: EnemyXPosArray by the formation's layout).</summary>
        public static int EnemyX(Ps2Game g, int slot)
        {
            // Mother Brain: her body is a 320-pixel tile block drawn 160 to the left of her and her
            // effects are centred on her, so she stands in the middle (whatever the table says)
            if (EnemyIdOf(g, slot) == 126) return 160;
            var f = Ps2.ps2_formations[(ushort)(g.battle.formation - 1) % Ps2.ps2_formations.Length];   // numbered from 1, as the engine (asm: Enemy_formation - 1)
            var row = BattleAnims.EnemyX[f.layout % BattleAnims.EnemyX.Length];
            return row[slot % row.Length] - 0x80;
        }

        static int PartyX(int slot) => slotX[slot & 3];

        /// <summary>Works out the picture `t` frames after the page `shot` came up.</summary>
        public void Update(Ps2Game g, BattleShot shot, int t)
        {
            sprites.Clear();
            Blinked.Clear();
            EnemyHurt = EnemyKilled = 0;
            RedFlash = false;
            PartyHurt = 0;
            Finished = true;
            var b = g.battle;

            // ---- the action's timeline: actor script, its effect, the hit --------------------
            int actor = shot.hasAction ? shot.action.actor : -1;
            int hitAt = -1, actorEnd = 0;
            byte[] actorScript = null;
            int actorTick = 4;
            int enemyAnim = 0;
            var effects = new List<(string sheet, byte[] script, int start, int tick, int x, int y, int mapBase)>();
            Tech = 0; TechStart = -1; TechTargets.Clear();

            int partySlotOf(int ch)
            {
                for (int p = 0; p <= System.Math.Min((int)g.party_count_m1, 3); p++) if (g.party[p] == ch) return p;
                return -1;
            }
            int firstTargetEnemy = -1, targetEnemies = 0;
            // the enemies the action aims at, hit or missed (a miss still leaps at its target)
            int aimed = shot.hurt | shot.healed | (shot.hasAction ? shot.action.targets : 0);
            for (int f = 8; f < 16; f++) if ((aimed & (1 << f)) != 0) { targetEnemies++; if (firstTargetEnemy < 0) firstTargetEnemy = f - 8; }
            int actorX = 0, actorY = 0;

            if (actor >= 0 && actor < 8)
            {
                int anim = shot.action.anim;
                actorScript = anim >= 0 && anim < BattleAnims.Character.Length ? BattleAnims.Character[anim] : null;
                int slot = partySlotOf(actor);
                actorX = slot >= 0 ? PartyX(slot) : 160;
                actorY = slot >= 0 ? slotY[slot] : 168;
                bool melee = anim < 8;
                // asm: Character_DoAttack/BattleAttack_FixedDamage stand the attacker under its target,
                // or under the leftmost one it hits; techniques on a group or everyone cast from the
                // middle ($120), on one enemy from under it (TechAction_*)
                if (firstTargetEnemy >= 0 && (melee || targetEnemies == 1)) actorX = EnemyX(g, firstTargetEnemy);
                else if (targetEnemies > 1 && shot.action.Kind != ActionKind.Technique)
                {
                    actorX = int.MaxValue;
                    for (int f = 8; f < 16; f++)
                        if ((aimed & (1 << f)) != 0) actorX = System.Math.Min(actorX, EnemyX(g, f - 8));
                }
                else if (targetEnemies > 1) actorX = 160;
                if (melee) actorY = 128;
            }
            else if (actor >= 8)
            {
                var e = Ps2.ps2_enemies[EnemyIdOf(g, actor - 8)];
                enemyAnim = e.anim[0];
                actorTick = e.anim_delay + 1;
                var table = shot.action.Kind == ActionKind.EnemyTechnique ? BattleAnims.EnemyUseSkill : BattleAnims.EnemyAct;
                actorScript = enemyAnim < table.Length ? table[enemyAnim] : null;
                actorX = EnemyX(g, actor - 8);
            }

            if (actorScript != null)
            {
                for (int i = 0; i < actorScript.Length; i++)
                {
                    int v = actorScript[i], at = i * actorTick;
                    if (v == 0xFF) { actorEnd = at; break; }
                    if (v == 0xFD && hitAt < 0) hitAt = at;
                    if (v == 0xF3 || v == 0xF4 || v == 0xF5)
                    {
                        int before = effects.Count;
                        AddCast(g, shot, v, at, actorX, effects, ref hitAt);
                        if (v == 0xF3 && shot.tech >= 1 && TechStart < 0)
                        {   // a technique: its effects marked (the Gen 2 mode draws gen2's in their place)
                            Tech = shot.tech; TechStart = at;
                            for (int e = before; e < effects.Count; e++) { var x = effects[e]; x.mapBase = -2; effects[e] = x; }
                            for (int f = 0; f < 16; f++) if (((shot.hurt | shot.healed) & (1 << f)) != 0) TechTargets.Add(f);
                            if (TechTargets.Count == 0)
                            {   // missed, or nothing to change (full health, a guard): where it was aimed,
                                // the party for the techniques that help, else the enemies on show
                                if (Array.IndexOf(SupportTechs, shot.tech) >= 0)
                                {
                                    for (int p = 0; p <= System.Math.Min((int)g.party_count_m1, 3); p++)
                                        if ((shot.party & (1 << p)) != 0) TechTargets.Add(g.party[p]);
                                }
                                else
                                    for (int e = 0; e < 8; e++) if ((shot.enemies & (1 << e)) != 0) TechTargets.Add(8 + e);
                            }
                        }
                    }
                    if (v == 0xF0 || v == 0xEF) AddEnemyEffect(g, shot, actor - 8, enemyAnim, v == 0xEF, at, actorX, effects, ref hitAt);
                    actorEnd = at + actorTick;
                }
            }
            if (shot.hasAction && hitAt < 0) hitAt = actorEnd;          // no hit command: the result shows at the end
            int end = System.Math.Max(actorEnd, hitAt + HitFrames);
            foreach (var fx in effects) end = System.Math.Max(end, fx.start + fx.script.Length * fx.tick);
            Finished = !shot.hasAction || t >= end;
            EffectsEnd = end;
            HitLanded = shot.hasAction && hitAt >= 0 && t >= hitAt;
            Actor = actor; ActorEnd = actorEnd; HitAt = hitAt;
            ActorTechnique = shot.hasAction && shot.action.Kind == ActionKind.EnemyTechnique;
            ActorAnim = shot.hasAction ? shot.action.anim : -1;
            ActorScript = actorScript; ActorTick = actorTick;
            Info = $"t {t} action {shot.hasAction} actor {actor} hit at {hitAt} end {end} hurt {shot.hurt:X} killed {shot.killed:X}";

            // ---- enemies ------------------------------------------------------------------------
            for (int slot = 0; slot < 8; slot++)
            {
                if ((shot.enemies & (1 << slot)) == 0) continue;
                int f = 8 + slot;
                bool hit = shot.hasAction && (shot.hurt & (1 << f)) != 0 && t >= hitAt;
                if ((shot.killed & (1 << f)) != 0 && t >= hitAt + HitFrames) continue;      // gone
                bool blink = hit && t < hitAt + HitFrames && ((t - hitAt) & 15) >= 8;
                if (hit && t < hitAt + HitFrames)
                {
                    EnemyHurt |= 1 << slot;
                    if ((shot.killed & (1 << f)) != 0) EnemyKilled |= 1 << slot;
                }
                int id = EnemyIdOf(g, slot);
                if (id == 126) continue;                  // Mother Brain: drawn with the backdrop (Ps2MotherBrain)
                var e = Ps2.ps2_enemies[id];
                int tick = e.anim_delay + 1;
                int frame;
                (int next, int k) step = (-1, 0);
                if (f == actor && actorScript != null && t < actorEnd)
                {
                    frame = ScriptFrame(actorScript, t / tick, false, actorTick);
                    step = ScriptStep(actorScript, t, tick, false);
                }
                else
                {
                    var idle = e.anim[0] < BattleAnims.EnemyIdle.Length ? BattleAnims.EnemyIdle[e.anim[0]] : null;
                    frame = idle != null ? ScriptFrame(idle, t / tick, true, tick) : 0;
                    if (idle != null) step = ScriptStep(idle, t, tick, true);
                }
                if (frame < 0) continue;
                var sp = EnemySprite(id, frame, EnemyX(g, slot), EnemyFloor);
                if (step.next >= 0) sp = Toward(sp, EnemySprite(id, step.next, EnemyX(g, slot), EnemyFloor), step.k);
                sp.enemy = slot + 1;
                if (sp.sheet != null) (blink ? Blinked : (List<BattleSprite>)sprites).Add(sp);
            }

            // ---- the party: everyone while giving orders; in a fight, the actor and its targets --
            for (int p = 0; p <= System.Math.Min((int)g.party_count_m1, 3); p++)
            {
                if ((shot.party & (1 << p)) == 0) continue;
                int ch = g.party[p];
                bool acting = ch == actor, targeted = ((shot.hurt | shot.healed) & (1 << ch)) != 0;
                if (shot.hasAction && !acting && !targeted) continue;
                if (!shot.hasAction && !(shot.enemies != 0)) continue;
                int x = PartyX(p), y = slotY[p], frame = 0;
                (int next, int k) step = (-1, 0);
                if (acting && actorScript != null && t < actorEnd)
                {
                    x = actorX; y = actorY;
                    frame = ScriptFrame(actorScript, t / actorTick, false, actorTick);
                    if (frame < 0) continue;
                    step = ScriptStep(actorScript, t, actorTick, false);
                }
                else if (acting && !targeted) continue;      // done: off the screen while the hit plays (asm: Character_Fight)
                // one character an enemy goes for faces it (asm: Enemy_TargetCharacter); when it hits
                // everyone they stay in their places (EnemyTech_TargetAll)
                else if (targeted && actor >= 8 && PartyTargets(shot) == 1) x = actorX;
                bool hurt = (shot.hurt & (1 << ch)) != 0 && t >= hitAt && t < hitAt + HitFrames;
                if (hurt)
                {
                    PartyHurt |= 1 << ch;
                    int k = (t - hitAt) & 15;
                    if (k != 0) { if (k < 8) RedFlash = true; continue; }       // hidden but 1 frame in 16
                }
                if ((shot.killed & (1 << ch)) != 0 && t >= hitAt + HitFrames) continue;
                var body = new BattleSprite { sheet = "bparty_" + ch, frame = frame, x = x, y = y, anchor = BattleAnchor.PartyOrigin, member = ch + 1 };
                if (step.next >= 0) body = Toward(body, new BattleSprite { sheet = body.sheet, frame = step.next, x = x, y = y, anchor = body.anchor }, step.k);
                sprites.Add(body);
            }

            // ---- effects, in front ------------------------------------------------------------
            foreach (var fx in effects)
            {
                if (t < fx.start) continue;
                int i = (t - fx.start) / fx.tick;
                if (i >= fx.script.Length) continue;
                int v = LastFrame(fx.script, i);
                if (v <= 0) continue;
                var sp = FxSprite(fx.sheet, v - 1, fx.x, fx.y, fx.mapBase);
                if (sp.sheet == null) continue;
                sp.techFx = fx.mapBase == -2;
                var step = ScriptStep(fx.script, t - fx.start, fx.tick, false);
                if (step.next >= 0) sp = Toward(sp, FxSprite(fx.sheet, step.next, fx.x, fx.y, fx.mapBase), step.k);
                sprites.Add(sp);
            }
        }

        public static int EnemyIdOf(Ps2Game g, int slot) =>
            g.battle.enemy_id[g.battle.fighter[8 + (slot & 7)].fighter_id == 0 ? 0 : 1] % Ps2.ps2_enemies.Length;

        /// <summary>The swing, shot or technique an actor's script starts ($F4 melee, $F5 range,
        /// $F3 technique), and the hits on its targets.</summary>
        static void AddCast(Ps2Game g, BattleShot shot, int cmd, int at, int actorX,
                            List<(string, byte[], int, int, int, int, int)> effects, ref int hitAt)
        {
            BattleAnims.Fx fx;
            byte[] script;
            if (cmd == 0xF3 && shot.tech >= 1 && shot.tech <= BattleAnims.TechFx.Length)
            {
                fx = BattleAnims.TechFx[shot.tech - 1];       // asm: TechniqueProperties-$A: id 1 is the first record
                script = shot.tech < BattleAnims.Technique.Length ? BattleAnims.Technique[shot.tech] : null;
            }
            else
            {
                int w = shot.weapon - ITEM_KNIFE;
                if (w < 0 || w >= BattleAnims.WeaponFx.Length) return;
                fx = BattleAnims.WeaponFx[w];
                script = w < BattleAnims.Weapon.Length ? BattleAnims.Weapon[w] : null;
            }
            if (fx.castSheet == null || script == null) return;
            int x0 = actorX - 24, y0 = 72;
            effects.Add((fx.castSheet, script, at, 2, x0, y0, 0));
            // the hits: where the cast script says so ($FD on the target, $FB/$F9/$FC/$FA effects on each)
            for (int i = 0; i < script.Length; i++)
            {
                int v = script[i], when = at + i * 2;
                if (v == 0xFD || v == 0xF8) { if (hitAt < 0) hitAt = when; }
                else if ((v == 0xFB || v == 0xF9 || v == 0xFC || v == 0xFA) && fx.hitSheet != null && fx.hitAnim < BattleAnims.Weapon.Length)
                {
                    var hit = BattleAnims.Weapon[fx.hitAnim];
                    for (int f = 0; f < 16; f++)
                    {
                        if (((shot.hurt | shot.healed) & (1 << f)) == 0) continue;
                        int tx = f >= 8 ? EnemyX(g, f - 8) : slotX[0];
                        if (fx.hitAnim == 0x2B || fx.hitAnim == 0x2C) tx = 160;     // Gra: once, in the middle
                        effects.Add((fx.hitSheet, hit, when, 3, tx - 24, y0, 0));
                        int h = HitTick(hit);
                        if (h >= 0 && (hitAt < 0 || when + h * 3 < hitAt)) hitAt = when + h * 3;
                        if (fx.hitAnim == 0x2B || fx.hitAnim == 0x2C) break;
                    }
                }
            }
        }

        /// <summary>An enemy's attack ($F0) or technique ($EF) effect: frames from the enemy's own
        /// sheet (the effects the tools cut off from its body frames).</summary>
        static void AddEnemyEffect(Ps2Game g, BattleShot shot, int slot, int anim, bool skill, int at, int x,
                                   List<(string, byte[], int, int, int, int, int)> effects, ref int hitAt)
        {
            var table = skill ? BattleAnims.EnemySkill : BattleAnims.EnemyAttack;
            if (anim >= table.Length) return;
            var script = table[anim];
            int id = EnemyIdOf(g, slot);
            // asm: loc_8D4 - the enemy record's bytes give the attack effect's y ($12 = b0*2), its x
            // offset ($1C = -b1*2, used for both) and the technique effect's y ($38 = b2*2);
            // Obj_EnemyAttack/Obj_EnemySkill start there
            var u = Ps2.ps2_enemies[id].unknown;
            int ey = (skill ? u[2] : u[0]) * 2 - 0x80, ex = x - u[1] * 2;
            effects.Add(("efx_" + id, script, at, 2, ex, ey, id));      // (last: the enemy, for its frames)
            int h = HitTick(script);
            if (h >= 0 && (hitAt < 0 || at + h * 2 < hitAt)) hitAt = at + h * 2;
        }

        /// <summary>An enemy's mapping frame `mapping` drawn for an object at (x, y): a body cell at
        /// the place worked out for it (EnemyFrames), or an effect cell centred where its frame
        /// was. Enemies whose box is not known stand on their feet at y.</summary>
        /// <summary>An enemy as it stands, not acting: its waiting script's first picture, in its slot.</summary>
        public static BattleSprite EnemyRest(Ps2Game g, int slot)
        {
            int id = EnemyIdOf(g, slot);
            var e = Ps2.ps2_enemies[id];
            var idle = e.anim[0] < BattleAnims.EnemyIdle.Length ? BattleAnims.EnemyIdle[e.anim[0]] : null;
            int frame = idle != null ? System.Math.Max(0, ScriptFrame(idle, 0, true, e.anim_delay + 1)) : 0;
            return EnemySprite(id, frame, EnemyX(g, slot), EnemyFloor);
        }

        static BattleSprite EnemySprite(int id, int mapping, int x, int y)
        {
            var info = id > 0 && id < EnemyFrames.ById.Length ? EnemyFrames.ById[id] : default;
            if (info.cells == null || mapping < 0 || mapping >= info.cells.Length)
                return mapping >= 0 ? new BattleSprite { sheet = "ebody_" + id, frame = mapping, x = x, y = y, anchor = BattleAnchor.Feet } : default;
            int c = info.cells[mapping];
            if (c >= 0)
                return info.known
                    ? new BattleSprite { sheet = "ebody_" + id, frame = c, x = x + info.boxX, y = y + info.boxY, anchor = BattleAnchor.TopLeft }
                    : new BattleSprite { sheet = "ebody_" + id, frame = c, x = x, y = y, anchor = BattleAnchor.Feet };
            if (c <= -2)
            {
                int n = -(c + 2);
                if (n * 2 + 1 >= info.fxMiddles.Length) return default;
                return new BattleSprite { sheet = "efx_" + id, frame = n, x = x + info.fxMiddles[n * 2], y = y + info.fxMiddles[n * 2 + 1], anchor = BattleAnchor.Middle };
            }
            return default;
        }

        static int PartyTargets(BattleShot shot)
        {
            int n = 0;
            for (int f = 0; f < 8; f++) if (((shot.hurt | shot.healed) & (1 << f)) != 0) n++;
            return n;
        }

        static int HitTick(byte[] script)
        {
            for (int i = 0; i < script.Length; i++) if (script[i] == 0xFD || script[i] == 0xF8) return i;
            return -1;
        }

        /// <summary>The mapping frame shown at tick `i` (-1: hidden). Command bytes keep the frame
        /// before them; an idle script loops from its second byte.</summary>
        static int ScriptFrame(byte[] s, int i, bool loop, int tick)
        {
            int n = 0;
            while (n < s.Length && s[n] != 0xFF && s[n] != 0xFE) n++;
            if (n == 0) return 0;
            if (i >= n)
            {
                if (!loop) i = n - 1;
                else i = n > 1 ? 1 + (i - n) % (n - 1) : 0;
            }
            int v = LastFrame(s, i);
            return v <= 0 ? -1 : v - 1;
        }

        /// <summary>The frame a script shows after the one at frame `t` (ticks of `tick` frames),
        /// and how far (0..TweenSteps-1, moving every 2 frames) the picture is on its way there;
        /// (-1, 0) when nothing follows.</summary>
        static (int next, int k) ScriptStep(byte[] s, int t, int tick, bool loop)
        {
            if (s == null || tick <= 0) return (-1, 0);
            int n = 0;
            while (n < s.Length && s[n] != 0xFF && s[n] != 0xFE) n++;
            int i = t / tick, f = ScriptFrame(s, i, loop, tick);
            if (f < 0 || n == 0) return (-1, 0);
            int start = i;
            while (start > 0 && i - start < n && ScriptFrame(s, start - 1, loop, tick) == f) start--;
            int end = i + 1;
            while (end - i <= n && (loop || end < n) && ScriptFrame(s, end, loop, tick) == f) end++;
            if (end - i > n || (!loop && end >= n)) return (-1, 0);
            int next = ScriptFrame(s, end, loop, tick);
            if (next < 0) return (-1, 0);
            int len = (end - start) * tick, el = (t - start * tick) & ~1;
            int k = el * Ps2Art.TweenSteps / len;
            return (next, System.Math.Max(0, System.Math.Min(Ps2Art.TweenSteps - 1, k)));
        }

        /// <summary>Sets a sprite on its way to the one it turns into (same sheet only).</summary>
        static BattleSprite Toward(BattleSprite a, BattleSprite b, int k)
        {
            if (k > 0 && b.sheet != null && b.sheet == a.sheet && b.frame != a.frame && Ps2Art.HasTween(a.sheet, a.frame, b.frame))
            {
                a.next = b.frame;
                a.tween = k;
            }
            return a;
        }

        /// <summary>An effect's sprite for its mapping frame (null sheet: nothing drawn).</summary>
        static BattleSprite FxSprite(string sheet, int mapping, int x, int y, int mapBase)
        {
            if (!BattleAnims.FrameMiddles.TryGetValue(sheet, out var mids) || mapping * 2 + 1 >= mids.Length)
                return sheet.StartsWith("efx_") ? EnemySprite(mapBase, mapping, x, y) : default;
            if (mids[mapping * 2] == int.MinValue) return default;
            int png = mapping;                                   // frames with nothing in them were left out
            for (int k = 0; k < mapping; k++) if (mids[k * 2] == int.MinValue) png--;
            return new BattleSprite { sheet = "fx_" + sheet, frame = png, x = x + mids[mapping * 2], y = y + mids[mapping * 2 + 1], anchor = BattleAnchor.Middle };
        }

        /// <summary>For ps2cs/tools/gen_tweens.py: every pair of battle frames that can follow each
        /// other (sheet, cell a, cell b, where b's cell goes from a's: dx, dy).</summary>
        public static List<(string sheet, int a, int b, int dx, int dy)> TweenPairs()
        {
            var pairs = new HashSet<(string, int, int, int, int)>();
            void add(BattleSprite a, BattleSprite b)
            {
                if (a.sheet == null || b.sheet != a.sheet || a.frame == b.frame) return;
                if (!Ps2Art.BattlePlace(a, out int al, out int at) || !Ps2Art.BattlePlace(b, out int bl, out int bt)) return;
                pairs.Add((a.sheet, a.frame, b.frame, bl - al, bt - at));
            }
            // the frames a script shows, step by step (twice round a loop)
            IEnumerable<(int, int)> steps(byte[] s, bool loop)
            {
                if (s == null) yield break;
                int n = 0;
                while (n < s.Length && s[n] != 0xFF && s[n] != 0xFE) n++;
                for (int i = 0; i + 1 < (loop ? 2 * n + 1 : n); i++)
                {
                    int f = ScriptFrame(s, i, loop, 1), g = ScriptFrame(s, i + 1, loop, 1);
                    if (f >= 0 && g >= 0 && f != g) yield return (f, g);
                }
            }
            foreach (var s in BattleAnims.Character)
                foreach (var (f, g) in steps(s, false))
                    for (int ch = 0; ch < 8; ch++)
                        add(new BattleSprite { sheet = "bparty_" + ch, frame = f, x = 128, y = 128, anchor = BattleAnchor.PartyOrigin },
                            new BattleSprite { sheet = "bparty_" + ch, frame = g, x = 128, y = 128, anchor = BattleAnchor.PartyOrigin });
            for (int id = 1; id < Ps2.ps2_enemies.Length; id++)
            {
                if (id == 126) continue;
                int anim = Ps2.ps2_enemies[id].anim[0];
                byte[] get(byte[][] table) => anim < table.Length ? table[anim] : null;
                foreach (var (s, loop) in new[] { (get(BattleAnims.EnemyIdle), true), (get(BattleAnims.EnemyAct), false), (get(BattleAnims.EnemyUseSkill), false) })
                    foreach (var (f, g) in steps(s, loop))
                        add(EnemySprite(id, f, 160, EnemyFloor), EnemySprite(id, g, 160, EnemyFloor));
                foreach (var s in new[] { get(BattleAnims.EnemyAttack), get(BattleAnims.EnemySkill) })
                    foreach (var (f, g) in steps(s, false))
                        add(FxSprite("efx_" + id, f, 160, 60, id), FxSprite("efx_" + id, g, 160, 60, id));
            }
            void fx(string sheet, byte[] s)
            {
                if (sheet == null) return;
                foreach (var (f, g) in steps(s, false)) add(FxSprite(sheet, f, 100, 72, 0), FxSprite(sheet, g, 100, 72, 0));
            }
            for (int t = 1; t <= BattleAnims.TechFx.Length; t++)
                fx(BattleAnims.TechFx[t - 1].castSheet, t < BattleAnims.Technique.Length ? BattleAnims.Technique[t] : null);
            for (int w = 0; w < BattleAnims.WeaponFx.Length; w++)
            {
                var wf = BattleAnims.WeaponFx[w];
                fx(wf.castSheet, w < BattleAnims.Weapon.Length ? BattleAnims.Weapon[w] : null);
                fx(wf.hitSheet, wf.hitAnim < BattleAnims.Weapon.Length ? BattleAnims.Weapon[wf.hitAnim] : null);
            }
            var list = new List<(string, int, int, int, int)>(pairs);
            list.Sort();
            return list;
        }

        static int LastFrame(byte[] s, int i)
        {
            for (int k = System.Math.Min(i, s.Length - 1); k >= 0; k--)
            {
                int v = s[k];
                if (v < 0x80) return v;
            }
            return 1;
        }
    }
}
