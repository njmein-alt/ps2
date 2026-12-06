// Ps2FrontEnd.cs - what is shown around the game: the title menu, the opening
// narration, the ending and the game over screen. No drawing: a view shows the
// Picture (a Ps2Art screen), the Message and the Options.
//
// The title is the original's (asm GameMode_Title: the logo, "(C)SEGA 1989" and the blinking
// "PUSH START BUTTON"; generation:2's in the Gen 2 mode, ps2cs/tools/gen_title.py); Start or A
// then opens the menu over it. The narration is the game's own script. The
// engine does not run these parts of the original, so they are staged here: the
// narration plays before a new game, and the ending shows each companion's picture.
using System;
using System.Collections.Generic;

namespace PhantasyStar2
{
    public enum FrontKind { Title, Intro, Ending, GameOver }
    public enum FrontChoice { None, NewGame, Continue, ToTitle, Smooth, Graphics, ThreeD, Fill, Walk, Music, Explore, Fps, Benchmark }

    public sealed class Ps2FrontEnd
    {
        struct Page
        {
            public string text, picture;
            public int x, y;            // > 0: the text is written straight on the picture there
            public bool credits;        // a screen of the staff credits
            public int fade;            // +1: the picture builds up from black, -1: it dissolves to black
        }

        readonly List<Page> pages = new List<Page>();
        readonly List<string> options = new List<string>();
        readonly List<FrontChoice> choices = new List<FrontChoice>();
        int at;
        string picture = "title_full";
        // the title before Start: "PUSH START BUTTON" blinking (asm Obj_PushStartButton: shown
        // while its 40-frame timer is above 16). Not in the original: the words show from the
        // start (there they appear once a button other than Start is pressed), and A opens the
        // menu as Start does, A being the phone's main button
        bool waiting;
        int blink;

        public FrontKind Kind { get; private set; }
        /// <summary>Set once this screen is finished: what the game should do next.</summary>
        public FrontChoice Choice { get; private set; }
        public string Message => at < pages.Count ? pages[at].text : null;
        public string Picture => at < pages.Count ? pages[at].picture : waiting && blink % 41 < 24 ? picture + "_push" : picture;
        /// <summary>The title waits for Start (or A) before its menu.</summary>
        public bool Waiting => waiting;
        /// <summary>Where the page's text is written on the picture, with no window (0: in a window).</summary>
        public int TextX => at < pages.Count ? pages[at].x : 0;
        public int TextY => at < pages.Count ? pages[at].y : 0;
        /// <summary>The page is a screen of the credits: lines centred, "~" lines are jobs.</summary>
        public bool Credits => at < pages.Count && pages[at].credits;
        /// <summary>+1: the picture builds up tile by tile on this page (asm: ArtGradualFill);
        /// -1: it dissolves to black (ArtGradualClear); 0: it is simply shown.</summary>
        public int Fade => at < pages.Count ? pages[at].fade : 0;
        /// <summary>Which page is on show, to time a build-up or dissolve from its start.</summary>
        public int PageIndex => at;
        public IReadOnlyList<string> Options => waiting ? (IReadOnlyList<string>)Array.Empty<string>() : options;
        public int Cursor { get; private set; }

        /// <summary>The title menu. CONTINUE is offered when there is a save to load.</summary>
        public static Ps2FrontEnd Title(bool canContinue)
        {
            var f = new Ps2FrontEnd { Kind = FrontKind.Title, waiting = true };
            f.Add("NEW GAME", FrontChoice.NewGame);
            if (canContinue)
            {
                f.Add("CONTINUE", FrontChoice.Continue);
                f.Cursor = 1;
            }
            // not in the original: in-between sprite frames (Ps2Art.Tweening), switched here
            f.Add(SmoothLabel, FrontChoice.Smooth);
            // not in the original: the generation:2 remake's pictures (Ps2Art.Gen2)
            f.Add(GraphicsLabel, FrontChoice.Graphics);
            // not in the original: the towns and the field in 3D (Ps2Art.ThreeD), with either graphics
            f.Add(ThreeDLabel, FrontChoice.ThreeD);
            // not in the original: the whole screen filled (Ps2Art.FillScreen)
            f.Add(FillLabel, FrontChoice.Fill);
            // not in the original: walking twice as fast (Ps2Art.SpeedWalk)
            f.Add(WalkLabel, FrontChoice.Walk);
            // not in the original: the music, the remix, the original's or Gen 2's (Ps2Art.Music)
            f.Add(MusicLabel, FrontChoice.Music);
            // not in the original: no random battles (Ps2Art.Explore)
            f.Add(ExploreLabel, FrontChoice.Explore);
            // not in the original: the frames a second, shown in a corner (Ps2Art.ShowFps)
            f.Add(FpsLabel, FrontChoice.Fps);
            // not in the original: a set walk through a town, the field and a dungeon, timing the frames
            f.Add("BENCHMARK", FrontChoice.Benchmark);
            return f;
        }

        /// <summary>The hero's dream before a new game. B or Start skips it. (The narration
        /// "This is the second planet..." is the title's demo, not part of a new game.)</summary>
        public static Ps2FrontEnd Intro(string leader)
        {
            var f = new Ps2FrontEnd { Kind = FrontKind.Intro };
            // the dream (asm: Intro_EventStartGame), as in the reference play-through: $1501 with
            // the dream music while the girl and the demon build up from black (ArtGradualFill),
            // $1502 over them, $1503 while they dissolve to black (ArtGradualClear), then the
            // hero's room with $1504 (pictures by ps2cs/tools/gen_dream_pictures.py)
            f.AddScript(0x1501, "dream_1", leader, +1);
            f.AddScript(0x1502, "dream_1", leader);
            f.AddScript(0x1503, "dream_1", leader, -1);
            f.AddScript(0x1504, "dream_2", leader);
            return f;
        }

        // the ending pictures, by character id (Nei, id 1, has none)
        static readonly string[] ending_pictures = { "ending_0", null, "ending_2", "ending_3", "ending_4", "ending_5", "ending_6", "ending_7" };

        /// <summary>After the last speech: the companions who made it, one picture each.</summary>
        public static Ps2FrontEnd Ending(Ps2Session session)
        {
            // asm: GameMode_Ending - every companion in turn, each with their last words written
            // beside their picture (at (176, 88) when the picture is on the left, (16, 88) when on
            // the right), then Rolf, then "$1830" over the planet, then the staff credits
            var f = new Ps2FrontEnd { Kind = FrontKind.Ending, picture = "ending" };
            foreach (var (id, script, textX) in new[] { (2, 0x182A, 176), (3, 0x182B, 16), (6, 0x182C, 176),
                                                         (7, 0x182D, 176), (4, 0x182E, 16), (5, 0x182F, 176) })
                f.pages.Add(new Page { text = Lines(script), picture = ending_pictures[id], x = textX, y = 88 });
            f.pages.Add(new Page { text = "", picture = ending_pictures[0], x = 176, y = 88 });
            f.pages.Add(new Page { text = Lines(0x1830), picture = "ending", x = 96, y = 64 });
            var credits = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Ps2Text/credits");
            if (credits != null)
                foreach (var screen in credits.text.Replace("\r", "").Split(new[] { "\n---\n" }, StringSplitOptions.None))
                    f.pages.Add(new Page { text = screen.TrimEnd('\n'), picture = "ending", credits = true });
            else f.pages.Add(new Page { text = "THE END", picture = "ending", credits = true });
            return f;
        }

        static string Lines(int script) => (Ps2Text.Raw(script) ?? "").Replace("\\n", "\n").Replace("\\p", "\n");

        public static Ps2FrontEnd GameOver()
        {
            var f = new Ps2FrontEnd { Kind = FrontKind.GameOver, picture = "gameover" };
            f.pages.Add(new Page { text = "GAME OVER", picture = "gameover" });
            return f;
        }

        public void Press(Buttons pressed)
        {
            if (Choice != FrontChoice.None) return;
            if (Kind == FrontKind.Title && waiting)
            {
                blink++;
                if ((pressed & (Buttons.A | Buttons.Start)) != 0) waiting = false;
                return;
            }
            if (Kind == FrontKind.Title)
            {
                if ((pressed & Buttons.Up) != 0) Cursor = (Cursor + options.Count - 1) % options.Count;
                if ((pressed & Buttons.Down) != 0) Cursor = (Cursor + 1) % options.Count;
                if ((pressed & (Buttons.A | Buttons.Start)) != 0)
                {
                    if (choices[Cursor] == FrontChoice.Smooth)
                    {
                        Ps2Art.Tweening = !Ps2Art.Tweening;         // switched in place, kept for next time
                        options[Cursor] = SmoothLabel;
                    }
                    else if (choices[Cursor] == FrontChoice.Graphics)
                    {
                        Ps2Art.NextGraphics();
                        options[Cursor] = GraphicsLabel;
                    }
                    else if (choices[Cursor] == FrontChoice.ThreeD)
                    {
                        Ps2Art.ThreeD = !Ps2Art.ThreeD;
                        options[Cursor] = ThreeDLabel;
                    }
                    else if (choices[Cursor] == FrontChoice.Fill)
                    {
                        Ps2Art.FillScreen = !Ps2Art.FillScreen;
                        options[Cursor] = FillLabel;
                    }
                    else if (choices[Cursor] == FrontChoice.Walk)
                    {
                        Ps2Art.SpeedWalk = !Ps2Art.SpeedWalk;
                        options[Cursor] = WalkLabel;
                    }
                    else if (choices[Cursor] == FrontChoice.Music)
                    {
                        Ps2Art.NextMusic();                         // (the title's music changes over at once)
                        options[Cursor] = MusicLabel;
                    }
                    else if (choices[Cursor] == FrontChoice.Explore)
                    {
                        Ps2Art.Explore = !Ps2Art.Explore;
                        options[Cursor] = ExploreLabel;
                    }
                    else if (choices[Cursor] == FrontChoice.Fps)
                    {
                        Ps2Art.ShowFps = !Ps2Art.ShowFps;
                        options[Cursor] = FpsLabel;
                    }
                    else Choice = choices[Cursor];
                }
                return;
            }
            if (Kind == FrontKind.Intro && (pressed & (Buttons.B | Buttons.Start)) != 0) at = pages.Count;
            else if ((pressed & (Buttons.A | Buttons.Start)) != 0) at++;
            else return;
            if (at >= pages.Count) Choice = Kind == FrontKind.Intro ? FrontChoice.NewGame : FrontChoice.ToTitle;
        }

        internal static string GraphicsLabel => "GRAPHICS " + Ps2Art.GraphicsName;

        internal static string ThreeDLabel => Ps2Art.ThreeD ? "3D ON" : "3D OFF";

        internal static string FillLabel => Ps2Art.FillScreen ? "SCREEN FILL" : "SCREEN FIT";

        internal static string WalkLabel => Ps2Art.SpeedWalk ? "WALK FAST" : "WALK NORMAL";

        internal static string ExploreLabel => Ps2Art.Explore ? "BATTLES OFF" : "BATTLES ON";

        internal static string FpsLabel => Ps2Art.ShowFps ? "FPS ON" : "FPS OFF";

        internal static string MusicLabel => "MUSIC " + Ps2Art.MusicName;

        internal static string SmoothLabel => Ps2Art.Tweening ? "SMOOTH ANIM ON" : "SMOOTH ANIM OFF";

        void Add(string label, FrontChoice choice)
        {
            options.Add(label);
            choices.Add(choice);
        }

        /// <summary>A script line, at most three lines to a page.</summary>
        void AddScript(int script, string pictureKey, string leader, int fade = 0)
        {
            int first = pages.Count;
            AddPages(script, pictureKey, leader);
            if (pages.Count == first || fade == 0) return;
            // a build-up on the script's first page; a dissolve on its last
            int i = fade > 0 ? first : pages.Count - 1;
            var p = pages[i];
            p.fade = fade;
            pages[i] = p;
        }

        void AddPages(int script, string pictureKey, string leader)
        {
            string raw = Ps2Text.Raw(script);
            if (raw == null) return;
            raw = raw.Replace("{char}", leader).Replace("\\n", "\n");
            foreach (var screen in raw.Split(new[] { "\\p" }, StringSplitOptions.None))
            {
                var lines = new List<string>();
                foreach (var line in screen.Split('\n'))
                    if (line.Trim().Length > 0) lines.Add(line.Trim());
                for (int i = 0; i < lines.Count; i += 3)
                    pages.Add(new Page { text = string.Join("\n", lines.GetRange(i, Math.Min(3, lines.Count - i))), picture = pictureKey });
            }
        }
    }
}
