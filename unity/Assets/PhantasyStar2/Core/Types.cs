// Types.cs - the game state and data record types.
//
// Field names and integer widths are the C ones on purpose: the rules code in
// Ps2.*.cs is a line-by-line port and wrap-around must match the original.
// C structs became classes (the C code passes pointers to them everywhere), so
// "a = b" on a struct in C is a.CopyFrom(b) here.
using System;

namespace PhantasyStar2
{
    /// <summary>Character or enemy statistics (Character_stats, 64 bytes in the ROM).</summary>
    public sealed class Ps2Stats
    {
        public byte status;          // ST_*
        public byte paralyze;        // PAR_*; enemies: also type bits
        public ushort hp, max_hp;
        public ushort tp, max_tp;
        public ushort level;         // enemies: meseta
        public uint exp;             // enemies: EXP is the high word
        public ushort strength;
        public ushort mental;
        public ushort agility;
        public ushort luck;
        public ushort dexterity;
        public ushort attack;        // base attack
        public ushort attack_mod;    // attack with equipment; enemies: attack
        public ushort defense;       // includes equipment
        public readonly byte[] equip = new byte[Consts.EQ_COUNT];   // head, right hand, left hand, body, legs
        public byte battle_techs;    // enemies: technique
        public byte map_techs;       // enemies: technique use rate
        public byte item_count;      // enemies: technique success index
        public readonly byte[] items = new byte[Consts.PS2_MAX_ITEMS];
        public readonly byte[] name = new byte[8];                  // 4 spaces + 4-letter name (ASCII)

        public void CopyFrom(Ps2Stats o)
        {
            status = o.status; paralyze = o.paralyze;
            hp = o.hp; max_hp = o.max_hp; tp = o.tp; max_tp = o.max_tp;
            level = o.level; exp = o.exp;
            strength = o.strength; mental = o.mental; agility = o.agility; luck = o.luck;
            dexterity = o.dexterity; attack = o.attack; attack_mod = o.attack_mod; defense = o.defense;
            Array.Copy(o.equip, equip, equip.Length);
            battle_techs = o.battle_techs; map_techs = o.map_techs; item_count = o.item_count;
            Array.Copy(o.items, items, items.Length);
            Array.Copy(o.name, name, name.Length);
        }

        public void Clear()
        {
            status = 0; paralyze = 0;
            hp = 0; max_hp = 0; tp = 0; max_tp = 0;
            level = 0; exp = 0;
            strength = 0; mental = 0; agility = 0; luck = 0;
            dexterity = 0; attack = 0; attack_mod = 0; defense = 0;
            Array.Clear(equip, 0, equip.Length);
            battle_techs = 0; map_techs = 0; item_count = 0;
            Array.Clear(items, 0, items.Length);
            Array.Clear(name, 0, name.Length);
        }
    }

    /// <summary>Char_battle_commands entry.</summary>
    public sealed class Ps2BattleCmd
    {
        public ushort command;       // CMD_*
        public ushort arg;           // tech/item id; for attacks: weapon toggle
        public ushort target;        // enemy group start index or character id

        public void CopyFrom(Ps2BattleCmd o) { command = o.command; arg = o.arg; target = o.target; }
        public void Clear() { command = 0; arg = 0; target = 0; }
    }

    /// <summary>The logic fields of one battle object.</summary>
    public sealed class Ps2Fighter
    {
        public ushort obj_id;        // 0 = no object (absent / removed)
        public ushort routine;       // characters: 3 = dead; enemies: 4 = dead
        public byte bstat;           // BS_*
        public ushort target;        // battle_target
        public ushort fighter_id;    // characters: char id; enemies: group start
        public ushort hits;          // multi-hit counter
        public byte attack_sound;    // enemies
        public byte tech_sound;
        public ushort anim;          // battle_anim (animation request for the UI)

        public void CopyFrom(Ps2Fighter o)
        {
            obj_id = o.obj_id; routine = o.routine; bstat = o.bstat; target = o.target;
            fighter_id = o.fighter_id; hits = o.hits; attack_sound = o.attack_sound;
            tech_sound = o.tech_sound; anim = o.anim;
        }

        public void Clear()
        {
            obj_id = 0; routine = 0; bstat = 0; target = 0; fighter_id = 0; hits = 0;
            attack_sound = 0; tech_sound = 0; anim = 0;
        }
    }

    public sealed class Ps2Battle
    {
        public ushort formation;                              // Enemy_formation
        public readonly ushort[] enemy_id = new ushort[2];    // Enemy_1 / Enemy_2
        public readonly short[] enemy_num = new short[2];     // alive count - 1 (-1 = none)
        public ushort group2_start;                           // Enemy_group_2_start_num
        public ushort escape_rate;                            // 0..$100; 0 = can't run (bosses)
        public readonly ushort[] enemy_damage = new ushort[2]; // damage shown for each group this action
        public uint total_exp;
        public uint total_meseta;
        public readonly Ps2Stats[] enemies = Ps2Game.NewArray<Ps2Stats>(16);
        public readonly Ps2Fighter[] fighter = Ps2Game.NewArray<Ps2Fighter>(Consts.PS2_FIGHTERS);
        public readonly Ps2BattleCmd[] cmd = Ps2Game.NewArray<Ps2BattleCmd>(Ids.PS2_CHAR_COUNT);
        public readonly ushort[][] turn_order = Ps2Game.NewRows<ushort>(16, 2);   // { fighter, agility }
        public ushort turn_index;
        public ushort plasma_ring_countup;
        public ushort command_used;      // Battle_command_used (-1 after the hit)
        public ushort script_id;         // Battle_script_ID: message after the action
        public byte tech_type;           // type bits of the technique
        public byte tech_tp;             // Tech_TP_consumption
        public byte technique;           // Technique_index
        public byte item;                // Item_index
        public ushort enemies_first;     // enemies act first (ambush / run)
        public ushort curse_cured;
        public ushort enemy_index;       // enemy name for messages
        public ushort d0_high;           // high word of d0 (read by a luck-check bug)
        public bool escaped;             // Shinb worked: leave the battle
        public bool plasma_ring;         // Army Eye's Plasma Ring: taken to Gaira
        public readonly Ps2Stats[] saved_chars = Ps2Game.NewArray<Ps2Stats>(Ids.PS2_CHAR_COUNT);

        /// <summary>Deep copy of every field (g-&gt;battle = o-&gt;battle).</summary>
        public void CopyFrom(Ps2Battle o)
        {
            formation = o.formation;
            Array.Copy(o.enemy_id, enemy_id, 2); Array.Copy(o.enemy_num, enemy_num, 2);
            group2_start = o.group2_start; escape_rate = o.escape_rate;
            Array.Copy(o.enemy_damage, enemy_damage, 2);
            total_exp = o.total_exp; total_meseta = o.total_meseta;
            for (int i = 0; i < enemies.Length; i++) enemies[i].CopyFrom(o.enemies[i]);
            for (int i = 0; i < fighter.Length; i++) fighter[i].CopyFrom(o.fighter[i]);
            for (int i = 0; i < cmd.Length; i++) cmd[i].CopyFrom(o.cmd[i]);
            for (int i = 0; i < turn_order.Length; i++) Array.Copy(o.turn_order[i], turn_order[i], turn_order[i].Length);
            turn_index = o.turn_index; plasma_ring_countup = o.plasma_ring_countup;
            command_used = o.command_used; script_id = o.script_id;
            tech_type = o.tech_type; tech_tp = o.tech_tp; technique = o.technique; item = o.item;
            enemies_first = o.enemies_first; curse_cured = o.curse_cured; enemy_index = o.enemy_index;
            d0_high = o.d0_high; escaped = o.escaped; plasma_ring = o.plasma_ring;
            for (int i = 0; i < saved_chars.Length; i++) saved_chars[i].CopyFrom(o.saved_chars[i]);
        }

        /// <summary>memset(&amp;g->battle, 0, sizeof g->battle)</summary>
        public void Clear()
        {
            formation = 0;
            Array.Clear(enemy_id, 0, 2); Array.Clear(enemy_num, 0, 2);
            group2_start = 0; escape_rate = 0;
            Array.Clear(enemy_damage, 0, 2);
            total_exp = 0; total_meseta = 0;
            foreach (var e in enemies) e.Clear();
            foreach (var f in fighter) f.Clear();
            foreach (var c in cmd) c.Clear();
            foreach (var t in turn_order) Array.Clear(t, 0, t.Length);
            turn_index = 0; plasma_ring_countup = 0; command_used = 0; script_id = 0;
            tech_type = 0; tech_tp = 0; technique = 0; item = 0;
            enemies_first = 0; curse_cured = 0; enemy_index = 0; d0_high = 0;
            escaped = false; plasma_ring = false;
            foreach (var s in saved_chars) s.Clear();
        }
    }

    /// <summary>An object in the map: a party sprite or a map object (person, chest, door, event spot).</summary>
    public sealed class Ps2MapObj
    {
        public ushort id;                 // OBJ_* (0 = free slot)
        public byte type, subtype;        // interaction type and argument
        public ushort x, y;               // position in pixels
        public byte render;               // bit0 delete, bit1 hidden, bit7 drawn
        public byte frozen;               // nonzero while talking (stands still)
        public ushort routine;
        public short x_step, y_step;      // pixels added each frame
        public ushort sprite_y, sprite_x; // screen position + $80
        public ushort frame;              // mapping frame (facing + walk frame)
        public short anim_timer;
        public short timer;               // step duration / wait timer
        public ushort facing;             // 0 up, 3 down, 6 left, 9 right
        public ushort hitbox;             // row of the interaction box table
        public ushort step_flag;          // damage floor hurts once per step
        public ushort anim;               // walk animation counter
        public sbyte range_x, range_y;    // how far an NPC has wandered
        // not in the original: how far the object was moved to stand on gen2's map (Ps2.Gen2.cs),
        // for the code that knows the original's places by number
        public short gen2_dx, gen2_dy;

        public void CopyFrom(Ps2MapObj o)
        {
            id = o.id; type = o.type; subtype = o.subtype; x = o.x; y = o.y;
            render = o.render; frozen = o.frozen; routine = o.routine;
            x_step = o.x_step; y_step = o.y_step; sprite_y = o.sprite_y; sprite_x = o.sprite_x;
            frame = o.frame; anim_timer = o.anim_timer; timer = o.timer; facing = o.facing;
            hitbox = o.hitbox; step_flag = o.step_flag; anim = o.anim;
            range_x = o.range_x; range_y = o.range_y;
            gen2_dx = o.gen2_dx; gen2_dy = o.gen2_dy;
        }

        public void Clear()
        {
            id = 0; type = 0; subtype = 0; x = 0; y = 0;
            render = 0; frozen = 0; routine = 0;
            x_step = 0; y_step = 0; sprite_y = 0; sprite_x = 0;
            frame = 0; anim_timer = 0; timer = 0; facing = 0;
            hitbox = 0; step_flag = 0; anim = 0;
            range_x = 0; range_y = 0;
            gen2_dx = 0; gen2_dy = 0;
        }
    }

    /// <summary>One battle action, reported to the host (ps2_hooks.h).</summary>
    public struct Ps2BattleAction
    {
        public int kind;      // PS2_ACT_*
        public int actor;     // fighter slot: 0..7 character id, 8..15 enemy
        public int anim;      // battle_anim requested (weapon/tech animation)
        public int sound;     // sound played on impact
        public int targets;   // bit n = fighter slot n was targeted
    }

    /// <summary>Host callbacks (Ps2Callbacks in ps2_hooks.h). Unset ones do nothing / answer NO.</summary>
    public sealed class Ps2Callbacks
    {
        public Action<int> sound;                    // SFX (0xA0..) or music (0x81..)
        public Action<int> message;                  // script id (high byte = table, low = entry)
        public Func<bool> yes_no;                    // YES/NO window
        public Func<bool> can_land;                  // getting off the Jet Scooter
        public Action<Ps2BattleAction> battle_action;
        public Action<int, bool> battle_hit;         // fighter, no_damage
        public Action<int> battle_death;             // fighter
    }

    /// <summary>The map object the leader is facing (ps2_field.h).</summary>
    public sealed class Ps2Facing
    {
        public bool present;
        public byte type, subtype;
        public ushort obj_x, obj_y;

        public void CopyFrom(Ps2Facing o)
        {
            present = o.present; type = o.type; subtype = o.subtype; obj_x = o.obj_x; obj_y = o.obj_y;
        }
    }

    /// <summary>The whole game state (struct Ps2Game in ps2.h).</summary>
    public sealed class Ps2Game
    {
        public readonly Ps2Stats[] chars = NewArray<Ps2Stats>(Ids.PS2_CHAR_COUNT);  // Character_stats
        public ushort party_count_m1;            // Party_members_num (count - 1)
        public ushort party_joined;              // Party_members_joined
        public ushort party_join_next;           // Party_member_join_next
        public readonly ushort[] party = new ushort[8];        // Party_member_ID; [4..7] is scratch space
        public readonly ushort[] party_backup = new ushort[4]; // Neifirst battle, reorder
        public uint money;                       // Current_money
        public ushort party_count_backup;
        public byte storage_count;               // the Central Tower item keeper
        public readonly byte[] storage = new byte[Consts.PS2_MAX_ITEMS];
        public ushort scratch_c602;              // loop counter used by menus
        public ushort map;                       // Map_index
        public ushort map_y, map_x;              // Map_Y_pos / Map_X_pos
        public ushort jet_scooter;               // Jet_Scooter_flag
        public ushort scooter_y, scooter_x;
        public ushort planet;                    // 0 Motavia, 1 Dezolis
        public ushort save_map, save_y, save_x;  // where the last Data Memory save was
        public ushort dungeon_map, dungeon_y, dungeon_x;  // last dungeon entrance (Escapipe)
        public ushort save_planet;               // planet of the last save
        public ushort save_town;                 // which Data Memory (town)
        public readonly byte[][] names = NewRows<byte>(8, Consts.PS2_NAME_LEN);   // Character_names (ASCII)
        public readonly byte[] flags = new byte[Consts.PS2_FLAG_BYTES];           // town/event/chest flags

        // encounters
        public readonly ushort[] formations_index = new ushort[2];
        public ushort encounter_step_flag;
        public ushort encounter_step_counter;
        public ushort encounter_rate_decreased;  // Hidapipe

        public uint rng_seed;                    // RNG_seed
        public uint rng_last;                    // d0 returned by the last ps2_rng()
        public byte game_mode;                   // Game_mode_index (GAMEMODE_*)
        public short screen_changed;             // Screen_changed_flag: -1 = reload map
        public ushort scene;                     // Scene_index (SCENE_*)
        public ushort portrait;                  // Portrait_index
        public readonly ushort[] scene_param = new ushort[2];   // price rate, shop id...
        public ushort map_type;                  // tileset type of the map
        public ushort camera_max_y, camera_max_x; // map size in pixels
        public byte collision_table;             // index into ps2_map_collision
        public bool collide_bg;                  // collision uses the BG layout
        public Ps2Gen2Field gen2;                // not in the original: the map is played on gen2's (Ps2.Gen2.cs)
        public int gen2_pos_map = -1;            // map_y / map_x were taken on gen2's version of this map
        public bool dungeon_gen2;                // dungeon_y / dungeon_x were taken on gen2's version of dungeon_map
        public bool gen2_falling;                // down a pit onto the next gen2 floor: map_y / map_x are gen2's
        public int gen2_sub;                     // which of the map's gen2 floors (Ps2Gen2Field.floors) the party is on
        public bool scooter_gen2;                // scooter_y / scooter_x are on gen2's Motavia
        public readonly Ps2MapObj[] objects = NewArray<Ps2MapObj>(32);     // map objects ($E800)
        public readonly Ps2MapObj[] party_objs = NewArray<Ps2MapObj>(16);  // party sprites ($E400, 4 used)

        // per-frame map state (motion)
        public readonly ushort[][] pos_table = NewRows<ushort>(64, 2);   // Character_pos_table: leader x, y
        public ushort pos_index;                 // Character_pos_table_index (bytes)
        public ushort camera_y, camera_x;        // Camera_Y/X_pos_BG
        public short camera_step_y, camera_step_x;
        public ushort scroll_mode;               // 0 = the map wraps
        public ushort cutscene_flag;
        public ushort cutscene_index;
        public ushort cutscene_frame;            // Cutscene_input_frame
        public byte cutscene_joypad;             // high byte of Cutscene_joypad
        public byte joy_held, joy_pressed;       // Joypad_held / Joypad_pressed
        public ushort general_timer;
        public ushort event_map, event_y, event_x;  // map after a timed event
        public ushort opening_text;              // next opening-demo text
        public bool interaction_pending;         // Interaction_routine set by a map event
        public ushort interaction_type;          // Interaction_type to run
        public bool talking;                     // an NPC was frozen by Map_Interact
        public ushort d6;                        // register d6 between object routines
        public readonly short[] shake = new short[4];           // screen shake offsets
        public readonly byte[] layout_bg = new byte[0x1800];    // Map_layout_BG: one byte per 32x32
        public readonly byte[] layout_fg = new byte[0x1800];    // Map_layout_FG
        public short cutscene_started;           // last cutscene started, for the host (-1 none)

        // scratch variables the original keeps in RAM between routines
        public ushort character_index;
        public ushort character_index_2;
        public ushort inventory_offset;
        public byte item_index;
        public uint meseta_value;                // Meseta_value / EXP_points_buffer
        public byte current_sound;               // Current_sound (map music)

        public readonly Ps2Battle battle = new Ps2Battle();
        public readonly Ps2Stats[] gaira_saved_chars = NewArray<Ps2Stats>(Ids.PS2_CHAR_COUNT);  // kit taken at Gaira

        public Ps2Callbacks cb = new Ps2Callbacks();   // host callbacks (ps2_set_callbacks)

        // bytes of $C600-$C6FF the port doesn't interpret, kept so a loaded save is written back unchanged
        public readonly byte[] raw_c600 = new byte[256];

        /// <summary>Deep copy of the whole state except <see cref="cb"/>. Each array element keeps its
        /// own object, so references held to characters and map objects stay valid.</summary>
        public void CopyFrom(Ps2Game o)
        {
            for (int i = 0; i < chars.Length; i++) chars[i].CopyFrom(o.chars[i]);
            party_count_m1 = o.party_count_m1;
            party_joined = o.party_joined;
            party_join_next = o.party_join_next;
            Array.Copy(o.party, party, party.Length);
            Array.Copy(o.party_backup, party_backup, party_backup.Length);
            money = o.money;
            party_count_backup = o.party_count_backup;
            storage_count = o.storage_count;
            Array.Copy(o.storage, storage, storage.Length);
            scratch_c602 = o.scratch_c602;
            map = o.map;
            map_y = o.map_y;
            map_x = o.map_x;
            jet_scooter = o.jet_scooter;
            scooter_y = o.scooter_y;
            scooter_x = o.scooter_x;
            planet = o.planet;
            save_map = o.save_map;
            save_y = o.save_y;
            save_x = o.save_x;
            dungeon_map = o.dungeon_map;
            dungeon_y = o.dungeon_y;
            dungeon_x = o.dungeon_x;
            save_planet = o.save_planet;
            save_town = o.save_town;
            for (int i = 0; i < names.Length; i++) Array.Copy(o.names[i], names[i], names[i].Length);
            Array.Copy(o.flags, flags, flags.Length);
            Array.Copy(o.formations_index, formations_index, formations_index.Length);
            encounter_step_flag = o.encounter_step_flag;
            encounter_step_counter = o.encounter_step_counter;
            encounter_rate_decreased = o.encounter_rate_decreased;
            rng_seed = o.rng_seed;
            rng_last = o.rng_last;
            game_mode = o.game_mode;
            screen_changed = o.screen_changed;
            scene = o.scene;
            portrait = o.portrait;
            Array.Copy(o.scene_param, scene_param, scene_param.Length);
            map_type = o.map_type;
            camera_max_y = o.camera_max_y;
            camera_max_x = o.camera_max_x;
            collision_table = o.collision_table;
            collide_bg = o.collide_bg;
            gen2 = o.gen2; gen2_pos_map = o.gen2_pos_map; dungeon_gen2 = o.dungeon_gen2; scooter_gen2 = o.scooter_gen2; gen2_falling = o.gen2_falling; gen2_sub = o.gen2_sub;
            for (int i = 0; i < objects.Length; i++) objects[i].CopyFrom(o.objects[i]);
            for (int i = 0; i < party_objs.Length; i++) party_objs[i].CopyFrom(o.party_objs[i]);
            for (int i = 0; i < pos_table.Length; i++) Array.Copy(o.pos_table[i], pos_table[i], pos_table[i].Length);
            pos_index = o.pos_index;
            camera_y = o.camera_y;
            camera_x = o.camera_x;
            camera_step_y = o.camera_step_y;
            camera_step_x = o.camera_step_x;
            scroll_mode = o.scroll_mode;
            cutscene_flag = o.cutscene_flag;
            cutscene_index = o.cutscene_index;
            cutscene_frame = o.cutscene_frame;
            cutscene_joypad = o.cutscene_joypad;
            joy_held = o.joy_held;
            joy_pressed = o.joy_pressed;
            general_timer = o.general_timer;
            event_map = o.event_map;
            event_y = o.event_y;
            event_x = o.event_x;
            opening_text = o.opening_text;
            interaction_pending = o.interaction_pending;
            interaction_type = o.interaction_type;
            talking = o.talking;
            d6 = o.d6;
            Array.Copy(o.shake, shake, shake.Length);
            Array.Copy(o.layout_bg, layout_bg, layout_bg.Length);
            Array.Copy(o.layout_fg, layout_fg, layout_fg.Length);
            cutscene_started = o.cutscene_started;
            character_index = o.character_index;
            character_index_2 = o.character_index_2;
            inventory_offset = o.inventory_offset;
            item_index = o.item_index;
            meseta_value = o.meseta_value;
            current_sound = o.current_sound;
            battle.CopyFrom(o.battle);
            for (int i = 0; i < gaira_saved_chars.Length; i++) gaira_saved_chars[i].CopyFrom(o.gaira_saved_chars[i]);
            Array.Copy(o.raw_c600, raw_c600, raw_c600.Length);
        }

        /// <summary>memset(g, 0, sizeof *g), except that <see cref="cb"/> is left alone.</summary>
        public void Clear()
        {
            foreach (var c in chars) c.Clear();
            party_count_m1 = 0; party_joined = 0; party_join_next = 0;
            Array.Clear(party, 0, party.Length);
            Array.Clear(party_backup, 0, party_backup.Length);
            money = 0; party_count_backup = 0; storage_count = 0;
            Array.Clear(storage, 0, storage.Length);
            scratch_c602 = 0; map = 0; map_y = 0; map_x = 0;
            jet_scooter = 0; scooter_y = 0; scooter_x = 0; planet = 0;
            save_map = 0; save_y = 0; save_x = 0;
            dungeon_map = 0; dungeon_y = 0; dungeon_x = 0;
            save_planet = 0; save_town = 0;
            foreach (var n in names) Array.Clear(n, 0, n.Length);
            Array.Clear(flags, 0, flags.Length);
            Array.Clear(formations_index, 0, 2);
            encounter_step_flag = 0; encounter_step_counter = 0; encounter_rate_decreased = 0;
            rng_seed = 0; rng_last = 0; game_mode = 0; screen_changed = 0;
            scene = 0; portrait = 0;
            Array.Clear(scene_param, 0, 2);
            map_type = 0; camera_max_y = 0; camera_max_x = 0;
            collision_table = 0; collide_bg = false;
            gen2 = null; gen2_pos_map = -1; dungeon_gen2 = false; scooter_gen2 = false; gen2_falling = false; gen2_sub = 0;
            foreach (var o in objects) o.Clear();
            foreach (var o in party_objs) o.Clear();
            foreach (var p in pos_table) Array.Clear(p, 0, p.Length);
            pos_index = 0; camera_y = 0; camera_x = 0; camera_step_y = 0; camera_step_x = 0;
            scroll_mode = 0; cutscene_flag = 0; cutscene_index = 0; cutscene_frame = 0;
            cutscene_joypad = 0; joy_held = 0; joy_pressed = 0; general_timer = 0;
            event_map = 0; event_y = 0; event_x = 0; opening_text = 0;
            interaction_pending = false; interaction_type = 0; talking = false; d6 = 0;
            Array.Clear(shake, 0, shake.Length);
            Array.Clear(layout_bg, 0, layout_bg.Length);
            Array.Clear(layout_fg, 0, layout_fg.Length);
            cutscene_started = 0;
            character_index = 0; character_index_2 = 0; inventory_offset = 0;
            item_index = 0; meseta_value = 0; current_sound = 0;
            battle.Clear();
            foreach (var s in gaira_saved_chars) s.Clear();
            Array.Clear(raw_c600, 0, raw_c600.Length);
        }

        internal static T[] NewArray<T>(int n) where T : new()
        {
            var a = new T[n];
            for (int i = 0; i < n; i++) a[i] = new T();
            return a;
        }

        internal static T[][] NewRows<T>(int n, int width)
        {
            var a = new T[n][];
            for (int i = 0; i < n; i++) a[i] = new T[width];
            return a;
        }
    }

    // ---- read-only data records (ps2_data.h, ps2_map.h) -------------------------

    public sealed class Ps2ItemData
    {
        public readonly string name;
        public readonly ushort price;
        public readonly byte flags;        // ITEMF_*
        public readonly byte equip_mask;   // bit n = character n can equip
        public readonly byte attack;
        public readonly byte defense;
        public Ps2ItemData(string name, ushort price, byte flags, byte equip_mask, byte attack, byte defense)
        {
            this.name = name; this.price = price; this.flags = flags; this.equip_mask = equip_mask;
            this.attack = attack; this.defense = defense;
        }
    }

    public sealed class Ps2TechData
    {
        public readonly string name;
        public readonly byte tp;       // TP cost
        public readonly byte flags;    // TECHF_*
        public readonly byte power;    // damage/heal rate; $FF means 500
        public Ps2TechData(string name, byte tp, byte flags, byte power)
        {
            this.name = name; this.tp = tp; this.flags = flags; this.power = power;
        }
    }

    public sealed class Ps2TechProps
    {
        public readonly byte success;  // success rate 0..255
        public readonly byte sound;    // SFX id
        public readonly byte anim;     // graphics set index
        public Ps2TechProps(byte success, byte sound, byte anim)
        {
            this.success = success; this.sound = sound; this.anim = anim;
        }
    }

    public sealed class Ps2WeaponProps
    {
        public readonly byte fixed_damage;  // guns: fixed damage rate; 1 = paralysis shot
        public readonly byte range;         // sword types: 0 single, 1 group, 2 all. guns: number of hits
        public readonly byte sound;
        public readonly byte anim;
        public Ps2WeaponProps(byte fixed_damage, byte range, byte sound, byte anim)
        {
            this.fixed_damage = fixed_damage; this.range = range; this.sound = sound; this.anim = anim;
        }
    }

    public sealed class Ps2EnemyData
    {
        public readonly string name;
        public readonly ushort exp;
        public readonly ushort meseta;
        public readonly ushort attack;
        public readonly ushort defense;
        public readonly byte type;           // ENEMY_TYPE_*
        public readonly byte agility;
        public readonly ushort hp;
        public readonly sbyte tech;          // <0: damage tech with rate -tech (odd = all); >0 special
        public readonly byte tech_rate;      // chance to use tech (0..255, $FF always)
        public readonly byte tech_success;   // base index into the enemy tech success table
        public readonly byte escape;         // escape chance 0..255
        public readonly byte obj_id;
        public readonly byte anim_delay;
        public readonly byte[] unknown;      // 4 bytes: battle effect y/2, x offset/2 (negated), technique effect y/2, unused (asm: loc_8D4)
        public readonly byte attack_sound;
        public readonly byte tech_sound;
        public readonly byte[] anim;         // 2 bytes
        public Ps2EnemyData(string name, ushort exp, ushort meseta, ushort attack, ushort defense, byte type,
                            byte agility, ushort hp, sbyte tech, byte tech_rate, byte tech_success, byte escape,
                            byte obj_id, byte anim_delay, byte[] unknown, byte attack_sound, byte tech_sound,
                            byte[] anim)
        {
            this.name = name; this.exp = exp; this.meseta = meseta; this.attack = attack; this.defense = defense;
            this.type = type; this.agility = agility; this.hp = hp; this.tech = tech; this.tech_rate = tech_rate;
            this.tech_success = tech_success; this.escape = escape; this.obj_id = obj_id;
            this.anim_delay = anim_delay; this.unknown = unknown; this.attack_sound = attack_sound;
            this.tech_sound = tech_sound; this.anim = anim;
        }
    }

    public sealed class Ps2Formation
    {
        public readonly byte enemy1, count1, enemy2, count2, layout;
        public Ps2Formation(byte enemy1, byte count1, byte enemy2, byte count2, byte layout)
        {
            this.enemy1 = enemy1; this.count1 = count1; this.enemy2 = enemy2; this.count2 = count2;
            this.layout = layout;
        }
    }

    public sealed class Ps2LevelEntry
    {
        public readonly byte level;
        public readonly uint exp;        // EXP needed (24-bit)
        public readonly byte[] stat;     // indexed by LVSTAT_* (9 entries)
        public readonly byte techs;      // high nibble: battle techs gained, low: map techs
        public Ps2LevelEntry(byte level, uint exp, byte[] stat, byte techs)
        {
            this.level = level; this.exp = exp; this.stat = stat; this.techs = techs;
        }
    }

    public sealed class Ps2MapInfo
    {
        public readonly byte planet;          // 0 Motavia, 1 Dezolis
        public readonly byte tileset;         // low nibble: tileset; type (2 = town, 3 = dungeon)
        public readonly byte camera_max;      // high nibble y, low nibble x (x 256 px)
        public readonly byte[] formations;    // encounter group before / after Climatrol
        public readonly byte collision_flags;
        public readonly byte palette;
        public readonly ushort transitions;   // offset into ps2_map_transitions
        public readonly byte flags;           // bit 7: ($F73C)
        public readonly byte music;
        public Ps2MapInfo(byte planet, byte tileset, byte camera_max, byte formations0, byte formations1,
                          byte collision_flags, byte palette, ushort transitions, byte flags, byte music)
        {
            this.planet = planet; this.tileset = tileset; this.camera_max = camera_max;
            formations = new[] { formations0, formations1 };
            this.collision_flags = collision_flags; this.palette = palette; this.transitions = transitions;
            this.flags = flags; this.music = music;
        }
    }

    public sealed class Ps2MapLayout
    {
        public readonly uint bg, fg;      // offsets of the compressed layouts in ps2_map_layout_data
        public readonly byte collision;   // which collision table the map uses
        public Ps2MapLayout(uint bg, uint fg, byte collision)
        {
            this.bg = bg; this.fg = fg; this.collision = collision;
        }
    }

    // ---- host-facing copies (ps2_api.h) -----------------------------------------

    public sealed class Ps2CharInfo
    {
        public int status, paralyze;
        public int hp, max_hp, tp, max_tp, level;
        public int exp;
        public int strength, mental, agility, luck, dexterity, attack, attack_mod, defense;
        public readonly int[] equip = new int[5];     // head, right, left, body, legs (item ids)
        public int battle_techs, map_techs, item_count;
        public readonly int[] items = new int[16];    // bit 7 = equipped
        public readonly byte[] name = new byte[8];    // ASCII, NUL padded

        public string Name
        {
            get
            {
                int n = 0;
                while (n < name.Length && name[n] != 0) n++;
                return System.Text.Encoding.ASCII.GetString(name, 0, n).Trim();
            }
        }
    }

    public struct Ps2TextContext
    {
        public int character, character2;   // character ids
        public int enemy;                   // enemy id (battle)
        public int item, technique;
        public int value;                   // meseta or EXP
    }

    public struct Ps2ActorInfo
    {
        public int id;                      // OBJ_*; 0 = empty slot
        public int x, y;                    // map position in pixels
        public int screen_x, screen_y;      // sprite position: screen + 128
        public int frame;                   // mapping frame (facing + walk frame)
        public int facing;                  // 0 up, 3 down, 6 left, 9 right
        public int flags;                   // PS2_ACTOR_*
        public int type, subtype;           // interaction type and argument
    }
}
