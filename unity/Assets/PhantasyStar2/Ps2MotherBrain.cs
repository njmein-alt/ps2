// Ps2MotherBrain.cs - Mother Brain's fight picture: her body and the back plane (stars, waves)
// from "mother_brain" (palette numbers, by ps2cs/tools/gen_mother_brain.py), coloured by the
// original's colour effects (asm: loc_67B8 with $CC98 = 2, run once a frame in the battle loop):
//  - every 4th frame, unless the backdrop is red: one wave colour of eight lights up in turn and
//    the one before goes dark (loc_6958, then for good loc_6978 once the sixteenth has lit);
//  - after that, every 4th frame: her body's eight colours fade in (loc_6998, 8 steps) and then
//    cycle (loc_6A18); her six outline colours fade in (loc_6A44, 6 steps) and then cycle
//    (loc_6A8C);
//  - while the party is hurt the waves flash red (Character_IsHit, formation $103).
using UnityEngine;

namespace PhantasyStar2
{
    public sealed class Ps2MotherBrain
    {
        public const int Formation = 0x103;
        public const int Height = 112;          // the picture covers the top 112 lines

        readonly ushort[] pal = new ushort[64];
        int timer, waveStep, bodyStep, hairStep;   // $F634, $F650, $F652, $F654
        bool wavesDone, bodyCycling, hairCycling;  // $F656, $F658, $F65A
        int frames;

        public Ps2MotherBrain()
        {
            System.Array.Copy(MotherBrainTables.BattlePalette, pal, 64);
            for (int i = 33; i < 48; i++) pal[i] = 0;          // her palette data is all 0 (Enemy_MotherBrain)
            for (int i = 56; i < 64; i++) pal[i] = 0;
        }

        /// <summary>Runs the colour effects up to `frame` frames into the fight.</summary>
        public void RunTo(int frame, bool redBackdrop)
        {
            while (frames < frame) { Step(redBackdrop); frames++; }
        }

        void Step(bool redBackdrop)
        {
            if (--timer >= 0) return;
            timer = 3;
            if (!redBackdrop)
            {
                int d1 = waveStep;
                waveStep += 2;
                var table = wavesDone ? MotherBrainTables.WavesAfter : MotherBrainTables.Waves;
                pal[56 + (((d1 - 2) & 0xE) >> 1)] = 0;
                int d2 = d1 & 0x1E;
                if (d2 == 0x1E) wavesDone = true;
                pal[56 + ((d1 & 0xE) >> 1)] = table[d2 >> 1];
            }
            if (!wavesDone) return;
            if (!bodyCycling)
            {
                int d0 = bodyStep;
                bodyStep += 2;
                if (d0 == 0xE) { bodyStep = 0; bodyCycling = true; }
                int row = (d0 & 0xE) * 8 / 2;                  // 16 bytes = 8 colours a row
                for (int k = 0; k < 8; k++) pal[40 + k] = MotherBrainTables.BodyFadeIn[row + k];
                return;                                        // (the original returns here too)
            }
            {
                int d0 = bodyStep;
                bodyStep -= 2;
                if (bodyStep < 0) bodyStep = 0x1A;
                int at = (d0 & 0x1E) / 2;
                for (int k = 0; k < 8; k++) pal[40 + k] = MotherBrainTables.BodyCycle[at + k];
            }
            if (!hairCycling)
            {
                int d0 = hairStep;
                hairStep += 2;
                if (hairStep == 0xC) { hairStep = 0; hairCycling = true; }
                int at = (d0 & 0xE) * 6 / 2;
                for (int k = 0; k < 6; k++) pal[33 + k] = MotherBrainTables.HairFadeIn[at + k];
            }
            else
            {
                int d0 = hairStep;
                hairStep -= 2;
                if (hairStep < 0) hairStep = 0x44;
                int at = (d0 & 0xFE) / 2;
                for (int k = 0; k < 6; k++) pal[33 + k] = MotherBrainTables.HairCycle[at + k];
            }
        }

        static Color32 Colour(ushort w) =>
            new Color32((byte)(((w >> 1) & 7) * 36), (byte)(((w >> 5) & 7) * 36), (byte)(((w >> 9) & 7) * 36), 255);

        /// <summary>Draws her and the back plane over the top of the battle picture. `hurt`: the
        /// party is being hit (the waves flash red).</summary>
        public void Draw(Color32[] dst, int w, Color32 backdrop, bool hurt)
        {
            var art = Ps2Art.Picture("mother_brain");
            if (art == null) return;
            for (int y = 0; y < Height && y < art.h; y++)
                for (int x = 0; x < w && x < art.w; x++)
                {
                    var p = art.px[y * art.w + x];
                    if (p.a == 0) continue;
                    int n = p.r;
                    dst[y * w + x] = n == 0 ? backdrop
                        : hurt && n >= 56 ? new Color32(238, 0, 0, 255)
                        : Colour(pal[n & 63]);
                }
        }
    }
}
