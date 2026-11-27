// Ps2.Techs.cs - which techniques a character knows (asm: loc_112D6 / loc_112FC).
using System.Collections.Generic;
using static PhantasyStar2.Ids;

namespace PhantasyStar2
{
    public static partial class Ps2
    {
        /// <summary>The techniques character `ch` knows, in menu order: for battle, or for the
        /// map. The count is the low 5 bits of battle_techs / map_techs; bit 7 of map_techs
        /// (the music lesson) makes the last of them Musik.</summary>
        public static List<byte> ps2_known_techs(Ps2Game g, uint ch, bool battle)
        {
            Ps2Stats c = ps2_char(g, ch);
            byte stored = battle ? c.battle_techs : c.map_techs;
            byte[] list = (battle ? ps2_char_battle_techs : ps2_char_map_techs)[ch & 7];
            int count = stored & 0x1F;
            var known = new List<byte>(count);
            for (int i = 0; i < count; i++)
                known.Add(i < list.Length ? list[i] : (byte)TECH_NONE);
            if ((stored & 0x80) != 0 && count > 0)
                known[count - 1] = TECH_MUSIK;
            known.RemoveAll(t => t == TECH_NONE);
            return known;
        }
    }
}
