// Ps2.Save.cs - save games in the original
// battery RAM format.
//
// asm: SaveData, LoadSavedData, loc_D676 (checksum), loc_D6AA (signature).
//
// A save is 1024 bytes: the RAM blocks $C000-$C1FF (characters),
// $C700-$C7FF (flags) and $C600-$C6FF (party, money, positions, names).
// Bytes 926-927 hold a checksum of the first 926 bytes and 928-1023 the
// copyright string used as a signature. On the cartridge each byte sits on an
// odd address and each save is written twice (slots n and n+4).
//
// C pointers into the image (`uint8_t *p`) are an array plus an offset here
// (`byte[] p, int o`).
using System;
using static PhantasyStar2.Consts;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        static readonly byte[] copyright = System.Text.Encoding.ASCII.GetBytes(
            "SEGA MEGA DRIVE " +
            "(C)SEGA 1988.NOV" +
            "PHANTASY STAR 2       " +
            "BACKUP RAM" +
            "PROGRAMMED BY          " +
            "NAKA YUJI");

        static void put16(byte[] p, int o, ushort v) { p[o + 0] = (byte)(v >> 8); p[o + 1] = (byte)v; }
        static void put32(byte[] p, int o, uint v) { put16(p, o, (ushort)(v >> 16)); put16(p, o + 2, (ushort)v); }
        static ushort get16(byte[] p, int o) { return (ushort)(p[o + 0] << 8 | p[o + 1]); }
        static uint get32(byte[] p, int o) { return (uint)get16(p, o) << 16 | get16(p, o + 2); }

        /* ASCII name <-> the game's character codes ($C4 pads short names) */
        static byte encode_char(byte c)
        {
            if (c == 0) return 0xC4;
            byte v = ps2_charset1[c & 0x7F];
            return v == 0xFF ? (byte)0x00 : v;
        }
        static byte decode_char(byte v)
        {
            if (v == 0xC4 || v == 0) return v == 0 ? (byte)' ' : (byte)0;
            for (uint i = 0; i < 128; i++)
                if (ps2_charset1[i] == v) return (byte)i;
            return (byte)'?';
        }

        static void stats_to_bytes(Ps2Stats c, byte[] name, byte[] p, int o)
        {
            p[o + 0] = c.status; p[o + 1] = c.paralyze;
            put16(p, o + 0x02, c.hp);       put16(p, o + 0x04, c.max_hp);
            put16(p, o + 0x06, c.tp);       put16(p, o + 0x08, c.max_tp);
            put16(p, o + 0x0A, c.level);    put32(p, o + 0x0C, c.exp);
            put16(p, o + 0x10, c.strength); put16(p, o + 0x12, c.mental);
            put16(p, o + 0x14, c.agility);  put16(p, o + 0x16, c.luck);
            put16(p, o + 0x18, c.dexterity); put16(p, o + 0x1A, c.attack);
            put16(p, o + 0x1C, c.attack_mod); put16(p, o + 0x1E, c.defense);
            Array.Copy(c.equip, 0, p, o + 0x20, EQ_COUNT);
            p[o + 0x25] = c.battle_techs; p[o + 0x26] = c.map_techs; p[o + 0x27] = c.item_count;
            Array.Copy(c.items, 0, p, o + 0x28, PS2_MAX_ITEMS);
            /* SetCharNames: top tiles in the first four bytes, bottom tiles after */
            for (int i = 0; i < PS2_NAME_LEN; i++)
            {
                byte code = encode_char(name[i]);
                if (code < ps2_vdp_char_map_count)
                {
                    p[o + 0x38 + i] = ps2_vdp_char_maps[code][0];
                    p[o + 0x3C + i] = ps2_vdp_char_maps[code][1];
                }
                else
                {
                    p[o + 0x38 + i] = p[o + 0x3C + i] = 0;
                }
            }
        }

        static void stats_from_bytes(Ps2Stats c, byte[] p, int o)
        {
            c.status = p[o + 0]; c.paralyze = p[o + 1];
            c.hp = get16(p, o + 0x02); c.max_hp = get16(p, o + 0x04);
            c.tp = get16(p, o + 0x06); c.max_tp = get16(p, o + 0x08);
            c.level = get16(p, o + 0x0A); c.exp = get32(p, o + 0x0C);
            c.strength = get16(p, o + 0x10); c.mental = get16(p, o + 0x12);
            c.agility = get16(p, o + 0x14); c.luck = get16(p, o + 0x16);
            c.dexterity = get16(p, o + 0x18); c.attack = get16(p, o + 0x1A);
            c.attack_mod = get16(p, o + 0x1C); c.defense = get16(p, o + 0x1E);
            Array.Copy(p, o + 0x20, c.equip, 0, EQ_COUNT);
            c.battle_techs = p[o + 0x25]; c.map_techs = p[o + 0x26]; c.item_count = p[o + 0x27];
            Array.Copy(p, o + 0x28, c.items, 0, PS2_MAX_ITEMS);
        }

        /* The $C600 block */
        /// <summary>The save file's name ($C680, 4 letters, in the image at 768 + $80): what the
        /// Data Memory's name window gave (asm: loc_B5A4, loc_B600).</summary>
        public static void ps2_set_save_name(Ps2Game g, string name)
        {
            for (int i = 0; i < 4; i++)
                g.raw_c600[0x80 + i] = encode_char(i < name.Length && name[i] != ' ' ? (byte)name[i] : (byte)0);
        }

        /// <summary>A saved image's file name ("" if none).</summary>
        public static string ps2_save_name(byte[] img)
        {
            if (img == null || img.Length < 768 + 0x84) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 4; i++)
            {
                byte c = decode_char(img[768 + 0x80 + i]);
                sb.Append(c == 0 ? ' ' : (char)c);
            }
            return sb.ToString().TrimEnd();
        }

        static void c600_to_bytes(Ps2Game g, byte[] p, int o)
        {
            Array.Copy(g.raw_c600, 0, p, o, 256);
            put16(p, o + 0x00, g.party_count_m1);
            put16(p, o + 0x02, g.scratch_c602);
            put16(p, o + 0x04, g.party_joined);
            put16(p, o + 0x06, g.party_join_next);
            for (int i = 0; i < 8; i++) put16(p, o + 0x08 + 2 * i, g.party[i]);
            for (int i = 0; i < 4; i++) put16(p, o + 0x18 + 2 * i, g.party_backup[i]);
            put32(p, o + 0x20, g.money);
            put16(p, o + 0x24, g.party_count_backup);
            p[o + 0x27] = g.storage_count;
            Array.Copy(g.storage, 0, p, o + 0x28, PS2_MAX_ITEMS);
            {   /* on gen2's version of the map: saved as the original's nearest place */
                var (sy, sx) = g.gen2 != null && g.gen2.map == g.map ? g.gen2.ToOriginal(g.map_y, g.map_x) : (g.map_y, g.map_x);
                put16(p, o + 0x40, g.map);     put16(p, o + 0x42, sy);           put16(p, o + 0x44, sx);
            }
            put16(p, o + 0x46, g.save_map);    put16(p, o + 0x48, g.save_y);     put16(p, o + 0x4A, g.save_x);
            {   /* a dungeon entrance on gen2's map: saved as the original's nearest place */
                var df = g.dungeon_gen2 ? ps2_gen2_field?.Invoke(g, g.dungeon_map) : null;
                var (dy, dx) = df != null ? df.ToOriginal(g.dungeon_y, g.dungeon_x) : (g.dungeon_y, g.dungeon_x);
                put16(p, o + 0x4C, g.dungeon_map); put16(p, o + 0x4E, dy);        put16(p, o + 0x50, dx);
            }
            {   /* parked on gen2's Motavia: saved as the original's nearest place */
                var sf = g.scooter_gen2 ? ps2_gen2_field?.Invoke(g, MAP_MOTA_OVERWORLD) : null;
                var (sy, sx) = sf != null ? sf.ToOriginal(g.scooter_y, g.scooter_x) : (g.scooter_y, g.scooter_x);
                put16(p, o + 0x52, g.jet_scooter); put16(p, o + 0x54, sy);         put16(p, o + 0x56, sx);
            }
            put16(p, o + 0x58, g.planet);
            put16(p, o + 0x5A, g.save_planet);
            put16(p, o + 0x5C, g.save_town);
            for (int ch = 0; ch < 8; ch++)
                for (int i = 0; i < PS2_NAME_LEN; i++)
                    p[o + 0x60 + ch * 4 + i] = encode_char(g.names[ch][i]);
            Array.Copy(copyright, 0, p, o + 0xA0, 96);
        }

        static void c600_from_bytes(Ps2Game g, byte[] p, int o)
        {
            Array.Copy(p, o, g.raw_c600, 0, 256);
            g.party_count_m1 = get16(p, o + 0x00);
            g.scratch_c602 = get16(p, o + 0x02);
            g.party_joined = get16(p, o + 0x04);
            g.party_join_next = get16(p, o + 0x06);
            for (int i = 0; i < 8; i++) g.party[i] = get16(p, o + 0x08 + 2 * i);
            for (int i = 0; i < 4; i++) g.party_backup[i] = get16(p, o + 0x18 + 2 * i);
            g.money = get32(p, o + 0x20);
            g.party_count_backup = get16(p, o + 0x24);
            g.storage_count = p[o + 0x27];
            Array.Copy(p, o + 0x28, g.storage, 0, PS2_MAX_ITEMS);
            g.map = get16(p, o + 0x40); g.map_y = get16(p, o + 0x42); g.map_x = get16(p, o + 0x44);
            g.save_map = get16(p, o + 0x46); g.save_y = get16(p, o + 0x48); g.save_x = get16(p, o + 0x4A);
            g.dungeon_map = get16(p, o + 0x4C); g.dungeon_y = get16(p, o + 0x4E); g.dungeon_x = get16(p, o + 0x50);
            g.dungeon_gen2 = false;                                   /* saves hold the original's places */
            g.jet_scooter = get16(p, o + 0x52); g.scooter_y = get16(p, o + 0x54); g.scooter_x = get16(p, o + 0x56);
            g.scooter_gen2 = false;
            g.planet = get16(p, o + 0x58);
            g.save_planet = get16(p, o + 0x5A);
            g.save_town = get16(p, o + 0x5C);
            for (int ch = 0; ch < 8; ch++)
                for (int i = 0; i < PS2_NAME_LEN; i++)
                    g.names[ch][i] = decode_char(p[o + 0x60 + ch * 4 + i]);
        }

        /* Build the 1024-byte save image (asm: SaveData without the SRAM layout) */
        public static void ps2_save_image(Ps2Game g, byte[] img)
        {
            for (int ch = 0; ch < 8; ch++)
                stats_to_bytes(g.chars[ch], g.names[ch], img, ch * 64);
            Array.Copy(g.flags, 0, img, 512, 256);
            c600_to_bytes(g, img, 768);
            put16(img, 768 + 0x9C, 0xFFFF);                       /* $C69C set when saving */
            ushort sum = 0;
            for (int i = 0; i < 926; i++) sum = (ushort)(sum + img[i]);
            put16(img, 926, sum);                                 /* $C69E */
        }

        /* asm: loc_D676 + loc_D6AA */
        public static bool ps2_save_image_valid(byte[] img)
        {
            ushort sum = 0;
            for (int i = 0; i < 926; i++) sum = (ushort)(sum + img[i]);
            if (sum != get16(img, 926)) return false;
            for (int i = 0; i < 96; i++)                          /* memcmp(img + 928, copyright, 96) == 0 */
                if (img[928 + i] != copyright[i]) return false;
            return true;
        }

        /* asm: LoadSavedData. Returns false (and leaves g alone) if the image fails
         * the checksum or signature. */
        public static bool ps2_load_image(Ps2Game g, byte[] img)
        {
            if (!ps2_save_image_valid(img)) return false;
            for (int ch = 0; ch < 8; ch++)
                stats_from_bytes(g.chars[ch], img, ch * 64);
            Array.Copy(img, 512, g.flags, 0, 256);
            c600_from_bytes(g, img, 768);
            ps2_set_char_names(g);
            return true;
        }

        /* Battery RAM: 8 slots of 2048 bytes, data on odd addresses. Saves go to
         * slot n and the backup slot n+4. `sram` is the whole 16 KB as the cartridge
         * maps it from $200000. */
        public static void ps2_sram_write(byte[] sram, uint slot, byte[] img)
        {
            for (uint copy = 0; copy < 2; copy++)
            {
                uint @base = ((slot + copy * 4) & 7) * 2048;
                for (uint i = 0; i < PS2_SAVE_SIZE; i++)
                    sram[@base + 1 + 2 * i] = img[i];
            }
        }

        /* Read slot n, falling back to the backup copy like the game does. */
        public static bool ps2_sram_read(byte[] sram, uint slot, byte[] img)
        {
            for (uint copy = 0; copy < 2; copy++)
            {
                uint @base = ((slot + copy * 4) & 7) * 2048;
                for (uint i = 0; i < PS2_SAVE_SIZE; i++)
                    img[i] = sram[@base + 1 + 2 * i];
                if (ps2_save_image_valid(img)) return true;
            }
            return false;
        }

        /* Is a slot in use? (asm: loc_B53C tests the byte at $200739) */
        public static bool ps2_sram_slot_used(byte[] sram, uint slot)
        {
            return sram[(slot & 7) * 2048 + 0x739] != 0;
        }
    }
}
