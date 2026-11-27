// Ps2Native.cs - P/Invoke bindings for the ps2 native plugin (Phantasy Star II
// game logic). Drop the built library into Assets/Plugins/<platform>/ and this
// file anywhere under Assets/.
//
//   Windows ps2.dll, macOS ps2.bundle, Linux/Android libps2.so,
//   iOS/WebGL: link the static library (imported as "__Internal").
//
// Ps2Session wraps a native game, routes the native callbacks to C# events
// and is safe for IL2CPP (callbacks are static and find the session through
// a GCHandle passed as the native `user` pointer).
using System;
using System.Runtime.InteropServices;
using System.Text;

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

    // ---- structs (sequential, blittable) ----------------------------------------------

    [StructLayout(LayoutKind.Sequential)]
    public struct BattleAction
    {
        public int kind, actor, anim, sound, targets;
        public ActionKind Kind => (ActionKind)kind;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CharInfo
    {
        public int status, paralyze, hp, maxHp, tp, maxTp, level, exp;
        public int strength, mental, agility, luck, dexterity, attack, attackMod, defense;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 5)] public int[] equip;   // head, right, left, body, legs
        public int battleTechs, mapTechs, itemCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public int[] items;  // bit 7 = equipped
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public byte[] name;
        public string Name => name == null ? "" : Encoding.ASCII.GetString(name).TrimEnd('\0', ' ');
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TextContext { public int character, character2, enemy, item, technique, value; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Facing
    {
        public byte present, type, subtype;
        public ushort objX, objY;
    }

    /// <summary>A party sprite or map object (ps2_get_actor). Slots 0-15 party, 16-47 map objects.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ActorInfo
    {
        public int id, x, y, screenX, screenY, frame, facing, flags, type, subtype;
        public ActorFlags Flags => (ActorFlags)flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Callbacks
    {
        public IntPtr user, sound, message, yesNo, canLand, battleAction, battleHit, battleDeath;
    }

    // ---- raw imports -----------------------------------------------------------------

    public static class Native
    {
#if (UNITY_IOS || UNITY_WEBGL) && !UNITY_EDITOR
        const string Lib = "__Internal";
#else
        const string Lib = "ps2";
#endif
        const CallingConvention CC = CallingConvention.Cdecl;

        [UnmanagedFunctionPointer(CC)] internal delegate void IntCallback(IntPtr user, int value);
        [UnmanagedFunctionPointer(CC)] internal delegate int AskCallback(IntPtr user);
        [UnmanagedFunctionPointer(CC)] internal delegate void ActionCallback(IntPtr user, ref BattleAction action);
        [UnmanagedFunctionPointer(CC)] internal delegate void HitCallback(IntPtr user, int fighter, int noDamage);

        // lifecycle and callbacks
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_api_version();
        [DllImport(Lib, CallingConvention = CC)] public static extern IntPtr ps2_create(uint seed);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_destroy(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] internal static extern void ps2_set_callbacks(IntPtr g, ref Callbacks cb);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_new_game(IntPtr g);

        // state
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_get_char(IntPtr g, int id, out CharInfo info);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_get_enemy(IntPtr g, int slot, out CharInfo info);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_set_char_hp_tp(IntPtr g, int id, int hp, int tp);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_party_count(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_party_member(IntPtr g, int index);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_money(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_set_money(IntPtr g, int money);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_game_mode(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_set_game_mode(IntPtr g, int mode);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_get_position(IntPtr g, out int map, out int y, out int x);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_set_position(IntPtr g, int map, int y, int x);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_take_screen_changed(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_take_cutscene(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_scene(IntPtr g, out int portrait, out int param0, out int param1);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_flag(IntPtr g, int index);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_set_flag(IntPtr g, int index, int value);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_jet_scooter(IntPtr g, out int y, out int x);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_set_jet_scooter(IntPtr g, int on);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_get_text_context(IntPtr g, out TextContext ctx);
        [DllImport(Lib, CallingConvention = CC)] public static extern IntPtr ps2_item_name(int item);
        [DllImport(Lib, CallingConvention = CC)] public static extern IntPtr ps2_tech_name(int tech);
        [DllImport(Lib, CallingConvention = CC)] public static extern IntPtr ps2_enemy_name(int enemy);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_item_price(int item);

        // battle
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_battle_start(IntPtr g, ushort formation);
        [DllImport(Lib, CallingConvention = CC)] public static extern ushort ps2_battle_check_command(IntPtr g, uint ch, ushort cmd, ushort arg);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_battle_set_command(IntPtr g, uint ch, ushort cmd, ushort arg, ushort target);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_battle_get_command(IntPtr g, int ch, out int cmd, out int arg, out int target);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_battle_round(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_battle_try_run(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_battle_enemies_round(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_battle_victory(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_battle_defeat(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_battle_escaped(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_battle_formation(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_battle_enemy_present(IntPtr g, int slot);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_battle_enemy_group(IntPtr g, int slot);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_battle_group_info(IntPtr g, int group, out int enemyId, out int alive);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_battle_group2_start(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_battle_shown_damage(IntPtr g, int group);

        // map menu
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_field_use_item(IntPtr g, uint user, uint offset, uint target, ref Facing facing);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_field_give_item(IntPtr g, uint from, uint offset, uint to);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_field_drop_item(IntPtr g, uint ch, uint offset, [MarshalAs(UnmanagedType.I1)] bool confirm);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_field_use_tech(IntPtr g, uint caster, byte tech, uint target, ref Facing facing);
        [DllImport(Lib, CallingConvention = CC)] public static extern ushort ps2_field_can_equip(IntPtr g, uint ch, uint offset);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_field_equip(IntPtr g, uint ch, uint offset, uint hand);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_field_reorder_party(IntPtr g, ushort[] order);

        // towns
        [DllImport(Lib, CallingConvention = CC)] public static extern ushort ps2_shop_enter(IntPtr g, int kind);
        [DllImport(Lib, CallingConvention = CC)] public static extern uint ps2_shop_price(IntPtr g, byte item);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_shop_buy(IntPtr g, int kind, byte item, uint ch, [MarshalAs(UnmanagedType.I1)] bool buyAnyway);
        [DllImport(Lib, CallingConvention = CC)] public static extern uint ps2_shop_sell(IntPtr g, uint ch, uint offset, [MarshalAs(UnmanagedType.I1)] bool confirm);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_shop_leave(IntPtr g, int kind);
        [DllImport(Lib, CallingConvention = CC)] public static extern uint ps2_hospital_heal_price(IntPtr g, ushort townRate);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_hospital_heal(IntPtr g, ushort townRate);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_hospital_cure(IntPtr g, uint ch);
        [DllImport(Lib, CallingConvention = CC)] public static extern uint ps2_clone_lab_price(IntPtr g, uint ch);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_clone_lab_revive(IntPtr g, uint ch);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_clone_lab_after_nei(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_exp_to_next_level(IntPtr g, uint ch, out uint need);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_data_memory_mark(IntPtr g, ushort town);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_teleport_available(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_teleport(IntPtr g, byte townMap);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_rolf_house_start(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_rolf_house_visit(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_rolf_house_reorganize(IntPtr g, ushort[] chosen, uint n);

        // story scenes
        [DllImport(Lib, CallingConvention = CC)] public static extern ushort ps2_central_tower_outside(IntPtr g, uint choice);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_storage_deposit(IntPtr g, uint ch, uint offset);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_storage_withdraw(IntPtr g, uint offset, uint ch);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_storage_leave(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_library_enter(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_library_read(IntPtr g, uint topic);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_roof(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_ustvestia_talk(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_ustvestia_lesson(IntPtr g, uint ch);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_inventor(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_governor(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_gaira_control_panel(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_tyler_spaceship(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_esper_mansion(IntPtr g);

        // map
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_map_enter(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_map_load_objects(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_map_object(IntPtr g, int slot, out int id, out int type, out int subtype, out int x, out int y);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_set_map_object_pos(IntPtr g, int slot, int x, int y);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_map_try_move(IntPtr g, ushort y, ushort x, int dy, int dx, [MarshalAs(UnmanagedType.I1)] bool facingUp);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_map_step_tile(IntPtr g, ushort y, ushort x);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_map_transition(IntPtr g, ushort y, ushort x);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_random_encounter(IntPtr g, ushort y, ushort x);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_map_facing_get(IntPtr g, int y, int x, int dir, out Facing facing);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_interact(IntPtr g, ref Facing facing);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_run_event(IntPtr g, byte subtype);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_run_interaction(IntPtr g, ushort typeWord);

        // the map, frame by frame (ps2_motion.h)
        public const int ActorSlots = 48;
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_map_begin(IntPtr g);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_map_frame(IntPtr g, int held, int pressed, int uiBusy);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_actor(IntPtr g, int slot, out ActorInfo info);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_get_camera(IntPtr g, out int x, out int y, out int mapW, out int mapH);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_get_screen_shake(IntPtr g, [Out] int[] out4);
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_get_leader_facing(IntPtr g, out Facing facing);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_get_tile_flags(IntPtr g, int y, int x);
        [DllImport(Lib, CallingConvention = CC)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool ps2_motion_scooter_off(IntPtr g);

        // saves (buffers of 1024 bytes)
        [DllImport(Lib, CallingConvention = CC)] public static extern void ps2_save_to(IntPtr g, byte[] buf);
        [DllImport(Lib, CallingConvention = CC)] public static extern int ps2_load_from(IntPtr g, byte[] buf);

        public static string Str(IntPtr p) => p == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(p);
    }

    // ---- managed wrapper ------------------------------------------------------------

    /// <summary>One running game. Subscribe to the events, then drive it with the Native.* rules calls
    /// using <see cref="Handle"/>.</summary>
    public sealed class Ps2Session : IDisposable
    {
        public IntPtr Handle { get; private set; }

        public event Action<int> Sound;              // SFX / music id
        public event Action<int> Message;            // script id; see GetTextContext()
        public Func<bool> AskYesNo = () => false;    // answer the YES/NO window
        public Func<bool> CanLand = () => false;     // getting off the Jet Scooter
        public event Action<BattleAction> BattleActionPlayed;
        public event Action<int, bool> BattleHit;
        public event Action<int> BattleDeath;

        GCHandle self;
        // delegates are static so IL2CPP can call them; keep them referenced
        static readonly Native.IntCallback s_sound = OnSound, s_message = OnMessage, s_death = OnDeath;
        static readonly Native.AskCallback s_yesNo = OnYesNo, s_canLand = OnCanLand;
        static readonly Native.ActionCallback s_action = OnAction;
        static readonly Native.HitCallback s_hit = OnHit;

        public Ps2Session(uint seed)
        {
            Handle = Native.ps2_create(seed);
            if (Handle == IntPtr.Zero) throw new OutOfMemoryException("ps2_create");
            self = GCHandle.Alloc(this);
            var cb = new Callbacks
            {
                user = GCHandle.ToIntPtr(self),
                sound = Marshal.GetFunctionPointerForDelegate(s_sound),
                message = Marshal.GetFunctionPointerForDelegate(s_message),
                yesNo = Marshal.GetFunctionPointerForDelegate(s_yesNo),
                canLand = Marshal.GetFunctionPointerForDelegate(s_canLand),
                battleAction = Marshal.GetFunctionPointerForDelegate(s_action),
                battleHit = Marshal.GetFunctionPointerForDelegate(s_hit),
                battleDeath = Marshal.GetFunctionPointerForDelegate(s_death),
            };
            Native.ps2_set_callbacks(Handle, ref cb);
        }

        public CharInfo GetChar(int id) { Native.ps2_get_char(Handle, id, out var c); return c; }
        public TextContext GetTextContext() { Native.ps2_get_text_context(Handle, out var t); return t; }
        public GameMode Mode => (GameMode)Native.ps2_get_game_mode(Handle);

        /// <summary>Enter the map (after a new game, a battle, a scene, or FrameFlags.MapChanged).</summary>
        public void BeginMap() => Native.ps2_map_begin(Handle);
        /// <summary>One 60 Hz map frame. uiBusy: a message / menu window is still open.</summary>
        public FrameFlags MapFrame(Buttons held, Buttons pressed, bool uiBusy) =>
            (FrameFlags)Native.ps2_map_frame(Handle, (int)held, (int)pressed, uiBusy ? 1 : 0);
        public bool GetActor(int slot, out ActorInfo a) => Native.ps2_get_actor(Handle, slot, out a) != 0;

        public void Dispose()
        {
            if (Handle != IntPtr.Zero) { Native.ps2_destroy(Handle); Handle = IntPtr.Zero; }
            if (self.IsAllocated) self.Free();
        }

        static Ps2Session From(IntPtr user) => (Ps2Session)GCHandle.FromIntPtr(user).Target;

        [AOT.MonoPInvokeCallback(typeof(Native.IntCallback))]
        static void OnSound(IntPtr u, int id) => From(u).Sound?.Invoke(id);
        [AOT.MonoPInvokeCallback(typeof(Native.IntCallback))]
        static void OnMessage(IntPtr u, int s) => From(u).Message?.Invoke(s);
        [AOT.MonoPInvokeCallback(typeof(Native.AskCallback))]
        static int OnYesNo(IntPtr u) => From(u).AskYesNo() ? 1 : 0;
        [AOT.MonoPInvokeCallback(typeof(Native.AskCallback))]
        static int OnCanLand(IntPtr u) => From(u).CanLand() ? 1 : 0;
        [AOT.MonoPInvokeCallback(typeof(Native.ActionCallback))]
        static void OnAction(IntPtr u, ref BattleAction a) => From(u).BattleActionPlayed?.Invoke(a);
        [AOT.MonoPInvokeCallback(typeof(Native.HitCallback))]
        static void OnHit(IntPtr u, int f, int nd) => From(u).BattleHit?.Invoke(f, nd != 0);
        [AOT.MonoPInvokeCallback(typeof(Native.IntCallback))]
        static void OnDeath(IntPtr u, int f) => From(u).BattleDeath?.Invoke(f);
    }
}

#if !UNITY_5_3_OR_NEWER
// Outside Unity (plain .NET tests) provide the attribute IL2CPP needs.
namespace AOT
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MonoPInvokeCallbackAttribute : Attribute { public MonoPInvokeCallbackAttribute(Type t) { } }
}
#endif
