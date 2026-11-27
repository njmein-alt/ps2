// StateHash.cs - hashes the whole game state in a fixed field order (FNV-1a over each field at its original width).
// The recorded results in ps2cs/golden/ depend on this order: changing it changes every hash.
using System.IO;
using PhantasyStar2;

namespace Ps2Trace
{
    public static class StateHash
    {
        static uint sh_hash;
        public static TextWriter sh_dump;      // when set, every field is printed as "path=value"

        static void sh_put(string path, string name, int i, int j, uint v, int width)
        {
            if (width == 1) v &= 0xFFu; else if (width == 2) v &= 0xFFFFu;
            for (int k = 0; k < width; k++) { sh_hash ^= (v >> (8 * k)) & 0xFFu; sh_hash *= 16777619u; }
            if (sh_dump != null)
            {
                sh_dump.Write(path); sh_dump.Write(name);
                if (i >= 0) { sh_dump.Write('['); sh_dump.Write(i); sh_dump.Write(']'); }
                if (j >= 0) { sh_dump.Write('['); sh_dump.Write(j); sh_dump.Write(']'); }
                sh_dump.Write('='); sh_dump.Write(v); sh_dump.Write('\n');
            }
        }

        static void sh_Stats(Ps2Stats s, string path)
        {
            sh_put(path, "status", -1, -1, (uint)(s.status), 1);
            sh_put(path, "paralyze", -1, -1, (uint)(s.paralyze), 1);
            sh_put(path, "hp", -1, -1, (uint)(s.hp), 2);
            sh_put(path, "max_hp", -1, -1, (uint)(s.max_hp), 2);
            sh_put(path, "tp", -1, -1, (uint)(s.tp), 2);
            sh_put(path, "max_tp", -1, -1, (uint)(s.max_tp), 2);
            sh_put(path, "level", -1, -1, (uint)(s.level), 2);
            sh_put(path, "exp", -1, -1, (uint)(s.exp), 4);
            sh_put(path, "strength", -1, -1, (uint)(s.strength), 2);
            sh_put(path, "mental", -1, -1, (uint)(s.mental), 2);
            sh_put(path, "agility", -1, -1, (uint)(s.agility), 2);
            sh_put(path, "luck", -1, -1, (uint)(s.luck), 2);
            sh_put(path, "dexterity", -1, -1, (uint)(s.dexterity), 2);
            sh_put(path, "attack", -1, -1, (uint)(s.attack), 2);
            sh_put(path, "attack_mod", -1, -1, (uint)(s.attack_mod), 2);
            sh_put(path, "defense", -1, -1, (uint)(s.defense), 2);
            for (int i = 0; i < 5; i++) sh_put(path, "equip", i, -1, (uint)(s.equip[i]), 1);
            sh_put(path, "battle_techs", -1, -1, (uint)(s.battle_techs), 1);
            sh_put(path, "map_techs", -1, -1, (uint)(s.map_techs), 1);
            sh_put(path, "item_count", -1, -1, (uint)(s.item_count), 1);
            for (int i = 0; i < 16; i++) sh_put(path, "items", i, -1, (uint)(s.items[i]), 1);
            for (int i = 0; i < 8; i++) sh_put(path, "name", i, -1, (uint)(s.name[i]), 1);
        }

        static void sh_Cmd(Ps2BattleCmd s, string path)
        {
            sh_put(path, "command", -1, -1, (uint)(s.command), 2);
            sh_put(path, "arg", -1, -1, (uint)(s.arg), 2);
            sh_put(path, "target", -1, -1, (uint)(s.target), 2);
        }

        static void sh_Fighter(Ps2Fighter s, string path)
        {
            sh_put(path, "obj_id", -1, -1, (uint)(s.obj_id), 2);
            sh_put(path, "routine", -1, -1, (uint)(s.routine), 2);
            sh_put(path, "bstat", -1, -1, (uint)(s.bstat), 1);
            sh_put(path, "target", -1, -1, (uint)(s.target), 2);
            sh_put(path, "fighter_id", -1, -1, (uint)(s.fighter_id), 2);
            sh_put(path, "hits", -1, -1, (uint)(s.hits), 2);
            sh_put(path, "attack_sound", -1, -1, (uint)(s.attack_sound), 1);
            sh_put(path, "tech_sound", -1, -1, (uint)(s.tech_sound), 1);
            sh_put(path, "anim", -1, -1, (uint)(s.anim), 2);
        }

        static void sh_MapObj(Ps2MapObj s, string path)
        {
            sh_put(path, "id", -1, -1, (uint)(s.id), 2);
            sh_put(path, "type", -1, -1, (uint)(s.type), 1);
            sh_put(path, "subtype", -1, -1, (uint)(s.subtype), 1);
            sh_put(path, "x", -1, -1, (uint)(s.x), 2);
            sh_put(path, "y", -1, -1, (uint)(s.y), 2);
            sh_put(path, "render", -1, -1, (uint)(s.render), 1);
            sh_put(path, "frozen", -1, -1, (uint)(s.frozen), 1);
            sh_put(path, "routine", -1, -1, (uint)(s.routine), 2);
            sh_put(path, "x_step", -1, -1, (uint)(s.x_step), 2);
            sh_put(path, "y_step", -1, -1, (uint)(s.y_step), 2);
            sh_put(path, "sprite_y", -1, -1, (uint)(s.sprite_y), 2);
            sh_put(path, "sprite_x", -1, -1, (uint)(s.sprite_x), 2);
            sh_put(path, "frame", -1, -1, (uint)(s.frame), 2);
            sh_put(path, "anim_timer", -1, -1, (uint)(s.anim_timer), 2);
            sh_put(path, "timer", -1, -1, (uint)(s.timer), 2);
            sh_put(path, "facing", -1, -1, (uint)(s.facing), 2);
            sh_put(path, "hitbox", -1, -1, (uint)(s.hitbox), 2);
            sh_put(path, "step_flag", -1, -1, (uint)(s.step_flag), 2);
            sh_put(path, "anim", -1, -1, (uint)(s.anim), 2);
            sh_put(path, "range_x", -1, -1, (uint)(s.range_x), 1);
            sh_put(path, "range_y", -1, -1, (uint)(s.range_y), 1);
        }

        static void sh_Battle(Ps2Battle s, string path)
        {
            sh_put(path, "formation", -1, -1, (uint)(s.formation), 2);
            for (int i = 0; i < 2; i++) sh_put(path, "enemy_id", i, -1, (uint)(s.enemy_id[i]), 2);
            for (int i = 0; i < 2; i++) sh_put(path, "enemy_num", i, -1, (uint)(s.enemy_num[i]), 2);
            sh_put(path, "group2_start", -1, -1, (uint)(s.group2_start), 2);
            sh_put(path, "escape_rate", -1, -1, (uint)(s.escape_rate), 2);
            for (int i = 0; i < 2; i++) sh_put(path, "enemy_damage", i, -1, (uint)(s.enemy_damage[i]), 2);
            sh_put(path, "total_exp", -1, -1, (uint)(s.total_exp), 4);
            sh_put(path, "total_meseta", -1, -1, (uint)(s.total_meseta), 4);
            for (int i = 0; i < 16; i++) sh_Stats(s.enemies[i], sh_dump != null ? path + "enemies[" + i + "]." : null);
            for (int i = 0; i < 16; i++) sh_Fighter(s.fighter[i], sh_dump != null ? path + "fighter[" + i + "]." : null);
            for (int i = 0; i < 8; i++) sh_Cmd(s.cmd[i], sh_dump != null ? path + "cmd[" + i + "]." : null);
            for (int i = 0; i < 16; i++) for (int j = 0; j < 2; j++) sh_put(path, "turn_order", i, j, (uint)(s.turn_order[i][j]), 2);
            sh_put(path, "turn_index", -1, -1, (uint)(s.turn_index), 2);
            sh_put(path, "plasma_ring_countup", -1, -1, (uint)(s.plasma_ring_countup), 2);
            sh_put(path, "command_used", -1, -1, (uint)(s.command_used), 2);
            sh_put(path, "script_id", -1, -1, (uint)(s.script_id), 2);
            sh_put(path, "tech_type", -1, -1, (uint)(s.tech_type), 1);
            sh_put(path, "tech_tp", -1, -1, (uint)(s.tech_tp), 1);
            sh_put(path, "technique", -1, -1, (uint)(s.technique), 1);
            sh_put(path, "item", -1, -1, (uint)(s.item), 1);
            sh_put(path, "enemies_first", -1, -1, (uint)(s.enemies_first), 2);
            sh_put(path, "curse_cured", -1, -1, (uint)(s.curse_cured), 2);
            sh_put(path, "enemy_index", -1, -1, (uint)(s.enemy_index), 2);
            sh_put(path, "d0_high", -1, -1, (uint)(s.d0_high), 2);
            sh_put(path, "escaped", -1, -1, (s.escaped ? 1u : 0u), 1);
            sh_put(path, "plasma_ring", -1, -1, (s.plasma_ring ? 1u : 0u), 1);
            for (int i = 0; i < 8; i++) sh_Stats(s.saved_chars[i], sh_dump != null ? path + "saved_chars[" + i + "]." : null);
        }

        static void sh_Game(Ps2Game s, string path)
        {
            for (int i = 0; i < 8; i++) sh_Stats(s.chars[i], sh_dump != null ? path + "chars[" + i + "]." : null);
            sh_put(path, "party_count_m1", -1, -1, (uint)(s.party_count_m1), 2);
            sh_put(path, "party_joined", -1, -1, (uint)(s.party_joined), 2);
            sh_put(path, "party_join_next", -1, -1, (uint)(s.party_join_next), 2);
            for (int i = 0; i < 8; i++) sh_put(path, "party", i, -1, (uint)(s.party[i]), 2);
            for (int i = 0; i < 4; i++) sh_put(path, "party_backup", i, -1, (uint)(s.party_backup[i]), 2);
            sh_put(path, "money", -1, -1, (uint)(s.money), 4);
            sh_put(path, "party_count_backup", -1, -1, (uint)(s.party_count_backup), 2);
            sh_put(path, "storage_count", -1, -1, (uint)(s.storage_count), 1);
            for (int i = 0; i < 16; i++) sh_put(path, "storage", i, -1, (uint)(s.storage[i]), 1);
            sh_put(path, "scratch_c602", -1, -1, (uint)(s.scratch_c602), 2);
            sh_put(path, "map", -1, -1, (uint)(s.map), 2);
            sh_put(path, "map_y", -1, -1, (uint)(s.map_y), 2);
            sh_put(path, "map_x", -1, -1, (uint)(s.map_x), 2);
            sh_put(path, "jet_scooter", -1, -1, (uint)(s.jet_scooter), 2);
            sh_put(path, "scooter_y", -1, -1, (uint)(s.scooter_y), 2);
            sh_put(path, "scooter_x", -1, -1, (uint)(s.scooter_x), 2);
            sh_put(path, "planet", -1, -1, (uint)(s.planet), 2);
            sh_put(path, "save_map", -1, -1, (uint)(s.save_map), 2);
            sh_put(path, "save_y", -1, -1, (uint)(s.save_y), 2);
            sh_put(path, "save_x", -1, -1, (uint)(s.save_x), 2);
            sh_put(path, "dungeon_map", -1, -1, (uint)(s.dungeon_map), 2);
            sh_put(path, "dungeon_y", -1, -1, (uint)(s.dungeon_y), 2);
            sh_put(path, "dungeon_x", -1, -1, (uint)(s.dungeon_x), 2);
            sh_put(path, "save_planet", -1, -1, (uint)(s.save_planet), 2);
            sh_put(path, "save_town", -1, -1, (uint)(s.save_town), 2);
            for (int i = 0; i < 8; i++) for (int j = 0; j < 4; j++) sh_put(path, "names", i, j, (uint)(s.names[i][j]), 1);
            for (int i = 0; i < 256; i++) sh_put(path, "flags", i, -1, (uint)(s.flags[i]), 1);
            for (int i = 0; i < 2; i++) sh_put(path, "formations_index", i, -1, (uint)(s.formations_index[i]), 2);
            sh_put(path, "encounter_step_flag", -1, -1, (uint)(s.encounter_step_flag), 2);
            sh_put(path, "encounter_step_counter", -1, -1, (uint)(s.encounter_step_counter), 2);
            sh_put(path, "encounter_rate_decreased", -1, -1, (uint)(s.encounter_rate_decreased), 2);
            sh_put(path, "rng_seed", -1, -1, (uint)(s.rng_seed), 4);
            sh_put(path, "rng_last", -1, -1, (uint)(s.rng_last), 4);
            sh_put(path, "game_mode", -1, -1, (uint)(s.game_mode), 1);
            sh_put(path, "screen_changed", -1, -1, (uint)(s.screen_changed), 2);
            sh_put(path, "scene", -1, -1, (uint)(s.scene), 2);
            sh_put(path, "portrait", -1, -1, (uint)(s.portrait), 2);
            for (int i = 0; i < 2; i++) sh_put(path, "scene_param", i, -1, (uint)(s.scene_param[i]), 2);
            sh_put(path, "map_type", -1, -1, (uint)(s.map_type), 2);
            sh_put(path, "camera_max_y", -1, -1, (uint)(s.camera_max_y), 2);
            sh_put(path, "camera_max_x", -1, -1, (uint)(s.camera_max_x), 2);
            sh_put(path, "collision_table", -1, -1, (uint)(s.collision_table), 1);
            sh_put(path, "collide_bg", -1, -1, (s.collide_bg ? 1u : 0u), 1);
            for (int i = 0; i < 32; i++) sh_MapObj(s.objects[i], sh_dump != null ? path + "objects[" + i + "]." : null);
            for (int i = 0; i < 16; i++) sh_MapObj(s.party_objs[i], sh_dump != null ? path + "party_objs[" + i + "]." : null);
            for (int i = 0; i < 64; i++) for (int j = 0; j < 2; j++) sh_put(path, "pos_table", i, j, (uint)(s.pos_table[i][j]), 2);
            sh_put(path, "pos_index", -1, -1, (uint)(s.pos_index), 2);
            sh_put(path, "camera_y", -1, -1, (uint)(s.camera_y), 2);
            sh_put(path, "camera_x", -1, -1, (uint)(s.camera_x), 2);
            sh_put(path, "camera_step_y", -1, -1, (uint)(s.camera_step_y), 2);
            sh_put(path, "camera_step_x", -1, -1, (uint)(s.camera_step_x), 2);
            sh_put(path, "scroll_mode", -1, -1, (uint)(s.scroll_mode), 2);
            sh_put(path, "cutscene_flag", -1, -1, (uint)(s.cutscene_flag), 2);
            sh_put(path, "cutscene_index", -1, -1, (uint)(s.cutscene_index), 2);
            sh_put(path, "cutscene_frame", -1, -1, (uint)(s.cutscene_frame), 2);
            sh_put(path, "cutscene_joypad", -1, -1, (uint)(s.cutscene_joypad), 1);
            sh_put(path, "joy_held", -1, -1, (uint)(s.joy_held), 1);
            sh_put(path, "joy_pressed", -1, -1, (uint)(s.joy_pressed), 1);
            sh_put(path, "general_timer", -1, -1, (uint)(s.general_timer), 2);
            sh_put(path, "event_map", -1, -1, (uint)(s.event_map), 2);
            sh_put(path, "event_y", -1, -1, (uint)(s.event_y), 2);
            sh_put(path, "event_x", -1, -1, (uint)(s.event_x), 2);
            sh_put(path, "opening_text", -1, -1, (uint)(s.opening_text), 2);
            sh_put(path, "interaction_pending", -1, -1, (s.interaction_pending ? 1u : 0u), 1);
            sh_put(path, "interaction_type", -1, -1, (uint)(s.interaction_type), 2);
            sh_put(path, "talking", -1, -1, (s.talking ? 1u : 0u), 1);
            sh_put(path, "d6", -1, -1, (uint)(s.d6), 2);
            for (int i = 0; i < 4; i++) sh_put(path, "shake", i, -1, (uint)(s.shake[i]), 2);
            for (int i = 0; i < 6144; i++) sh_put(path, "layout_bg", i, -1, (uint)(s.layout_bg[i]), 1);
            for (int i = 0; i < 6144; i++) sh_put(path, "layout_fg", i, -1, (uint)(s.layout_fg[i]), 1);
            sh_put(path, "cutscene_started", -1, -1, (uint)(s.cutscene_started), 2);
            sh_put(path, "character_index", -1, -1, (uint)(s.character_index), 2);
            sh_put(path, "character_index_2", -1, -1, (uint)(s.character_index_2), 2);
            sh_put(path, "inventory_offset", -1, -1, (uint)(s.inventory_offset), 2);
            sh_put(path, "item_index", -1, -1, (uint)(s.item_index), 1);
            sh_put(path, "meseta_value", -1, -1, (uint)(s.meseta_value), 4);
            sh_put(path, "current_sound", -1, -1, (uint)(s.current_sound), 1);
            sh_Battle(s.battle, sh_dump != null ? path + "battle." : null);
            for (int i = 0; i < 8; i++) sh_Stats(s.gaira_saved_chars[i], sh_dump != null ? path + "gaira_saved_chars[" + i + "]." : null);
            for (int i = 0; i < 256; i++) sh_put(path, "raw_c600", i, -1, (uint)(s.raw_c600[i]), 1);
        }
        public static uint state_hash(Ps2Game g)
        {
            sh_hash = 2166136261u;
            sh_Game(g, sh_dump != null ? "" : null);
            return sh_hash;
        }
    }
}
