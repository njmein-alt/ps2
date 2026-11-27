// Ps2BattleGallery.cs - renders battle animations to picture strips, without playing the game:
// a formation is set up, one action is staged (who acts, with what, who is hit), and the battle
// picture is drawn every few frames into one PNG per action. For checking Ps2BattleView.
//
//   Unity -batchmode -quit -projectPath unity -executeMethod PhantasyStar2.EditorTools.Ps2BattleGallery.Run -ps2shots <folder>
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static PhantasyStar2.Ids;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2BattleGallery
    {
        const int W = 320, H = 224, Step = 6, Columns = 6;

        public static void Run()
        {
            string dir = "gallery";
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-ps2shots") dir = a[i + 1];
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            try
            {
                foreach (var (name, setup) in Cases())
                {
                    var g = Ps2.ps2_create(1);
                    var shot = setup(g);
                    log.AppendLine(Render(g, shot, Path.Combine(dir, name + ".png"), name));
                }
            }
            catch (Exception e) { log.AppendLine("EXCEPTION " + e); }
            File.WriteAllText(Path.Combine(dir, "gallery.txt"), log.ToString());
            EditorApplicationExit();
        }

        static void EditorApplicationExit() { if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0); }

        /// <summary>The staged actions: Rolf and Nei against three Fire Ants (formation 1).</summary>
        static IEnumerable<(string, Func<Ps2Game, BattleShot>)> Cases()
        {
            // party weapons (Rolf swings; anim = his melee script; guns use anim 8)
            foreach (var (item, anim) in new[] { (ITEM_KNIFE, 0), (ITEM_SWORD, 0), (ITEM_STEEL_BAR, 0), (ITEM_SLASHER, 9), (ITEM_LASER_SHOT, 8) })
                yield return ($"weapon-{Ps2.ps2_item_name(item).Replace(' ', '_')}", g => Party(g, 0, anim, item, -1, 1 << 9));
            // techniques (anim $A = casting); one target, or all
            foreach (var (tech, all) in new[] { (TECH_FOI, false), (TECH_ZAN, true), (TECH_GRA, true), (TECH_TSU, true), (TECH_SHIFT, false), (TECH_GAJ, false), (TECH_MEGID, true) })
                yield return ($"tech-{Ps2.ps2_tech_name(tech)}", g => Party(g, 0, 0x0A, 0, tech, all ? 0x700 : 1 << 9));
            // an enemy's attack on Nei, and one that kills it
            yield return ("enemy-attack", g => Enemy(g, 1, ActionKind.EnemyAttack, 1 << 1));
            yield return ("rolf-kills", g =>
            {
                var s = Party(g, 0, 0, ITEM_SWORD, -1, 1 << 9);
                s.killed = 1 << 9;
                return s;
            });
        }

        static void Start(Ps2Game g)
        {
            Ps2.ps2_battle_start(g, 1);                      // formation 1: Fire Ants
            g.party[0] = CHAR_ROLF; g.party[1] = CHAR_NEI; g.party_count_m1 = 1;
            g.chars[CHAR_ROLF].hp = g.chars[CHAR_ROLF].max_hp = 50;
            g.chars[CHAR_NEI].hp = g.chars[CHAR_NEI].max_hp = 50;
        }

        static BattleShot Party(Ps2Game g, int actor, int anim, int weapon, int tech, int hurt)
        {
            Start(g);
            var s = Standing(g);
            s.hasAction = true;
            s.action = new BattleAction { kind = (int)(tech > 0 ? ActionKind.Technique : ActionKind.Attack), actor = actor, anim = anim, targets = hurt };
            s.weapon = weapon;
            s.tech = tech;
            s.hurt = hurt;
            return s;
        }

        static BattleShot Enemy(Ps2Game g, int slot, ActionKind kind, int hurt)
        {
            Start(g);
            var s = Standing(g);
            s.hasAction = true;
            s.action = new BattleAction { kind = (int)kind, actor = 8 + slot, targets = hurt };
            s.hurt = hurt;
            return s;
        }

        static BattleShot Standing(Ps2Game g)
        {
            var s = new BattleShot();
            for (int f = 0; f < 8; f++)
                if (g.battle.fighter[8 + f].obj_id != 0 && g.battle.enemies[f].hp != 0) s.enemies |= 1 << f;
            for (int p = 0; p <= g.party_count_m1; p++) s.party |= 1 << p;
            return s;
        }

        /// <summary>Draws the picture every Step frames until the animation ends, side by side.</summary>
        static string Render(Ps2Game g, BattleShot shot, string file, string name)
        {
            var view = new Ps2BattleView();
            var back = Ps2Art.Screen("battle");
            var frames = new List<Color32[]>();
            var sprites = new List<int>();
            for (int t = 0; t < 400; t += Step)
            {
                view.Update(g, shot, t);
                var px = new Color32[W * H];
                for (int i = 0; i < px.Length; i++)
                {
                    int x = i % W, y = i / W;
                    px[i] = back != null && x < back.w && y < back.h ? back.px[y * back.w + x] : new Color32(8, 8, 24, 255);
                }
                if (view.RedFlash) for (int i = 0; i < px.Length; i++) if (px[i].r < 20 && px[i].g < 20 && px[i].b < 60) px[i] = new Color32(238, 0, 0, 255);
                foreach (var sp in view.Sprites) Ps2Art.DrawBattleSprite(sp, px, W, H);
                frames.Add(px);
                sprites.Add(view.Sprites.Count);
                if (view.Finished && t > 0) break;
            }
            int cols = Math.Min(Columns, frames.Count), rows = (frames.Count + cols - 1) / cols;
            var tex = new Texture2D(cols * W, rows * H, TextureFormat.RGBA32, false);
            var all = new Color32[cols * W * rows * H];
            for (int k = 0; k < frames.Count; k++)
            {
                int ox = (k % cols) * W, oy = (rows - 1 - k / cols) * H;          // texture rows go up
                for (int y = 0; y < H; y++)
                    Array.Copy(frames[k], y * W, all, (oy + H - 1 - y) * cols * W + ox, W);
            }
            tex.SetPixels32(all);
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return $"{name}: {frames.Count} pictures every {Step} frames; {view.Info}; sprites per picture {string.Join(",", sprites)}";
        }
    }
}
