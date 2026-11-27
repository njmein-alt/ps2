// Consts.cs - the game constants (everything except
// ps2_ids.h, which is Ids.cs). All are plain ints, as C enums are.
namespace PhantasyStar2
{
    public static class Consts
    {
        // ---- build options (ps2.h) ------------------------------------------------
        // PS2_BUGFIXES and PS2_DEZO_STEAL_FIX are C# compiler symbols (#if PS2_BUGFIXES).
        public const int PS2_EXP_GAIN = 0;       // 0 normal, 1 double, 2 quadruple
        public const int PS2_MESETA_GAIN = 0;

        // ---- ps2.h ----------------------------------------------------------------
        // status byte
        public const int ST_DEFEND = 0x01;
        public const int ST_DEBAN = 0x02;
        public const int ST_TECH_SEAL = 0x04;
        public const int ST_CONTE = 0x08;
        public const int ST_DAZED = 0x10;
        public const int ST_ASLEEP = 0x40;
        public const int ST_POISON = 0x80;
        // paralyze byte
        public const int PAR_TIMER_MASK = 0x07;
        public const int PAR_FRESH = 0x08;
        public const int PAR_CURSE = 0x10;

        public const int PS2_MAX_ITEMS = 16;
        public const int PS2_NAME_LEN = 4;

        public const int EQ_HEAD = 0, EQ_RIGHT = 1, EQ_LEFT = 2, EQ_BODY = 3, EQ_LEGS = 4, EQ_COUNT = 5;

        public const int CMD_ATTACK = 0, CMD_TECH = 1, CMD_ITEM = 2, CMD_DEFEND = 3;

        // battle object status
        public const int BS_ACTING = 0x01;
        public const int BS_ALT_ANIM = 0x02;
        public const int BS_NO_DEATH_MSG = 0x08;
        public const int BS_NO_DAMAGE = 0x10;
        public const int BS_KILLED = 0x20;
        public const int BS_HIT = 0x40;
        public const int BS_TARGET = 0x80;

        public const int PS2_FIGHTERS = 16;
        public const int FROUT_INIT = 0, FROUT_WAIT = 1, FROUT_ACT = 2, FROUT_SKILL_OR_DEAD = 3, FROUT_ENEMY_DEAD = 4;

        public const int PS2_FLAG_BYTES = 256;
        public const int FLAGS_TOWN = 0x00;
        public const int FLAGS_EVENT = 0x10;
        public const int FLAGS_CHESTS = 0x80;

        // ---- ps2_data.h -----------------------------------------------------------
        public const int ITEMF_SLOT_MASK = 0x07;
        public const int ITEMF_MAP_USE = 0x08;
        public const int ITEMF_BATTLE_USE = 0x10;
        public const int ITEMF_STORABLE = 0x20;
        public const int ITEMF_REVERT = 0x40;
        public const int ITEMF_SELLABLE = 0x80;

        public const int SLOT_NONE = 0, SLOT_HEAD = 1, SLOT_ONE_HAND = 2, SLOT_TWO_HAND = 3, SLOT_BODY = 4, SLOT_FEET = 5;

        public const int TECHF_TARGET_MASK = 0x03;
        public const int TECHF_ROBOT = 0x40;
        public const int TECHF_BIO = 0x20;
        public const int TECHF_ENEMY_TARGET = 0x80;

        public const int PS2_WEAPON_FIRST = Ids.ITEM_KNIFE;
        public const int PS2_WEAPON_COUNT = 37;

        public const int ENEMY_TYPE_BIO = 0x20;
        public const int ENEMY_TYPE_ROBOT = 0x40;

        public const int PS2_FORMATION_COUNT = 259;
        public const int FORMATION_NEIFIRST = 0x100;
        public const int FORMATION_DARK_FORCE = 0x102;
        public const int FORMATION_MOTHER_BRAIN = 0x103;

        public const int PS2_ENCOUNTER_GROUPS = 84;
        public const int ENC_MOTA = 0;
        public const int ENC_MOTA_SCOOTER = 96;
        public const int ENC_MOTA_AFTER = 192;
        public const int ENC_DEZO = 384;

        public const int LVSTAT_HP = 0, LVSTAT_TP = 1, LVSTAT_STRENGTH = 2, LVSTAT_MENTAL = 3, LVSTAT_AGILITY = 4,
                         LVSTAT_LUCK = 5, LVSTAT_DEXTERITY = 6, LVSTAT_ATTACK = 7, LVSTAT_DEFENSE = 8;
        public const int PS2_LEVELS = 50;

        // ---- ps2_hooks.h ----------------------------------------------------------
        public const int PS2_ACT_ATTACK = 0, PS2_ACT_TECH = 1, PS2_ACT_ITEM_NO_EFFECT = 2, PS2_ACT_DEFEND = 3,
                         PS2_ACT_LOSE_TURN = 4, PS2_ACT_ENEMY_ATTACK = 5, PS2_ACT_ENEMY_TECH = 6;

        // ---- ps2_battle.h ---------------------------------------------------------
        public const int PS2_BATTLE_CONTINUE = 0, PS2_BATTLE_WON = 1, PS2_BATTLE_LOST = 2, PS2_BATTLE_ESCAPED = 3;

        // ---- ps2_field.h ----------------------------------------------------------
        public const int PS2_FIELD_NO_EFFECT = 0, PS2_FIELD_USED = 1, PS2_FIELD_MAP_CHANGED = 2,
                         PS2_FIELD_CUTSCENE = 3, PS2_FIELD_SCENE = 4;

        // ---- ps2_interact.h -------------------------------------------------------
        public const int PS2_INTERACT_DONE = 0, PS2_INTERACT_MAP_CHANGED = 1, PS2_INTERACT_BATTLE = 2,
                         PS2_INTERACT_SCENE = 3, PS2_INTERACT_CUTSCENE = 4, PS2_INTERACT_GAME_OVER = 5,
                         PS2_INTERACT_ENDING = 6;
        public const int PS2_OBJ_EVENT = 0, PS2_OBJ_NPC = 1, PS2_OBJ_CHEST = 2, PS2_OBJ_TEIM_DARUM = 3;

        // ---- ps2_map.h ------------------------------------------------------------
        public const int PS2_MAP_COUNT = 0x65;
        public const int PS2_MOVE_OK = 0, PS2_MOVE_BLOCKED = 1, PS2_MOVE_EXIT = 2;
        public const int PS2_TRANS_NONE = 0, PS2_TRANS_MAP = 1, PS2_TRANS_SCENE = 2, PS2_TRANS_EVENT = 3,
                         PS2_TRANS_BLOCKED = 4;
        public const int PS2_MAP_OBJECTS = 32;

        // ---- ps2_motion.h ---------------------------------------------------------
        public const int PS2_BTN_UP = 0x01, PS2_BTN_DOWN = 0x02, PS2_BTN_LEFT = 0x04, PS2_BTN_RIGHT = 0x08,
                         PS2_BTN_B = 0x10, PS2_BTN_C = 0x20, PS2_BTN_A = 0x40, PS2_BTN_START = 0x80;
        public const int PS2_FRAME_MAP_CHANGED = 0x01;
        public const int PS2_FRAME_BATTLE = 0x02;
        public const int PS2_FRAME_MODE = 0x04;
        public const int PS2_FRAME_INTERACTED = 0x08;
        public const int PS2_FRAME_STEP = 0x10;
        public const int PS2_FRAME_CUTSCENE_END = 0x20;
        public const int PS2_ACTORS = 48;
        public const int PS2_CUTSCENE_COUNT = 11;
        public const int PS2_INTERACT_BOX_ROWS = 49;

        // ---- ps2_save.h -----------------------------------------------------------
        public const int PS2_SAVE_SIZE = 1024;
        public const int PS2_SRAM_SIZE = 0x4000;

        // ---- ps2_scenes.h ---------------------------------------------------------
        public const int PS2_GOV_FIRST_MISSION = 0, PS2_GOV_LIBRARY = 1, PS2_GOV_LEAVE = 2;
        public const int PS2_LUTZ_NOTHING = 0, PS2_LUTZ_NEI_SWORD = 1, PS2_LUTZ_PRISM = 2, PS2_LUTZ_TO_NOAH = 3,
                         PS2_LUTZ_REST = 4;

        // ---- ps2_services.h -------------------------------------------------------
        public const int PS2_STORE_COUNT = 25;
        public const int PS2_SHOP_WEAPONS = 0, PS2_SHOP_ARMOR = 1, PS2_SHOP_ITEMS = 2;
        public const int PS2_SHOP_OK = 0, PS2_SHOP_FULL = 1, PS2_SHOP_DECLINED = 2, PS2_SHOP_NO_MONEY = 3;
        public const int PS2_STEAL_WEAPON = 0, PS2_STEAL_ARMOR = 1, PS2_STEAL_ITEM = 2, PS2_STEAL_ROOM = 3;
        public const int PS2_HOUSE_NOTHING_NEW = 0, PS2_HOUSE_NEW_MEMBER = 1, PS2_HOUSE_SHIR_RETURNS = 2;

        // ---- ps2_api.h ------------------------------------------------------------
        public const int PS2_API_VERSION = 2;
        public const int PS2_ACTOR_HIDDEN = 1, PS2_ACTOR_ON_SCREEN = 2, PS2_ACTOR_MOVING = 4, PS2_ACTOR_FROZEN = 8;
    }
}
