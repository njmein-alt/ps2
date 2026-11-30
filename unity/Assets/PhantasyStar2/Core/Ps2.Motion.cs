/*
 * Ps2.Motion.cs - the map frame by frame: party, townspeople, Jet Scooter,
 * doors, camera, cutscene scripts and the per-frame map events.
 *
 * asm: GameMode_Map, GameMode_MapLoop, RunObjects/RunObject (logic part),
 * Obj_MapCharacter, Obj_FollowingCharacter, Obj_MotaMan & co., Obj_Dezolian,
 * Obj_Motavian, Obj_MuskCat, Obj_JetScooter, Obj_Door, Obj_BreakableDoor,
 * the treasure chests, Obj_Move, Map_ChkTargetInteract, loc_8BBA (camera),
 * Map_CheckInteractions / Map_Interact, Map_EventLoad, Map_EventRun.
 *
 * Fidelity notes
 * - The RNG is called exactly where the townspeople call UpdateRNGSeed, in
 *   object slot order, so a frame-by-frame replay stays in step with the ROM.
 * - Map_ChkTargetInteract compares screen positions (sprite_x/y, which
 *   include the camera) and only sees objects that were drawn last frame,
 *   so the camera is simulated too. Sprite-table overflow is not.
 * - Dezolians probe diagonally with whatever register d6 holds. d6 is
 *   carried between the routines here; at the start of a frame (after
 *   BuildSprites and the window code, which are not emulated) it is taken
 *   to be 4.
 * - Interactions run synchronously (ps2_interact). An NPC that is talked to
 *   stays frozen until a frame arrives with ui_busy == 0. Cutscene walking
 *   that the original interleaves with an event's text plays after it.
 */
using System;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        static readonly byte[] walk_frames  = { 0, 1, 0, 2 };   /* Map_SpriteMappingsArray  */
        static readonly byte[] walk_frames2 = { 0, 1, 0, 1 };   /* Map_SpriteMappingsArray2 */
        static readonly byte[] walk_frames3 = { 0, 1, 2, 0 };   /* Map_SpriteMappingsArray3 */

        /* initial facing_dir of the townspeople: "move.w mappings(a0),facing_dir(a0)"
         * reads the high word of their sprite mappings address ($0005xxxx) */
#if PS2_BUGFIXES
        const int NPC_START_FACING = 3;
#else
        const int NPC_START_FACING = 5;
#endif

        public static Ps2MapObj ps2_actor(Ps2Game g, uint slot)
        {
            if (slot < 16) return g.party_objs[slot];
            if (slot < PS2_ACTORS) return g.objects[slot - 16];
            return null;
        }

        static uint slot_of(Ps2Game g, Ps2MapObj o)
        {
            for (uint k = 0; k < 16; k++)
                if (ReferenceEquals(g.party_objs[k], o)) return k;
            for (uint k = 0; k < 32; k++)
                if (ReferenceEquals(g.objects[k], o)) return 16u + k;
            return 16u + 32u;                           /* (not an actor: never happens) */
        }

        static byte[] box_row(ushort n)
        {
            int k = (short)n + 1;                       /* row -1 is index 0 */
            if (k < 0 || k >= PS2_INTERACT_BOX_ROWS) k = 1;
            return ps2_interact_boxes[k];
        }

        /* ------------------------------------------------------------------------ */
        /* Collision                                                                */
        /* ------------------------------------------------------------------------ */

        /* asm: Map_ChkTargetInteract. The probe box row is d6; party objects test
         * the 32 map objects, map objects test all 48 slots. */
        public static Ps2MapObj ps2_motion_target(Ps2Game g, uint self, ushort d6)
        {
            Ps2MapObj me = ps2_actor(g, self);
            byte[] t = box_row(d6);
            ushort x0 = (ushort)((sbyte)t[0] + me.sprite_x), x1 = (ushort)(x0 + t[1]);
            ushort y0 = (ushort)((sbyte)t[2] + me.sprite_y), y1 = (ushort)(y0 + t[3]);
            uint first = self >= 16 ? 0u : 16u, n = self >= 16 ? 48u : 32u;
            for (uint k = 0; k < n; k++)
            {
                Ps2MapObj o = ps2_actor(g, first + k);
                if (o.id == 0 || (o.render & 0x80) == 0 || o.hitbox == 0) continue;
                byte[] h = box_row(o.hitbox);
                ushort a = (ushort)((sbyte)h[0] + o.sprite_x);
                if (a > x1) continue;
                if ((ushort)(a + h[1]) < x0) continue;
                ushort b = (ushort)((sbyte)h[2] + o.sprite_y);
                if (b > y1) continue;
                if ((ushort)(b + h[3]) < y0) continue;
                g.d6 = (ushort)(n - 1 - k);             /* dbf counter where it stopped */
                return o;
            }
            g.d6 = 0xFFFF;
            return null;
        }

        static bool solid(Ps2Game g, Ps2MapObj o, int dy, int dx)
        {
            uint bit;
            byte block;
            byte c = ps2_map_collision_at(g, (short)o.y + dy, (short)o.x + dx, g.collide_bg, out block, out bit);
            return ((c >> (int)bit) & 1) != 0;
        }

        /* asm: Obj_Move. Returns true when blocked; hit = object in the way. */
        static bool obj_move(Ps2Game g, Ps2MapObj o, int dy, int dx, ushort d6, out Ps2MapObj hit)
        {
            hit = null;
            g.d6 = d6;
            uint self = slot_of(g, o);
            if (self < 16)
            {
                int r = ps2_map_try_move(g, o.y, o.x, dy, dx, d6 == 0);
                if (r != PS2_MOVE_OK) return true;
            }
            else if (solid(g, o, dy, dx))
            {
                return true;
            }
            Ps2MapObj t = ps2_motion_target(g, self, d6);
            hit = t;
            return t != null;
        }

        /* asm: JetScooter_ChkCanMove */
        static bool scooter_blocked(Ps2Game g, Ps2MapObj o, int dy, int dx)
        {
            if (g.gen2 != null && gen2_scooter_entrance(g, (short)o.y + dy, (short)o.x + dx)) return true;
            uint bit;
            byte block;
            int py = (short)o.y + dy, px = (short)o.x + dx;
            byte c = ps2_map_collision_at(g, py, px, g.collide_bg, out block, out bit);
            if (((c >> (int)bit) & 1) == 0) return false;
            if (((c >> (int)(bit + 4)) & 1) != 0)
            {
                int my = g.camera_max_y, mx = g.camera_max_x;
                if (py < 0) py += my; else if (my != 0 && py >= my) py -= my;
                if (px < 0) px += mx; else if (mx != 0 && px >= mx) px -= mx;
                ps2_map_transition(g, (ushort)py, (ushort)px);
            }
            return true;
        }

        /* ------------------------------------------------------------------------ */
        /* Camera (asm: loc_8BBA, BG plane - the FG plane is only drawn)            */
        /* ------------------------------------------------------------------------ */

        static ushort cam_step(ushort cam, short step, ushort max, ushort view, bool clamp)
        {
            ushort v = (ushort)(cam + step);
            if (step < 0)
            {
                if (cam + (ushort)step > 0xFFFF) return v;           /* carry: no underflow */
                return clamp ? (ushort)0 : (ushort)(v + max);
            }
            ushort lim = clamp ? (ushort)(max - view) : max;
            if (v < lim) return v;
            return clamp ? lim : (ushort)(v - lim);
        }

        static void camera_update(Ps2Game g)
        {
            if (g.screen_changed != 0) return;
            bool clamp = g.scroll_mode != 0;
            if (g.camera_step_y != 0)
                g.camera_y = cam_step(g.camera_y, g.camera_step_y, g.camera_max_y, 0xE0, clamp);
            if (g.camera_step_x != 0)
                g.camera_x = cam_step(g.camera_x, g.camera_step_x, g.camera_max_x, 0x140, clamp);
        }

        /* asm: Map_LoadData, the camera part */
        static void camera_init(Ps2Game g)
        {
            bool clamp = g.scroll_mode != 0;
            ushort d0 = (ushort)(g.map_x - 0xA0), d1 = (ushort)(g.camera_max_x - 0x140);
            if (g.map_x < 0xA0) d0 = clamp ? (ushort)0 : (ushort)(d0 + g.camera_max_x);
            if (d0 >= d1 && clamp) d0 = d1;
            g.camera_x = d0;
            d0 = (ushort)(g.map_y - 0x80); d1 = (ushort)(g.camera_max_y - 0xE0);
            if (g.map_y < 0x80) d0 = clamp ? (ushort)0 : (ushort)(d0 + g.camera_max_y);
            if (d0 >= d1 && clamp) d0 = d1;
            g.camera_y = d0;
            g.camera_step_x = g.camera_step_y = 0;
        }

        /* ------------------------------------------------------------------------ */
        /* RunObject: after the routine                                             */
        /* ------------------------------------------------------------------------ */

        static void post_object(Ps2Game g, Ps2MapObj o)
        {
            if ((o.render & 1) != 0) { o.Clear(); return; }      /* Obj_Delete */
            o.render &= 0x7F;
            ushort v = (ushort)(o.x + o.x_step);
            if ((v & 0x8000) != 0) v = (ushort)(v + g.camera_max_x);
            else if ((o.render & 0x10) == 0 && v >= g.camera_max_x) v = (ushort)(v - g.camera_max_x);
            o.x = v;
            v = (ushort)(o.y + o.y_step);
            if ((v & 0x8000) != 0) v = (ushort)(v + g.camera_max_y);
            else if ((o.render & 0x10) == 0 && v >= g.camera_max_y) v = (ushort)(v - g.camera_max_y);
            o.y = v;

            /* screen position (the original's non-bugfix version for both builds) */
            ushort s = o.x;
            if ((o.render & 0x10) == 0)
            {
                if (s < g.camera_x) s = (ushort)(s - g.camera_x + g.camera_max_x);
                else s = (ushort)(s - g.camera_x);
                s = (ushort)(s + 0x80);
            }
            if (s <= 0x40 || s >= 0x1E0) return;
            o.sprite_x = s;
            s = o.y;
            if ((o.render & 0x10) == 0)
            {
                if (s < g.camera_y) s = (ushort)(s - g.camera_y + g.camera_max_y);
                else s = (ushort)(s - g.camera_y);
                s = (ushort)(s + 0x80);
            }
            if (s <= 0x40 || (s & 0x8000) != 0 || s >= 0x180) return;
            o.sprite_y = s;
            if ((o.render & 2) == 0) o.render |= 0x80;           /* in the sprite table */
        }

        static void walk_anim(Ps2MapObj o, byte[] frames, short delay)
        {
            if (--o.anim_timer >= 0) return;
            o.anim_timer = delay;
            uint d0 = o.anim;
            o.anim = (ushort)((o.anim + 1) & 3);
            o.frame = (ushort)(frames[d0 & 3] + o.facing);
        }

        /* ------------------------------------------------------------------------ */
        /* The party                                                                */
        /* ------------------------------------------------------------------------ */

        static bool riding(Ps2Game g) { return g.map == MAP_MOTA_OVERWORLD && g.jet_scooter != 0; }

        /* asm: MapCharacter_Main, from loc_390E on */
        static int leader_moving(Ps2Game g, Ps2MapObj o)
        {
            g.pos_table[(g.pos_index >> 2) & 63][0] = o.x;
            g.pos_table[(g.pos_index >> 2) & 63][1] = o.y;
            g.pos_index = (ushort)((g.pos_index + 4) & 0xFF);
            if (--o.anim_timer < 0)
            {
                o.anim_timer = 7;
                uint d0 = o.anim;
                o.anim = (ushort)((o.anim + 1) & 3);
                o.frame = (ushort)(walk_frames[d0 & 3] + o.facing);
            }
            g.camera_step_x = g.camera_step_y = 0;
            byte cj = g.cutscene_joypad;
            if ((cj & 0x10) != 0 || (o.sprite_y <= 0xC8 && o.facing == 0)) g.camera_step_y = -1;
            if (o.sprite_y >= 0x118 && o.facing == 3) g.camera_step_y = 1;
            if ((cj & 0x40) != 0 || (o.sprite_x <= 0xD8 && o.facing == 6)) g.camera_step_x = -1;
            if (o.sprite_x >= 0x168 && o.facing == 9) g.camera_step_x = 1;
            camera_update(g);
            return 0;
        }

        static int leader(Ps2Game g, bool ui_busy)
        {
            Ps2MapObj o = g.party_objs[0];
            if (riding(g)) { o.render = 2; return 0; }
            if (o.routine == 0)                                    /* MapCharacter_Init */
            {
                o.x = (ushort)(o.x + 8);
                o.y = (ushort)(o.y + 8);
                o.facing = o.frame;
                o.hitbox = 4;
                o.routine = 1;
                for (uint k = 0; k < 64; k++) { g.pos_table[k][0] = o.x; g.pos_table[k][1] = o.y; }
                return 0;
            }
            if (o.timer != 0) { o.timer--; return leader_moving(g, o); }

            if (ps2_map_event_load(g) != 0 || ui_busy)             /* loc_39D0 */
            {
                o.frame = o.facing;
                o.x_step = o.y_step = 0;
                return 0;
            }
            byte cj = 0;
            if (g.cutscene_flag != 0)
            {
                int s = ps2_cutscene_offsets[g.cutscene_index % PS2_CUTSCENE_COUNT];   /* offset into ps2_cutscene_data */
                byte b = ps2_cutscene_data[s + g.cutscene_frame];
                /* not in the original: on gen2's version of a map (Ps2.Gen2.cs) the scripted
                   presses would walk the original's streets, so the walk goes straight to its end */
                while (g.gen2 != null && (b & 0x80) == 0)
                    b = ps2_cutscene_data[s + ++g.cutscene_frame];
                if ((b & 0x80) != 0)
                {
                    if (b == 0xFF)                                 /* into a scene */
                    {
                        g.game_mode = GAMEMODE_SCENE;
                        g.map_y = (ushort)(o.y & 0xFFF0);
                        g.map_x = (ushort)(o.x & 0xFFF0);
                        gen2_mark(g);
                        g.joy_held = g.joy_pressed = 0;
                        g.cutscene_flag = 0;   /* the scene loader clears it in the ROM */
                        return PS2_FRAME_MODE | PS2_FRAME_CUTSCENE_END;
                    }
                    if (b == 0xFE) { g.cutscene_flag = 0; return PS2_FRAME_CUTSCENE_END; }
                    if (b == 0xFD)                                 /* a door opens */
                    {
                        ps2_hook_sound(g, SFX_DOOR_OPEN);
                        g.objects[0].routine = 2;
                        g.cutscene_flag = 0;
                        return PS2_FRAME_CUTSCENE_END;
                    }
                    return 0;
                }
#if PS2_BUGFIXES
                g.joy_held = (byte)((g.joy_held & 0x80) | (b & 0x0F));
#else
                g.joy_held = (byte)(b & 0x0F);
#endif
                g.joy_pressed = 0;
                g.cutscene_frame++;
                cj = b;
            }
            g.cutscene_joypad = cj;
            ps2_map_step_tile_flag(g, o.y, o.x, ref o.step_flag);  /* loc_6F56 */
            o.x_step = o.y_step = 0;
            byte held = g.joy_held;
            Ps2MapObj hit;
            if ((held & PS2_BTN_UP) != 0)
            {
                o.facing = 0;
                if (!obj_move(g, o, -16, 0, 0, out _)) { o.y_step = -1; goto start; }
            }
            if ((held & PS2_BTN_DOWN) != 0)
            {
                o.facing = 3;
                if (!obj_move(g, o, 16, 0, 1, out _)) { o.y_step = 1; goto start; }
            }
            if ((held & PS2_BTN_LEFT) != 0)
            {
                o.facing = 6;
                if (!obj_move(g, o, 0, -16, 2, out hit)) { o.x_step = -1; goto start; }
                if (hit != null && hit.type == 3)                  /* Teim / Darum: talk */
                {
                    g.joy_held = 0;
                    g.joy_pressed = PS2_BTN_A;
                    o.frame = o.facing;
                    return 0;
                }
            }
            if ((held & PS2_BTN_RIGHT) != 0)
            {
                o.facing = 9;
                if (!obj_move(g, o, 0, 16, 3, out _)) { o.x_step = 1; goto start; }
            }
            o.frame = o.facing;
            return 0;
        start:
            o.timer = 15;
            g.encounter_step_flag = 1;
            o.step_flag = 1;
            leader_moving(g, o);
            return PS2_FRAME_STEP;
        }

        static void follower(Ps2Game g, uint k)
        {
            Ps2MapObj o = g.party_objs[k];
            if (riding(g)) { o.render = 2; return; }
            if (o.routine == 0) { o.hitbox = 4; o.routine = 1; }
            if (o.routine != 1) return;
            Ps2MapObj L = g.party_objs[0];
            uint idx = ((uint)(g.pos_index + L.frozen) - 0x40u * k) & 0xFF;
            ushort nx = g.pos_table[idx >> 2][0], ny = g.pos_table[idx >> 2][1];
            ushort d2 = 3;
            bool moved = true;
            if (ny == o.y)
            {
                d2 = 9;
                if (nx == o.x) moved = false;
                else if (!(nx > o.x)) d2 = 6;
            }
            else if (!(ny > o.y))
            {
                d2 = 0;
            }
            if (moved) o.facing = d2;
            o.x = nx; o.y = ny;
            if (L.x_step != 0 || L.y_step != 0)
            {
                if (L.timer == 0) return;
#if PS2_BUGFIXES
                if (!moved) return;
#endif
                walk_anim(o, walk_frames, 7);
                return;
            }
            o.frame = o.facing;
        }

        /* ------------------------------------------------------------------------ */
        /* Townspeople                                                              */
        /* ------------------------------------------------------------------------ */

        /* typedef enum Ai */
        const int AI_VERTICAL = 0, AI_HORIZONTAL = 1, AI_DEZOLIAN = 2, AI_MOTAVIAN = 3, AI_MUSKCAT = 4, AI_NONE = 5;

        static int ai_of(ushort id)
        {
            switch (id)
            {
            case OBJ_MOTA_MAN: case OBJ_MOTA_CHILD: case OBJ_MOTA_MAN2: case OBJ_MOTA_MAN3:
            case OBJ_MOTA_CHILD2:
                return AI_VERTICAL;
            case OBJ_MOTA_WOMAN: case OBJ_MOTA_OLD_MAN: case OBJ_MOTA_WOMAN2: case OBJ_MOTA_OLD_MAN2:
                return AI_HORIZONTAL;
            case OBJ_DEZOLIAN: return AI_DEZOLIAN;
            case OBJ_MOTAVIAN: return AI_MOTAVIAN;
            case OBJ_MUSK_CAT: return AI_MUSKCAT;
            default: return AI_NONE;
            }
        }

        static void npc_init(Ps2Game g, Ps2MapObj o, int ai)
        {
            o.facing = NPC_START_FACING;
            o.hitbox = 4;
            o.routine = 1;
            switch (ai)
            {
            case AI_VERTICAL:
                o.timer = (short)((o.id == OBJ_MOTA_CHILD || o.id == OBJ_MOTA_CHILD2) ? 8 : 0x20);
                o.range_y = 0;
                break;
            case AI_HORIZONTAL:
                o.timer = (short)((o.id == OBJ_MOTA_OLD_MAN || o.id == OBJ_MOTA_OLD_MAN2) ? 0x28 : 0x20);
                o.range_x = 0;
                break;
            case AI_DEZOLIAN: o.timer = 0x28; o.range_x = o.range_y = 0; break;
            case AI_MOTAVIAN:
                o.timer = 0x30; o.range_x = o.range_y = 0;
                if ((((uint)o.type << 8 | o.subtype) == 0x186 || ((uint)o.type << 8 | o.subtype) == 0x187)
                    && g.flags[FLAGS_EVENT + 0x06] == 2)
                    o.render = 1;                                  /* gone once the scooter is fixed */
                break;
            case AI_MUSKCAT: o.timer = 0x30; o.range_x = o.range_y = 0; break;
            default: break;
            }
        }

        /* start a 16-frame step */
        static void npc_go(Ps2MapObj o, int dy, int dx, short anim_delay)
        {
            o.timer = 15;
            if (dy != 0) o.y_step = (short)dy; else o.x_step = (short)dx;
            o.anim_timer = anim_delay;
            o.frame = o.facing;
            o.routine = 2;
        }

        static void npc_wait(Ps2MapObj o, short t) { o.frame = o.facing; o.timer = t; }

        /* MotaMan_Main (up and down) */
        static void ai_vertical(Ps2Game g, Ps2MapObj o)
        {
            if (--o.timer >= 0) return;
            uint d5 = ps2_rng(g) & 0xF, f = o.facing;
            if (f != 3 && d5 == 0)   { o.facing = 0; goto wait; }
            if (f != 0 && d5 == 4)   { o.facing = 3; goto wait; }
            if (f != 9 && d5 == 8)   { o.facing = 6; goto wait; }
            if (f != 6 && d5 == 0xF) { o.facing = 9; goto wait; }
            if ((d5 == 1 || d5 == 5) && f != 3)
            {
                o.facing = 0;
                if (o.range_y == -5 || obj_move(g, o, -16, 0, 0, out _)) goto wait;
                npc_go(o, -1, 0, 4); o.range_y--; return;
            }
            if ((d5 == 9 || d5 == 0xA) && f != 0)
            {
                o.facing = 3;
                if (o.range_y == 5 || obj_move(g, o, 16, 0, 1, out _)) goto wait;
                npc_go(o, 1, 0, 4); o.range_y++; return;
            }
        wait:
            npc_wait(o, 0x20);
        }

        /* loc_3DCA (left and right) */
        static void ai_horizontal(Ps2Game g, Ps2MapObj o)
        {
            if (--o.timer >= 0) return;
            uint d5 = ps2_rng(g) & 0xF, f = o.facing;
            if (f != 3 && d5 == 0)   { o.facing = 0; goto wait; }
            if (f != 0 && d5 == 4)   { o.facing = 3; goto wait; }
            if (f != 9 && d5 == 8)   { o.facing = 6; goto wait; }
            if (f != 6 && d5 == 0xF) { o.facing = 9; goto wait; }
            if ((d5 == 1 || d5 == 5) && f != 9)
            {
                o.facing = 6;
                if (o.range_x == -5 || obj_move(g, o, 0, -16, 2, out _)) goto wait;
                npc_go(o, 0, -1, 4); o.range_x--; return;
            }
            if ((d5 == 9 || d5 == 0xA) && f != 6)
            {
                o.facing = 9;
                if (o.range_x == 5 || obj_move(g, o, 0, 16, 3, out _)) goto wait;
                npc_go(o, 0, 1, 4); o.range_x++; return;
            }
        wait:
            npc_wait(o, 0x20);
        }

        /* loc_402C */
        static void ai_dezolian(Ps2Game g, Ps2MapObj o)
        {
            if (--o.timer >= 0) return;
            uint d5 = ps2_rng(g) & 0xF, f = o.facing;
            if (f != 3 && d5 == 1) { o.facing = 0; goto wait; }
            if (f != 0 && d5 == 2) { o.facing = 3; goto wait; }
            if (f != 9 && d5 == 3) { o.facing = 6; goto wait; }
            if (f != 6 && d5 == 4) { o.facing = 9; goto wait; }
            if (d5 == 8 || d5 == 9)
            {
                if (f == 3) goto wait;
                o.facing = 0;
                if (o.range_y == -5 || solid(g, o, -32, 0) || obj_move(g, o, -16, 0, 0, out _)) goto wait;
                npc_go(o, -1, 0, 4); o.range_y--; return;
            }
            if (d5 == 0xA || d5 == 0xB)
            {
                if (f == 0) goto wait;
                o.facing = 3;
                if (o.range_y == 5 || obj_move(g, o, 16, 0, 1, out _)) goto wait;
                npc_go(o, 1, 0, 4); o.range_y++; return;
            }
            if (d5 == 0xC || d5 == 0xD)
            {
                if (f == 9) goto wait;
                if (obj_move(g, o, -16, -16, g.d6, out _) || obj_move(g, o, 0, -16, 2, out _)) goto wait;
                o.facing = 6;
                if (o.range_x == -5) goto wait;
                npc_go(o, 0, -1, 4); o.range_x--; return;
            }
            if (d5 == 0xE || d5 == 0)
            {
                if (f == 6) goto wait;
                if (obj_move(g, o, -16, 16, g.d6, out _) || obj_move(g, o, 0, 16, 3, out _)) goto wait;
                o.facing = 9;
                if (o.range_x == 5) goto wait;
                npc_go(o, 0, 1, 4); o.range_x++; return;
            }
        wait:
            npc_wait(o, 0x28);
        }

        /* loc_42F8 */
        static void ai_motavian(Ps2Game g, Ps2MapObj o)
        {
            if (--o.timer >= 0) return;
            uint d5 = ps2_rng(g) & 0xF, f = o.facing;
            if (f != 0 && f != 1 && d5 == 1) { o.facing = 3; goto wait; }
            if (f != 3 && f != 4 && d5 == 3) { o.facing = 0; goto wait; }
            if (f != 9 && d5 == 5) { o.facing = 6; goto wait; }
            if (f != 6 && d5 == 7) { o.facing = 9; goto wait; }
            if (d5 == 0xA || d5 == 0xB)
            {
                if (f == 3 || f == 4) goto wait;
                o.facing = 1;
                if (o.range_y == -3 || obj_move(g, o, -16, 0, 0, out _)) goto wait;
                npc_go(o, -1, 0, 3); o.range_y--; return;
            }
            if (d5 == 0xC || d5 == 0xD)
            {
                if (f == 0 || f == 1) goto wait;
                o.facing = 4;
                if (o.range_y == 3 || obj_move(g, o, 16, 0, 1, out _)) goto wait;
                npc_go(o, 1, 0, 3); o.range_y++; return;
            }
            if (d5 == 8 || d5 == 9)
            {
                if (f == 9) goto wait;
                o.facing = 6;
                if (o.range_x == -5 || obj_move(g, o, 0, -16, 2, out _)) goto wait;
                npc_go(o, 0, -1, 3); o.range_x--; return;
            }
            if (d5 == 0xE || d5 == 0xF)
            {
                if (f == 6) goto wait;
                o.facing = 9;
                if (o.range_x == 5 || obj_move(g, o, 0, 16, 3, out _)) goto wait;
                npc_go(o, 0, 1, 3); o.range_x++; return;
            }
        wait:
            npc_wait(o, 0x30);
        }

        /* loc_45A0 */
        static void ai_muskcat(Ps2Game g, Ps2MapObj o)
        {
            if (--o.timer >= 0) return;
            uint d5 = ps2_rng(g) & 0xF, f = o.facing;
            if (f != 0 && d5 == 3)      { o.facing = 3; goto wait; }
            if (f != 3 && d5 == 1)      { o.facing = 0; goto wait; }
            if (f != 0x10 && d5 == 5)   { o.facing = 0xC; goto wait; }
            if (f != 0xC && d5 == 7)    { o.facing = 0x10; goto wait; }
            if (f != 3 && d5 == 0xB)
            {
                if (o.range_y == -4 || obj_move(g, o, -16, 0, 0, out _)) goto wait;
                o.facing = 0; npc_go(o, -1, 0, 5); o.range_y--; return;
            }
            if (f != 0 && d5 == 0xD)
            {
                if (o.range_y == 4 || obj_move(g, o, 16, 0, 1, out _)) goto wait;
                o.facing = 3; npc_go(o, 1, 0, 5); o.range_y++; return;
            }
            if (f != 9 && d5 == 9)
            {
                if (o.range_x == -5 || obj_move(g, o, 0, -16, 2, out _)) goto wait;
                o.facing = 0xD; npc_go(o, 0, -1, 5); o.range_x--; return;
            }
            if (f != 6 && d5 == 0xF)
            {
                if (o.range_x == 5 || obj_move(g, o, 0, 16, 3, out _)) goto wait;
                o.facing = 0x11; npc_go(o, 0, 1, 5); o.range_x++; return;
            }
        wait:
            npc_wait(o, 0x30);
        }

        static readonly short[] npc_walk_wait = { 0x20, 0x20, 0x28, 0x30, 0x30 };

        /* the walking routine (MotaMan_Animate, loc_3EF4, loc_4234, loc_44F6, loc_475C) */
        static void npc_walk(Ps2MapObj o, int ai)
        {
            if (--o.timer < 0)
            {
                switch (ai)
                {
                case AI_VERTICAL:   o.y_step = 0; break;       /* each kind clears only its axis */
                case AI_HORIZONTAL: o.x_step = 0; break;
                default:            o.x_step = o.y_step = 0; break;
                }
                o.timer = npc_walk_wait[ai];
                if (ai == AI_MUSKCAT && (o.facing == 0xD || o.facing == 0x11)) o.facing--;
                o.frame = o.facing;
                o.routine = 1;
                return;
            }
            switch (ai)
            {
            case AI_MOTAVIAN: walk_anim(o, walk_frames2, 3); break;
            case AI_MUSKCAT:  walk_anim(o, walk_frames3, 5); break;
            default:          walk_anim(o, walk_frames, 4); break;
            }
        }

        /* ------------------------------------------------------------------------ */
        /* Jet Scooter, doors, chests, the rest                                     */
        /* ------------------------------------------------------------------------ */

        static void scooter_anim(Ps2MapObj o)                    /* loc_4AF4 */
        {
            uint d0 = o.anim;
            if (--o.anim_timer < 0) { o.anim_timer = 3; o.anim++; }
            o.frame = (ushort)((d0 & 1) + o.facing);
        }

        static int jet_scooter(Ps2Game g, Ps2MapObj o, bool ui_busy)
        {
            if (o.frozen != 0) return 0;
            if (o.routine == 0)                                    /* ObjJetSctr_Init */
            {
                o.render = 0;
                o.hitbox = 5;
                o.type = 0; o.subtype = 6;                         /* Event_JetScooter */
                o.timer = 0;
                if (g.flags[FLAGS_EVENT + 0x06] == 0) o.render = 1;
                if (g.jet_scooter != 0)
                {
                    g.collision_table = ps2_collision_scooter;
                    o.routine = 1;
                    o.hitbox = 0;
                    ps2_hook_sound(g, 0xD8);
                }
                return 0;
            }
            int res = 0;
            if (o.timer != 0) { o.timer--; goto camera; }
            if (ui_busy) { scooter_anim(o); o.x_step = o.y_step = 0; return 0; }
            o.x_step = o.y_step = 0;
            byte held = g.joy_held;
            if ((held & PS2_BTN_UP) != 0)
            {
                o.facing = 0;
                if (!scooter_blocked(g, o, -32, 0) && !scooter_blocked(g, o, -32, -16)) { o.y_step = -2; goto start; }
            }
            if ((held & PS2_BTN_DOWN) != 0)
            {
                o.facing = 3;
                if (!scooter_blocked(g, o, 16, 0) && !scooter_blocked(g, o, 16, -16)) { o.y_step = 2; goto start; }
            }
            if ((held & PS2_BTN_LEFT) != 0)
            {
                o.facing = 6;
                if (!scooter_blocked(g, o, 0, -32) && !scooter_blocked(g, o, -16, -32)) { o.x_step = -2; goto start; }
            }
            if ((held & PS2_BTN_RIGHT) != 0)
            {
                o.facing = 9;
                if (!scooter_blocked(g, o, 0, 16) && !scooter_blocked(g, o, -16, 16)) { o.x_step = 2; goto start; }
            }
            o.frame = o.facing;
            goto copy;
        start:
            o.timer = 7;
            g.encounter_step_flag = 1;
            res = PS2_FRAME_STEP;
        camera:
            g.camera_step_x = g.camera_step_y = 0;
            if (o.sprite_y <= 0xE0 && o.facing == 0) g.camera_step_y = -2;
            if (o.sprite_y >= 0x100 && o.facing == 3) g.camera_step_y = 2;
            if (o.sprite_x <= 0x100 && o.facing == 6) g.camera_step_x = -2;
            if (o.sprite_x >= 0x140 && o.facing == 9) g.camera_step_x = 2;
            camera_update(g);
        copy:
            g.party_objs[0].y = o.y;
            g.party_objs[0].x = o.x;
            g.party_objs[0].facing = o.facing;
            scooter_anim(o);
            return res;
        }

        static readonly sbyte[][] ps2_motion_scooter_off_off = {
            new sbyte[] { -32, 0 }, new sbyte[] { 16, 0 }, new sbyte[] { 0, -32 }, new sbyte[] { 0, 16 } };  /* JetScooter_CharOffPosOffsets */

        public static bool ps2_motion_scooter_off(Ps2Game g)
        {
            sbyte[][] off = ps2_motion_scooter_off_off;
            Ps2MapObj s = g.objects[0], L = g.party_objs[0];
#if PS2_BUGFIXES
            L.y = s.y; L.x = s.x; L.facing = s.facing;
#endif
            uint d = (s.facing != 0 ? s.facing / 3u : 0u) & 3;
            L.y = (ushort)(L.y + off[d][0]);
            L.x = (ushort)(L.x + off[d][1]);
            g.collision_table = ps2_collision_walk_overworld;
            if (solid(g, s, off[d][0], off[d][1]))
            {
                g.collision_table = ps2_collision_scooter;
                return false;
            }
            /* loc_DA26 */
            g.scooter_y = (ushort)(s.y & 0xFFF0);
            g.scooter_x = (ushort)(s.x & 0xFFF0);
            g.scooter_gen2 = g.gen2 != null;
            g.jet_scooter = 0;
            for (uint k = 0; k <= g.party_count_m1 && k < 16; k++)
            {
                g.party_objs[k].routine = 0;
                g.party_objs[k].facing = L.facing;
                g.party_objs[k].render &= unchecked((byte)~2);     /* (visible again) */
            }
            s.routine = 0;
            return true;
        }

        static void door(Ps2Game g, Ps2MapObj o, bool breakable)
        {
            if (o.frozen != 0) return;
            switch (o.routine)
            {
            case 0:
                o.render = 0;
                o.hitbox = 6;
                o.frame = 0;
                if (!breakable) o.anim_timer = 0xF;
                if (g.flags[FLAGS_EVENT + o.subtype] != 0) { o.frame = (ushort)(breakable ? 3 : 2); o.routine = 3; }
                else o.routine = 1;
                break;
            case 2:
                if (breakable)                                     /* loc_57C6: blow it open */
                {
                    for (uint k = 0; k < 16; k++)
                    {
                        if (g.objects[k].id != 0) continue;
                        g.objects[k].Clear();
                        g.objects[k].id = OBJ_DARUM_TEIM_EXPLOSION;
                        g.objects[k].x = o.x;
                        g.objects[k].y = o.y;
                        o.frame = 3;
                        o.routine = 3;
                        break;
                    }
                    break;
                }
                if (--o.anim_timer >= 0) break;
                o.anim_timer = 0xF;
                if (++o.frame == 2) o.routine = 3;
                break;
            case 3:
                o.hitbox = 0;
                o.type = o.subtype = 0;
                break;
            default: break;
            }
        }

        static void chest(Ps2Game g, Ps2MapObj o)
        {
            if (o.routine == 0)
            {
                o.render = 0;
                o.frame = 0;
                o.hitbox = (ushort)(o.id == OBJ_MOTA_TREASURE_CHEST ? 0xD : 4);
                o.routine = 1;
            }
            int f = o.type != 0 ? FLAGS_CHESTS : FLAGS_EVENT;    /* offset into g.flags */
            if ((g.flags[f + o.subtype] & 0x7F) != 0) o.frame = 1;   /* open */
        }

        /* The two Espers at the mansion door (asm: Obj_MovingEsper, loc_5308). Once the
         * Esper_Mansion flag is set ($C742) they each step 8 pixels aside; on a later visit
         * they are already standing there. */
        static void moving_esper(Ps2Game g, Ps2MapObj o)
        {
            bool open = g.flags[FLAGS_EVENT + 0x32] != 0;
            switch (o.routine)
            {
            case 0:                                            /* loc_532C */
                o.frame = 3;
                o.timer = 0;                                   /* $34: steps taken */
                o.hitbox = 4;
                o.routine = 1;
                if (open)
                {
                    o.routine = 4;
                    ushort was = (ushort)(o.x - o.gen2_dx);         /* the original's place */
                    o.x = (ushort)(0x118 + o.gen2_dx); o.frame = 6;
                    if (was != 0x110) { o.x = (ushort)(0xE8 + o.gen2_dx); o.frame = 9; }
                }
                break;
            case 1:                                            /* loc_5388 */
                if (open) o.routine = 2;
                break;
            case 2:                                            /* loc_5396 */
                if ((ushort)(o.x - o.gen2_dx) == 0xF0) { o.facing = 6; o.x_step = -1; }
                else { o.facing = 9; o.x_step = 1; }
                o.routine = 3;
                break;
            case 3:                                            /* loc_53C0 */
            {
                uint d0 = o.anim;
                o.anim = (ushort)((o.anim + 1) & 3);
                o.frame = (ushort)(walk_frames[d0 & 3] + o.facing);
                o.anim_timer = 4;
                if (++o.timer == 8)
                {
                    o.x_step = 0;
                    o.frame = 3;
                    o.routine = 4;
                }
                break;
            }
            default: break;
            }
        }

        /* Lutz's cryogenic chamber in the Esper Mansion (asm: Obj_CryogenicChamberPart1-5,
         * loc_4B2A-loc_4DD6). The first four parts wait in their first routine until the
         * Espers' second word sets Event_flag_Lutz ($C743) to 2; then parts 1-3 and 5 slide
         * aside one pixel at a time, part 5 opens, and a while later Lutz's scene begins
         * (which also ends map event $D). $28 is timer, $26 anim_timer, $32 anim. */
        static readonly short[] chamber_wait  = { 0xD0, 0x160, 0x1F8, 0, 0x240 };
        static readonly short[] chamber_pace  = { 2, 2, 3, 0, 1 };
        static readonly short[] chamber_step  = { 1, 1, -1, 0, -1 };
        static readonly ushort[] chamber_stop = { 0x158, 0x138, 0xF8, 0, 0xD0 };
        static readonly ushort[] chamber_frame = { 3, 2, 1, 0, 0 };

        static void cryogenic_chamber(Ps2Game g, Ps2MapObj o, ref int res)
        {
            int part = o.id - OBJ_CRYOGENIC_CHAMBER_PART1;
            byte lutz = g.flags[FLAGS_EVENT + 0x33];
            if (part == 3)                                          /* loc_4CD0: only its box */
            {
                o.hitbox = (ushort)(lutz == 3 ? 0xB : 0xA);
                return;
            }
            switch (o.routine)
            {
            case 0:
                if (part != 4) o.frame = chamber_frame[part];
                o.timer = chamber_wait[part];
                o.anim_timer = chamber_pace[part];
                if (lutz == 2) o.routine = 1;
                return;
            case 1:
                if (--o.timer >= 0) return;
                if (--o.anim_timer >= 0) { o.x_step = 0; return; }
                o.x_step = chamber_step[part];
                o.anim_timer = chamber_pace[part];
                if ((ushort)(o.x - o.gen2_dx) != chamber_stop[part]) return;
                o.x_step = 0;
                if (part != 4) { o.routine = 2; return; }
                o.timer = 0x78;                                     /* part 5: now open its doors */
                o.anim_timer = 7;
                o.anim = 0x50;
                o.routine = 2;
                return;
            case 2:
                if (part != 4) return;
                if (--o.timer >= 0) return;                         /* loc_4D92 */
                if (--o.anim_timer >= 0) return;
                o.frame++;
                o.anim_timer = 7;
                if (o.frame != 2) return;
                o.x_step = 0;
                o.routine = 3;
                return;
            case 3:                                                 /* loc_4DBE */
                o.anim--;
                if ((short)o.anim >= 0) return;
                g.scene = SCENE_ESPER_MANSION;
                g.portrait = 0x39;
                g.game_mode = GAMEMODE_SCENE;
                res |= PS2_FRAME_MODE;
                return;
            }
        }

        static void map_object(Ps2Game g, Ps2MapObj o, bool ui_busy, ref int res)
        {
            int ai = ai_of(o.id);
            if (ai != AI_NONE)
            {
                if (o.frozen != 0) return;
                if (o.routine == 0) { npc_init(g, o, ai); return; }
                if (o.routine == 2) { npc_walk(o, ai); return; }
                switch (ai)
                {
                case AI_VERTICAL:   ai_vertical(g, o); break;
                case AI_HORIZONTAL: ai_horizontal(g, o); break;
                case AI_DEZOLIAN:   ai_dezolian(g, o); break;
                case AI_MOTAVIAN:   ai_motavian(g, o); break;
                case AI_MUSKCAT:    ai_muskcat(g, o); break;
                default: break;
                }
                return;
            }
            switch (o.id)
            {
            case OBJ_JET_SCOOTER: res |= jet_scooter(g, o, ui_busy); return;
            case OBJ_DOOR: door(g, o, false); return;
            case OBJ_BREAKABLE_DOOR: door(g, o, true); return;
            case OBJ_DEZO_TREASURE_CHEST: case OBJ_MOTA_TREASURE_CHEST: chest(g, o); return;
            case OBJ_MOVING_ESPER: moving_esper(g, o); return;
            case OBJ_ESPER:                                    /* asm: Obj_Esper, loc_5280 */
                if (o.routine == 0)
                {
                    o.frame = 3;
                    o.hitbox = 4;
                    o.routine = 1;
                    /* once Lutz has woken (Event_flag_Lutz $C743 = 3) the basement Espers are gone */
                    if (g.flags[FLAGS_EVENT + 0x33] == 3 && g.map == MAP_ESPER_MANSION_B1) o.render = 1;
                }
                return;
            case OBJ_LUTZ:                                     /* asm: Obj_Lutz, loc_54B4 */
                if (o.routine == 0)
                {
                    o.render = 2;                              /* hidden until he has woken */
                    o.frame = 1;
                    o.hitbox = 0xC;
                    o.routine = 1;
                    if (g.flags[FLAGS_EVENT + 0x33] == 3) o.render = 0;
                }
                return;
            case OBJ_CRYOGENIC_CHAMBER_PART1: case OBJ_CRYOGENIC_CHAMBER_PART2: case OBJ_CRYOGENIC_CHAMBER_PART3:
            case OBJ_CRYOGENIC_CHAMBER_PART4: case OBJ_CRYOGENIC_CHAMBER_PART5:
                cryogenic_chamber(g, o, ref res); return;
            case OBJ_DARUM:                                    /* asm: Obj_Darum, loc_4E2A */
                if (o.routine == 0)
                {
                    o.hitbox = 8;
                    o.routine = 1;
                    if (g.flags[FLAGS_EVENT + 0x05] != 0) o.render |= 1;   /* gone once Teim has met him ($C715) */
                }
                return;
            case OBJ_TEIM:                                     /* asm: Obj_Teim, loc_4F36 */
                if (o.routine == 0)
                {
                    o.hitbox = 4;
                    o.routine = 1;
                    if (g.map == MAP_DARUM_TUBE ? o.frame == 0               /* there only in the cutscene */
                                                : g.flags[FLAGS_EVENT + 0x17] != 0)   /* taken from her cell ($C727) */
                        o.render |= 1;
                }
                return;
            default:
                /* other objects stand still here: only their interaction box */
                if (o.routine == 0)
                {
                    o.hitbox = (o.id - 1u) < 69 ? ps2_object_hitbox[o.id - 1] : (ushort)4;
                    o.routine = 1;
                }
                return;
            }
        }

        /* asm: RunObjects, the $E400-$EFFF slots */
        static int run_objects(Ps2Game g, bool ui_busy)
        {
            int res = 0;
            g.d6 = 4;
            for (uint s = 0; s < PS2_ACTORS; s++)
            {
                Ps2MapObj o = ps2_actor(g, s);
                if (o.id == 0) continue;
                if (o.id == OBJ_MAP_CHARACTER) res |= leader(g, ui_busy);
                else if (o.id == OBJ_FOLLOWING_CHARACTER) follower(g, s);
                else map_object(g, o, ui_busy, ref res);
                post_object(g, o);
            }
            return res;
        }

        /* ------------------------------------------------------------------------ */
        /* Map_EventLoad / Map_EventRun                                             */
        /* ------------------------------------------------------------------------ */

        static void pend(Ps2Game g, ushort type)
        {
            g.interaction_pending = true;
            g.interaction_type = type;
        }

        static void event_load(Ps2Game g)
        {
            Ps2MapObj L = g.party_objs[0];
            switch (ps2_map_event_load(g))
            {
            case 0: return;
            case 0x01:                                             /* Nei dies */
                L.id = 0;
                pend(g, 0x26); ps2_set_map_event(g, 0x8200);
                ps2_hook_sound(g, MUSIC_POWER);
                g.current_sound = MUSIC_ADVANCED;
                return;
            case 0x02:                                             /* after Neifirst */
                L.id = 0;
                pend(g, 0x27); ps2_set_map_event(g, 0x8300);
                if (g.chars[CHAR_NEI].hp == 0) ps2_hook_sound(g, MUSIC_POWER);
                g.current_sound = MUSIC_ADVANCED;
                return;
            case 0x03:                                             /* Climatrol overflows */
                pend(g, 0x28); ps2_set_map_event(g, 0x0403);
                g.map = MAP_MOTA_OVERWORLD; g.map_y = 0x4A0; g.map_x = 0x490;
                g.current_sound = MUSIC_RESTORATION;
                return;
            case 0x04:
                L.id = 0;
                g.general_timer = 0x12C; ps2_set_map_event(g, 0x0501);
                g.map = MAP_CLIMATROL_F7; g.map_y = 0x1A0; g.map_x = 0x300;
                g.current_sound = MUSIC_ADVANCED;
                return;
            case 0x05:
                pend(g, 0x29); g.general_timer = 0x12C; ps2_set_map_event(g, 0x0602);
                g.map = MAP_MOTA_OVERWORLD; g.map_y = 0x4A0; g.map_x = 0x490;
                g.flags[FLAGS_EVENT + 0x25] = 1;                   /* Event_flag_Neifirst $C735 */
                g.current_sound = MUSIC_RESTORATION;
                return;
            case 0x06:
                L.id = 0;
                g.general_timer = 0x12C; ps2_set_map_event(g, 0x0704);
                g.event_map = MAP_CLIMATROL_F7; g.event_y = 0x1A0; g.event_x = 0x300;
                g.current_sound = MUSIC_ADVANCED;
                return;
            case 0x07:
                pend(g, 0x2A); ps2_set_map_event(g, 0);
                g.current_sound = MUSIC_PLEASURE;
                return;
            case 0x08: case 0x09: case 0x0D: return;
            case 0x0A: pend(g, 0x2D); ps2_set_map_event(g, 0); return;     /* Gaira */
            case 0x0B: L.id = 0; pend(g, 0x36); ps2_set_map_event(g, 0x8000); return;
            case 0x0C: pend(g, 0x31); return;
            case 0x0E:                                             /* Mother Brain */
                L.frame = 0;
                L.y = (ushort)(L.y + 0x10);
                g.objects[16].Clear(); g.objects[17].Clear(); g.objects[18].Clear();
                g.objects[16].id = OBJ_MOTHER_BRAIN;
                g.objects[17].id = OBJ_EYE_BEAM; g.objects[17].x = 0x20C; g.objects[17].y = 0x1B1;
                g.objects[18].id = OBJ_EYE_BEAM; g.objects[18].x = 0x214; g.objects[18].y = 0x1B1;
                pend(g, 0x37);
                return;
            case 0x0F: pend(g, 0x38); return;
            case 0x10: pend(g, 0x3B); return;                      /* opening demo text */
            default: ps2_set_map_event(g, 0); return;
            }
        }

        static int timer_done(Ps2Game g)                          /* loc_8240 / loc_824C */
        {
            if (g.general_timer != 0) { g.general_timer--; return 0; }
            g.flags[FLAGS_EVENT + 1] = 0;
            g.screen_changed = -1;
            return PS2_FRAME_MAP_CHANGED;
        }

        static int event_run(Ps2Game g, bool ui_busy)
        {
            bool busy = ui_busy || g.interaction_pending;
            uint r;
            int res = 0;
            switch (ps2_map_event_run(g))
            {
            case 0: return 0;
            case 1: return timer_done(g);
            case 2:                                                /* the ground shakes (loc_8226) */
                r = ps2_rng(g);
                g.shake[0] = (short)(r & 7); g.shake[1] = (short)((r >> 8) & 3);
                r = ps2_rng(g);
                g.shake[2] = (short)(r & 7); g.shake[3] = (short)((r >> 8) & 3);
                return timer_done(g);
            case 3:                                                /* shaking for good */
                r = ps2_rng(g);
                g.shake[0] = (short)((r >> 16) & 1); g.shake[1] = (short)(r & 1);
                r = ps2_rng(g);
                g.shake[2] = (short)((r >> 16) & 1); g.shake[3] = (short)(r & 1);
                return 0;
            case 4:
                res = timer_done(g);
                if (g.screen_changed != 0) { g.map = g.event_map; g.map_y = g.event_y; g.map_x = g.event_x; }
                return res;
            case 5:                                                /* back to the dungeon entrance */
                if (ui_busy) return 0;
                g.map = g.dungeon_map; g.map_y = g.dungeon_y; g.map_x = g.dungeon_x;
                gen2_back_to_entrance(g);
                g.flags[FLAGS_EVENT + 1] = 0;
                g.screen_changed = -1;
                return PS2_FRAME_MAP_CHANGED;
            case 6:                                                /* Gaira falls */
                if (busy) return 0;
                if (g.general_timer != 0) { g.general_timer--; return 0; }
                pend(g, 0x2E); ps2_set_map_event(g, 0);
                return 0;
            case 7: {                                              /* opening demo: pan the camera */
                if (g.interaction_pending) return 0;
                short dy = 0, dx = 0;
                if (g.save_y != g.camera_y) dy = (short)(g.save_y > g.camera_y ? 1 : -1);
                if (g.save_x != g.camera_x) dx = (short)(g.save_x > g.camera_x ? 1 : -1);
                g.camera_step_y = dy; g.camera_step_x = dx;
                if (dy != 0 || dx != 0) { camera_update(g); return 0; }
                pend(g, g.opening_text++);
                return 0;
            }
            case 8:                                                /* the four cards */
                if (ui_busy) return 0;
                if (g.flags[FLAGS_EVENT + 0x1C] == 1 && g.flags[FLAGS_EVENT + 0x1D] == 1 &&
                    g.flags[FLAGS_EVENT + 0x1E] == 1 && g.flags[FLAGS_EVENT + 0x1F] == 1 &&
                    g.flags[FLAGS_EVENT + 0x20] == 1 && g.flags[FLAGS_EVENT + 0x21] == 1 &&
                    g.flags[FLAGS_EVENT + 0x22] == 1 && g.flags[FLAGS_EVENT + 0x23] == 1)
                {
                    g.battle.formation = 0x101;                    /* Army Eye */
                    g.game_mode = GAMEMODE_BATTLE;
                    res = PS2_FRAME_BATTLE;
                }
                ps2_set_map_event(g, 0);
                return res;
            default: return 0;
            }
        }

        /* ------------------------------------------------------------------------ */
        /* Map_CheckInteractions                                                    */
        /* ------------------------------------------------------------------------ */

        static int interact_result(Ps2Game g, int r)
        {
            int res = PS2_FRAME_INTERACTED;
            if (r == PS2_INTERACT_BATTLE || g.game_mode == GAMEMODE_BATTLE) res |= PS2_FRAME_BATTLE;
            else if (g.game_mode != GAMEMODE_MAP) res |= PS2_FRAME_MODE;
            if (g.screen_changed != 0) res |= PS2_FRAME_MAP_CHANGED;
            return res;
        }

        static readonly byte[] check_interactions_dirs = { 3, 0, 9, 6 };

        static int check_interactions(Ps2Game g, bool ui_busy)
        {
            if (ui_busy) return 0;
            if (g.talking)                                         /* loc_E53A */
            {
                for (uint k = 0; k < 16; k++) g.objects[k].frozen = 0;
                g.talking = false;
            }
            if (g.interaction_pending)
            {
                if (g.cutscene_flag != 0) return 0;  /* (the ROM runs both at once) */
                g.interaction_pending = false;
                return interact_result(g, ps2_run_interaction(g, g.interaction_type));
            }
            if (g.cutscene_flag != 0 || ps2_map_event_load(g) != 0) return 0;
            if ((g.joy_pressed & PS2_BTN_A) == 0) return 0;

            /* Map_Interact */
            Ps2MapObj L = g.party_objs[0];
            ushort d6 = L.facing != 0 ? (ushort)(L.facing / 3) : (ushort)0;
            Ps2MapObj t = ps2_motion_target(g, 0, d6);
            Ps2Facing f = new Ps2Facing();
            if (t != null)
            {
                if (t.y_step != 0 || t.x_step != 0) { ps2_hook_sound(g, SFX_SELECTION); return 0; }
                if (t.type == 1)                                   /* a person turns to face you */
                {
                    byte[] dirs = check_interactions_dirs;
                    t.frame = t.facing = dirs[d6 & 3];
                    t.frozen = 0xFF;
                    g.talking = true;
                }
                f.present = true;
                f.type = t.type;
                f.subtype = t.subtype;
            }
            return interact_result(g, ps2_interact(g, f));
        }

        /* ------------------------------------------------------------------------ */
        /* Entry points                                                             */
        /* ------------------------------------------------------------------------ */

        public static void ps2_map_begin(Ps2Game g)
        {
            g.screen_changed = 0;
#if PS2_BUGFIXES
            g.encounter_step_flag = 0;
#endif
            g.encounter_step_counter = 0;
            if (riding(g)) { g.scooter_y = g.map_y; g.scooter_x = g.map_x; g.scooter_gen2 = g.gen2_pos_map == g.map; }
            foreach (Ps2MapObj p in g.party_objs) p.Clear();
            foreach (Ps2MapObj p in g.objects) p.Clear();
            Array.Clear(g.shake, 0, g.shake.Length);
            g.pos_index = 0;
            g.talking = false;
            gen2_begin(g);
            Ps2MapObj L = g.party_objs[0];
            L.id = OBJ_MAP_CHARACTER;
            L.frame = 3;
            L.x = g.map_x;
            L.y = g.map_y;
            ps2_map_enter(g);
            camera_init(g);
            ps2_map_load_objects(g);
            event_load(g);
            if (L.id != 0)
            {
                for (uint k = 1; k <= g.party_count_m1 && k < 16; k++)
                    g.party_objs[k].id = OBJ_FOLLOWING_CHARACTER;
            }
            g.flags[FLAGS_EVENT] &= 0x7F;                           /* bclr #7,(Map_event_load) */
            g.joy_held = g.joy_pressed = 0;
            run_objects(g, false);
        }

        public static int ps2_map_frame(Ps2Game g, int held, int pressed, int ui_busy_)
        {
            bool ui_busy = ui_busy_ != 0;
            int res = 0;
            if (g.screen_changed != 0) return PS2_FRAME_MAP_CHANGED;
            g.joy_held = (byte)held;
            g.joy_pressed = (byte)pressed;
            res |= run_objects(g, ui_busy);
            res |= check_interactions(g, ui_busy);
            if (g.game_mode == GAMEMODE_MAP && g.screen_changed == 0) res |= event_run(g, ui_busy);
            if (g.game_mode == GAMEMODE_MAP && g.screen_changed == 0 && !ui_busy && !g.interaction_pending &&
                g.cutscene_flag == 0)
            {
                Ps2MapObj L = g.party_objs[0];
                if (ps2_random_encounter(g, L.y, L.x)) res |= PS2_FRAME_BATTLE;
            }
            if (g.screen_changed != 0) res |= PS2_FRAME_MAP_CHANGED;
            if (g.game_mode == GAMEMODE_BATTLE) res |= PS2_FRAME_BATTLE;
            else if (g.game_mode != GAMEMODE_MAP) res |= PS2_FRAME_MODE;
            return res;
        }
    }
}
