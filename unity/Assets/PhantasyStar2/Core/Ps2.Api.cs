// Ps2.Api.cs - host-facing accessors: what a front end reads and sets.
using System;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        public static int ps2_api_version() { return PS2_API_VERSION; }

        /// <summary>A new game with the given RNG seed.</summary>
        public static Ps2Game ps2_create(uint rng_seed)
        {
            Ps2Game g = new Ps2Game();
            g.rng_seed = rng_seed;
            ps2_new_game(g);
            return g;
        }

        static void stats_info(Ps2Stats c, Ps2CharInfo o)
        {
            o.status = c.status; o.paralyze = c.paralyze;
            o.hp = c.hp; o.max_hp = c.max_hp; o.tp = c.tp; o.max_tp = c.max_tp;
            o.level = c.level; o.exp = (int)c.exp;
            o.strength = c.strength; o.mental = c.mental; o.agility = c.agility;
            o.luck = c.luck; o.dexterity = c.dexterity; o.attack = c.attack;
            o.attack_mod = c.attack_mod; o.defense = c.defense;
            for (int i = 0; i < EQ_COUNT; i++) o.equip[i] = c.equip[i];
            o.battle_techs = c.battle_techs; o.map_techs = c.map_techs; o.item_count = c.item_count;
            for (int i = 0; i < PS2_MAX_ITEMS; i++) o.items[i] = c.items[i];
            Array.Clear(o.name, 0, o.name.Length);
        }

        public static void ps2_get_char(Ps2Game g, int id, Ps2CharInfo @out)
        {
            stats_info(g.chars[id & 7], @out);
            Array.Copy(g.names[id & 7], @out.name, PS2_NAME_LEN);
        }
        public static void ps2_get_enemy(Ps2Game g, int slot, Ps2CharInfo @out) { stats_info(g.battle.enemies[slot & 15], @out); }
        public static void ps2_set_char_hp_tp(Ps2Game g, int id, int hp, int tp)
        {
            g.chars[id & 7].hp = (ushort)hp; g.chars[id & 7].tp = (ushort)tp;
        }

        public static int ps2_get_party_count(Ps2Game g) { return g.party_count_m1 + 1; }
        public static int ps2_get_party_member(Ps2Game g, int i) { return g.party[i & 7]; }
        public static int ps2_get_money(Ps2Game g) { return (int)g.money; }
        public static void ps2_set_money(Ps2Game g, int m) { g.money = (uint)m; }
        public static int ps2_get_game_mode(Ps2Game g) { return g.game_mode; }
        public static void ps2_set_game_mode(Ps2Game g, int m) { g.game_mode = (byte)m; }
        public static void ps2_get_position(Ps2Game g, out int map, out int y, out int x)
        {
            map = g.map;
            y = g.map_y;
            x = g.map_x;
        }
        public static void ps2_set_position(Ps2Game g, int map, int y, int x)
        {
            g.map = (ushort)map; g.map_y = (ushort)y; g.map_x = (ushort)x;
        }
        public static int ps2_take_screen_changed(Ps2Game g) { int v = g.screen_changed; g.screen_changed = 0; return v != 0 ? 1 : 0; }
        public static int ps2_take_cutscene(Ps2Game g) { int v = g.cutscene_started; g.cutscene_started = -1; return v; }
        public static int ps2_get_scene(Ps2Game g, out int portrait, out int p0, out int p1)
        {
            portrait = g.portrait;
            p0 = g.scene_param[0];
            p1 = g.scene_param[1];
            return g.scene;
        }
        public static int ps2_get_flag(Ps2Game g, int i) { return g.flags[i & 0xFF]; }
        public static void ps2_set_flag(Ps2Game g, int i, int v) { g.flags[i & 0xFF] = (byte)v; }
        public static int ps2_get_jet_scooter(Ps2Game g, out int y, out int x)
        {
            y = g.scooter_y;
            x = g.scooter_x;
            return g.jet_scooter;
        }
        public static void ps2_set_jet_scooter(Ps2Game g, int on) { g.jet_scooter = (ushort)(on != 0 ? 1 : 0); }

        public static void ps2_get_text_context(Ps2Game g, out Ps2TextContext o)
        {
            o.character = g.character_index;
            o.character2 = g.character_index_2;
            o.enemy = g.battle.enemy_index;
            o.item = g.item_index;
            o.technique = g.battle.technique;
            o.value = (int)g.meseta_value;
        }

        public static int ps2_battle_formation(Ps2Game g) { return g.battle.formation; }
        public static int ps2_battle_enemy_present(Ps2Game g, int s) { return g.battle.fighter[8 + (s & 7)].obj_id != 0 ? 1 : 0; }
        public static int ps2_battle_enemy_group(Ps2Game g, int s) { return g.battle.fighter[8 + (s & 7)].fighter_id; }
        public static void ps2_battle_group_info(Ps2Game g, int grp, out int id, out int alive)
        {
            id = g.battle.enemy_id[grp & 1];
            alive = g.battle.enemy_num[grp & 1] + 1;
        }
        public static int ps2_battle_group2_start(Ps2Game g) { return g.battle.group2_start; }
        public static int ps2_battle_shown_damage(Ps2Game g, int grp) { return g.battle.enemy_damage[grp & 1]; }
        public static void ps2_battle_get_command(Ps2Game g, int ch, out int cmd, out int arg, out int target)
        {
            Ps2BattleCmd c = g.battle.cmd[ch & 7];
            cmd = c.command;
            arg = c.arg;
            target = c.target;
        }

        public static int ps2_get_map_object(Ps2Game g, int s, out int id, out int type,
                                             out int sub, out int x, out int y)
        {
            Ps2MapObj o = g.objects[s & 31];
            id = o.id;
            type = o.type;
            sub = o.subtype;
            x = o.x;
            y = o.y;
            return o.id != 0 ? 1 : 0;
        }
        public static void ps2_set_map_object_pos(Ps2Game g, int s, int x, int y)
        {
            g.objects[s & 31].x = (ushort)x; g.objects[s & 31].y = (ushort)y;
        }

        public static string ps2_item_name(int i) { return ps2_items[i & 0x7F].name; }
        public static string ps2_tech_name(int t) { return ps2_techs[t & 63].name; }
        public static string ps2_enemy_name(int e) { return (e > 0 && e < PS2_ENEMY_COUNT) ? ps2_enemies[e].name : ""; }
        public static int ps2_item_price(int i) { return ps2_items[i & 0x7F].price; }

        public static void ps2_save_to(Ps2Game g, byte[] buf) { ps2_save_image(g, buf); }
        public static int ps2_load_from(Ps2Game g, byte[] buf) { return ps2_load_image(g, buf) ? 1 : 0; }

        /// <summary>Saving anywhere on the map (not in the original): the image holds the tile
        /// the party (or the Jet Scooter) stands on, so loading it starts there. The original
        /// only saves in a building, where the map position is already the party's.</summary>
        public static void ps2_save_here(Ps2Game g, out byte[] image)
        {
            ushort y = g.map_y, x = g.map_x;
            Ps2MapObj o = g.map == MAP_MOTA_OVERWORLD && g.jet_scooter != 0 && g.objects[0].id == OBJ_JET_SCOOTER
                          ? g.objects[0] : g.party_objs[0];
            g.map_y = (ushort)(o.y & 0xFFF0);
            g.map_x = (ushort)(o.x & 0xFFF0);
            image = new byte[PS2_SAVE_SIZE];
            ps2_save_image(g, image);
            g.map_y = y; g.map_x = x;
        }

        public static void ps2_map_facing_get(Ps2Game g, int y, int x, int dir, Ps2Facing @out)
        {
            @out.CopyFrom(ps2_map_facing(g, (ushort)y, (ushort)x, (uint)dir));
        }

        // ------------------------------------------------------------------------
        // The map, frame by frame
        // ------------------------------------------------------------------------

        /// <summary>slot 0-15: party (0 = leader), 16-47: map objects. Returns 0 if empty.</summary>
        public static int ps2_get_actor(Ps2Game g, int slot, out Ps2ActorInfo @out)
        {
            @out = default(Ps2ActorInfo);
            Ps2MapObj o = ps2_actor(g, (uint)slot);
            if (o == null || o.id == 0) return 0;
            @out.id = o.id;
            @out.x = o.x; @out.y = o.y;
            @out.screen_x = o.sprite_x; @out.screen_y = o.sprite_y;
            @out.frame = o.frame; @out.facing = o.facing;
            @out.flags = ((o.render & 2) != 0 ? PS2_ACTOR_HIDDEN : 0) | ((o.render & 0x80) != 0 ? PS2_ACTOR_ON_SCREEN : 0) |
                         ((o.x_step != 0 || o.y_step != 0) ? PS2_ACTOR_MOVING : 0) | (o.frozen != 0 ? PS2_ACTOR_FROZEN : 0);
            @out.type = o.type; @out.subtype = o.subtype;
            return 1;
        }

        public static void ps2_get_camera(Ps2Game g, out int x, out int y, out int w, out int h)
        {
            x = g.camera_x;
            y = g.camera_y;
            w = g.camera_max_x;
            h = g.camera_max_y;
        }

        public static void ps2_get_screen_shake(Ps2Game g, int[] out4)
        {
            for (int i = 0; i < 4; i++) out4[i] = g.shake[i];
        }

        /// <summary>What the leader faces, using the on-screen boxes as the A button does.</summary>
        public static void ps2_get_leader_facing(Ps2Game g, Ps2Facing @out)
        {
            @out.present = false; @out.type = 0; @out.subtype = 0; @out.obj_x = 0; @out.obj_y = 0;
            Ps2MapObj L = g.party_objs[0];
            ushort saved = g.d6;
            Ps2MapObj t = ps2_motion_target(g, 0, L.facing != 0 ? (ushort)(L.facing / 3) : (ushort)0);
            g.d6 = saved;
            if (t != null) { @out.present = true; @out.type = t.type; @out.subtype = t.subtype; }
            @out.obj_x = g.objects[0].x;                       // see Ps2Facing
            @out.obj_y = g.objects[0].y;
        }

        /// <summary>Collision of the 16x16 tile at pixel (y, x), wrapping like the map:
        /// bit 0 solid, bit 1 something happens there (exit, door, hole...),
        /// bits 8-15 the 32x32 block number. For drawing debug maps.</summary>
        public static int ps2_get_tile_flags(Ps2Game g, int y, int x)
        {
            byte block;
            uint bit;
            byte c = ps2_map_collision_at(g, y, x, g.collide_bg, out block, out bit);
            int f = (int)((uint)((c >> (int)bit) & 1) | ((uint)((c >> (int)(bit + 4)) & 1) << 1) | ((uint)block << 8));
            if (g.map_type == 2 && !g.collide_bg)
            {                                                  // towns: exits are in the BG layout (loc_6F56)
                byte b2;
                c = ps2_map_collision_at(g, y, x, true, out b2, out bit);
                f |= (int)(((c >> (int)(bit + 4)) & 1) << 1);
            }
            return f;
        }
    }
}
