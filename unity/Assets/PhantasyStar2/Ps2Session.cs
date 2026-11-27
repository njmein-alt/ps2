// Ps2Session.cs - a running game on the C# engine (Core/), with C# events for
// the engine's callbacks. No native plugin: everything is C#. The rules functions are plain static methods on Ps2 that
// take the session's Game, e.g. Ps2.ps2_battle_round(session.Game).
using System;

namespace PhantasyStar2
{
    // ---- enums mirroring the C headers ------------------------------------------------

    public enum GameMode { Sega = 0x00, Title = 0x04, Ending = 0x08, Map = 0x0C, Scene = 0x10, Battle = 0x14, Intro = 0x18 }
    public enum BattleCommand { Attack = 0, Technique = 1, Item = 2, Defend = 3 }
    public enum BattleResult { Continue, Won, Lost, Escaped }
    public enum ActionKind { Attack, Technique, ItemNoEffect, Defend, LoseTurn, EnemyAttack, EnemyTechnique }
    public enum FieldResult { NoEffect, Used, MapChanged, Cutscene, Scene }
    public enum ShopKind { Weapons, Armor, Items }
    public enum ShopResult { Ok, Full, Declined, NoMoney }
    public enum StealTable { Weapon, Armor, Item, Room }
    public enum HouseEvent { NothingNew, NewMember, ShirReturns }
    public enum InteractResult { Done, MapChanged, Battle, Scene, Cutscene, GameOver, Ending }
    public enum TransResult { None, Map, Scene, Event, Blocked }
    [Flags] public enum Buttons { None = 0, Up = 0x01, Down = 0x02, Left = 0x04, Right = 0x08, B = 0x10, C = 0x20, A = 0x40, Start = 0x80 }
    [Flags] public enum FrameFlags { None = 0, MapChanged = 0x01, Battle = 0x02, Mode = 0x04, Interacted = 0x08, Step = 0x10, CutsceneEnd = 0x20 }
    [Flags] public enum ActorFlags { None = 0, Hidden = 1, OnScreen = 2, Moving = 4, Frozen = 8 }
    public enum MoveResult { Ok, Blocked, Exit }
    public enum GovernorResult { FirstMission, Library, Leave }
    public enum LutzResult { Nothing, NeiSword, Prism, ToNoah, Rest }

    // ---- friendlier copies of the engine's records ------------------------------------

    public struct BattleAction
    {
        public int kind, actor, anim, sound, targets;
        public ActionKind Kind => (ActionKind)kind;
    }

    public struct CharInfo
    {
        public int status, paralyze, hp, maxHp, tp, maxTp, level, exp;
        public int strength, mental, agility, luck, dexterity, attack, attackMod, defense;
        public int[] equip;          // head, right, left, body, legs
        public int battleTechs, mapTechs, itemCount;
        public int[] items;          // bit 7 = equipped
        public string Name;
    }

    /// <summary>A party sprite or map object. Slots 0-15 party, 16-47 map objects.</summary>
    public struct ActorInfo
    {
        public int id, x, y, screenX, screenY, frame, facing, flags, type, subtype;
        public ActorFlags Flags => (ActorFlags)flags;
    }

    /// <summary>One running game. Subscribe to the events, then drive it with the Ps2.* rules calls on <see cref="Game"/>.</summary>
    public sealed class Ps2Session : IDisposable
    {
        public const int ActorSlots = Consts.PS2_ACTORS;

        public Ps2Game Game { get; private set; }

        public event Action<int> Sound;              // SFX / music id
        public event Action<int> Message;            // script id; see GetTextContext()
        public Func<bool> AskYesNo = () => false;    // answer the YES/NO window
        public Func<bool> CanLand = () => false;     // getting off the Jet Scooter
        public event Action<BattleAction> BattleActionPlayed;
        public event Action<int, bool> BattleHit;
        public event Action<int> BattleDeath;

        readonly Ps2CharInfo charBuf = new Ps2CharInfo();

        public Ps2Session(uint seed)
        {
            Game = Ps2.ps2_create(seed);
            Ps2.ps2_set_callbacks(Game, new Ps2Callbacks
            {
                sound = id => Sound?.Invoke(id),
                message = s => Message?.Invoke(s),
                yes_no = () => AskYesNo(),
                can_land = () => CanLand(),
                battle_action = a => BattleActionPlayed?.Invoke(new BattleAction
                    { kind = a.kind, actor = a.actor, anim = a.anim, sound = a.sound, targets = a.targets }),
                battle_hit = (f, nd) => BattleHit?.Invoke(f, nd),
                battle_death = f => BattleDeath?.Invoke(f),
            });
        }

        public CharInfo GetChar(int id)
        {
            Ps2.ps2_get_char(Game, id, charBuf);
            Ps2CharInfo c = charBuf;
            return new CharInfo
            {
                status = c.status, paralyze = c.paralyze, hp = c.hp, maxHp = c.max_hp, tp = c.tp, maxTp = c.max_tp,
                level = c.level, exp = c.exp, strength = c.strength, mental = c.mental, agility = c.agility,
                luck = c.luck, dexterity = c.dexterity, attack = c.attack, attackMod = c.attack_mod, defense = c.defense,
                equip = (int[])c.equip.Clone(), battleTechs = c.battle_techs, mapTechs = c.map_techs,
                itemCount = c.item_count, items = (int[])c.items.Clone(), Name = c.Name,
            };
        }

        public Ps2TextContext GetTextContext() { Ps2.ps2_get_text_context(Game, out var t); return t; }
        public GameMode Mode => (GameMode)Ps2.ps2_get_game_mode(Game);

        /// <summary>Enter the map (after a new game, a battle, a scene, or FrameFlags.MapChanged).</summary>
        public void BeginMap() => Ps2.ps2_map_begin(Game);
        /// <summary>One 60 Hz map frame. uiBusy: a message / menu window is still open.</summary>
        public FrameFlags MapFrame(Buttons held, Buttons pressed, bool uiBusy) =>
            (FrameFlags)Ps2.ps2_map_frame(Game, (int)held, (int)pressed, uiBusy ? 1 : 0);

        public bool GetActor(int slot, out ActorInfo a)
        {
            int ok = Ps2.ps2_get_actor(Game, slot, out Ps2ActorInfo o);
            a = new ActorInfo
            {
                id = o.id, x = o.x, y = o.y, screenX = o.screen_x, screenY = o.screen_y, frame = o.frame,
                facing = o.facing, flags = o.flags, type = o.type, subtype = o.subtype,
            };
            return ok != 0;
        }

        /// <summary>Nothing to free any more; kept so code written for the plugin still compiles.</summary>
        public void Dispose() { }
    }
}
