// Ps2TestScene.cs - a throwaway debug view for the C# engine (Core/).
//
// Add this component to any GameObject in an empty scene and press Play.
// It runs the game at 60 frames a second through Ps2Session and draws the
// maps and actors with the art (G shows the collision tiles instead).
//
//   Arrows / WASD   walk            Z / Space   A (talk, close a message)
//   X               B               C / Enter   menu
//   Up / Down       choose YES or NO when asked (A confirms, B = NO)
//   P               pause           N           one frame while paused
//   F (hold)        fast forward x4
//   R               new game          G           art / collision tiles
//   L               load the newest Data Memory save
//
// Battles use the battle menu: Up / Down to choose, Z / Space to confirm,
// X to go back. Buildings (shops, hospital, Rolf's house...) work the same way.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace PhantasyStar2
{
    public sealed class Ps2TestScene : MonoBehaviour
    {
        public uint seed = 0x2A6D365A;
        bool choiceYes = true;                // the highlighted answer
        /// <summary>Draw the collision tiles and boxes instead of the art (G toggles).</summary>
        public bool showTiles;
        /// <summary>When set, read instead of the keyboard (used by the editor play check).</summary>
        public Func<Buttons> scriptedInput;
        public Ps2Session Session => game;
        public string Overlay => overlay;
        public int PendingMessages => messages.Count;
        /// <summary>For checks: the message on show, or null.</summary>
        public string MessageNow => messages.Count > 0 ? messages.Peek() : null;
        /// <summary>The YES/NO window is showing (the question's last message stays above it).</summary>
        public bool Choosing => game != null && game.WaitingForAnswer && messages.Count <= 1;

        /// <summary>The battle in progress, or null.</summary>
        public Ps2BattleMenu Battle => battle;
        Ps2BattleMenu battle;
        bool startingBattle;                  // its messages belong to the battle menu
        /// <summary>The building screen showing, or null.</summary>
        public Ps2SceneMenu SceneMenu => sceneMenu;
        Ps2SceneMenu sceneMenu;
        bool startingScene, sceneFromCutscene;
        IPs2SaveSlots saves;
        /// <summary>The map menu, while open.</summary>
        public Ps2MapMenu MapMenu => mapMenu;
        Ps2MapMenu mapMenu;
        bool startingMenu;
        /// <summary>The title, narration, ending or game over screen, while showing.</summary>
        public Ps2FrontEnd Front => front;
        Ps2FrontEnd front;
        /// <summary>Naming the hero at the start of a new game, or null.</summary>
        public Ps2NameMenu Naming => naming;
        Ps2NameMenu naming;

        const int W = 320, H = 224;           // the Mega Drive screen
        const double FrameTime = 1.0 / 60.0;

        Ps2Session game;
        Texture2D screen;
        Color32[] pixels = new Color32[W * H];
        int[] tiles;                          // ps2_get_tile_flags per 16x16 tile
        int tilesW, tilesH, mapW, mapH, tileMap = -1;

        readonly Queue<string> messages = new Queue<string>();
        readonly List<string> log = new List<string>();
        string overlay;                       // scene or game over: waits for A
        Buttons prevHeld;
        double acc;

        // Smooth 3D movement: the game moves everyone in 1/60 s steps, but the screen draws at its
        // own rate (often 90 or 120 a second, and unevenly in 3D), so a picture could show 0, 1 or 2
        // steps and the models hopped. The 3D view puts each figure, and the camera, between where
        // it was a step ago and where it is now, by how far the clock is into the next step.
        readonly Vector2[] placeWas = new Vector2[Ps2Session.ActorSlots];
        readonly bool[] placeKept = new bool[Ps2Session.ActorSlots];
        Vector2 cameraWas; bool cameraKept;
        float smoothK = 1f;

        void KeepPlaces()
        {
            for (int s = 0; s < Ps2Session.ActorSlots; s++)
            {
                placeKept[s] = game.GetActor(s, out var a);
                if (placeKept[s]) placeWas[s] = new Vector2(a.x, a.y);
            }
            Ps2.ps2_get_camera(game.Game, out int cx, out int cy, out _, out _);
            cameraWas = new Vector2(cx, cy); cameraKept = true;
        }

        /// <summary>Where slot's figure is drawn in 3D: between its last two places (not after a jump).</summary>
        Vector2 Smooth(int slot, float x, float y)
        {
            if (slot < 0 || slot >= placeKept.Length || !placeKept[slot]) return new Vector2(x, y);
            var was = placeWas[slot];
            if (Mathf.Abs(x - was.x) > 24 || Mathf.Abs(y - was.y) > 24) return new Vector2(x, y);
            return Vector2.Lerp(was, new Vector2(x, y), smoothK);
        }
        bool paused, stepOnce;
        long frames;
        FrameFlags lastFlags;
        int lastSound = -1;
        GUIStyle style, boxStyle, tagStyle;

        // the game's own letters, smoothed (ps2cs/tools/gen_font.py); null falls back to Unity's font
        static Font gameFont;
        static Font GameFont => gameFont != null ? gameFont : (gameFont = Resources.Load<Font>("Ps2Text/ps2font"));

        void Start()
        {
            if (Ps2.ps2_api_version() < 2)
                Debug.LogError("ps2 plugin is too old: rebuild it from this source tree");
            screen = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Ps2.ps2_gen2_field = Ps2Gen2Fields.Provider;      // the Gen 2 mode plays some maps on gen2's own
            // (a phone runs Unity at 30 frames a second unless asked: the screen's own rate, 60 at least)
            Application.targetFrameRate = Mathf.Max(60, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            NewGame();
            ShowTitle();
            // for checking a build (not in the original): -ps2gen2 0|1, -ps2fill 0|1, -ps2touch (the touch controls), -ps2zoom Z, -ps2play MAP Y X
            // starts on that map (decimal), -ps2walk DIR SECONDS holds a direction, -ps2shot FILE SECONDS saves the screen then quits,
            // -ps2tap "SECONDS:LINE;..." points at menu lines (Taps), -ps2fight FORMATION starts a fight
            // -ps2load FILE plays on from a save image (e.g. ps2cs/story.ps1 -Checkpoints writes one for each map)
            var a = Application.isEditor ? new string[0] : Environment.GetCommandLineArgs();   // (the editor's checks have their own)
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == "-ps2gen2" && i + 1 < a.Length) Ps2Art.Gen2 = a[i + 1] == "1";
                if (a[i] == "-ps2explore" && i + 1 < a.Length) Ps2Art.Explore = a[i + 1] == "1";
                if (a[i] == "-ps2fps" && i + 1 < a.Length) Ps2Art.ShowFps = a[i + 1] == "1";
                if (a[i] == "-ps2music" && i + 1 < a.Length) Ps2Art.Music = int.Parse(a[i + 1]);   // 0 remix, 1 original, 2 Gen 2
                if (a[i] == "-ps23d" && i + 1 < a.Length) Ps2Art.ThreeD = a[i + 1] == "1";   // the 3D mode (with -ps2gen2 for its graphics)
                if (a[i] == "-ps2touch") Ps2TouchPad.Show();
                if (a[i] == "-ps2noceiling") Ps2World3D.TestNoCeiling = true;
                if (a[i] == "-ps2edgestop" && i + 1 < a.Length) Ps2World3D.EdgeStop = a[i + 1] != "0";   // (0: the 3D view runs past the map's edges)
                if (a[i] == "-ps2gen2water" && i + 1 < a.Length) Ps2World3D.Gen2WaterMoves = a[i + 1] != "0";   // (0: gen2's water still in 3D)
                if (a[i] == "-ps2gallery" && i + 1 < a.Length) new GameObject("gallery").AddComponent<Ps2ModelGallery>().folder = a[i + 1];
                if (a[i] == "-ps2fill" && i + 1 < a.Length) Ps2Art.FillScreen = a[i + 1] == "1";
                if (a[i] == "-ps2zoom" && i + 1 < a.Length) Zoom = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
            }
            if (a.Length > 1 && front != null && front.Kind == FrontKind.Title) ShowTitle();   // (its option lines as the arguments set them)
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == "-ps2play" && i + 3 < a.Length)
                {
                    PlayMap(int.Parse(a[i + 1]), int.Parse(a[i + 2]), int.Parse(a[i + 3]));
                    int n = Array.IndexOf(a, "-ps2party");      // -ps2party N: the first N characters (1-4)
                    if (n >= 0 && n + 1 < a.Length && Array.IndexOf(a, "-ps2fight") < 0)
                    {
                        var ids = a[n + 1].Split(',');                  // or -ps2party 4,5,6,7: those characters
                        int count = ids.Length > 1 ? Mathf.Min(ids.Length, 4) : Mathf.Clamp(int.Parse(a[n + 1]), 1, 4);
                        for (int c = 0; c < count; c++) game.Game.party[c] = (byte)(ids.Length > 1 ? int.Parse(ids[c]) : c);
                        game.Game.party_count_m1 = (byte)(count - 1);
                        game.BeginMap(); Ps2Art.MapLoaded();
                    }
                }
                if (a[i] == "-ps2g2town" && i + 1 < a.Length) Ps2World3D.Gen2Town3D = a[i + 1] != "0";
                if (a[i] == "-ps2g2turn" && i + 1 < a.Length) Ps2World3D.Gen2TownTurn = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2g2fit" && i + 1 < a.Length) Ps2World3D.Gen2TownFit = a[i + 1] != "0";
                if (a[i] == "-ps2g2grow" && i + 1 < a.Length) Ps2World3D.Gen2TownGrow = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2guardyaw" && i + 1 < a.Length) Ps2Battle3D.TestGuardYaw = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2heroclip" && i + 1 < a.Length)
                {
                    Ps2Battle3D.TestClip = a[i + 1];
                    if (i + 2 < a.Length && float.TryParse(a[i + 2], out float at)) Ps2Battle3D.TestTime = at;
                }
                if (a[i] == "-ps2mapsize" && i + 1 < a.Length) Ps2World3D.MapHeroSize = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2origmatch" && i + 1 < a.Length) Ps2World3D.OrigMatch = a[i + 1] != "0";
                if (a[i] == "-ps2origlight" && i + 1 < a.Length) Ps2World3D.OrigLight = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2origstrength" && i + 1 < a.Length) Ps2World3D.OrigStrength = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2maptall" && i + 1 < a.Length) Ps2World3D.MapTall = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2mapthin" && i + 1 < a.Length) Ps2World3D.MapThin = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2leaftint" && i + 1 < a.Length) Ps2World3D.PixelLeafTint = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2pinewidth" && i + 1 < a.Length) Ps2World3D.PineWidth = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2blockwalls" && i + 1 < a.Length) Ps2World3D.BlockWallsOn = a[i + 1] != "0";
                if (a[i] == "-ps2hole" && i + 1 < a.Length) Ps2World3D.HoleSize = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2lightsnow" && i + 1 < a.Length) Ps2World3D.LightSnow = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2snowlie" && i + 1 < a.Length) Ps2World3D.SnowLie = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2snowground" && i + 1 < a.Length) Ps2World3D.SnowLieGround = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2snowbuild" && i + 1 < a.Length) Ps2World3D.SnowBuild = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2peoplesnow" && i + 1 < a.Length) Ps2World3D.PeopleSnowBuild = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2signx" && i + 1 < a.Length) Ps2World3D.SignShiftX = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2signy" && i + 1 < a.Length) Ps2World3D.SignShiftY = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2signup" && i + 1 < a.Length) Ps2World3D.SignUp = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2signlean" && i + 1 < a.Length) Ps2World3D.SignLean = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2snowkicks" && i + 1 < a.Length) Ps2World3D.SnowKicks = a[i + 1] != "0";
                if (a[i] == "-ps2tripodez" && i + 1 < a.Length) Ps2World3D.TripoDezolis = a[i + 1] != "0";
                if (a[i] == "-ps2domesprite" && i + 1 < a.Length) Ps2World3D.DomeSprite = a[i + 1] != "0";
                if (a[i] == "-ps2spriteturn" && i + 1 < a.Length) Ps2World3D.SpriteDomeTurn = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2spritedepth" && i + 1 < a.Length) Ps2World3D.SpriteDomeDepth = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2spritetall" && i + 1 < a.Length) Ps2World3D.SpriteDomeTall = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2spritewidth" && i + 1 < a.Length) Ps2World3D.SpriteDomeWidth = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2dometurn" && i + 1 < a.Length) Ps2World3D.DomeTurn = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2follow" && i + 1 < a.Length) Ps2Battle3D.FollowOn = a[i + 1] != "0";
                if (a[i] == "-ps2followfill" && i + 1 < a.Length) Ps2Battle3D.FollowFill = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2followmost" && i + 1 < a.Length) Ps2Battle3D.FollowMost = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2g2heroes" && i + 1 < a.Length) Ps2ColourMatch.Heroes = a[i + 1] != "0";
                if (a[i] == "-ps2g2match" && i + 1 < a.Length) Ps2ColourMatch.On = a[i + 1] != "0";
                if (a[i] == "-ps2g2light" && i + 1 < a.Length) Ps2ColourMatch.Light = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2g2strength" && i + 1 < a.Length) Ps2ColourMatch.Strength = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2domegrow" && i + 1 < a.Length) Ps2World3D.SpriteDomeGrow = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2domewidth" && i + 1 < a.Length) Ps2World3D.TripoDomeWidth = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2tpinewidth" && i + 1 < a.Length) Ps2World3D.TripoPineWidth = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2pitch" && i + 1 < a.Length) Ps2World3D.Pitch = Ps2World3D.BasePitch = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2g2townpitch" && i + 1 < a.Length) Ps2World3D.Gen2TownPitch = float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (a[i] == "-ps2heroraise" && i + 1 < a.Length) Ps2Battle3D.TestRaise = float.Parse(a[i + 1]);
                if (a[i] == "-ps2load" && i + 1 < a.Length) { demo = false; LoadImage(System.IO.File.ReadAllBytes(a[i + 1]), a[i + 1]); front = null; naming = null; }
                if (a[i] == "-ps2shot" && i + 2 < a.Length) StartCoroutine(ShotAndQuit(a[i + 1], float.Parse(a[i + 2])));
                if (a[i] == "-ps2tap" && i + 1 < a.Length) StartCoroutine(Taps(a[i + 1]));
                if (a[i] == "-ps2script" && i + 1 < a.Length) StartCoroutine(Script(a[i + 1]));
                if (a[i] == "-ps2bench") StartCoroutine(Benchmark(true));      // the benchmark, then quit (its lines in the log)
                if (a[i] == "-ps2fight" && i + 1 < a.Length)
                {   // a fight with that formation (decimal), Rolf and Nei, on the map started (-ps2play) or the first
                    if (front != null || demo) PlayMap(game.Game.map, game.Game.map_y, game.Game.map_x);
                    var g = game.Game;
                    g.party[0] = Ids.CHAR_ROLF; g.party[1] = Ids.CHAR_NEI; g.party_count_m1 = 1;
                    int n = Array.IndexOf(a, "-ps2party");      // -ps2party N: the first N characters (1-4)
                    if (n >= 0 && n + 1 < a.Length)
                    {
                        int count = Mathf.Clamp(int.Parse(a[n + 1]), 1, 4);
                        int from = Array.IndexOf(a, "-ps2partyfrom");       // -ps2partyfrom K: starting with character K (0-7)
                        from = from >= 0 && from + 1 < a.Length ? Mathf.Clamp(int.Parse(a[from + 1]), 0, 8 - count) : 0;
                        for (int c = 0; c < count; c++) g.party[c] = (byte)(c + from);
                        g.party_count_m1 = (byte)(count - 1);
                    }
                    g.battle.formation = (ushort)int.Parse(a[i + 1]);
                    g.game_mode = (byte)GameMode.Battle;
                }
                if (a[i] == "-ps2walk" && i + 2 < a.Length)
                {   // holds a direction (up, down, left, right) for that many seconds from the start
                    var dir = (Buttons)Enum.Parse(typeof(Buttons), a[i + 1], true);
                    float until = Time.unscaledTime + float.Parse(a[i + 2], System.Globalization.CultureInfo.InvariantCulture);
                    scriptedInput = () => Time.unscaledTime < until ? dir : Buttons.None;
                }
                if (a[i] == "-ps2keys" && i + 1 < a.Length)
                {   // presses buttons in turn from 5 seconds on, one every 0.4 s (held 0.2 s): "start.down.a"
                    var keys = Array.ConvertAll(a[i + 1].Split('.'), k => (Buttons)Enum.Parse(typeof(Buttons), k, true));
                    float t0 = Time.unscaledTime + 5;
                    scriptedInput = () =>
                    {
                        float t = Time.unscaledTime - t0;
                        int k = (int)Math.Floor(t / 0.4f);
                        return t >= 0 && k < keys.Length && t - k * 0.4f < 0.2f ? keys[k] : Buttons.None;
                    };
                }
            }
        }

        /// <summary>-ps2tap "SECONDS:WHAT;...": points at the screen at those times (from the start):
        /// WHAT a number is that line of the menu being chosen from, "c" the middle of the screen, "m" the message page, "X,Y" a point.</summary>
        System.Collections.IEnumerator Taps(string list)
        {
            float t0 = Time.unscaledTime;
            foreach (var tap in list.Split(';'))
            {
                var p = tap.Split(':');
                float at = t0 + float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
                while (Time.unscaledTime < at) yield return null;
                Vector2 where = new Vector2(Screen.width / 2f, Screen.height / 2f);
                if (p[1].Contains(","))                      // "X,Y": that point (screen pixels, top left origin)
                    where = new Vector2(float.Parse(p[1].Split(',')[0]), float.Parse(p[1].Split(',')[1]));
                else if (p[1] == "m") { if (messageRects.Count > 0) where = messageRects[messageRects.Count - 1].center; }
                else if (p[1] != "c")
                    foreach (var (lines, chosen) in MenuLinesShown)
                        if (chosen >= 0 && int.Parse(p[1]) < lines.Count) where = lines[int.Parse(p[1])].center;
                Log($"tap {p[1]} at {where}: " + (PointAt(where) ? "pressed" : "nothing there"));
            }
        }

        // ---- a test script (-ps2script FILE; not in the original) ----------------------------
        // One step a line, played from the start (# starts a comment):
        //   wait S            press K[+K..] [N]      hold K S        tap LINE|c|m|X,Y
        //   until COND S      mash K COND S (K pressed again and again until COND)
        //   holduntil K COND S (K held until COND)   shot NAME (a picture by the script)
        //   state             log TEXT               quit
        // COND: free (walking on a map), battle, nobattle, title (the title or its menu), naming,
        // scene, mapmenu, message (a page to read), choosing, map:N / notmap:N (on map N, decimal, or
        // not). Each step's result goes to the log.
        Buttons scriptHeld;

        System.Collections.IEnumerator Script(string file)
        {
            string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file));
            var lines = System.IO.File.ReadAllLines(file);
            scriptedInput = () => scriptHeld;
            yield return null;
            foreach (var raw in lines)
            {
                var line = raw.Split('#')[0].Trim();
                if (line.Length == 0) continue;
                var w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                float F(int k) => float.Parse(w[k], System.Globalization.CultureInfo.InvariantCulture);
                Buttons K(string k) { var b = Buttons.None; foreach (var p in k.Split('+')) b |= (Buttons)Enum.Parse(typeof(Buttons), p, true); return b; }
                switch (w[0])
                {
                    case "wait": yield return ScriptWait(F(1)); break;
                    case "load": demo = false; LoadImage(System.IO.File.ReadAllBytes(w[1]), w[1]); front = null; naming = null; break;   // load FILE: plays on from a save image
                    case "press":
                        for (int n = w.Length > 2 ? int.Parse(w[2]) : 1; n > 0; n--)
                        {
                            scriptHeld = K(w[1]); yield return new WaitForSecondsRealtime(0.12f);
                            scriptHeld = Buttons.None; yield return new WaitForSecondsRealtime(0.15f);
                        }
                        break;
                    case "hold": scriptHeld = K(w[1]); yield return ScriptWait(F(2)); scriptHeld = Buttons.None; break;
                    case "tap": yield return TapOnce(w[1]); break;
                    case "until":
                    case "mash":
                    case "holduntil":
                    {
                        bool mash = w[0] == "mash", hold = w[0] == "holduntil";
                        int c = w[0] == "until" ? 1 : 2;
                        float end = Time.unscaledTime + F(c + 1);
                        var key = c == 2 ? K(w[1]) : Buttons.None;
                        while (!ScriptCond(w[c]) && Time.unscaledTime < end)
                        {
                            if (hold) { scriptHeld = key; yield return null; }
                            else if (mash && w[c] == "free" && ScriptFree) yield return null;   // free: only wait the second out
                            else if (mash)
                            {
                                scriptHeld = key; yield return new WaitForSecondsRealtime(0.12f);
                                scriptHeld = Buttons.None; yield return new WaitForSecondsRealtime(0.15f);
                            }
                            else yield return null;
                        }
                        scriptHeld = Buttons.None;
                        Log($"script: {line}: " + (ScriptCond(w[c]) ? "ok" : "TIMED OUT") + " - " + ScriptState());
                        break;
                    }
                    case "shot":
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, w[1]));
                        yield return null; yield return null;
                        Log($"script: shot {w[1]} - " + ScriptState());
                        break;
                    case "walkshot":                                 // walkshot DIR SECONDS FILE: a picture while still walking
                        scriptHeld = K(w[1]); yield return new WaitForSecondsRealtime(F(2));
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, w[3]));
                        yield return null; yield return null; scriptHeld = Buttons.None;
                        Log($"script: shot {w[3]} - " + ScriptState());
                        break;
                    case "record":                                   // record DIR | record off: every frame a JPG there, 30 a second
                        recordTo = w[1] == "off" ? null : System.IO.Path.Combine(dir, w[1]);
                        Time.captureFramerate = recordTo == null ? 0 : 30; Ps2Art.Recording = recordTo != null;
                        if (recordTo != null) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = 30; }
                        if (recordTo != null) { System.IO.Directory.CreateDirectory(recordTo); StartCoroutine(Record()); }
                        break;
                    case "state": Log("script: state - " + ScriptState()); break;
                    case "automap": AutomapKey(); break;            // automap: the M key (the automap opened or closed)
                    case "camera":                                   // camera YAW PANX PANY: the 3D view turned and dragged (checking it)
                        if (world3D != null) { world3D.ResetView(); world3D.Yaw = F(1); world3D.PanBy(new Vector2(F(2), F(3))); }
                        break;
                    case "layout":                                   // layout FILE: the map's blocks (width, height, then back and front layers in hex)
                    {
                        var g = game.Game;
                        int across = g.camera_max_x >> 5, down = g.camera_max_y >> 5;
                        var sb = new System.Text.StringBuilder($"{g.map} {across} {down}\n");
                        foreach (var lay in new[] { g.layout_bg, g.layout_fg })
                            for (int y = 0; y < down; y++)
                            {
                                for (int x = 0; x < across; x++) sb.Append(lay[y * across + x].ToString("X2")).Append(' ');
                                sb.Append('\n');
                            }
                        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, w[1]), sb.ToString());
                        break;
                    }
                    case "log": Log("script: " + line.Substring(4)); break;
                    case "quit": yield return new WaitForSecondsRealtime(1f); Application.Quit(); yield break;
                    default: Log("script: not understood: " + line); break;
                }
            }
        }

        string recordTo; int recordFrame;

        /// <summary>A script wait: while recording, in game time (each frame 1/30 s then), so a 2D and a
        /// 3D run of one script get the same keys on the same frames however fast each draws.</summary>
        object ScriptWait(float s) => recordTo != null ? (object)new WaitForSeconds(s) : new WaitForSecondsRealtime(s);

        System.Collections.IEnumerator Record()
        {
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            string to = recordTo;
            while (recordTo == to)
            {
                yield return new WaitForEndOfFrame();
                tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(to, (recordFrame++).ToString("D5") + ".jpg"), tex.EncodeToJPG(92));
            }
            Destroy(tex);
        }

        System.Collections.IEnumerator TapOnce(string what)
        {
            yield return null;
            Vector2 where = new Vector2(Screen.width / 2f, Screen.height / 2f);
            if (what.Contains(","))
                where = new Vector2(float.Parse(what.Split(',')[0]), float.Parse(what.Split(',')[1]));
            else if (what == "m") { if (messageRects.Count > 0) where = messageRects[messageRects.Count - 1].center; }
            else if (what != "c")
                foreach (var (lines, chosen) in MenuLinesShown)
                    if (chosen >= 0 && int.Parse(what) < lines.Count) where = lines[int.Parse(what)].center;
            Log($"script: tap {what} at {where}: " + (PointAt(where) ? "pressed" : "nothing there"));
            yield return new WaitForSecondsRealtime(0.5f);
        }

        bool ScriptFree => front == null && naming == null && battle == null && sceneMenu == null && mapMenu == null && automap == null &&
                           !demo && messages.Count == 0 && overlay == null && game.Mode == GameMode.Map &&
                           game.Game.cutscene_flag == 0 && !game.Game.interaction_pending;
        float scriptFreeSince = -1;

        /// <summary>Free to walk, and for a second now (not a pause between a cutscene's steps).</summary>
        bool ScriptFreeAWhile()
        {
            if (!ScriptFree) { scriptFreeSince = -1; return false; }
            if (scriptFreeSince < 0) scriptFreeSince = Time.unscaledTime;
            return Time.unscaledTime - scriptFreeSince >= 1f;
        }

        bool ScriptCond(string c)
        {
            switch (c)
            {
                case "free": return ScriptFreeAWhile();
                case "battle": return battle != null;
                case "nobattle": return battle == null;
                case "title": return front != null && front.Kind == FrontKind.Title;
                case "naming": return naming != null;
                case "scene": return sceneMenu != null;
                case "mapmenu": return mapMenu != null;
                case "automap": return automap != null;
                case "message": return messages.Count > 0 || overlay != null || sceneMenu?.Message != null || battle?.Message != null;
                case "choosing": return Choosing || (sceneMenu != null && sceneMenu.Choosing) || (mapMenu != null && mapMenu.Choosing) ||
                                        (battle != null && (battle.Options.Count > 0 || battle.ChoosingInBox));
                default:
                    if (c.StartsWith("map:") || c.StartsWith("notmap:"))
                    {   // on that map (decimal) / not on it
                        Ps2.ps2_get_position(game.Game, out int map, out _, out _);
                        return (map == int.Parse(c.Substring(c.IndexOf(':') + 1))) == c.StartsWith("map:");
                    }
                    Log("script: unknown condition " + c); return true;
            }
        }

        static string Short(string t)
        {
            if (t == null) return "-";
            t = t.Replace("\n", " / ");
            return t.Length > 70 ? t.Substring(0, 70) + "..." : t;
        }

        string ScriptState()
        {
            var g = game.Game;
            Ps2.ps2_get_position(g, out int map, out int my, out int mx);
            string what =
                naming != null ? $"naming '{naming.Title}' msg {Short(naming.Message)}" :
                front != null ? $"front {front.Kind}{(front.Waiting ? " waiting" : "")} [{string.Join("|", front.Options)}] at {front.Cursor} msg {Short(front.Message)}" :
                battle != null ? $"battle '{battle.Title}' [{string.Join("|", battle.Options)}] at {battle.Cursor} box {battle.ChoosingInBox} msg {Short(battle.Message)}" :
                sceneMenu != null ? $"scene {sceneMenu.Scene} pic {sceneMenu.Picture} '{sceneMenu.Title}' [{string.Join("|", sceneMenu.Options)}] msg {Short(sceneMenu.Message)}" :
                mapMenu != null ? $"mapmenu '{mapMenu.Title}' [{string.Join("|", mapMenu.Options)}] msg {Short(mapMenu.Message)}" :
                demo ? "demo" :
                overlay != null ? $"overlay {Short(overlay)}" :
                messages.Count > 0 ? $"message {Short(messages.Peek())}" + (Choosing ? " (choosing)" : "") : "free";
            var party = new StringBuilder();
            for (int i = 0; i < Ps2.ps2_get_party_count(g); i++)
            {
                var ch = game.GetChar(Ps2.ps2_get_party_member(g, i));
                party.Append($"{ch.Name} L{ch.level} {ch.hp}/{ch.maxHp} ");
            }
            return $"mode {game.Mode} map {map} ({my:X},{mx:X}) {what} | {party}meseta {Ps2.ps2_get_money(g)} gen2 {Ps2Art.Gen2}";
        }

        System.Collections.IEnumerator ShotAndQuit(string file, float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            ScreenCapture.CaptureScreenshot(file);
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        void ShowTitle() { front = Ps2FrontEnd.Title(((FileSaves)saves).Newest() >= 0); PlayMusic(Ids.MUSIC_PHANTASY); }

        // ---- music --------------------------------------------------------------------------
        // The tracks are Ps2Music/music_XX (XX = the game's music number), cut from Luke Jansen's
        // "Phantasy Star II - Compilation Remix" by ps2cs/tools/gen_music.py; without them
        // the game is silent. What plays when is the original's: the map's own track
        // (sent by the engine), $92 for a fight and $93 for a boss (GameMode_Battle), $94 once it
        // is won, the scene's track (SceneMusicPtrs), $95 for game over, $81 for the title, $8F
        // for the dream, $93 then $97 for the ending. The remix has no Bracky News (the shops):
        // Step Up plays instead.

        AudioSource music;
        int musicNow = -1;
        /// <summary>For checks: the music number playing, or -1.</summary>
        public int MusicPlaying => music != null && music.isPlaying ? musicNow : -1;

        static readonly int[] sceneMusic =
        {
            0x8D, 0x8D, 0x8B, 0x8C, 0x8B, 0x8C, 0x8C, 0x8B, 0x8E, 0x8B, 0x8E, 0x8E, 0x8B, 0x8B, 0x8E, 0x8B, 0x88, 0x8F, 0x90,
        };

        // The MUSIC option (not in the original; Ps2Art.Music) picks the set: the remix, the original's
        // Mega Drive music (Ps2MusicMd: ps2cs/tools/gen_music_md.py) or generation:2's (Ps2MusicG2:
        // ps2cs/tools/gen_music_gen2.py). A track the set lacks plays from the remix; switching the
        // option starts the track that is on over in the new set.
        int musicSet = -1;

        static readonly string[] musicFolders = { "Ps2Music", "Ps2MusicMd", "Ps2MusicG2" };

        void PlayMusic(int id)
        {
            if (id == Ids.MUSIC_BRACKY_NEWS && Ps2Art.Music == 0) id = Ids.MUSIC_STEP_UP;   // (the remix has no Bracky News)
            if (id == musicNow && musicSet == Ps2Art.Music) return;
            musicSet = Ps2Art.Music;
            if (music == null)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.loop = true;
                music.volume = 0.6f;
                if (FindObjectOfType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            }
            var clip = Resources.Load<AudioClip>($"{musicFolders[musicSet]}/music_{id:X2}");
            if (clip == null && musicSet != 0)
                clip = Resources.Load<AudioClip>($"Ps2Music/music_{(id == Ids.MUSIC_BRACKY_NEWS ? Ids.MUSIC_STEP_UP : id):X2}");
            if (music.clip != null && music.clip != clip) Resources.UnloadAsset(music.clip);
            musicNow = id;
            (int, int) lp = default;
            if (clip != null && musicSet == 1) MusicLoops().TryGetValue(id, out lp);
            (loopStart, loopEnd) = lp;
            if (clip == null) { music.Stop(); return; }
            music.clip = clip;
            music.Play();
        }

        void StopMusic() { if (music != null) music.Stop(); musicNow = -1; }

        // the original's tracks are rendered a little past their loop (Ps2MusicMd/loops.txt, in samples):
        // at the loop's end the music jumps back by the loop's length, so it runs on without a seam
        int loopStart, loopEnd;
        Dictionary<int, (int, int)> musicLoops;

        Dictionary<int, (int, int)> MusicLoops()
        {
            if (musicLoops != null) return musicLoops;
            musicLoops = new Dictionary<int, (int, int)>();
            var txt = Resources.Load<TextAsset>("Ps2MusicMd/loops");
            if (txt != null)
                foreach (var line in txt.text.Split((char)10))
                {
                    var p = line.Trim().Split(' ');
                    if (p.Length == 3) musicLoops[Convert.ToInt32(p[0], 16)] = (int.Parse(p[1]), int.Parse(p[2]));
                }
            return musicLoops;
        }

        /// <summary>The MUSIC option switched: the track that is on, from the new set.</summary>
        void MusicSetCheck()
        {
            if (music != null && loopEnd > loopStart && music.isPlaying && music.timeSamples >= loopEnd)
                music.timeSamples -= loopEnd - loopStart;
            if (musicNow >= 0 && musicSet != Ps2Art.Music && music != null && music.isPlaying) PlayMusic(musicNow);
        }

        // ---- sound effects (generation:2's samples, Resources/Ps2Sfx: gen_gen2_sfx.py) ------------
        // The original's sounds ($A0-$D6) play the sample sfx.txt pairs with each. In the Gen 2 mode a
        // battle plays what gen2's own animations play, on the step gen2 plays it (gen2 puts the
        // sample in the animation's steps: gen_gen2_enemies.py), timed as the pictures are.
        AudioSource sfx;
        readonly Dictionary<int, AudioClip> samples = new Dictionary<int, AudioClip>();
        Dictionary<int, int> sfxSample;

        void PlaySample(int n)
        {
            if (demo || n < 0) return;
            if (!samples.TryGetValue(n, out var clip)) samples[n] = clip = Resources.Load<AudioClip>($"Ps2Sfx/g2_{n:D3}");
            if (clip == null) return;
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.volume = 0.8f;
                if (FindObjectOfType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            }
            sfx.PlayOneShot(clip);
        }

        // With MUSIC ORIGINAL the sounds are the original's too: Ps2SfxMd/sfx_XX (XX = the sound's
        // number, $A0-$D6), rendered from the Mega Drive sound driver by ps2cs/tools/gen_sfx_md.py.
        readonly Dictionary<int, AudioClip> mdSfx = new Dictionary<int, AudioClip>();

        void PlaySfx(int id)
        {
            if (Ps2Art.Music == 1 && !demo)
            {
                if (!mdSfx.TryGetValue(id, out var md)) mdSfx[id] = md = Resources.Load<AudioClip>($"Ps2SfxMd/sfx_{id:X2}");
                if (md != null)
                {
                    if (sfx == null)
                    {
                        sfx = gameObject.AddComponent<AudioSource>();
                        sfx.volume = 0.8f;
                        if (FindObjectOfType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
                    }
                    sfx.PlayOneShot(md);
                    return;
                }
            }
            if (sfxSample == null)
            {
                sfxSample = new Dictionary<int, int>();
                var txt = Resources.Load<TextAsset>("Ps2Sfx/sfx");
                if (txt != null)
                    foreach (var line in txt.text.Split((char)10))
                    {
                        var p = line.Trim().Split(' ');
                        if (p.Length == 2) sfxSample[Convert.ToInt32(p[0], 16)] = int.Parse(p[1]);
                    }
            }
            if (sfxSample.TryGetValue(id, out int n)) PlaySample(n);
        }

        // a battle's sounds come with its pictures: the action's sound as its page comes up (in the
        // Gen 2 mode, gen2's own as its animations go), the party's hurt and the enemies' end where
        // the hit lands (the engine works the round out at once, so the ones it signals then are
        // left to these)
        int sfxShot = -1, sfxT;
        bool sfxHit;
        readonly List<int> due = new List<int>();

        void BattleSounds(int t)
        {
            var shot = battle.Shot;
            bool fresh = battle.ShotNumber != sfxShot;
            if (fresh) { sfxShot = battle.ShotNumber; sfxHit = false; sfxT = -1; }
            if (shot == null) return;
            if (shot.hasAction && (fresh || t > sfxT))
            {
                // the Gen 2 mode: gen2's sounds for the actor's animation and the technique's effect,
                // when gen2 draws them and they have any; else the original's sound, at the start
                bool gen2 = false;
                int actor = battleView.Actor, from = fresh ? -1 : sfxT;
                due.Clear();
                if (Ps2Art.Gen2 && Ps2Art.Music != 1 && actor >= 0 && battleView.ActorEnd > 0)   // (MUSIC ORIGINAL: the original's sounds)
                {
                    var all = new List<int>();
                    if (actor >= 8)
                    {
                        int id = Ps2BattleView.EnemyIdOf(game.Game, actor - 8), kind = battleView.ActorTechnique ? 2 : 1;
                        if (Ps2Gen2Battle.Has(id))
                        {
                            Ps2Gen2Battle.EnemySounds(id, kind, -1, int.MaxValue, battleView.ActorEnd, battleView.HitAt, all);
                            Ps2Gen2Battle.EnemySounds(id, kind, from, t, battleView.ActorEnd, battleView.HitAt, due);
                        }
                    }
                    else if (Ps2Gen2Battle.HasMember(actor))
                    {
                        int kind = Ps2Gen2Battle.MemberKind(battleView.ActorAnim);
                        Ps2Gen2Battle.MemberSounds(actor, kind, -1, int.MaxValue, battleView.ActorEnd, battleView.HitAt, all);
                        Ps2Gen2Battle.MemberSounds(actor, kind, from, t, battleView.ActorEnd, battleView.HitAt, due);
                    }
                    if (battleView.TechStart >= 0 && Ps2Gen2Battle.HasTech(battleView.Tech))
                    {
                        int s0 = battleView.TechStart, len = battleView.EffectsEnd - s0, hit = battleView.HitAt - s0;
                        Ps2Gen2Battle.TechSounds(battleView.Tech, -1, int.MaxValue, len, hit, all);
                        Ps2Gen2Battle.TechSounds(battleView.Tech, from - s0, t - s0, len, hit, due);
                    }
                    gen2 = all.Count > 0;
                }
                if (gen2) foreach (int n in due) PlaySample(n);
                else if (fresh) PlaySfx(shot.action.sound);
            }
            sfxT = t;
            if (sfxHit || battleView.HitAt < 0 || t < battleView.HitAt) return;
            sfxHit = true;
            if ((shot.hurt & 0xFF) != 0) PlaySfx(Ids.SFX_DAMAGE_RED_SCREEN);
            if ((shot.killed & 0xFF00) != 0) PlaySfx(Ids.SFX_ENEMY_KILLED);
        }

        void OnSound(int id)
        {
            lastSound = id;
            if (!(battle != null && (id == Ids.SFX_ENEMY_KILLED || id == Ids.SFX_DAMAGE_RED_SCREEN))) PlaySfx(id);
            if (id >= Ids.MUSIC_PHANTASY && id <= Ids.MUSIC_NEVER_DREAM && !demo) PlayMusic(id);
            else if (id == 0xE0 || id == 0xE1) StopMusic();              // the sound driver's fade / stop
        }

        /// <summary>Music that the screen on show calls for, beside what the engine asks.</summary>
        void MusicFrame()
        {
            if (battle != null)
                PlayMusic(battle.Over && battle.Outcome == BattleOutcome.Won ? Ids.MUSIC_MOVEMENT
                          : game.Game.battle.formation >= 0x100 ? Ids.MUSIC_THE_PLACE_OF_DEATH : Ids.MUSIC_RISE_OR_FALL);
            else if (sceneMenu != null && sceneMenu.Scene >= 0 && sceneMenu.Scene < sceneMusic.Length && !(sceneMenu.Picture == "lutz" || sceneMenu.Picture == "tyler"))
                PlayMusic(sceneMusic[sceneMenu.Scene]);
            else if (front != null && front.Kind == FrontKind.Intro) PlayMusic(Ids.MUSIC_DREAM);
            else if (front != null && front.Kind == FrontKind.GameOver) PlayMusic(Ids.MUSIC_OVER);
            else if (front != null && front.Kind == FrontKind.Ending) PlayMusic(front.Credits ? Ids.MUSIC_NEVER_DREAM : Ids.MUSIC_THE_PLACE_OF_DEATH);
            else if (sceneLeft) { sceneLeft = false; musicNow = -1; PlayMusic(Ps2.ps2_maps[MapNumber() % Consts.PS2_MAP_COUNT].music); }
        }

        bool sceneLeft;

        /// <summary>For checks: a new game's title screen.</summary>
        public void BackToTitle() { demo = false; NewGame(); ShowTitle(); titleIdle = 0; }

        /// <summary>For checks: a new game standing on a map at the original's position (y, x).</summary>
        public void PlayMap(int map, int y, int x)
        {
            demo = false; NewGame(); front = null; naming = null;
            var g = game.Game;
            if (y == 0 && x == 0)
            {   // no place given: where some door or way in puts the party on this map
                byte[] t = Ps2.ps2_map_transitions;
                bool found = false;
                for (int from = 0; from < Consts.PS2_MAP_COUNT && !found; from++)
                    for (int k = Ps2.ps2_maps[from].transitions; k + 5 < t.Length && t[k] != 0xFF; k += 6)
                        if (t[k + 2] == 0 && t[k + 3] == map) { y = t[k + 4] << 4; x = t[k + 5] << 4; found = true; break; }
            }
            g.map = (ushort)map; g.map_y = (ushort)y; g.map_x = (ushort)x;
            g.game_mode = (byte)GameMode.Map;
            game.BeginMap(); Ps2Art.MapLoaded();
        }

        /// <summary>For checks: the ending screens.</summary>
        public void ShowEnding() { demo = false; front = Ps2FrontEnd.Ending(game); }

        void NamingFrame(Buttons pressed)
        {
            naming.Press(pressed);
            if (!naming.Done) return;
            naming.Dispose();
            naming = null;
            front = Ps2FrontEnd.Intro(game.GetChar(Ids.CHAR_ROLF).Name);    // then the narration, with the name
        }

        // ---- the title's demo (asm: MoveToOpeningScreen, Event_OpeningText1-6) ---------------
        // Left alone, the title gives way to the opening narration over Motavia: the camera pans
        // from place to place and each text stays 270 frames ($10E); no party, no control; Start
        // goes back to the title, and so does the end of the last text (via the SEGA screen).

        // asm: GameMode_Title waits $B4 frames, then sets General_timer to $6CC (counting on through
        // the women's and the logo's build-up): 32 s on the title before the demo, the title's
        // "Phantasy" playing on into it
        const int TitleWait = 0xB4 + 0x6CC, DemoTextFrames = 0x10E;
        bool demo;
        int titleIdle, demoTimer;
        public bool Demo => demo;

        void StartDemo()
        {
            NewGame();
            front = null;
            var g = game.Game;
            // asm: MoveToOpeningScreen
            g.map = Ids.MAP_MOTA_OVERWORLD; g.map_y = 0x520; g.map_x = 0x5B0;
            Ps2.ps2_set_map_event(g, 0x1007);
            g.opening_text = 0x3C;            // $FFFFF780: the next narration line after the first
            g.game_mode = (byte)GameMode.Map;
            demo = true; demoTimer = 0;       // before the map loads: the title music plays on ($F640)
            game.BeginMap(); Ps2Art.MapLoaded();
            Log("demo");
        }

        // one letter a frame, four for a new line (asm: RenderScript, once a frame from DrawWindows)
        const int DemoFramesPerChar = 1;
        float demoTextAt;
        string demoLine;

        static float TypingSeconds(string text)
        {
            float frames = 0;
            foreach (char c in text) frames += c == '\n' ? 4 : 1;
            return frames * DemoFramesPerChar / 60f;
        }

        void DemoFrame(Buttons pressed)
        {
            if ((pressed & Buttons.Start) != 0) { EndDemo(); return; }
            // each line stays $10E frames and the camera waits meanwhile (asm: Event_OpeningText1
            // keeps its interaction running on General_timer; EventRun_Opening pans only without one)
            if (messages.Count > 0)
            {
                // the line's time runs only once it is all typed out (asm: Map_CheckInteractions
                // steps the interaction only while Window_active_flag is clear)
                if (!ReferenceEquals(messages.Peek(), demoLine)) { demoLine = messages.Peek(); demoTextAt = Time.unscaledTime; }
                if (Time.unscaledTime - demoTextAt < TypingSeconds(demoLine)) return;
                if (++demoTimer >= DemoTextFrames) { messages.Dequeue(); demoTimer = 0; }
                return;
            }
            if (game.Mode != GameMode.Map) { EndDemo(); return; }     // after the last line: the title
            var f = game.MapFrame(Buttons.None, Buttons.None, false);
            Ps2Art.MapFrame(game.Game);
            if (game.Mode != GameMode.Map && messages.Count == 0) EndDemo();
            else if ((f & FrameFlags.MapChanged) != 0) { game.BeginMap(); Ps2Art.MapLoaded(); }
        }

        void EndDemo()
        {
            demo = false;
            messages.Clear();
            NewGame();
            // asm: the demo set $F640 to $82, so the title's UpdateSoundQueue($81) starts "Phantasy" afresh
            musicNow = -1;
            ShowTitle();
        }

        void FrontFrame(Buttons pressed)
        {
            if (front.Kind == FrontKind.Title)
            {
                titleIdle = pressed != Buttons.None ? 0 : titleIdle + 1;
                if (titleIdle >= TitleWait) { titleIdle = 0; StartDemo(); return; }
            }
            front.Press(pressed);
            switch (front.Choice)
            {
                case FrontChoice.NewGame:
                    Ps2World3D.ClearFog();                // the overworld's fog of war: nothing explored yet
                    Ps2Automap.Clear();                   // the automap: nowhere visited yet
                    bool afterIntro = front.Kind == FrontKind.Intro;
                    if (afterIntro)
                    {
                        // the opening: the walk to the Central Tower, the Governor's mission, the walk
                        // home and Nei (asm: Intro_EventStartGame -> cutscene 0 -> the Governor)
                        front = null;
                        Ps2.ps2_start_opening(game.Game);
                        game.BeginMap(); Ps2Art.MapLoaded();
                        Log("opening");
                        return;
                    }
                    NewGame();
                    front = null;
                    naming = new Ps2NameMenu(game);       // the original asks the hero's name first
                    return;
                case FrontChoice.Benchmark:
                    StartCoroutine(Benchmark(false));
                    return;
                case FrontChoice.Continue:
                    front = null;
                    LoadGame();
                    return;
                case FrontChoice.ToTitle:
                    NewGame();
                    ShowTitle();
                    return;
            }
        }

        /// <summary>The game has left the map for good: the ending, or game over.</summary>
        void GameEnded()
        {
            front = game.Mode == GameMode.Ending ? Ps2FrontEnd.Ending(game) : Ps2FrontEnd.GameOver();
            Log(front.Kind.ToString());
        }

        void NewGame()
        {
            game?.Dispose();
            EndBattleMenu();
            EndSceneMenu();
            EndMapMenu();
            saves = saves ?? new FileSaves();
            game = new Ps2Session(seed);
            game.Message += OnMessage;
            game.Sound += OnSound;
            messages.Clear();
            overlay = null;
            tileMap = -1;
            frames = 0;
            { game.BeginMap(); Ps2Art.MapLoaded(); }
            Log("new game, seed 0x" + seed.ToString("X8"));
        }

        void OnDestroy() { game?.Dispose(); game = null; }

        void OnMessage(int script)
        {
            if (battle != null || startingBattle || sceneMenu != null || startingScene || mapMenu != null || startingMenu) return;
            // names and numbers are read now, while the engine's text context belongs to this message
            foreach (var page in Ps2Text.Pages(game, script)) messages.Enqueue(page);
            Log($"script ${script:X4}");
        }

        void Log(string s)
        {
            log.Add(s);
            if (log.Count > 8) log.RemoveAt(0);
            Debug.Log("[ps2] " + s);
        }

        // ---- input --------------------------------------------------------------------

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        static bool K(Key k) => Keyboard.current != null && Keyboard.current[k].isPressed;
        static bool KDown(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;
        static Buttons ReadHeld()
        {
            Buttons b = Buttons.None;
            if (K(Key.UpArrow) || K(Key.W)) b |= Buttons.Up;
            if (K(Key.DownArrow) || K(Key.S)) b |= Buttons.Down;
            if (K(Key.LeftArrow) || K(Key.A)) b |= Buttons.Left;
            if (K(Key.RightArrow) || K(Key.D)) b |= Buttons.Right;
            if (K(Key.Z) || K(Key.Space)) b |= Buttons.A;
            if (K(Key.X)) b |= Buttons.B;
            if (K(Key.C)) b |= Buttons.C;
            if (K(Key.Enter)) b |= Buttons.Start;
            return b;
        }
        // the checking keys (pause, step, reset, load, tiles) only in the editor
        static bool PausePressed => Application.isEditor && KDown(Key.P);
        static bool StepPressed => Application.isEditor && KDown(Key.N);
        static bool ResetPressed => Application.isEditor && KDown(Key.R);
        static bool LoadPressed => Application.isEditor && KDown(Key.L);
        static bool TilesPressed => Application.isEditor && KDown(Key.G);
        static bool TweenPressed => KDown(Key.I);          // in-between frames on/off
        static bool AutomapPressed => KDown(Key.M);        // the automap
        static bool FastHeld => K(Key.F);
        static float WheelSteps => Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 120f : 0;
#else
        static bool K(KeyCode k) => Input.GetKey(k);
        static Buttons ReadHeld()
        {
            Buttons b = Buttons.None;
            if (K(KeyCode.UpArrow) || K(KeyCode.W)) b |= Buttons.Up;
            if (K(KeyCode.DownArrow) || K(KeyCode.S)) b |= Buttons.Down;
            if (K(KeyCode.LeftArrow) || K(KeyCode.A)) b |= Buttons.Left;
            if (K(KeyCode.RightArrow) || K(KeyCode.D)) b |= Buttons.Right;
            if (K(KeyCode.Z) || K(KeyCode.Space)) b |= Buttons.A;
            if (K(KeyCode.X)) b |= Buttons.B;
            if (K(KeyCode.C)) b |= Buttons.C;
            if (K(KeyCode.Return)) b |= Buttons.Start;
            // a gamepad: face buttons as on the Mega Drive pad (A, B, C), Start, stick or d-pad
            if (K(KeyCode.JoystickButton0)) b |= Buttons.A;
            if (K(KeyCode.JoystickButton1)) b |= Buttons.B;
            if (K(KeyCode.JoystickButton2) || K(KeyCode.JoystickButton3)) b |= Buttons.C;
            if (K(KeyCode.JoystickButton7) || K(KeyCode.JoystickButton9)) b |= Buttons.Start;
            float h = Input.GetAxisRaw("Horizontal"), v = Input.GetAxisRaw("Vertical");
            if (h < -0.5f) b |= Buttons.Left; else if (h > 0.5f) b |= Buttons.Right;
            if (v > 0.5f) b |= Buttons.Up; else if (v < -0.5f) b |= Buttons.Down;
            return b | Ps2TouchPad.Held();
        }
        // the checking keys (pause, step, reset, load, tiles) only in the editor
        static bool PausePressed => Application.isEditor && Input.GetKeyDown(KeyCode.P);
        static bool StepPressed => Application.isEditor && Input.GetKeyDown(KeyCode.N);
        static bool ResetPressed => Application.isEditor && Input.GetKeyDown(KeyCode.R);
        static bool LoadPressed => Application.isEditor && Input.GetKeyDown(KeyCode.L);
        static bool TilesPressed => Application.isEditor && Input.GetKeyDown(KeyCode.G);
        static float WheelSteps => Input.mouseScrollDelta.y;
        static bool TweenPressed => Input.GetKeyDown(KeyCode.I);
        static bool AutomapPressed => Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.JoystickButton6);
        static bool FastHeld => K(KeyCode.F);
#endif

        // ---- the 60 Hz loop -----------------------------------------------------------

        void Update()
        {
            if (game == null) return;
            Ps2Art.Now += Ps2Art.Dt;
            MusicSetCheck();
            Ps2.explore_mode = Ps2Art.Explore;     // (the engine's checks run with it off)
            if (ResetPressed) { NewGame(); front = null; naming?.Dispose(); naming = null; }
            if (LoadPressed) { front = null; LoadGame(); }
            if (PausePressed) paused = !paused;
            if (StepPressed) stepOnce = true;
            if (TilesPressed) showTiles = !showTiles;
            if (TweenPressed) Ps2Art.Tweening = !Ps2Art.Tweening;
            if (AutomapPressed) AutomapKey();
            Buttons held = scriptedInput != null ? scriptedInput() : ReadHeld();
            if (automap != null) AutomapInput(held);
            else { ZoomInput(); CameraInput(); }
            if (benchResult != null && Time.unscaledTime > benchDone + 1 && (held & (Buttons.A | Buttons.B | Buttons.Start)) != 0) benchResult = null;
            if (world3D != null && (held & (Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right)) != 0)
                world3D.Recentre(3 * Ps2Art.Dt);   // walking: the 3D view eases back onto the party
            if (scriptedInput == null) PointerInput();
            int n;
            if (paused) { n = stepOnce ? 1 : 0; stepOnce = false; acc = 0; }
            else
            {
                // speed walk (not in the original): the map twice as fast while a direction is held
                bool walking = Ps2Art.SpeedWalk && MapView && mapMenu == null && messages.Count == 0 && overlay == null &&
                               (held & (Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right)) != 0;
                acc += Ps2Art.Dt * (FastHeld ? 4 : walking ? 2 : 1);
                n = 0;
                while (acc >= FrameTime && n < 8) { acc -= FrameTime; n++; }
                if (n == 8) acc = 0;              // too far behind: drop time
            }
            if (fadeStage != Fade.None) AdvanceFade(n);       // the game waits while the screen fades
            else for (int i = 0; i < n && fadeStage == Fade.None; i++) { KeepPlaces(); GameFrame(held); }
            smoothK = paused ? 1f : Mathf.Clamp01((float)(acc / FrameTime));
            MusicFrame();
            Draw();
            world3D?.Show(view3D);
        }

        // ---- text typed out (asm: CheckRenderScript, RenderScript) -------------------------
        // The original prints a page one letter a frame, a new line after 4 frames; A, B or C
        // while it types shows the rest at once (Text_render_type), and only the next press turns
        // the page.

        string typedText;
        float typedAt;
        bool typedAll;

        /// <summary>As much of `text` as has been typed by now.</summary>
        string Typed(string text, int framesPerChar = 1)
        {
            if (text == null) return null;
            typedFrame = Time.frameCount;
            messageNext = true;                 // the window it goes in is a page: pointing at it turns it
            if (text != typedText) { typedText = text; typedAt = (float)Ps2Art.Now; typedAll = false; }
            if (typedAll) return text;
            float budget = ((float)Ps2Art.Now - typedAt) * 60 * (FastHeld ? 4 : 1) / framesPerChar;
            int n = 0;
            for (float cost = 0; n < text.Length; n++)
            {
                cost += text[n] == '\n' ? 4 : 1;
                if (cost > budget) break;
            }
            if (n >= text.Length) { typedAll = true; return text; }
            return text.Substring(0, n);
        }

        /// <summary>A page is still being typed: a press shows the rest instead of turning it.</summary>
        bool Typing => typedText != null && !typedAll && Time.frameCount - typedFrame <= 2;
        int typedFrame;

        void GameFrame(Buttons held)
        {
            Buttons pressed = held & ~prevHeld;
            prevHeld = held;
            pressed |= NextPointed();
            if (Typing && (pressed & (Buttons.A | Buttons.B | Buttons.C)) != 0)
            {
                typedAll = true;
                pressed &= ~(Buttons.A | Buttons.B | Buttons.C);
            }

            if (demo) { DemoFrame(pressed); return; }
            if (naming != null) { NamingFrame(pressed); return; }
            if (front != null) { FrontFrame(pressed); return; }
            if (automap != null)
            {   // the automap: the game waits; A zooms in, C out, B or Start closes it (the d-pad scrolls: AutomapInput)
                if ((pressed & (Buttons.B | Buttons.Start)) != 0) { automap = null; Log("automap closed"); }
                else if ((pressed & Buttons.A) != 0) AutomapZoom(1.5f);
                else if ((pressed & Buttons.C) != 0) AutomapZoom(1 / 1.5f);
                return;
            }
            if (mapMenu != null) { MenuFrame(pressed); return; }
            if (sceneMenu != null || game.Mode == GameMode.Scene) { SceneFrame(pressed); return; }
            if (battle == null && (game.Mode == GameMode.Ending || game.Mode == GameMode.Sega))
            {
                if (messages.Count == 0) GameEnded();
                else if ((pressed & Buttons.A) != 0) messages.Dequeue();
                return;
            }

            // a question: read its messages, then choose. The game waits meanwhile.
            if (game.WaitingForAnswer)
            {
                if (!Choosing)
                {
                    if ((pressed & Buttons.A) != 0) messages.Dequeue();
                    return;
                }
                if ((pressed & (Buttons.Up | Buttons.Down)) != 0) choiceYes = !choiceYes;
                if ((pressed & (Buttons.A | Buttons.B)) == 0) return;
                bool yes = (pressed & Buttons.A) != 0 && choiceYes;
                messages.Clear();                  // the question has been read
                Log(yes ? "answered YES" : "answered NO");
                choiceYes = true;
                if (game.Answer(yes)) AfterFrame((FrameFlags)game.Result);
                return;
            }

            if (game.Mode == GameMode.Battle || battle != null) { BattleFrame(pressed); return; }

            // A closes the message or overlay that is showing; the game doesn't see it
            if ((pressed & Buttons.A) != 0 && (messages.Count > 0 || overlay != null))
            {
                pressed &= ~Buttons.A;
                if (messages.Count > 0) messages.Dequeue();
                else LeaveOverlay();
            }
            if (overlay != null) return;

            // a press mid-step is kept until the step ends (up to 20 frames), rather than lost (not in
            // the original, which only looks at Start on a frame the leader stands on a square)
            if ((pressed & (Buttons.C | Buttons.Start)) != 0 && messages.Count == 0) menuWanted = 20;
            else if (menuWanted > 0) menuWanted--;
            if (menuWanted > 0 && messages.Count == 0 && Ps2MapMenu.CanOpen(game))
            {
                menuWanted = 0;
                startingMenu = true;
                mapMenu = new Ps2MapMenu(game, saves ??= new FileSaves());   // SAVE: anywhere on the map
                startingMenu = false;
                Log("menu");
                return;
            }

            bool busy = messages.Count > 0;
            if (view3D && world3D != null && !busy)
            {   // the 3D view turned (not in the original): the directions turn with it, so Up walks away from the camera
                held = TurnedWithCamera(held, world3D.Yaw);
                pressed = TurnedWithCamera(pressed, world3D.Yaw);
            }
            var f = game.MapFrame(held, pressed, busy);
            Ps2Art.MapFrame(game.Game);
            if (game.Mode == GameMode.Map) Ps2Automap.Walk(game.Game);
            if (game.WaitingForAnswer) return;     // the frame finishes when the player answers
            AfterFrame(f);
        }

        /// <summary>The directions in `b` as the 3D camera, turned `yaw` degrees (to the nearest
        /// quarter), sees them: at 90 (looking east) Up is east, Right is south and so on.</summary>
        static Buttons TurnedWithCamera(Buttons b, float yaw)
        {
            int k = ((int)Mathf.Round(yaw / 90f) % 4 + 4) % 4;
            if (k == 0) return b;
            var dirs = new[] { Buttons.Up, Buttons.Right, Buttons.Down, Buttons.Left };   // clockwise
            var o = b & ~(Buttons.Up | Buttons.Right | Buttons.Down | Buttons.Left);
            for (int i = 0; i < 4; i++) if ((b & dirs[i]) != 0) o |= dirs[(i + k) % 4];
            return o;
        }

        int menuWanted;                         // Start / C pressed this many frames ago at most (MapFrame)

        void AfterFrame(FrameFlags f)
        {
            frames++;
            if (f != FrameFlags.None && f != FrameFlags.Step) lastFlags = f;

            switch (game.Mode)
            {
                case GameMode.Battle: break;       // starts once the messages before it are read
                case GameMode.Scene:               // opens once the messages before it are read
                    sceneFromCutscene = (f & FrameFlags.CutsceneEnd) != 0;
                    break;
                case GameMode.Map:
                    // the walk towards Mother Brain goes through white, not black (asm: GameMode_Map
                    // with Map_event_load $E00: loc_634E out, loc_62CC in)
                    if ((f & FrameFlags.MapChanged) != 0 && Ps2.ps2_map_event_load(game.Game) == 0x0E) throughWhite = true;
                    if ((f & FrameFlags.MapChanged) != 0) mapReloaded = true;           // every map load fades
                    if ((f & FrameFlags.MapChanged) != 0) { { game.BeginMap(); Ps2Art.MapLoaded(); } Log("map " + MapNumber()); }
                    break;
                default:
                    if (messages.Count == 0) GameEnded();      // otherwise once the last lines are read
                    break;
            }
        }

        void LeaveOverlay()
        {
            var mode = game.Mode;
            overlay = null;
            if (mode == GameMode.Scene || mode == GameMode.Map)
            {
                Ps2.ps2_set_game_mode(game.Game, (int)GameMode.Map);
                { game.BeginMap(); Ps2Art.MapLoaded(); }
            }
            else NewGame();
        }


        void MenuFrame(Buttons pressed)
        {
            mapMenu.Press(pressed);
            if (!mapMenu.Done) return;
            bool graphics = mapMenu.GraphicsSwitched;
            bool wantMap = mapMenu.AutomapWanted;
            EndMapMenu();                      // the next map frame picks up what changed
            if (wantMap) OpenAutomap();
            if (graphics) SwitchGraphics();
        }

        /// <summary>The Start menu's OPTION switched the graphics: the game is saved where the party
        /// stands (the place turned into the original's) and loaded again, so the map is played in the
        /// other graphics (its own walls and places).</summary>
        void SwitchGraphics()
        {
            Ps2.ps2_save_here(game.Game, out var image);
            NewGame();
            if (Ps2.ps2_load_from(game.Game, image) == 0) { Log("the graphics switch could not reload the game"); return; }
            game.Game.game_mode = (byte)GameMode.Map;
            tileMap = -1;
            { game.BeginMap(); Ps2Art.MapLoaded(); }
            Log("graphics switched: " + Ps2Art.GraphicsName);
        }

        // ---- the automap (not in the original; Ps2Automap) ------------------------------------

        Texture2D automap;                      // showing: the map so far
        string automapTitle;
        // scrolling and zooming it: the block at the middle of the map's room, and pixels a block as
        // a multiple of the fitted view's (amZoom 1: as it opens). amRoom / amFit / amMin / amMax are
        // from the last drawing.
        Vector2 amCentre;
        float amZoom = 1, amFit = 1, amMin = 1, amMax = 1;
        Rect amRoom;
        bool amFresh;
        Vector3 amMouseWas;
        bool amDragging;
        Vector2 amLeader;                       // the party's block (the copy in the room, on the open land)
        bool amLeaderShown;

        void OpenAutomap()
        {
            automap = Ps2Automap.Picture(game.Game);
            if (automap == null) { Log("no automap here"); return; }
            int pct = Mathf.RoundToInt(Ps2Automap.Explored(game.Game) * 100);
            automapTitle = $"{Ps2Automap.Name(game.Game)}  {pct}%";
            amFresh = true; amZoom = 1;
            game.GetActor(0, out var lead);
            Log($"automap {automapTitle} ({Ps2Automap.Size.x}x{Ps2Automap.Size.y} blocks, leader {lead.x},{lead.y})");
        }

        /// <summary>The M key: the automap while the party is free to walk (a press closes it).</summary>
        void AutomapKey()
        {
            if (automap != null) { automap = null; return; }
            if (front == null && naming == null && battle == null && sceneMenu == null && mapMenu == null && !demo &&
                messages.Count == 0 && overlay == null && game.Mode == GameMode.Map && !game.WaitingForAnswer) OpenAutomap();
        }

        /// <summary>Zooms the automap by `by`, within what makes sense: the whole map at least, about
        /// five blocks across the room at most.</summary>
        void AutomapZoom(float by)
        {
            float was = amZoom;
            amZoom = Mathf.Clamp(amZoom * by, amMin, amMax);
            // about the party's mark where it shows (it stays put on the screen), else the middle
            if (amLeaderShown) amCentre = amLeader + (amCentre - amLeader) * (was / amZoom);
        }

        /// <summary>Once a frame while the automap shows: the d-pad (or a finger, or the mouse dragged)
        /// scrolls it, two fingers or the wheel (or + / -) zoom, two quick taps put it back.</summary>
        void AutomapInput(Buttons held)
        {
            if (amRoom.width <= 0) return;
            float k = amFit * amZoom, dt = Time.unscaledDeltaTime;
            float speed = 0.35f * Mathf.Min(amRoom.width, amRoom.height) / k;                // blocks a second
            var d = Vector2.zero;
            if ((held & Buttons.Left) != 0) d.x -= 1;
            if ((held & Buttons.Right) != 0) d.x += 1;
            if ((held & Buttons.Up) != 0) d.y -= 1;
            if ((held & Buttons.Down) != 0) d.y += 1;
            amCentre += d * speed * dt;
            // (Drag and the mouse: screen pixels, the screen's way up; the map follows the finger)
            if (Ps2TouchPad.Pinching) AutomapZoom(Ps2TouchPad.Pinch);
            else if (Ps2TouchPad.Drag != Vector2.zero) amCentre += new Vector2(-Ps2TouchPad.Drag.x, Ps2TouchPad.Drag.y) / k;
            if (Ps2TouchPad.DoubleTap) amFresh = true;
            if (Input.touchCount == 0)
            {
                var m = Input.mousePosition;
                if (Input.GetMouseButtonDown(0)) amDragging = !Ps2TouchPad.OnControls(new Vector2(m.x, Screen.height - m.y));
                if (amDragging && Input.GetMouseButton(0)) amCentre += new Vector2(-(m.x - amMouseWas.x), m.y - amMouseWas.y) / k;
                if (!Input.GetMouseButton(0)) amDragging = false;
                amMouseWas = m;
            }
            float wheel = WheelSteps;
            if (wheel != 0) AutomapZoom(Mathf.Pow(1.15f, wheel));
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) AutomapZoom(1.5f);
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) AutomapZoom(1 / 1.5f);
            if (Input.GetKeyDown(KeyCode.Home)) amFresh = true;
        }

        void DrawAutomap(Rect r, float scale)
        {
            var was = GUI.color;
            float bottom = Screen.height - (Ps2TouchPad.Shown && !Ps2TouchPad.Landscape ? Ps2TouchPad.Height : 0);
            float side = Ps2TouchPad.SideBand;
            GUI.color = Color.black;                                         // (opaque: in linear colour a dim one lets much through)
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = was;
            // the title in a window at the top of the screen, the map in all the room below it
            float m = 8 * scale;
            var titleAt = new Rect(r.x, Mathf.Min(r.y, m) - 8 * scale, r.width, r.height);
            Window(titleAt, scale, 8, 8, 304, 34, automapTitle + "\n<color=#aaaaaa>A ZOOM IN  C ZOOM OUT  B BACK</color>");
            float top = titleAt.y + 50 * scale;
            var room = new Rect(side + m, top, Screen.width - 2 * side - 2 * m, bottom - top - m);
            var size = Ps2Automap.Size;
            bool wraps = Ps2Automap.Wraps;
            // as it opens: what is explored fills the room (Ps2Automap.View)
            var view = Ps2Automap.View(3, Mathf.Min(size.x, 40), Mathf.Min(size.y, 28));
            amFit = Mathf.Min(room.width / view.width, room.height / view.height);
            // (zoomed right out: the whole map; on the open land, which repeats, no more than once over)
            float whole = wraps ? Mathf.Max(room.width / size.x, room.height / size.y) : Mathf.Min(room.width / size.x, room.height / size.y);
            amMin = wraps ? whole / amFit : Mathf.Min(1, whole / amFit);
            amMax = Mathf.Max(Mathf.Max(1, amMin), room.width / 5f / amFit);
            if (amFresh) { amFresh = false; amZoom = 1; amCentre = view.center; }
            amZoom = Mathf.Clamp(amZoom, amMin, amMax);
            amRoom = room;
            float k = amFit * amZoom;
            float w = room.width / k, h = room.height / k;
            // the centre stays where some of the map shows; round the wrap on the open land
            if (wraps) { amCentre.x = Mathf.Repeat(amCentre.x, size.x); amCentre.y = Mathf.Repeat(amCentre.y, size.y); }
            else
            {
                amCentre.x = w >= size.x ? size.x / 2f : Mathf.Clamp(amCentre.x, w / 2, size.x - w / 2);
                amCentre.y = h >= size.y ? size.y / 2f : Mathf.Clamp(amCentre.y, h / 2, size.y - h / 2);
            }
            var seen = new Rect(amCentre.x - w / 2, amCentre.y - h / 2, w, h);              // blocks in the room
            var part = seen;                                                            // ... that are the map's
            if (!wraps) part = Rect.MinMaxRect(Mathf.Max(0, seen.xMin), Mathf.Max(0, seen.yMin), Mathf.Min(size.x, seen.xMax), Mathf.Min(size.y, seen.yMax));
            var at = new Rect(room.x + (part.x - seen.x) * k, room.y + (part.y - seen.y) * k, part.width * k, part.height * k);
            GUI.color = new Color(0.08f, 0.1f, 0.22f, 1);                     // the map's extent, unvisited
            GUI.DrawTexture(at, Texture2D.whiteTexture);
            GUI.color = Color.white;
            // (row 0 of the picture is the map's bottom; the open land's repeats)
            var uv = new Rect(part.x / size.x, 1f - part.yMax / size.y, part.width / size.x, part.height / size.y);
            GUI.DrawTextureWithTexCoords(at, automap, uv, true);
            // where the party is: a red mark in white that pulses (the nearest copy on the open land)
            game.GetActor(0, out var lead);
            float bx = lead.x / 32f - seen.x, by = lead.y / 32f - seen.y;
            if (wraps) { bx = Mathf.Repeat(bx, size.x); by = Mathf.Repeat(by, size.y); }
            amLeader = new Vector2(seen.x + bx, seen.y + by);
            amLeaderShown = bx >= 0 && by >= 0 && bx <= w && by <= h;
            if (amLeaderShown)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6);
                float px = room.x + bx * k, py = room.y + by * k, d = Mathf.Clamp(1.2f * k, 10, 40 * scale / 4) * (1 + 0.25f * pulse);
                float e = Mathf.Max(2, d / 6);
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(px - d / 2 - e, py - d / 2 - e, d + 2 * e, d + 2 * e), Texture2D.whiteTexture);
                GUI.color = new Color(0.9f, 0.1f + 0.3f * pulse, 0.1f, 1);
                GUI.DrawTexture(new Rect(px - d / 2, py - d / 2, d, d), Texture2D.whiteTexture);
            }
            GUI.color = was;
            Ps2TouchPad.Draw();                                                // its buttons close the map
        }

        void EndMapMenu()
        {
            mapMenu?.Dispose();
            mapMenu = null;
        }

        void SceneFrame(Buttons pressed)
        {
            if (sceneMenu == null)
            {
                if (messages.Count > 0)
                {
                    if ((pressed & Buttons.A) != 0) messages.Dequeue();
                    return;
                }
                Log($"scene {Ps2.ps2_get_scene(game.Game, out _, out _, out _)}");
                startingScene = true;
                sceneMenu = new Ps2SceneMenu(game, saves, sceneFromCutscene);
                startingScene = false;
                sceneFromCutscene = false;
            }
            else sceneMenu.Press(pressed);
            if (!sceneMenu.Done) return;
            EndSceneMenu();
            if (game.Mode == GameMode.Map) { game.BeginMap(); Ps2Art.MapLoaded(); }
        }

        void EndSceneMenu()
        {
            if (sceneMenu != null) sceneLeft = true;           // back to the map's own music
            sceneMenu?.Dispose();
            sceneMenu = null;
        }

        void LoadGame()
        {
            int slot = ((FileSaves)saves).Newest();
            if (slot < 0) { Log("no save to load"); return; }
            LoadImage(saves.Read(slot), $"save {slot + 1}");
        }

        /// <summary>Plays on from a save image (a Data Memory slot, or a file: -ps2load FILE).</summary>
        void LoadImage(byte[] image, string what)
        {
            NewGame();
            if (Ps2.ps2_load_from(game.Game, image) == 0) { Log($"{what} is damaged"); return; }
            game.Game.game_mode = (byte)GameMode.Map;
            tileMap = -1;
            { game.BeginMap(); Ps2Art.MapLoaded(); }
            Log($"loaded {what}");
        }

        /// <summary>Data Memory slots as files in the app's data folder.</summary>
        sealed class FileSaves : IPs2SaveSlots
        {
            readonly string folder = Application.persistentDataPath;
            string PathOf(int slot) => System.IO.Path.Combine(folder, $"ps2_save_{slot + 1}.bin");
            public byte[] Read(int slot) => System.IO.File.Exists(PathOf(slot)) ? System.IO.File.ReadAllBytes(PathOf(slot)) : null;
            public void Write(int slot, byte[] image) => System.IO.File.WriteAllBytes(PathOf(slot), image);

            public int Newest()
            {
                int best = -1;
                DateTime when = DateTime.MinValue;
                for (int s = 0; s < Ps2SceneMenu.SaveSlots; s++)
                    if (System.IO.File.Exists(PathOf(s)) && System.IO.File.GetLastWriteTimeUtc(PathOf(s)) > when)
                    {
                        best = s;
                        when = System.IO.File.GetLastWriteTimeUtc(PathOf(s));
                    }
                return best;
            }
        }

        void BattleFrame(Buttons pressed)
        {
            if (battle == null)
            {
                // what was said before the fight is read first
                if (messages.Count > 0)
                {
                    if ((pressed & Buttons.A) != 0) messages.Dequeue();
                    return;
                }
                // the map fades to white first, frozen (asm: GameMode_Battle -> loc_634E)
                if (whiteFade < WhiteFadeFrames) { whiteFade++; return; }
                whiteFade = -1;
                fromWhite = true;
                int formation = Ps2.ps2_battle_formation(game.Game);
                Log($"battle {formation}");
                startingBattle = true;
                battle = new Ps2BattleMenu(game, formation);
                shownDamage[0] = shownDamage[1] = 0; damageShot = -1;
                motherBrain = game.Game.battle.enemy_id[0] == MotherBrainId ? new Ps2MotherBrain() : null;
                battleFrames = 0;
                startingBattle = false;
                return;
            }
            // a page stays until its animation has played, as the original waits for its effects
            if (battle.Message != null && !battleView.Finished) pressed &= ~(Buttons.A | Buttons.B);
            // (3D: and a moment more once it has, so the blow is seen to land and the camera comes back
            // before the next page; owner 2026-12-10: "too fast and abrupt")
            if (battle.Message != null && finishedShot == battle.ShotNumber && (Ps2Art.Now - finishedAt < Settle3D)) pressed &= ~(Buttons.A | Buttons.B);
            battle.Press(pressed);
            if (!battle.Done) return;
            Log($"battle {battle.Formation}: {battle.Outcome} after {battle.Rounds} rounds");
            EndBattleMenu();
            if (game.Mode == GameMode.Map) { game.BeginMap(); Ps2Art.MapLoaded(); }
        }

        void EndBattleMenu()
        {
            if (battle != null) sceneLeft = true;
            battle?.Dispose();
            battle = null;
        }

        int MapNumber() { Ps2.ps2_get_position(game.Game, out int map, out _, out _); return map; }

        // ---- drawing ------------------------------------------------------------------

        void LoadTiles()
        {
            Ps2.ps2_get_camera(game.Game, out _, out _, out mapW, out mapH);
            tilesW = Math.Max(1, mapW / 16); tilesH = Math.Max(1, mapH / 16);
            tiles = new int[tilesW * tilesH];
            for (int ty = 0; ty < tilesH; ty++)
                for (int tx = 0; tx < tilesW; tx++)
                    tiles[ty * tilesW + tx] = Ps2.ps2_get_tile_flags(game.Game, ty * 16, tx * 16);
            tileMap = MapNumber();
        }

        static Color32 TileColour(int f)
        {
            if ((f & 2) != 0) return new Color32(70, 110, 220, 255);        // exit / door / hole
            int b = (f >> 8) & 0xFF;
            byte v = (byte)(b * 37 % 24);                                     // vary by block, a little
            if ((f & 1) != 0) return new Color32((byte)(40 + v), (byte)(40 + v), (byte)(48 + v), 255);
            return new Color32((byte)(170 + v), (byte)(176 + v), (byte)(150 + v), 255);
        }

        static Color32 ActorColour(int id, int slot)
        {
            if (slot == 0) return new Color32(230, 40, 40, 255);              // leader
            if (slot < 16) return new Color32(250, 150, 40, 255);             // party
            if (id >= 0x16 && id <= 0x21) return new Color32(40, 170, 60, 255); // townspeople
            if (id == 0x22) return new Color32(40, 220, 230, 255);            // Jet Scooter
            if (id == 0x39 || id == 0x3A) return new Color32(240, 210, 40, 255); // chests
            if (id == 0x3B || id == 0x3C) return new Color32(140, 90, 40, 255);  // doors
            if (id == 0x37 || id == 0x38) return new Color32(0, 0, 0, 0);     // invisible blocks
            return new Color32(200, 60, 200, 255);
        }

        void Fill(int x0, int y0, int w, int h, Color32 c)
        {
            if (c.a == 0) return;
            for (int y = Math.Max(0, y0); y < Math.Min(H, y0 + h); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(W, x0 + w); x++)
                    screenTop[y * W + x] = c;
        }

        Ps2FrontEnd fadeFront;
        int fadePage = -1;
        float fadeStart;
        const float FadeSeconds = 1.5f;

        /// <summary>When an 8 x 8 tile appears in a build-up (0..1): a fixed scattered order.</summary>
        static float TileOrder(int tx, int ty)
        {
            uint h = (uint)(tx * 73856093) ^ (uint)(ty * 19349663);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 65536f;
        }

        readonly Color32[] screenTop = new Color32[W * H];     // the frame, top row first
        readonly List<int> drawOrder = new List<int>();
        readonly ActorInfo[] actors = new ActorInfo[Ps2Session.ActorSlots];

        // the Gen 2 mode's full-size pictures, drawn over the screen where their small copies are
        // (in 320x224 screen coordinates); made again with each frame
        readonly List<(Texture2D tex, int x, int y, int w, int h)> hiRes = new List<(Texture2D, int, int, int, int)>();
        // a gen2 field at gen2's own resolution: its picture under the screen, its top layer over
        // it, the screen itself see-through but for the characters (uv: the part of the picture shown)
        Texture2D fieldBack, fieldTop;
        Rect fieldUv;
        bool fieldHiRes;
        // a Gen 2 battle at gen2's resolution: its background and monsters under the screen, the
        // screen see-through but for the party, the effects and the windows (Ps2Gen2Battle)
        bool battleHiRes;
        readonly List<(Texture tex, Rect uv, Rect at)> battleHi = new List<(Texture, Rect, Rect)>();
        readonly Color32[] actorsLayer = new Color32[W * H];
        // the party on a gen2 field: gen2's sprites at gen2's size (Resources/Ps2Gen2/party.png),
        // drawn between the picture and its top layer; at the screen's size for the fades
        readonly Color32[] partyLayer = new Color32[W * H];
        readonly List<(Texture2D tex, Rect uv, float x, float y, float w, float h)> hiSprites = new List<(Texture2D, Rect, float, float, float, float)>();
        Texture2D partyTex;

        // ---- fill screen (Ps2Art.FillScreen) -----------------------------------------------------
        // The game's 320 x 224 picture stays in the middle; around it, `aroundMode` says what fills
        // the rest of the screen: more of the map (painted into `around`, aw x ah engine pixels,
        // the picture's corner at (amx, amy) in it), the background picture mirrored out past its
        // edges, a plain colour, or black. Kept as it was while the screen fades out, so the
        // margins fade with the picture they belong to.
        enum Around { Black, Map, Back, Solid }
        Around aroundMode;
        Color32[] around = new Color32[0];
        Color32[] aroundRows = new Color32[0];
        Texture2D aroundTex;
        int aw, ah, amx, amy;
        Texture2D aroundBack;
        Color aroundTint = Color.white;
        bool aroundGround;                      // the margin above is the picture's sky, below its ground (DrawSkyGround)
        Color32 aroundSolid;
        bool aroundHi;                            // the map margins on a gen2 field at its full size
        int fieldCamX, fieldCamY;                 // the camera of the gen2 field drawn (with the shake)
        readonly Dictionary<string, Texture2D> backTex = new Dictionary<string, Texture2D>();

        /// <summary>Where the game's picture goes on the screen and at what size; in fill screen, how
        /// many engine pixels of margin there are around it, and the whole area they make.</summary>
        // ---- zoom on the map (not in the original) ------------------------------------------------
        // Two fingers on the open screen pinch the map view bigger or smaller (the mouse wheel on a
        // computer); kept for next time (PlayerPrefs "ps2.zoom"). Battles, scenes and the windows
        // keep their size. With fill screen, zooming out shows more of the land around.
        const float ZoomMin = 0.5f, ZoomMax = 4f;
        static float zoom = -1;
        bool wasPinching;

        static float Zoom
        {
            get { if (zoom < 0) zoom = Mathf.Clamp(PlayerPrefs.GetFloat("ps2.zoom", 1f), ZoomMin, ZoomMax); return zoom; }
            set { zoom = Mathf.Clamp(value, ZoomMin, ZoomMax); }
        }

        /// <summary>The map is up (not a battle, a scene, the title or the naming).</summary>
        bool MapView => front == null && naming == null && battle == null && sceneMenu == null && !demo;

        void ZoomInput()
        {
            if (!MapView) { wasPinching = false; return; }
            // (the 3D overworld's fog of war: no zooming out past the explored land)
            bool capped = world3D != null && view3D && world3D.ZoomCapped;
            if (Ps2TouchPad.Pinching) { if (!(capped && Ps2TouchPad.Pinch < 1)) Zoom *= Ps2TouchPad.Pinch; }
            else if (wasPinching) { PlayerPrefs.SetFloat("ps2.zoom", Zoom); PlayerPrefs.Save(); }
            wasPinching = Ps2TouchPad.Pinching;
            float wheel = WheelSteps;
            if (wheel != 0 && !(capped && wheel < 0))
            {
                Zoom *= Mathf.Pow(1.1f, wheel);
                PlayerPrefs.SetFloat("ps2.zoom", Zoom);
            }
        }

        // ---- the 3D map's camera (not in the original) -------------------------------------------
        // Phone: two fingers twist to turn it (and pinch to zoom, above), one finger on the open
        // screen drags the view about, two quick taps put it back. Computer: the right mouse button
        // dragged (or Q / E) turns it, the left dragged moves the view, a middle double click or
        // Home puts it back. Walking eases the view back onto the party.
        Vector3 mouseWas;
        bool mouseDragging;
        float middleWas = -1;

        void CameraInput()
        {
            if (world3D == null || !MapView || !(Town3D || Field3D)) { mouseDragging = false; return; }
            float dt = Time.unscaledDeltaTime;
            if (Ps2TouchPad.Pinching) world3D.Yaw += Ps2TouchPad.Twist;
            else if (Ps2TouchPad.Drag != Vector2.zero) world3D.PanBy(Ps2TouchPad.Drag);
            if (Ps2TouchPad.DoubleTap) world3D.ResetView();
            if (Input.touchCount == 0)
            {
                var m = Input.mousePosition;
                var delta = m - mouseWas;
                bool overPad = Ps2TouchPad.OnControls(new Vector2(m.x, Screen.height - m.y));
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) mouseDragging = !overPad;
                if (mouseDragging && Input.GetMouseButton(1)) world3D.Yaw += delta.x * 0.3f;
                else if (mouseDragging && Input.GetMouseButton(0)) world3D.PanBy(new Vector2(delta.x, delta.y));
                if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) mouseDragging = false;
                if (Input.GetMouseButtonDown(2))
                {
                    if (Time.unscaledTime - middleWas < 0.35f) { world3D.ResetView(); middleWas = -1; }
                    else middleWas = Time.unscaledTime;
                }
                mouseWas = m;
            }
            if (Input.GetKey(KeyCode.Q)) world3D.Yaw -= 90 * dt;
            if (Input.GetKey(KeyCode.E)) world3D.Yaw += 90 * dt;
            if (Input.GetKeyDown(KeyCode.Home)) world3D.ResetView();
            world3D.Yaw = Mathf.Repeat(world3D.Yaw + 180, 360) - 180;
        }

        void Layout(out Rect r, out float scale, out int mx, out int my, out Rect ext, bool zoomed = true)
        {
            bool fill = Ps2Art.FillScreen;
            // on a phone the touch controls take the bottom of the screen; the picture may then
            // scale by any amount (whole steps leave too much unused on phone screens)
            float room = fill ? 0 : Ps2TouchPad.Shown ? Ps2TouchPad.Height + 8 : 140;
            float fit = Mathf.Min(Screen.width / (float)W, (Screen.height - room) / (float)H);
            scale = Ps2TouchPad.Shown || fill ? Mathf.Max(1f, fit) : Mathf.Max(1f, Mathf.Floor(fit));
            // sideways: the picture in the middle, the full height (the controls either side)
            float top = fill ? (Screen.height - H * scale) / 2 :
                        Ps2TouchPad.Shown ? (Ps2TouchPad.Landscape ? (Screen.height - H * scale) / 2 : 24) : 4;
            if (zoomed && MapView && Zoom != 1f)
            {   // zoomed about the picture's middle
                float cy = top + H * scale / 2;
                scale *= Zoom;
                top = cy - H * scale / 2;
            }
            if (fill && BattleTall)
            {   // the picture larger (the windows not: zoomed false), its party line on the bottom boxes (DrawBattleFilled)
                float boxTop = BattleBoxTop(scale);
                if (zoomed) scale *= BattleZoom(scale);
                top = boxTop - 168 * scale;
            }
            if (fill) top = Mathf.Round(top);       // whole pixels: no row left between the picture and the margins
            float left = (Screen.width - W * scale) / 2;
            if (fill) left = Mathf.Round(left);
            r = new Rect(left, top, W * scale, H * scale);
            mx = my = 0;
            if (fill)
            {
                mx = Math.Min(640, Mathf.CeilToInt(Math.Max(0, Math.Max(r.x, Screen.width - r.xMax)) / scale));
                my = Math.Min(640, Mathf.CeilToInt(Math.Max(0, Math.Max(r.y, Screen.height - r.yMax)) / scale));
            }
            ext = new Rect(r.x - mx * scale, r.y - my * scale, (W + 2 * mx) * scale, (H + 2 * my) * scale);
        }

        /// <summary>The fade's state, for the margins: they are covered by black or white this much.</summary>
        (Color c, float a) MarginFade()
        {
            float k = Mathf.Clamp01(fadeK / (float)FadeFrames);
            switch (fadeStage)
            {
                case Fade.Out: return (Color.black, k);
                case Fade.InFromBlack: return (Color.black, 1 - k);
                case Fade.OutToWhite: return (Color.white, k);
                case Fade.InFromWhite: return (Color.white, 1 - k);
            }
            return (Color.black, 0);
        }

        bool AroundFrozen => fadeStage == Fade.Out || fadeStage == Fade.OutToWhite;

        /// <summary>A 320 x 224 picture (Ps2Art.Screen) as a texture, for the margins.</summary>
        Texture2D BackTexture(string key)
        {
            if (key == null) return null;
            if (backTex.TryGetValue(key, out var t)) return t;
            var img = Ps2Art.Screen(key);
            if (img != null)
            {
                t = new Texture2D(img.w, img.h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[img.w * img.h];
                for (int y = 0; y < img.h; y++) Array.Copy(img.px, y * img.w, px, (img.h - 1 - y) * img.w, img.w);
                t.SetPixels32(px);
                t.Apply(false, true);
            }
            backTex[key] = t;
            return t;
        }

        /// <summary>The battle backdrop as the original shows it while the party is hurt: its colour 0 red ($000E).</summary>
        Texture2D RedBattleBack()
        {
            if (backTex.TryGetValue("battle.red", out var t)) return t;
            var img = Ps2Art.Screen("battle");
            if (img != null)
            {
                var px = new Color32[img.w * img.h];
                for (int y = 0; y < img.h; y++) Array.Copy(img.px, y * img.w, px, (img.h - 1 - y) * img.w, img.w);
                var back = Backdrop();
                var red = new Color32(238, 0, 0, 255);
                for (int i = 0; i < px.Length; i++)
                    if (px[i].r == back.r && px[i].g == back.g && px[i].b == back.b) px[i] = red;
                t = new Texture2D(img.w, img.h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                t.SetPixels32(px);
                t.Apply(false, true);
            }
            backTex["battle.red"] = t;
            return t;
        }

        /// <summary>The mean colour of a picture's left and right edges (a plain fill beside it).</summary>
        static Color32 EdgeColour(Ps2Image art)
        {
            if (edgeColours.TryGetValue(art, out var c)) return c;
            long r = 0, gr = 0, b = 0, n = 0;
            for (int y = 0; y < art.h; y++)
                foreach (int x in new[] { 0, 1, 2, art.w - 3, art.w - 2, art.w - 1 })
                {
                    var p = art.px[y * art.w + x];
                    r += p.r; gr += p.g; b += p.b; n++;
                }
            c = new Color32((byte)(r / n), (byte)(gr / n), (byte)(b / n), 255);
            edgeColours[art] = c;
            return c;
        }
        static readonly Dictionary<Ps2Image, Color32> edgeColours = new Dictionary<Ps2Image, Color32>();

        void SetAroundBack(Texture2D tex, Color tint, bool ground = false)
        {
            if (AroundFrozen) return;
            aroundMode = tex != null ? Around.Back : Around.Black;
            aroundBack = tex;
            aroundTint = tint;
            aroundGround = ground;
        }

        void SetAround(Around mode, Color32 solid = default)
        {
            if (AroundFrozen) return;
            aroundMode = mode;
            aroundSolid = solid;
        }

        /// <summary>The map's margins: its blocks around the picture (or, on a gen2 field at full
        /// size, only the sprites gen2 has no picture of), black past the edges of a map that
        /// does not wrap; the people in them are added by Draw.</summary>
        void BeginAroundMap(int camX, int camY, bool hi)
        {
            Layout(out _, out _, out amx, out amy, out _);
            aw = W + 2 * amx; ah = H + 2 * amy;
            if (around.Length != aw * ah) { around = new Color32[aw * ah]; aroundRows = new Color32[aw * ah]; }
            aroundHi = hi;
            if (hi) { Array.Clear(around, 0, around.Length); return; }
            if (!Ps2Art.DrawMap(game.Game, around, aw, ah, camX - amx, camY - amy, false))
                for (int i = 0; i < around.Length; i++) around[i] = new Color32(0, 0, 0, 255);
            BlackOutside(camX, camY);
        }

        void BlackOutside(int camX, int camY)
        {
            var g = game.Game;
            if (g.scroll_mode == 0) return;                  // the map wraps
            int mw = g.camera_max_x, mh = g.camera_max_y;
            var black = new Color32(0, 0, 0, 255);
            for (int y = 0; y < ah; y++)
            {
                int wy = camY - amy + y;
                bool rowOut = wy < 0 || wy >= mh;
                for (int x = 0; x < aw; x++)
                {
                    int wx = camX - amx + x;
                    if (rowOut || wx < 0 || wx >= mw) around[y * aw + x] = black;
                }
            }
        }

        void EndAroundMap(int camX, int camY, bool drawnBlocks)
        {
            if (!aroundHi && drawnBlocks)
            {
                Ps2Art.DrawMap(game.Game, around, aw, ah, camX - amx, camY - amy, true);    // roofs, treetops
                BlackOutside(camX, camY);
            }
            if (whiteFade > 0 && !aroundHi) Whiten(around, whiteFade);
            if (aroundTex == null || aroundTex.width != aw || aroundTex.height != ah)
            {
                if (aroundTex != null) Destroy(aroundTex);
                aroundTex = new Texture2D(aw, ah, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            }
            for (int y = 0; y < ah; y++) Array.Copy(around, y * aw, aroundRows, (ah - 1 - y) * aw, aw);
            aroundTex.SetPixels32(aroundRows);
            aroundTex.Apply(false);
            aroundMode = Around.Map;
        }

        /// <summary>The background picture `tex` (its part `uv` is the game's picture, drawn at
        /// `core`) carried out to `ext`: each margin is the picture's edge, mirrored.</summary>
        static void DrawMirrored(Texture2D tex, Rect uv, Rect core, Rect ext)
        {
            float L = core.x - ext.x, R = ext.xMax - core.xMax, T = core.y - ext.y, B = ext.yMax - core.yMax;
            float swL = uv.width * Mathf.Min(1, L / core.width), swR = uv.width * Mathf.Min(1, R / core.width);
            float shT = uv.height * Mathf.Min(1, T / core.height), shB = uv.height * Mathf.Min(1, B / core.height);
            var xs = new[] { (ext.x, L, uv.x + swL, -swL), (core.x, core.width, uv.x, uv.width), (core.xMax, R, uv.xMax, -swR) };
            var ys = new[] { (ext.y, T, uv.yMax, -shT), (core.y, core.height, uv.y, uv.height), (core.yMax, B, uv.y + shB, -shB) };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    if (i == 1 && j == 1) continue;
                    var (dx, dw, ux, uw) = xs[i];
                    var (dy, dh, uy, uh) = ys[j];
                    if (dw <= 0 || dh <= 0) continue;
                    GUI.DrawTextureWithTexCoords(new Rect(dx, dy, dw, dh), tex, new Rect(ux, uy, uw, uh), false);
                }
        }

        /// <summary>A fight's background picture `tex` (drawn at `core`) carried out to `ext`: above
        /// it, its top edge stretched up (the sky, or the ceiling, going on); below it, its bottom
        /// strip (the ground) again and again, every other one upside down so they meet; at the
        /// sides, mirrored as DrawMirrored does. Not in the original.</summary>
        static void DrawSkyGround(Texture2D tex, Rect core, Rect ext)
        {
            const float Sky = 2f / 448, Ground = 1f / 6;               // of the picture's height
            float L = core.x - ext.x, R = ext.xMax - core.xMax, T = core.y - ext.y, B = ext.yMax - core.yMax;
            float swL = Mathf.Min(1, L / core.width), swR = Mathf.Min(1, R / core.width);
            var xs = new[] { (ext.x, L, swL, -swL), (core.x, core.width, 0f, 1f), (core.xMax, R, 1f, -swR) };
            foreach (var (dx, dw, ux, uw) in xs)
            {
                if (dw <= 0) continue;
                if (ux != 0 || uw != 1)                                // the side, beside the picture
                    GUI.DrawTextureWithTexCoords(new Rect(dx, core.y, dw, core.height), tex, new Rect(ux, 0, uw, 1), false);
                // (each a pixel under the picture, so no row is left between them)
                if (T > 0) GUI.DrawTextureWithTexCoords(new Rect(dx, ext.y, dw, T + 1), tex, new Rect(ux, 1, uw, -Sky), false);
                float band = core.height * Ground;
                bool flip = true;                                      // the first one mirrors the picture's own bottom
                // on whole pixels, each a pixel over the next (no row left between them)
                for (float y = core.yMax - 1; y < ext.yMax; y += band, flip = !flip)
                {
                    float y0 = Mathf.Floor(y), h = Mathf.Min(Mathf.Ceil(y + band) + 1, Mathf.Ceil(ext.yMax)) - y0;
                    float part = Mathf.Min(Ground, Ground * h / band);
                    // flipped: from the picture's bottom edge up; else from the strip's top edge down
                    var uv = flip ? new Rect(ux, part, uw, -part) : new Rect(ux, Ground - part, uw, part);
                    GUI.DrawTextureWithTexCoords(new Rect(dx, y0, dw, h), tex, uv, false);
                }
            }
        }

        /// <summary>The margins, drawn under the game's picture.</summary>
        void DrawAround(Rect r, float scale, int mx, int my, Rect ext)
        {
            var was = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = was;
            switch (aroundMode)
            {
                case Around.Map:
                    if (aroundTex == null) break;
                    if (aroundHi && fieldHiRes)
                    {
                        // gen2's field at full size: the part of its picture inside the map
                        float fw = fieldBack.width / 2f, fh = fieldBack.height / 2f;
                        float x0 = Mathf.Max(0, fieldCamX - mx), y0 = Mathf.Max(0, fieldCamY - my);
                        float x1 = Mathf.Min(fw, fieldCamX - mx + W + 2 * mx), y1 = Mathf.Min(fh, fieldCamY - my + H + 2 * my);
                        if (x1 > x0 && y1 > y0)
                        {
                            var dst = new Rect(ext.x + (x0 - (fieldCamX - mx)) * scale, ext.y + (y0 - (fieldCamY - my)) * scale, (x1 - x0) * scale, (y1 - y0) * scale);
                            var uv = new Rect(x0 / fw, 1f - y1 / fh, (x1 - x0) / fw, (y1 - y0) / fh);
                            GUI.DrawTextureWithTexCoords(dst, fieldBack, uv, false);
                        }
                    }
                    GUI.DrawTexture(ext, aroundTex, ScaleMode.StretchToFill, true);
                    break;
                case Around.Back:
                    if (aroundBack == null) break;
                    GUI.color = aroundTint;
                    if (aroundGround) DrawSkyGround(aroundBack, r, ext);
                    else DrawMirrored(aroundBack, new Rect(0, 0, 1, 1), r, ext);
                    GUI.color = was;
                    break;
                case Around.Solid:
                    GUI.color = aroundSolid;
                    GUI.DrawTexture(ext, Texture2D.whiteTexture);
                    GUI.color = was;
                    break;
            }
            var (fc, fa) = MarginFade();
            if (fa > 0)
            {
                GUI.color = new Color(fc.r, fc.g, fc.b, fa);
                GUI.DrawTexture(ext, Texture2D.whiteTexture);
                GUI.color = was;
            }
        }
        // the kinds of people and animals gen2 draws a shadow under (not chests, doors and the like)
        /// <summary>The flat things that turn to face the 3D camera (effects, the scooter); the rest - doors,
        /// chests - stand still as drawn (owner 2026-12-15: they looked to spin with the camera).</summary>
        static readonly string[] FacesCamera = { "explosion", "pouring_water", "jet_scooter" };
        static readonly string[] Shadowed = { "young_man", "young_woman", "old_man", "child", "dezolian", "motavian",
                                              "musk_cat", "esper", "earthman" };

        void Draw()
        {
            hiRes.Clear();
            fieldHiRes = false;
            battleHiRes = false;
            view3D = false;
            if (naming != null) { SetAround(Around.Black); PaintBack("black"); Present(); return; }   // the original names the hero on black
            if (front != null)
            {
                Ps2Image art = Ps2Art.Screen(front.Picture) ?? Ps2Art.Picture(front.Picture);
                var dark = new Color32(0, 0, 0, 255);
                // a picture building up or dissolving tile by tile (asm: ArtGradualFill / Clear)
                if (front != fadeFront || front.PageIndex != fadePage) { fadeFront = front; fadePage = front.PageIndex; fadeStart = Time.unscaledTime; }
                float shown = front.Fade == 0 ? 1f : Mathf.Clamp01((Time.unscaledTime - fadeStart) / FadeSeconds);
                if (front.Fade < 0) shown = 1f - shown;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        bool on = art != null && x < art.w && y < art.h && (front.Fade == 0 || TileOrder(x >> 3, y >> 3) < shown);
                        pixels[(H - 1 - y) * W + x] = on ? art.px[y * art.w + x] : dark;
                    }
                screen.SetPixels32(pixels);
                screen.Apply(false);
                // what was last shown, for the fade into what comes next (the title fades out onto
                // the demo's map, as the original's palette fade does: asm MoveToOpeningScreen)
                for (int y = 0; y < H; y++) Array.Copy(pixels, (H - 1 - y) * W, lastShown, y * W, W);
                shownKey = "front";
                if ((front.Fade == 0 || front.Fade > 0 && shown >= 1f) && (Ps2Art.TitleHi(front.Picture) ?? Ps2Art.Gen2Texture(front.Picture)) is Texture2D big)
                {
                    hiRes.Add((big, 0, 0, W, H));
                    // the title's blinking words over it, at their place (gen_title_hi.py)
                    if (front.Picture.EndsWith("_push") && Ps2Art.TitleHi(front.Picture) != null && Ps2Art.TitlePush() is Texture2D words)
                    {
                        if (Ps2Art.Gen2) hiRes.Add((words, 7, 135, 138, 10));
                        else hiRes.Add((words, 89, 192, 136, 8));
                    }
                }
                if (front.Kind == FrontKind.Title && art != null)
                    SetAround(Around.Solid, EdgeColour(art));      // the title's words would show mirrored
                else if (front.Fade == 0 || front.Fade > 0 && shown >= 1f)
                    SetAroundBack(Ps2Art.Gen2Texture(front.Picture) ?? BackTexture(Ps2Art.Screen(front.Picture) != null ? front.Picture : null), Color.white);
                else SetAround(Around.Black);
                return;
            }
            if (battle != null) { PaintBattle(); Stale3D(); return; }
            if (sceneMenu != null) { PaintScene(); Stale3D(); return; }
            if (MapNumber() != tileMap) LoadTiles();
            if (mapW <= 0 || mapH <= 0) return;
            Ps2.ps2_get_camera(game.Game, out int camX, out int camY, out _, out _);
            int rawCamX = camX, rawCamY = camY;
            int[] shake = new int[4];
            Ps2.ps2_get_screen_shake(game.Game, shake);
            camX += shake[3]; camY += shake[1];

            // a gen2 field at full size, when nothing is fading or changing (else at the screen's)
            bool hiField = !showTiles && game.Game.gen2 != null && fadeStage == Fade.None && whiteFade <= 0 &&
                           shownKey == ScreenKey() && !mapReloaded &&
                           Ps2Gen2Fields.FullSize(game.Game.gen2.key, out fieldBack, out fieldTop);
            if (hiField) for (int i = 0; i < screenTop.Length; i++) screenTop[i] = default;   // the actors alone first

            // the map: assembled from its blocks (G shows the collision tiles instead)
            bool drawn = !hiField && !showTiles && Ps2Art.DrawMap(game.Game, screenTop, W, H, camX, camY, false);
            if (!drawn && !hiField) DrawTiles(camX, camY);
            bool fillMap = Ps2Art.FillScreen && !showTiles && !AroundFrozen;
            if (fillMap) BeginAroundMap(camX, camY, hiField);
            fieldCamX = camX; fieldCamY = camY;

            // actors, back to front (higher on screen first)
            drawOrder.Clear();
            var gm = game.Game;
            for (int slot = 0; slot < Ps2Session.ActorSlots; slot++)
            {
                if (!game.GetActor(slot, out actors[slot])) continue;
                if (fillMap)
                {
                    // fill screen: everyone near enough to show in the margins, placed from where
                    // they are on the map (the engine works out screen places for its picture only)
                    if ((actors[slot].Flags & ActorFlags.Hidden) != 0) continue;
                    int dx = actors[slot].x - rawCamX, dy = actors[slot].y - rawCamY;
                    if (gm.scroll_mode == 0 && gm.camera_max_x > 0 && gm.camera_max_y > 0)
                    {   // a map that wraps: the nearer way round
                        int mw = gm.camera_max_x, mh = gm.camera_max_y;
                        dx = ((dx % mw) + mw + mw / 2) % mw - mw / 2;
                        dy = ((dy % mh) + mh + mh / 2) % mh - mh / 2;
                    }
                    bool inside = (actors[slot].Flags & ActorFlags.OnScreen) != 0;
                    if (!inside && (dx < -amx - 48 || dx > W + amx + 48 || dy < -amy - 48 || dy > H + amy + 64)) continue;
                    if (!inside) { actors[slot].screenX = dx + 128; actors[slot].screenY = dy + 128; }
                }
                else if ((actors[slot].Flags & ActorFlags.OnScreen) == 0) continue;
                drawOrder.Add(slot);
            }
            drawOrder.Sort((p, q) => actors[p].screenY != actors[q].screenY ? actors[p].screenY.CompareTo(actors[q].screenY) : q.CompareTo(p));
            if (demo) drawOrder.Clear();                       // the demo shows the land only
            hiSprites.Clear();
            partyTex = hiField ? Ps2Gen2Fields.Party() : null;
            if (partyTex != null) Array.Clear(partyLayer, 0, partyLayer.Length);
            if (partyTex != null)                              // gen2's pictures on the map, under everyone
                foreach (var (name, dy, dx, dh, dw, need) in game.Game.gen2.decor)
                    if (Array.TrueForAll(need, k => game.Game.flags[k] != 0) && Ps2Gen2Fields.Decor(name) is Texture2D dtex)
                        hiSprites.Add((dtex, new Rect(0, 0, 1, 1), dx - camX, dy - camY, dw, dh));
            foreach (int slot in drawOrder)
            {
                var a = actors[slot];
                int sx = a.screenX - 128, sy = a.screenY - 128;
                int character = slot < 16 ? Ps2.ps2_get_party_member(game.Game, slot) : 0;
                if (partyTex != null && (a.id == Ids.OBJ_MAP_CHARACTER || a.id == Ids.OBJ_FOLLOWING_CHARACTER) &&
                    Ps2Art.Sprite(a.id, character, a.frame, out var psheet, out int pcell))
                {
                    // gen2's party sprite (same cells as the party sheet), and the original's for the fades
                    Ps2Art.Blit(psheet, pcell, partyLayer, W, H, sx, sy);
                    if (fillMap && !hiField) Ps2Art.Blit(psheet, pcell, around, aw, ah, sx + amx, sy + amy);
                    int row = pcell / 12, col = pcell % 12;
                    float pw = partyTex.width, ph = partyTex.height;
                    hiSprites.Add((Ps2Gen2Battle.Shadow(), new Rect(0, 0, 1, 1), sx - 8, sy + 4, 16, 7));   // gen2's shadow
                    hiSprites.Add((partyTex, new Rect(col * 40 / pw, 1f - (row + 1) * 72 / ph, 40 / pw, 72 / ph), sx - 10, sy + 8 - 36, 20, 36));
                    continue;
                }
                // townspeople and other things gen2 draws (chests, doors, musk cats, espers...):
                // gen2's figure, one cell for each of the original sheet's frames, at half size,
                // standing where the original's would (gen_gen2_sprites.py)
                if (partyTex != null && Ps2Gen2Fields.People(Ps2Art.SheetFor(a.id)) is Texture2D ptex &&
                    Ps2Art.Sprite(a.id, character, a.frame, out var nsheet, out int ncell))
                {
                    Ps2Art.Blit(nsheet, ncell, partyLayer, W, H, sx, sy);
                    int cells = Math.Max(1, nsheet.frames), col = ncell % cells;
                    float cw = ptex.width / (float)cells / 2, ch = ptex.height / 2f;
                    if (Array.IndexOf(Shadowed, Ps2Art.SheetFor(a.id)) >= 0)
                        hiSprites.Add((Ps2Gen2Battle.Shadow(), new Rect(0, 0, 1, 1), sx - 8, sy + 4, 16, 7));
                    hiSprites.Add((ptex, new Rect(col / (float)cells, 0, 1f / cells, 1), sx - cw / 2, sy + 8 - ch, cw, ch));
                    continue;
                }
                // on gen2's map the throne and the cryogenic chamber are in the picture already
                if (game.Game.gen2 != null && (a.id == Ids.OBJ_LUTZ_CHAIR ||
                    a.id >= Ids.OBJ_CRYOGENIC_CHAMBER_PART1 && a.id <= Ids.OBJ_CRYOGENIC_CHAMBER_PART5)) continue;
                if (!showTiles && Ps2Art.Sprite(a.id, character, a.frame, out var sheet, out int cell))
                {
                    int k = MapTween(slot, sheet, cell, out int from);
                    if (from >= 0) Ps2Art.Blit(sheet, from, cell, k, screenTop, W, H, sx, sy);     // step 0: the old frame
                    else Ps2Art.Blit(sheet, cell, screenTop, W, H, sx, sy);
                    if (fillMap)
                    {
                        if (from >= 0) Ps2Art.Blit(sheet, from, cell, k, around, aw, ah, sx + amx, sy + amy);
                        else Ps2Art.Blit(sheet, cell, around, aw, ah, sx + amx, sy + amy);
                    }
                    continue;
                }
                if (a.id == Ids.OBJ_INVISIBLE_BLOCK || a.id == Ids.OBJ_INVISIBLE_BLOCK2) continue;
                var c = ActorColour(a.id, slot);
                if ((a.Flags & ActorFlags.Frozen) != 0) c = new Color32(255, 255, 255, 255);
                Fill(sx - 7, sy - 7, 14, 14, c);
                int dir = a.facing >= 9 ? 3 : a.facing >= 6 ? 2 : a.facing >= 3 ? 1 : 0;   // up, down, left, right
                int mx = dir == 2 ? -6 : dir == 3 ? 4 : -1, my = dir == 0 ? -6 : dir == 1 ? 4 : -1;
                Fill(sx + mx, sy + my, 2, 2, new Color32(20, 20, 20, 255));
            }

            if (hiField)
            {
                // the screen as the fades will need it, and the actors alone for drawing
                Array.Copy(screenTop, actorsLayer, actorsLayer.Length);
                Ps2Art.DrawMap(game.Game, screenTop, W, H, camX, camY, false);
                for (int i = 0; i < screenTop.Length; i++) if (actorsLayer[i].a != 0) screenTop[i] = actorsLayer[i];
                if (partyTex != null)
                    for (int i = 0; i < screenTop.Length; i++) if (partyLayer[i].a != 0) screenTop[i] = partyLayer[i];
                Ps2Art.DrawMap(game.Game, screenTop, W, H, camX, camY, true);
                float tw = fieldBack.width, th = fieldBack.height;
                fieldUv = new Rect(camX * 2 / tw, 1f - (camY * 2 + H * 2) / th, W * 2 / tw, H * 2 / th);
            }
            if (drawn) Ps2Art.DrawMap(game.Game, screenTop, W, H, camX, camY, true);   // roofs, treetops
            if (fillMap) EndAroundMap(camX, camY, drawn || game.Game.gen2 != null && !hiField);
            else if (!Ps2Art.FillScreen || showTiles) SetAround(Around.Black);
            if (whiteFade > 0) Whiten(screenTop, whiteFade);
            Present();
            if (hiField && fadeStage == Fade.None)
            {
                fieldHiRes = true;
                for (int y = 0; y < H; y++) Array.Copy(actorsLayer, y * W, pixels, (H - 1 - y) * W, W);
                screen.SetPixels32(pixels);
                screen.Apply(false);
            }
            if ((Town3D || Field3D) && fadeStage != Fade.Out && fadeStage != Fade.OutToWhite) Sync3D(camX, camY);
            else Stale3D();
        }

        // ---- the 3D mode (not in the original): a town drawn as a 3D scene (Ps2World3D) ----------
        Ps2World3D world3D;
        bool view3D, was3D;                 // the scene is what shows now; it was what last showed
        Color veil3D;                       // drawn over it: the fades
        Rect area3D;
        readonly Dictionary<Ps2Sheet, Texture2D> sheetTextures = new Dictionary<Ps2Sheet, Texture2D>();

        bool Town3D => Ps2Art.ThreeD && !showTiles && game.Game.gen2 == null
                       && (Ps2World3D.Covers(MapNumber()) || MapNumber() == Ids.MAP_MOTA_OVERWORLD   // (with the original's graphics, its own field too,
                           || !Ps2Art.Gen2 && (Ps2World3D.Dungeon(MapNumber())                       //  the dungeons, with the owner's floor textures,
                                               || MapNumber() == Ids.MAP_DEZOLIS_SKURE               //  the Dezolis overworld
                                               || MapNumber() == Ids.MAP_SKURE_B1 || MapNumber() == Ids.MAP_SKURE_B2));   //  and Skure under it)

        // the Motavia overworld: gen2's own field, its picture laid flat
        // (and the towns, gen2's own maps with its buildings as models: owner 2026-12-12)
        // (and a town, dungeon or overworld whose buildings or objects stand as models: field_NN_3d.txt)
        bool Field3D => Ps2Art.ThreeD && !showTiles && game.Game.gen2 != null && (MapNumber() == Ids.MAP_MOTA_OVERWORLD
                        || Ps2Gen2Fields.Has3D(game.Game.gen2.key));

        static Color Veil(Fade stage, int k, int white)
        {
            float t = Mathf.Clamp01(k / (float)FadeFrames);
            switch (stage)
            {
                case Fade.Out: return new Color(0, 0, 0, t);
                case Fade.OutToWhite: return new Color(1, 1, 1, t);
                case Fade.InFromBlack: return new Color(0, 0, 0, 1 - t);
                case Fade.InFromWhite: return new Color(1, 1, 1, 1 - t);
            }
            return white > 0 ? new Color(1, 1, 1, Mathf.Clamp01(white / (float)WhiteFadeFrames)) : Color.clear;
        }

        /// <summary>Fading out of a 3D town: the scene as it was left, under the fade.</summary>
        void Stale3D()
        {
            if (was3D && world3D != null && (fadeStage == Fade.Out || fadeStage == Fade.OutToWhite))
            {
                view3D = true;
                veil3D = Veil(fadeStage, fadeK, 0);
            }
            else was3D = false;
        }

        Texture2D SheetTexture(Ps2Sheet s)
        {
            if (sheetTextures.TryGetValue(s, out var t)) return t;
            t = new Texture2D(s.img.w, s.img.h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var px = new Color32[s.img.w * s.img.h];
            for (int y = 0; y < s.img.h; y++) Array.Copy(s.img.px, y * s.img.w, px, (s.img.h - 1 - y) * s.img.w, s.img.w);
            t.SetPixels32(px);
            t.Apply(false);
            return sheetTextures[s] = t;
        }

        /// <summary>Puts the town's scene as the game has it now: the party's models, everyone else as
        /// flat figures (gen2's where it has them, else the original's), and the camera over the
        /// engine's own view.</summary>
        void Sync3D(int camX, int camY)
        {
            if (world3D == null) world3D = new Ps2World3D();
            var g = game.Game;
            if (g.gen2 != null)
            {
                if (Ps2Gen2Fields.Has3D(g.gen2.key) &&
                    Ps2Gen2Fields.Town3D(g.gen2.key, out var townBack, out var townTop, out var buildings))
                    world3D.BuildField(g.gen2.key, townBack, townTop, buildings);
                else
                {
                    Ps2Gen2Fields.FullSize(g.gen2.key, out fieldBack, out fieldTop);
                    world3D.BuildField(g.gen2.key, fieldBack, fieldTop);
                }
                fieldHiRes = false;                       // the scene shows instead of the flat picture
            }
            else world3D.Build(g);
            world3D.Begin();
            if (g.gen2 != null)                           // gen2's pictures on the map
                foreach (var (name, dy, dx, dh, dw, need) in g.gen2.decor)
                    if (Array.TrueForAll(need, k => g.flags[k] != 0)) world3D.Lie(Ps2Gen2Fields.Decor(name), dx, dy, dw, dh);
            for (int slot = 0; slot < Ps2Session.ActorSlots && !demo; slot++)
            {
                if (!game.GetActor(slot, out var a) || (a.Flags & ActorFlags.Hidden) != 0) continue;
                var at = Smooth(slot, a.x, a.y);
                int character = slot < 16 ? Ps2.ps2_get_party_member(g, slot) : 0;
                // riding the Jet Scooter, the party is the scooter: the sea round it is explored too
                // (else an unexplored stretch of sea stayed all black)
                if (a.id == Ids.OBJ_JET_SCOOTER) world3D.Explore(a.x, a.y);
                if (a.id == Ids.OBJ_MAP_CHARACTER || a.id == Ids.OBJ_FOLLOWING_CHARACTER)
                {
                    if (a.id == Ids.OBJ_MAP_CHARACTER) world3D.Explore(a.x, a.y);   // the overworld's fog of war
                    // standing on the leader's own spot: only the leader shows, as in the original's picture
                    else if (game.GetActor(0, out var lead0) && Math.Abs((int)a.x - (int)lead0.x) < 2 && Math.Abs((int)a.y - (int)lead0.y) < 2) continue;
                    // the original's sprite, scaled up and made round, as the townspeople (its sheet's
                    // columns are down, up, left, right, 3 each)
                    if (Ps2Art.Sprite(a.id, character, a.frame, out var ps, out int pc))
                    {
                        int row = pc / 12 * 12, pcol = pc % 12 / 3, way = pcol == 0 ? 1 : pcol == 1 ? 0 : pcol;
                        var g2 = Ps2Art.Gen2 ? Ps2World3D.Gen2Sheet("party", ps) : null;     // (gen2's sprites with its graphics, the same cells)
                        if (g2 != null) world3D.PersonAt(slot, "gen2 hero " + (character & 7), g2, row + 1, row + 4, way, at.x, at.y + 2, ps, row + 1);
                        // (the original's graphics: the Tripo model made from the map sprite, where there is one)
                        else if (Ps2World3D.HasModel("m_" + (character & 7))) world3D.Party(slot, character, at.x, at.y + 2, a.facing, "m_");
                        else world3D.PersonAt(slot, "hero " + (character & 7), ps, row + 1, row + 4, way, at.x, at.y + 2);
                    }
                    continue;
                }
                if (!Ps2Art.Sprite(a.id, character, a.frame, out var sheet, out int cell)) continue;
                string key = Ps2Art.SheetFor(a.id);
                if (Ps2World3D.IsPerson(key))                 // (the original's picture scaled up, or gen2's with its graphics)
                {
                    bool turns = sheet.frames >= 12;
                    int front = turns ? 4 : 0, back = turns ? 1 : 0, way = turns ? cell % 12 / 3 : 1;
                    var g2 = Ps2Art.Gen2 ? Ps2World3D.Gen2Sheet("people_" + key, sheet) : null;
                    if (g2 != null) world3D.PersonAt(slot, "gen2 " + key, g2, front, back, way, at.x, at.y + 2, sheet, front);
                    // (the original's graphics: the Tripo model made from the owner's render, where there is one)
                    else if (!world3D.Townsperson(slot, key, at.x, at.y + 2, way)) world3D.PersonAt(slot, key, sheet, front, back, way, at.x, at.y + 2);
                    continue;
                }
                if (Ps2Art.Gen2 && Ps2Gen2Fields.People(key) is Texture2D ptex)
                {
                    int cells = Math.Max(1, sheet.frames), col = cell % cells;
                    // the chests as models, shut or open (owner 2026-12-15)
                    if ((key == "mota_chest" || key == "dezo_chest") &&
                        world3D.Prop(slot, col == 0 ? "g2o_ch_closed" : "g2o_ch_open", at.x, at.y + 2, ptex.width / (float)cells / 2 * 0.9f)) continue;
                    world3D.Flat(slot, ptex, new Rect(col / (float)cells, 0, 1f / cells, 1), at.x, at.y + 2,
                                 ptex.width / (float)cells / 2, ptex.height / 2f, Array.IndexOf(Shadowed, key) >= 0, Array.IndexOf(FacesCamera, key) < 0);
                }
                else
                {
                    float tw = sheet.img.w, th = sheet.img.h, high = sheet.cellH - sheet.padBottom;
                    int cx = cell % sheet.cols * sheet.cellW, cy = cell / sheet.cols * sheet.cellH;
                    world3D.Flat(slot, SheetTexture(sheet), new Rect(cx / tw, 1f - (cy + high) / th, sheet.cellW / tw, high / th),
                                 at.x, at.y + Ps2Art.SpriteBottom(sheet.key), sheet.cellW, high, false, Array.IndexOf(FacesCamera, key) < 0);
                }
            }
            world3D.End();
            bool fill = Ps2Art.FillScreen;
            Layout(out var r, out float scale, out _, out _, out _, fill);
            area3D = fill ? new Rect(0, 0, Screen.width, Screen.height) : r;
            // the view follows the original's camera, which stops at the map's edges for a screen 320
            // wide: on a narrower or closer view the party would walk to the edge of it and off, so
            // the view goes with the leader once it is a fifth of the view from the middle
            Vector2 cam = new Vector2(camX, camY);
            if (cameraKept && Mathf.Abs(camX - cameraWas.x) <= 24 && Mathf.Abs(camY - cameraWas.y) <= 24) cam = Vector2.Lerp(cameraWas, cam, smoothK);
            float lookX = cam.x + W / 2f, lookY = cam.y + H / 2f, across3D = fill ? Screen.width / scale : W / Zoom;
            if (game.GetActor(0, out var lead3D))
            {
                float mx = across3D * 0.2f, my = across3D * area3D.height / Mathf.Max(1f, area3D.width) * 0.2f;
                var lead = Smooth(0, lead3D.x, lead3D.y);
                lookX = Mathf.Clamp(lookX, lead.x - mx, lead.x + mx);
                lookY = Mathf.Clamp(lookY, lead.y - my, lead.y + my);
            }
            world3D.Aim(lookX, lookY, across3D, area3D);
            view3D = was3D = true;
            veil3D = Veil(fadeStage, fadeK, whiteFade);
        }

        // In-between frames on the map. The engine only says which frame an actor shows now, so
        // when it changes the picture goes over from the old frame to the new one in as long as
        // the old one was shown (at most MapTweenMax frames), a new picture every 2 frames: the
        // pose runs that much behind, and always ends on the engine's own frame.
        const int MapTweenMax = 12;
        readonly (string sheet, int cell, int from, long at, int hold)[] mapTweens = new (string, int, int, long, int)[64];

        int MapTween(int slot, Ps2Sheet sheet, int cell, out int from)
        {
            from = -1;
            if (slot < 0 || slot >= mapTweens.Length) return 0;
            ref var m = ref mapTweens[slot];
            if (m.sheet != sheet.key) m = (sheet.key, cell, -1, frames, MapTweenMax);
            else if (m.cell != cell)
            {
                int held = (int)Math.Min(MapTweenMax, frames - m.at);
                m = (m.sheet, cell, Ps2Art.HasTween(m.sheet, m.cell, cell) && held >= 2 ? m.cell : -1, frames, held);
            }
            if (m.from < 0 || frames < m.at) { m.from = -1; return 0; }
            long el = (frames - m.at) & ~1L;
            if (el >= m.hold) { m.from = -1; return 0; }
            from = m.from;
            int k = (int)(el * Ps2Art.TweenSteps / m.hold);
            return Math.Max(0, Math.Min(Ps2Art.TweenSteps - 1, k));
        }

        /// <summary>The fade into a battle (asm: loc_634E): for 21 frames every colour of the map
        /// steps one level (of 8) towards white, its red first, then its green, then its blue.</summary>
        static void Whiten(Color32[] px, int steps)
        {
            for (int i = 0; i < px.Length; i++)
            {
                int left = steps;
                byte Up(byte v)
                {
                    int level = System.Math.Min(7, (v + 17) / 34), add = System.Math.Min(left, 7 - level);
                    left -= add;
                    return add == 0 ? v : (byte)((level + add) * 34);
                }
                var c = px[i];
                c.r = Up(c.r); c.g = Up(c.g); c.b = Up(c.b);
                px[i] = c;
            }
        }

        // ---- fades between screens (asm: PaletteFadeFrom, PaletteFadeTo, loc_62CC) -------------
        // Entering a map, a scene or a battle, the original fades the old picture out to black
        // over 21 frames (each colour losing a level of red, else of green, else of blue, a
        // frame), then the new one in from black (gaining blue first, then green, then red); a
        // battle comes in from white instead (after the fade to white), losing blue, then green,
        // then red. The game waits meanwhile.

        enum Fade { None, Out, OutToWhite, InFromBlack, InFromWhite }
        bool throughWhite, mapReloaded;
        const int FadeFrames = 21;
        Fade fadeStage;
        int fadeK;
        bool fromWhite;
        string shownKey;
        readonly Color32[] lastShown = new Color32[W * H];
        readonly Color32[] fadeFrom = new Color32[W * H];

        /// <summary>What kind of picture is up: a new one starts a fade.</summary>
        string ScreenKey() => battle != null ? "battle" : sceneMenu != null ? "scene" : "map " + MapNumber();

        void Transition()
        {
            string key = ScreenKey();
            if (shownKey != null && (key != shownKey || mapReloaded) && fadeStage == Fade.None)
            {
                fadeK = 0;
                if (fromWhite) fadeStage = Fade.InFromWhite;
                else { fadeStage = throughWhite ? Fade.OutToWhite : Fade.Out; Array.Copy(lastShown, fadeFrom, fadeFrom.Length); }
                fromWhite = false;
            }
            shownKey = key;
            mapReloaded = false;
            if (fadeStage == Fade.None) { Array.Copy(screenTop, lastShown, lastShown.Length); return; }
            if (fadeStage == Fade.Out)
                for (int i = 0; i < screenTop.Length; i++) screenTop[i] = Darker(fadeFrom[i], fadeK);
            else if (fadeStage == Fade.OutToWhite)
            {
                Array.Copy(fadeFrom, screenTop, screenTop.Length);
                Whiten(screenTop, fadeK);
            }
            else
                for (int i = 0; i < screenTop.Length; i++)
                    screenTop[i] = fadeStage == Fade.InFromBlack ? FromBlack(screenTop[i], fadeK) : FromWhite(screenTop[i], fadeK);
        }

        void AdvanceFade(int n)
        {
            fadeK += n;
            if (fadeK < FadeFrames) return;
            if (fadeStage == Fade.Out) { fadeStage = Fade.InFromBlack; fadeK = 0; }
            else if (fadeStage == Fade.OutToWhite) { fadeStage = Fade.InFromWhite; fadeK = 0; throughWhite = false; }
            else fadeStage = Fade.None;
        }

        static int Level(byte v) => (v * 7 + 127) / 255;
        static byte Byte(int level) => (byte)(level * 255 / 7);

        /// <summary>A colour after k frames of PaletteDecreaseColor: red goes first, then green, then blue.</summary>
        static Color32 Darker(Color32 c, int k)
        {
            int r = Level(c.r), g = Level(c.g), b = Level(c.b);
            int r2 = Math.Max(0, r - k); k -= r - r2;
            int g2 = Math.Max(0, g - k); k -= g - g2;
            int b2 = Math.Max(0, b - k);
            return new Color32(r2 == r ? c.r : Byte(r2), g2 == g ? c.g : Byte(g2), b2 == b ? c.b : Byte(b2), 255);
        }

        /// <summary>A colour k frames into PaletteAddColor from black: blue comes first, then green, then red.</summary>
        static Color32 FromBlack(Color32 c, int k)
        {
            int r = Level(c.r), g = Level(c.g), b = Level(c.b);
            int b2 = Math.Min(b, k); k -= b2;
            int g2 = Math.Min(g, k); k -= g2;
            int r2 = Math.Min(r, k);
            return new Color32(r2 == r ? c.r : Byte(r2), g2 == g ? c.g : Byte(g2), b2 == b ? c.b : Byte(b2), 255);
        }

        /// <summary>A colour k frames into loc_6302 from white: blue drops first, then green, then red.</summary>
        static Color32 FromWhite(Color32 c, int k)
        {
            int r = Level(c.r), g = Level(c.g), b = Level(c.b);
            int b2 = Math.Max(b, 7 - k); k -= 7 - b2;
            int g2 = Math.Max(g, 7 - k); k -= 7 - g2;
            int r2 = Math.Max(r, 7 - k);
            return new Color32(r2 == r ? c.r : Byte(r2), g2 == g ? c.g : Byte(g2), b2 == b ? c.b : Byte(b2), 255);
        }

        const int WhiteFadeFrames = 21;
        int whiteFade = -1;                     // frames into the fade before a battle, -1: none

        void DrawTiles(int camX, int camY)
        {
            for (int sy = 0; sy < H; sy++)
            {
                int wy = ((camY + sy) % mapH + mapH) % mapH;
                int row = (wy >> 4) * tilesW;
                for (int sx = 0; sx < W; sx++)
                {
                    int wx = ((camX + sx) % mapW + mapW) % mapW;
                    var c = TileColour(tiles[row + (wx >> 4)]);
                    if ((wx & 15) == 0 || (wy & 15) == 0) { c.r = (byte)(c.r * 7 / 8); c.g = (byte)(c.g * 7 / 8); c.b = (byte)(c.b * 7 / 8); }
                    screenTop[sy * W + sx] = c;
                }
            }
        }

        /// <summary>A window at (x, y) on the 320x224 screen.</summary>
        void Window(Rect r, float scale, float x, float y, float w, float h, string text)
        {
            if (measuring) { measured.Add(new Rect(x, y, w, h)); windowPad = 8; messageNext = false; return; }
            if (placed != null && placedAt < placed.Count)
            {   // a scene filling the screen: this window where DrawSceneFilled put it, at its size
                var t = placed[placedAt++];
                scale = t.s;
                r = new Rect(t.x - x * t.s, t.y - y * t.s, W * t.s, H * t.s);
            }
            if (boxStyle == null)
            {
                boxStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, richText = true, wordWrap = true, font = GameFont };
                boxStyle.normal.background = null;          // the window is drawn below; no skin shading over it
            }
            boxStyle.fontSize = (int)(8 * scale);           // the game's letters are 8 pixels
            int padX = (int)(windowPad * scale);
            boxStyle.padding = new RectOffset(padX, padX, (int)(6 * scale), (int)(6 * scale));
            boxStyle.normal.textColor = boxStyle.hover.textColor = boxStyle.active.textColor = boxStyle.focused.textColor = Color.white;   // the same under the mouse
            var wr = new Rect(r.x + x * scale, r.y + y * scale, w * scale, h * scale);
            var old = GUI.color;
            // the original's window tiles (measured from the reference video, colours from the
            // party palette): blue inside; top and bottom edges white, light grey, dark grey from
            // top to bottom; left and right edges dark, dark, light, light, white from left to right
            GUI.color = WinBlue;
            GUI.DrawTexture(wr, Texture2D.whiteTexture);
            Color[] rows = { WinWhite, WinLight, WinDark }, cols = { WinDark, WinDark, WinLight, WinLight, WinWhite };
            for (int i = 0; i < 3; i++)
            {
                GUI.color = rows[i];
                GUI.DrawTexture(new Rect(wr.x, wr.y + i * scale, wr.width, scale), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(wr.x, wr.yMax - (3 - i) * scale, wr.width, scale), Texture2D.whiteTexture);
            }
            for (int i = 0; i < 5; i++)
            {
                GUI.color = cols[i];
                GUI.DrawTexture(new Rect(wr.x + i * scale, wr.y + scale, scale, wr.height - scale), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(wr.xMax - (5 - i) * scale, wr.y + scale, scale, wr.height - scale), Texture2D.whiteTexture);
            }
            GUI.color = old;
            if (messageNext && Event.current.type == EventType.Repaint) messageRects.Add(ToScreen(wr));
            messageNext = false;
            if (text.IndexOf(Chosen) >= 0 || text.IndexOf(Choice) >= 0) MenuLines(wr, scale, text);
            else if (!Columns(wr, scale, w, text)) GUI.Label(wr, text, boxStyle);
            windowPad = 8;
        }

        float windowPad = 8;            // side margin of the next window drawn (back to 8 after it)

        void NarrowWindow(Rect r, float scale, float x, float y, float w, float h, string text)
        {
            windowPad = 4;
            Window(r, scale, x, y, w, h, text);
        }

        GUIStyle cellStyle;

        // the window colours (party palette, line 0: 1 white, 5 light grey, 6 dark grey, 11 blue)
        static readonly Color WinWhite = new Color32(0xFC, 0xFC, 0xFC, 0xFF), WinLight = new Color32(0xB4, 0xB4, 0xB4, 0xFF),
                              WinDark = new Color32(0x90, 0x90, 0x90, 0xFF), WinBlue = new Color32(0x00, 0x00, 0x90, 0xFF);

        // The choice box, tiles $B4 $B5 of the font, and the red cursor sprite drawn over it (tiles
        // $B6 $B7, Map_Cursor_Rectangle). W white, L light grey, D dark grey, . window blue,
        // R red, r dark red, P pink, p light pink. Checked against the reference video.
        static readonly string[] BoxPixels =
        {
            "WWWWWWWWWWWWWL",
            "WLLLLLLLLLLLDL",
            "WL..........DL",
            "WL..........DL",
            "WL..........DL",
            "WL..........DL",
            "WDDDDDDDDDDDDL",
            "LLLLLLLLLLLLLL",
        };
        static readonly string[] CursorPixels =
        {
            "RRRRRRRRRr",
            "RPpRRRRRRr",
            "RPRRRRRRRr",
            "rrrrrrrrrr",
        };
        static Texture2D boxTexture, chosenTexture;

        static Texture2D ChoiceBox(bool chosen)
        {
            if (boxTexture == null)
            {
                boxTexture = PixelTexture(BoxPixels, null);
                chosenTexture = PixelTexture(BoxPixels, CursorPixels);
            }
            return chosen ? chosenTexture : boxTexture;
        }

        static Texture2D PixelTexture(string[] box, string[] cursor)
        {
            int w = box[0].Length, h = box.Length;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char c = box[y][x];
                    if (cursor != null && y >= 2 && y < 6 && x >= 2 && x < 12) c = cursor[y - 2][x - 2];
                    Color col = c switch
                    {
                        'W' => WinWhite, 'L' => WinLight, 'D' => WinDark,
                        'R' => new Color32(0xFC, 0x00, 0x00, 0xFF), 'r' => new Color32(0xB4, 0x00, 0x00, 0xFF),
                        'P' => new Color32(0xFC, 0x90, 0x90, 0xFF), 'p' => new Color32(0xFC, 0xB4, 0xB4, 0xFF),
                        _ => WinBlue,
                    };
                    t.SetPixel(x, h - 1 - y, col);          // textures count rows from the bottom
                }
            t.Apply();
            return t;
        }

        /// <summary>A menu: each choice's box (hollow, or red for the chosen one) and its text on
        /// the 8-pixel grid, parts split by two spaces as in Columns; other lines as they are.</summary>
        void MenuLines(Rect wr, float scale, string text)
        {
            if (cellStyle == null)
                cellStyle = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false, padding = new RectOffset(), margin = new RectOffset() };
            cellStyle.font = boxStyle.font;
            cellStyle.fontSize = boxStyle.fontSize;
            cellStyle.normal.textColor = Color.white;
            bool tight = windowPad < 8;                         // a narrow window: the original's 8-pixel rows
            float x0 = wr.x + boxStyle.padding.left, y = wr.y + (tight ? 5 * scale : boxStyle.padding.top), lineH = cellStyle.lineHeight;
            float step = tight ? 8 * scale : lineH;
            var old = GUI.color;
            var hits = Event.current.type == EventType.Repaint ? new MenuHit() : null;
            foreach (var line in text.Split('\n'))
            {
                if (line.Length > 0 && (line[0] == Chosen || line[0] == Choice))
                {
                    if (hits != null)
                    {   // the whole line (a box alone on its line: its label under it too) can be pointed at
                        if (line[0] == Chosen) hits.chosen = hits.lines.Count;
                        hits.lines.Add(ToScreen(new Rect(wr.x, y, wr.width, line.Length == 1 ? 2 * step : step)));
                    }
                    float bw = 14 * scale, bh = 8 * scale, by = y + Mathf.Max(0f, (lineH - bh) / 2);
                    float bx = line.Length == 1 ? wr.center.x - bw / 2 : x0;     // a box alone on its line: centred
                    GUI.DrawTexture(new Rect(bx, by, bw, bh), ChoiceBox(line[0] == Chosen));
                    GUI.color = old;
                    int i = 1;
                    while (i < line.Length)
                    {
                        while (i < line.Length && line[i] == ' ') i++;
                        int start = i;
                        while (i < line.Length && !(line[i] == ' ' && i + 1 < line.Length && line[i + 1] == ' ')) i++;
                        if (i > start)
                            GUI.Label(new Rect(x0 + start * 8 * scale, y, wr.width, lineH * 1.5f), line.Substring(start, i - start), cellStyle);
                    }
                }
                else if (line.Length > 0)
                {
                    // in a narrow window (the battle command box) a label sits centred under its box
                    float lx = tight ? wr.center.x - cellStyle.CalcSize(new GUIContent(line.Trim())).x / 2 : x0;
                    GUI.Label(new Rect(lx, y, wr.width, lineH * 1.5f), tight ? line.Trim() : line, cellStyle);
                }
                y += step;
            }
            GUI.color = old;
            if (hits != null && hits.lines.Count > 0) menuHits.Add(hits);
        }

        // ---- pointing at menus (not in the original) ---------------------------------------
        // A finger on the screen (or the mouse's left button) on a menu line moves the cursor
        // there and chooses it: the presses the pad would make, one a frame (Up / Down to the line,
        // then A). On a message window it turns the page (A); on the title waiting for Start, Start.
        // Where the lines are is recorded as the windows are drawn (screen pixels, top left origin).

        sealed class MenuHit { public readonly List<Rect> lines = new List<Rect>(); public int chosen = -1; }
        readonly List<MenuHit> menuHits = new List<MenuHit>();
        readonly List<Rect> messageRects = new List<Rect>();
        bool messageNext;                       // the next window is a message page (Typed was asked)
        // the name grid: each letter's place, and the grid's moves (Ps2DialogueMenu.Press)
        readonly List<Rect> gridCells = new List<Rect>();
        int gridColumns, gridCursor;
        readonly Queue<Buttons> pointed = new Queue<Buttons>();
        float pointedAt;

        static Rect ToScreen(Rect g)
        {
            var a = GUIUtility.GUIToScreenPoint(g.position);
            var b = GUIUtility.GUIToScreenPoint(g.max);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        void ClearPointing()
        {
            menuHits.Clear(); messageRects.Clear(); gridCells.Clear();
        }

        Buttons NextPointed()
        {
            if (pointed.Count == 0) return Buttons.None;
            if (Time.unscaledTime - pointedAt > 1.5f) { pointed.Clear(); return Buttons.None; }   // stale: the game moved on
            return pointed.Dequeue();
        }

        void PointerInput()
        {
            Vector2? at = null;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began) { at = new Vector2(t.position.x, Screen.height - t.position.y); break; }
            }
            if (at == null && Input.touchCount == 0 && Input.GetMouseButtonDown(0))
                at = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (at != null) PointAt(at.Value);
        }

        /// <summary>What pointing at p (screen pixels, top left origin) presses; false: nothing there.</summary>
        public bool PointAt(Vector2 p)
        {
            if (Ps2TouchPad.OnControls(p)) return false;        // the pad's own buttons
            var presses = new List<Buttons>();
            if (front != null && front.Waiting) presses.Add(Buttons.Start);
            for (int m = menuHits.Count - 1; m >= 0 && presses.Count == 0; m--)
            {
                var hit = menuHits[m];
                if (hit.chosen < 0) continue;                    // a menu behind the one being chosen from
                for (int i = 0; i < hit.lines.Count; i++)
                {
                    if (!hit.lines[i].Contains(p)) continue;
                    int d = i - hit.chosen;
                    for (int k = 0; k < Math.Abs(d); k++) presses.Add(d < 0 ? Buttons.Up : Buttons.Down);
                    presses.Add(Buttons.A);
                    break;
                }
            }
            if (presses.Count == 0)
                for (int i = 0; i < gridCells.Count; i++)
                    if (gridCells[i].Contains(p)) { presses.AddRange(GridPath(gridCursor, i, gridCells.Count, gridColumns)); presses.Add(Buttons.A); break; }
            bool choosing = gridCells.Count > 0;
            foreach (var hit in menuHits) choosing |= hit.chosen >= 0;
            if (presses.Count == 0 && !choosing)                 // A on a page would also pick from a menu
                foreach (var m in messageRects)
                    if (m.Contains(p)) { presses.Add(Buttons.A); break; }
            if (presses.Count == 0) return false;
            pointed.Clear();
            foreach (var b in presses) { pointed.Enqueue(b); pointed.Enqueue(Buttons.None); }
            pointedAt = Time.unscaledTime;
            return true;
        }

        /// <summary>The menu lines drawn last (screen pixels), the chosen one's number (-1: none),
        /// for the checks.</summary>
        public IReadOnlyList<(IReadOnlyList<Rect> lines, int chosen)> MenuLinesShown
        {
            get
            {
                var l = new List<(IReadOnlyList<Rect>, int)>();
                foreach (var h in menuHits) l.Add((h.lines, h.chosen));
                return l;
            }
        }

        /// <summary>The fewest pad presses moving the name grid's cursor from `from` to `to`, by
        /// the grid's own moves (Ps2DialogueMenu.Press).</summary>
        public static List<Buttons> GridPath(int from, int to, int n, int w)
        {
            var came = new (int from, Buttons by)[n];
            for (int i = 0; i < n; i++) came[i] = (-1, Buttons.None);
            var q = new Queue<int>();
            q.Enqueue(from); came[from] = (from, Buttons.None);
            while (q.Count > 0 && came[to].from < 0)
            {
                int c = q.Dequeue();
                foreach (var (b, next) in new[] {
                    (Buttons.Left, (c + n - 1) % n), (Buttons.Right, (c + 1) % n),
                    (Buttons.Up, c >= w ? c - w : Math.Min(n - 1, c + (n - 1) / w * w)),
                    (Buttons.Down, c + w < n ? c + w : c % w) })
                    if (came[next].from < 0) { came[next] = (c, b); q.Enqueue(next); }
            }
            var path = new List<Buttons>();
            for (int c = to; c != from && came[c].from >= 0; c = came[c].from) path.Insert(0, came[c].by);
            return path;
        }

        /// <summary>Menus line up their columns with spaces, as the game does with its fixed-width
        /// letters. The smooth font spaces letters by their width, so a line whose parts are
        /// separated by two or more spaces is drawn part by part, each where the game would put it:
        /// on its 8-pixel grid. False (draw it as one label) when no line needs that, or a line
        /// would not fit as the game lays it out.</summary>
        bool Columns(Rect wr, float scale, float w, string text)
        {
            var lines = text.Split('\n');
            bool any = false;
            foreach (var line in lines)
            {
                if (line.IndexOf('<') >= 0) continue;              // titles and hints: drawn whole
                if (line.Length * 8 > w - 16) return false;      // a message that wraps
                if (line.Contains("  ")) any = true;
            }
            if (!any) return false;
            if (cellStyle == null)
                cellStyle = new GUIStyle(GUI.skin.label)
                    { richText = true, wordWrap = false, padding = new RectOffset(), margin = new RectOffset() };
            cellStyle.font = boxStyle.font;
            cellStyle.fontSize = boxStyle.fontSize;
            cellStyle.normal.textColor = boxStyle.normal.textColor;
            float x0 = wr.x + boxStyle.padding.left, y = wr.y + boxStyle.padding.top;
            float lineH = cellStyle.lineHeight;
            foreach (var line in lines)
            {
                if (line.IndexOf('<') >= 0 || !line.Contains("  ") && !line.StartsWith("> "))
                {
                    GUI.Label(new Rect(x0, y, wr.width, lineH * 1.5f), line, cellStyle);
                }
                else
                {
                    int i = 0;
                    if (line.StartsWith("> "))                     // the cursor: its own column
                    {
                        GUI.Label(new Rect(x0, y, wr.width, lineH * 1.5f), ">", cellStyle);
                        i = 1;
                    }
                    while (i < line.Length)
                    {
                        while (i < line.Length && line[i] == ' ') i++;
                        int start = i;
                        // a part ends at two spaces in a row (one space belongs to the part)
                        while (i < line.Length && !(line[i] == ' ' && i + 1 < line.Length && line[i + 1] == ' ')) i++;
                        if (i > start)
                            GUI.Label(new Rect(x0 + start * 8 * scale, y, wr.width, lineH * 1.5f), line.Substring(start, i - start), cellStyle);
                    }
                }
                y += lineH;
            }
            return true;
        }

        // the frames a second (Ps2Art.ShowFps), counted over half a second, in the top left corner
        // of the screen's safe area
        // ---- the benchmark (not in the original): the title's BENCHMARK line, or -ps2bench -------
        // A set walk round a town, the field and a dungeon, flat and in 3D, with the frame rate let
        // go as high as the screen allows. Each part: the frames a second, and the slowest hundredth's.
        string benchNow, benchResult;
        float benchDone;
        GUIStyle benchStyle;

        System.Collections.IEnumerator Benchmark(bool quit)
        {
            bool threeD = Ps2Art.ThreeD, explore = Ps2Art.Explore;
            int vsync = QualitySettings.vSyncCount, rate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 1000;
            Ps2Art.Explore = true;                                   // (no fights on the way)
            benchResult = null;
            var sb = new StringBuilder();
            bool gen2 = Ps2Art.Gen2;
            // (orig: the part drawn with the ORIGINAL graphics whatever the setting: the 3D mode's
            // own things there, the Dezolis firs and clouds, Skure, the pipes overhead)
            var parts = new (string name, bool threeD, int map, int y, int x, bool orig)[]
            {
                ("TOWN 2D", false, Ids.MAP_PIATA, 392, 512, false), ("TOWN 3D", true, Ids.MAP_PIATA, 392, 512, false),   // (the middle: a walk from the edge leaves the town)
                ("FIELD 2D", false, Ids.MAP_MOTA_OVERWORLD, 952, 1136, false), ("FIELD 3D", true, Ids.MAP_MOTA_OVERWORLD, 952, 1136, false),
                ("DUNGEON 2D", false, Ids.MAP_SHURE_GROUND_F, 0, 0, false), ("DUNGEON 3D", true, Ids.MAP_SHURE_GROUND_F, 0, 0, false),
                ("SNOW FIRS 3D", true, Ids.MAP_DEZOLIS_SKURE, 680, 1700, true),     // (by Skure: firs, peaks, snow)
                ("CLOUDS 3D", true, Ids.MAP_SKURE_B1, 448, 848, true),              // (wall-block models, cloud particles)
                ("PIPES 3D", true, Ids.MAP_GREEN_DAM_F1, 0, 0, true),                         // (Green Dam: the pipes overhead, their hole, raised walls)
            };
            var times = new List<float>();
            foreach (var p in parts)
            {
                Ps2Art.ThreeD = p.threeD;
                Ps2Art.Gen2 = p.orig ? false : gen2;
                PlayMap(p.map, p.y, p.x);
                for (int c = 0; c < 4; c++) game.Game.party[c] = (byte)c;
                game.Game.party_count_m1 = 3;
                game.BeginMap(); Ps2Art.MapLoaded();
                benchNow = p.name;
                float t0 = Time.realtimeSinceStartup;
                scriptedInput = () =>
                {   // round a square, a second a side
                    int k = (int)(Time.realtimeSinceStartup - t0) & 3;
                    return k == 0 ? Buttons.Left : k == 1 ? Buttons.Up : k == 2 ? Buttons.Right : Buttons.Down;
                };
                yield return new WaitForSecondsRealtime(3.5f);       // (the map built and settled)
                times.Clear();
                float start = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - start < 6f)
                {
                    yield return null; times.Add(Time.unscaledDeltaTime);
                    if (Time.unscaledDeltaTime > 0.1f) Log($"benchmark: {p.name}: a frame of {Time.unscaledDeltaTime:0.00} s, {Time.realtimeSinceStartup - start:0.0} s in");
                }
                float sum = 0;
                foreach (float f in times) sum += f;
                times.Sort();
                int slow = Mathf.Max(1, times.Count / 100);
                float slowSum = 0;
                for (int k = times.Count - slow; k < times.Count; k++) slowSum += times[k];
                string line = $"{p.name}: {times.Count / Mathf.Max(0.001f, sum):0} FPS (LOW {slow / Mathf.Max(0.001f, slowSum):0})";
                sb.AppendLine(line);
                Log("benchmark: " + line + $" (map {game.Game.map} at the end)");
            }
            scriptedInput = null;
            benchNow = null;
            Ps2Art.ThreeD = threeD; Ps2Art.Explore = explore; Ps2Art.Gen2 = gen2;
            QualitySettings.vSyncCount = vsync; Application.targetFrameRate = rate;
            sb.Append($"{Screen.width} x {Screen.height}, {SystemInfo.graphicsDeviceName}");
            Log("benchmark: " + $"{Screen.width} x {Screen.height}, {SystemInfo.graphicsDeviceName}");
            if (quit) { Application.Quit(); yield break; }
            benchResult = sb.ToString();
            benchDone = Time.unscaledTime;
            NewGame();
            ShowTitle();
        }

        void DrawBench()
        {
            if (benchNow == null && benchResult == null || Event.current.type != EventType.Repaint) return;
            int size = Mathf.Max(12, Mathf.Min(Screen.width, Screen.height) / 24);
            if (benchStyle == null) benchStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            benchStyle.fontSize = size;
            string text = benchResult != null ? "BENCHMARK\n\n" + benchResult + "\n\nPRESS A" : "BENCHMARK: " + benchNow;
            var at = benchResult != null ? new Rect(0, 0, Screen.width, Screen.height) : new Rect(0, Screen.safeArea.y + size * 3, Screen.width, size * 2);
            if (benchResult != null) { GUI.color = new Color(0, 0, 0, 0.8f); GUI.DrawTexture(at, Texture2D.whiteTexture); GUI.color = Color.white; }
            benchStyle.normal.textColor = Color.black;
            GUI.Label(new Rect(at.x + 2, at.y + 2, at.width, at.height), text, benchStyle);
            benchStyle.normal.textColor = Color.white;
            GUI.Label(at, text, benchStyle);
        }

        GUIStyle versionStyle;
        float fpsSince, fpsShown;
        int fpsFrame;
        GUIStyle fpsStyle;

        void DrawFps()
        {
            if (!Ps2Art.ShowFps || Event.current.type != EventType.Repaint) return;
            float now = Time.realtimeSinceStartup;
            if (now - fpsSince >= 0.5f)
            {
                fpsShown = (Time.frameCount - fpsFrame) / (now - fpsSince);
                fpsSince = now;
                fpsFrame = Time.frameCount;
            }
            int size = Mathf.Max(12, Screen.height / 30);
            if (fpsStyle == null) fpsStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            fpsStyle.fontSize = size;
            var safe = Screen.safeArea;
            var at = new Rect(safe.x + 6, Screen.height - safe.yMax + 4, size * 6, size * 1.5f);
            string text = Mathf.RoundToInt(fpsShown) + " FPS";
            fpsStyle.normal.textColor = Color.black;
            GUI.Label(new Rect(at.x + 1, at.y + 1, at.width, at.height), text, fpsStyle);
            fpsStyle.normal.textColor = Color.white;
            GUI.Label(at, text, fpsStyle);
        }

        void DrawFront(Rect r, float scale)
        {
            if (front.Kind == FrontKind.Title)
            {   // the version, small, in the top right corner of the screen (clear of the title's own writing)
                if (versionStyle == null) versionStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold };
                int size = Mathf.Max(11, Mathf.Min(Screen.width, Screen.height) / 28);
                versionStyle.fontSize = size;
                var safe = Screen.safeArea;
                var at = new Rect(safe.x, Screen.height - safe.yMax + 4, safe.width - 8, size * 1.5f);
                versionStyle.normal.textColor = Color.black;       // (a dark edge: the title's picture is light)
                foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                    GUI.Label(new Rect(at.x + dx, at.y + dy, at.width, at.height), "v" + Application.version, versionStyle);
                versionStyle.normal.textColor = Color.white;
                GUI.Label(at, "v" + Application.version, versionStyle);
            }
            if (front.Options.Count > 0)
                Window(r, scale, 76, Math.Min(140, 216 - (16 + 12 * front.Options.Count)), 168, 16 + 12 * front.Options.Count, MenuText("", front.Options, front.Cursor, front.Options.Count));   // raised to fit every line
            if (front.Message != null && (front.TextX > 0 || front.Credits))
            {
                // the ending writes on the picture itself: the last words beside each companion,
                // the credits in the middle with the jobs in blue
                if (cellStyle == null) cellStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, font = GameFont, richText = true };
                cellStyle.fontSize = (int)(8 * scale);
                var lines = front.Message.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i];
                    bool job = l.StartsWith("~");
                    if (job) l = l.Substring(1);
                    cellStyle.normal.textColor = job ? new Color(0.45f, 0.55f, 1f) : Color.white;
                    float x = front.Credits ? 160 - l.Length * 3.5f : front.TextX, y = front.Credits ? 112 - lines.Length * 6 + i * 12 : front.TextY + i * 10;
                    GUI.Label(new Rect(r.x + x * scale, r.y + y * scale, 300 * scale, 12 * scale), l, cellStyle);
                }
                return;
            }
            if (front.Message != null)
            {
                bool narration = front.Kind == FrontKind.Intro;
                Window(r, scale, narration ? 16 : 8, narration ? 142 : 190, narration ? 288 : 110, narration ? 74 : 28,
                       Typed(front.Message) + (narration ? "\n<size=" + (int)(7 * scale) + "><color=#aaaaaa>Z / Space: next    X: skip</color></size>" : ""));
            }
        }

        // ---- battle and building pictures ----------------------------------------------

        const int EnemyFloor = Ps2BattleView.EnemyFloor;   // where the enemies stand on the battle grid

        /// <summary>Each used enemy slot's middle, where the original puts it (EnemyXPosArray).</summary>
        IEnumerable<(int slot, int middle)> EnemyPlaces()
        {
            for (int slot = 0; slot < 8; slot++)
                if (battle.EnemyUsed(slot)) yield return (slot, Ps2BattleView.EnemyX(game.Game, slot));
        }

        void PaintBack(string picture)
        {
            Ps2Image art = Ps2Art.Screen(picture);
            var dark = new Color32(8, 8, 24, 255);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    screenTop[y * W + x] = art != null && x < art.w && y < art.h ? art.px[y * art.w + x] : dark;
        }

        void Present()
        {
            Transition();
            for (int y = 0; y < H; y++) Array.Copy(screenTop, y * W, pixels, (H - 1 - y) * W, W);   // texture rows go up
            screen.SetPixels32(pixels);
            screen.Apply(false);
        }

        readonly Ps2BattleView battleView = new Ps2BattleView();
        readonly Ps2Battle3D battle3D = new Ps2Battle3D();
        readonly Dictionary<string, (float feet, float tall)> heroTall = new Dictionary<string, (float, float)>();
        readonly List<Ps2Battle3D.Item> enemies3D = new List<Ps2Battle3D.Item>();
        readonly List<Ps2Battle3D.Shot> shots3D = new List<Ps2Battle3D.Shot>();
        Color32? backdrop;

        /// <summary>The battle picture's backdrop: its commonest colour.</summary>
        Color32 Backdrop()
        {
            if (backdrop.HasValue) return backdrop.Value;
            var art = Ps2Art.Screen("battle");
            var count = new Dictionary<int, int>();
            int best = 0, bestN = -1;
            if (art != null)
                foreach (var c in art.px)
                {
                    int k = c.r << 16 | c.g << 8 | c.b;
                    count.TryGetValue(k, out int n);
                    count[k] = ++n;
                    if (n > bestN) { bestN = n; best = k; }
                }
            backdrop = new Color32((byte)(best >> 16), (byte)(best >> 8), (byte)best, 255);
            return backdrop.Value;
        }
        public string BattleInfo => battleView.Info;
        int shownShot = -1;
        float shotStart;
        const int Lead3D = 24;                  // frames the 3D camera takes to swing round before an action
        const int Run3D = 36;                   // and a member then takes to run out to strike (3D)
        int meleeShot = -1;                     // the page whose action is a member's blow with a weapon
        const float Settle3D = 0.4f;            // seconds a 3D action's page stays once it is over
        int finishedShot = -1; double finishedAt;
        float camSwing, camZoom = 1;            // the 3D camera's swing and draw-back as shown (eased back)
        const float GuardIn = 10f;              // a defending member's arms up: ticks to get there
        float camFollow;                        // how far the 3D camera has closed in on the action (eased)
        readonly Vector2[] strikeFrom = new Vector2[8];     // where each member's sprite was while striking
        readonly int[] strikeShot = { -1, -1, -1, -1, -1, -1, -1, -1 };   // and on which page

        void PaintBattle()
        {
            PaintBack("battle");
            // the animation of the page on show, timed from when it came up (60 frames a second)
            if (battle.ShotNumber != shownShot) { shownShot = battle.ShotNumber; shotStart = (float)Ps2Art.Now; }
            int t = (int)(((float)Ps2Art.Now - shotStart) * 60 * (FastHeld ? 4 : 1));
            // (in 3D the camera first swings round and draws back - the action waits for it)
            int lead = battle.Shot.hasAction && Ps2Art.ThreeD && Ps2Battle3D.Available && motherBrain == null ? t : -1;
            // (and a member striking with a weapon first runs out to the enemy)
            int leadAll = Lead3D + (meleeShot == battle.ShotNumber ? Run3D : 0);
            if (lead >= 0) t = Math.Max(0, t - leadAll);
            battleView.Update(game.Game, battle.Shot, t);
            if (lead >= 0 && battleView.Actor >= 0 && battleView.ActorAnim >= 0 && battleView.ActorAnim < 8)
                for (int p = 0; p <= Math.Min((int)game.Game.party_count_m1, 3); p++)
                    if (game.Game.party[p] == battleView.Actor && battle.Shot.action.Kind != ActionKind.Defend) meleeShot = battle.ShotNumber;   // (defending: in their place - owner 2026-12-11)
            if (lead >= 0 && battleView.Finished && finishedShot != battle.ShotNumber) { finishedShot = battle.ShotNumber; finishedAt = Ps2Art.Now; }
            if (lead < 0 || lead >= leadAll) BattleSounds(t);     // (the action's sounds once the swing and run are done)
            // the damage boxes change when the hit lands (asm: a $FD hit queues WinID_*EnemyInfo)
            if (battleView.HitLanded && damageShot != battle.ShotNumber && battle.Shot.damage != null)
            {
                damageShot = battle.ShotNumber;
                shownDamage[0] = battle.Shot.damage[0]; shownDamage[1] = battle.Shot.damage[1];
            }
            if (motherBrain != null)
            {
                battleFrames += FastHeld ? 4 : 1;
                motherBrain.RunTo(battleFrames, battleView.RedFlash);
                motherBrain.Draw(screenTop, W, Backdrop(), battleView.RedFlash);
            }
            if (battleView.RedFlash)
            {
                // the backdrop colour (palette 0 colour 0) turns red ($000E); the grid and the enemies do not
                var back = Backdrop();
                var red = new Color32(238, 0, 0, 255);
                for (int i = 0; i < screenTop.Length; i++)
                {
                    var c = screenTop[i];
                    if (c.r == back.r && c.g == back.g && c.b == back.b) screenTop[i] = red;
                }
            }
            // the Gen 2 mode: gen2's monsters (at gen2's size over its background, when nothing fades)
            var g2back = Ps2Gen2Battle.Background(game.Game.map) ?? (Ps2Art.Gen2 ? Ps2Art.Gen2Texture("battle") : null);
            bool g2 = g2back != null;                                   // (Gen 2's own picture)
            // the 3D mode: the enemies that have models are models, with either graphics (the picture then
            // goes in layers, as Gen 2's: the backdrop, the models, the party and the effects)
            bool e3d = Ps2Art.ThreeD && motherBrain == null && Ps2Battle3D.Available;
            if (e3d && !g2) g2back = BackTexture("battle");
            battle3D.Shape = Ps2Gen2Battle.Background(game.Game.map) != null ? Ps2Gen2Battle.Room(game.Game.map) : -1;
            bool hi = g2back != null && motherBrain == null && fadeStage == Fade.None && whiteFade <= 0 && shownKey == ScreenKey();
            enemies3D.Clear();
            battleHi.Clear();
            battleShift = Vector2.zero;
            models3DTex = null;
            if (hi) for (int i = 0; i < actorsLayer.Length; i++) actorsLayer[i] = default;
            int clock = (int)(Ps2Art.Now * 60);
            foreach (var sp in battleView.Sprites)
            {
                int slot = sp.enemy - 1, id = slot >= 0 ? battle.EnemyId(slot) : 0;
                if (hi && e3d && slot >= 0 && Ps2Battle3D.Has(id))
                {
                    enemies3D.Add(EnemyItem3D(sp, slot, id, t));
                    Ps2Art.DrawBattleSprite(sp, screenTop, W, H);      // (the original's, for a fade from here)
                    continue;
                }
                if (hi && g2 && slot >= 0 && Ps2Gen2Battle.Has(id))
                {
                    int x = Ps2BattleView.EnemyX(game.Game, slot), cell;
                    if (battleView.Actor == 8 + slot && t < battleView.ActorEnd)
                        cell = Ps2Gen2Battle.Pose(id, battleView.ActorTechnique ? 2 : 1, t, battleView.ActorEnd, battleView.HitAt);
                    else cell = Ps2Gen2Battle.Pose(id, 0, clock + slot * 7);
                    if (Ps2Gen2Battle.Place(id, cell, x, EnemyFloor, out var at, out var tex, out var uv))
                    {
                        float sw = Ps2Gen2Battle.StandWidth(id) * 0.9f;          // its shadow on the floor, below it
                        if (sw > 0) battleHi.Add((Ps2Gen2Battle.Shadow(), new Rect(0, 0, 1, 1), new Rect(x - sw / 2, EnemyFloor + 4 - sw / 8, sw, sw / 4)));
                        battleHi.Add((tex, uv, at));
                        Ps2Art.DrawBattleSprite(sp, screenTop, W, H);      // (the original's, for a fade from here)
                        continue;
                    }
                }
                if (hi && g2 && sp.techFx && Ps2Gen2Battle.HasTech(battleView.Tech))
                {
                    Ps2Art.DrawBattleSprite(sp, screenTop, W, H);          // (the original's, for a fade from here)
                    continue;
                }
                int ch = sp.member - 1;
                if (hi && e3d && ch >= 0 && Ps2Battle3D.HasHero(ch) && (battleView.PartyHurt & (1 << ch)) != 0)
                {   // being hit: the original blinks the sprite; the model stays (below), where this was
                    Ps2Art.DrawBattleSprite(sp, screenTop, W, H);
                    continue;
                }
                if (hi && e3d && ch >= 0 && Ps2Battle3D.HasHero(ch))
                {   // the member's model, as tall as their standing sprite, on its feet (the slot's point)
                    int pslot = -1;
                    for (int p = 0; p <= Math.Min((int)game.Game.party_count_m1, 3); p++) if (game.Game.party[p] == ch) pslot = p;
                    // (the standing frame's picture: its height, and its feet below the slot's point, behind the boxes)
                    var stand = HeroStand(sp.sheet);
                    bool acting = battleView.Actor == ch && t < battleView.ActorEnd;
                    // (a blow over: the member stays where they struck till the next page, not back in a picture)
                    bool stays = !acting && lead >= 0 && battle.Shot.hasAction && meleeShot == battle.ShotNumber && strikeShot[ch & 7] == battle.ShotNumber;
                    bool defends = battle.Shot.action.Kind == ActionKind.Defend;
                    bool guardsHome = defends && lead >= 0 && battleView.Actor == ch && pslot >= 0;     // (defending: in their own place)
                    if (acting && !defends && battleView.ActorAnim >= 0 && battleView.ActorAnim < 8) { strikeFrom[ch & 7] = new Vector2(sp.x, sp.y); strikeShot[ch & 7] = battle.ShotNumber; }
                    // (the enemy struck: the first one aimed at)
                    int struck = -1;
                    for (int f = 8; f < 16 && struck < 0; f++) if ((battle.Shot.action.targets & (1 << f)) != 0) struck = f - 8;
                    enemies3D.Add(new Ps2Battle3D.Item { hero = true, slot = pslot, id = ch, x = stays ? strikeFrom[ch & 7].x : guardsHome ? Ps2BattleView.PartySpot(pslot).x : sp.x,
                                                         y = (stays ? strikeFrom[ch & 7].y : guardsHome ? Ps2BattleView.PartySpot(pslot).y : sp.y) + stand.feet, h = stand.tall, stay = stays,
                                                         attack = acting ? t / (float)Math.Max(1, battleView.ActorEnd) : -1, hurt = -1,
                                                         guard = lead >= 0 && defends && battleView.Actor == ch ? Mathf.Clamp01(t / GuardIn) : 0,
                                                         act = acting && !defends ? Ps2Gen2Battle.MemberKind(battleView.ActorAnim) : 0,
                                                         script = acting ? battleView.ActorScript : null, st = t / (float)Math.Max(1, battleView.ActorTick),
                                                         slash = acting && !defends && battleView.ActorAnim >= 0 && battleView.ActorAnim < 8 || stays, target = struck,
                                                         running = lead >= 0 && meleeShot == battle.ShotNumber,
                                                         runK = lead >= 0 ? Mathf.Clamp01((lead - Lead3D) / (float)Run3D) : 1,
                                                         homeX = pslot >= 0 ? Ps2BattleView.PartySpot(pslot).x : sp.x,
                                                         homeY = (pslot >= 0 ? Ps2BattleView.PartySpot(pslot).y : sp.y) + stand.feet });
                    if (!acting && !stays) heroHeld[ch & 7] = (sp.x, sp.y, true);
                    Ps2Art.DrawBattleSprite(sp, screenTop, W, H);      // (the original's, for a fade from here)
                    continue;
                }
                if (hi && g2 && ch >= 0 && Ps2Gen2Battle.HasMember(ch))
                {
                    // the member as gen2 draws them: seen from behind, the waist (the picture's foot)
                    // at the original's sprite's place (the front two then sit on the boxes along the
                    // bottom, at 168, as gen2's do; the back two, at 176, go behind them); a leap at an enemy on its feet there
                    // (PartyOrigin: the 96-pixel cell from 72 above the point)
                    bool acting = battleView.Actor == ch && t < battleView.ActorEnd;
                    int kind = acting ? Ps2Gen2Battle.MemberKind(battleView.ActorAnim) : 0;
                    int cell = Ps2Gen2Battle.MemberPose(ch, kind, acting ? t : 0, acting ? battleView.ActorEnd : -1, battleView.HitAt);
                    if (Ps2Gen2Battle.PlaceMember(ch, cell, kind, sp.x, kind == 1 ? sp.y + 22 : sp.y, out var mat, out var mtex, out var muv))
                    {
                        battleHi.Add((mtex, muv, mat));
                        Ps2Art.DrawBattleSprite(sp, screenTop, W, H);      // (the original's, for a fade from here)
                        continue;
                    }
                }
                Ps2Art.DrawBattleSprite(sp, screenTop, W, H);
                if (hi) Ps2Art.DrawBattleSprite(sp, actorsLayer, W, H);
            }
            // an enemy the original blinks out while it is hit: its model stays (it flinches)
            if (hi && e3d)
                foreach (var sp in battleView.Blinked)
                {
                    int slot = sp.enemy - 1, id = slot >= 0 ? battle.EnemyId(slot) : 0;
                    if (slot < 0 || !Ps2Battle3D.Has(id)) continue;
                    enemies3D.Add(EnemyItem3D(sp, slot, id, t));
                }
            // a technique's effect as gen2 draws it, on each fighter it lands on, played over the
            // time the original's effects take, its hit where theirs is
            if (hi && g2 && battleView.TechStart >= 0 && Ps2Gen2Battle.HasTech(battleView.Tech) && t >= battleView.TechStart && t < battleView.EffectsEnd)
            {
                int tech = battleView.Tech, len = battleView.EffectsEnd - battleView.TechStart;
                int fcell = Ps2Gen2Battle.TechPose(tech, t - battleView.TechStart, len, battleView.HitAt - battleView.TechStart);
                foreach (int f in battleView.TechTargets)
                {
                    int fx, fy;
                    if (f >= 8) { fx = Ps2BattleView.EnemyX(game.Game, f - 8); fy = EnemyFloor - 28; }
                    else
                    {
                        int slot = 0;
                        for (int p = 0; p <= Math.Min((int)game.Game.party_count_m1, 3); p++) if (game.Game.party[p] == f) slot = p;
                        (fx, fy) = Ps2BattleView.PartySpot(slot);
                        fy -= 40;
                    }
                    if (Ps2Gen2Battle.PlaceTech(tech, fcell, fx, fy, out var fat, out var ftex, out var fuv)) battleHi.Add((ftex, fuv, fat));
                }
            }
            // The original shows a member only while orders are given, on their turn and when aimed
            // at. The 3D mode does the same, but for these: the one whose turn it is stays (in their
            // place) once their sprite has gone, and so does one being hit, whose sprite blinks.
            // With no action on the page the whole party stands in its places; one who has fallen
            // lies there.
            if (hi && e3d)
                for (int p = 0; p <= Math.Min((int)game.Game.party_count_m1, 3); p++)
                {
                    int ch = game.Game.party[p];
                    if (!Ps2Battle3D.HasHero(ch) || enemies3D.Exists(i => i.hero && i.id == ch)) continue;
                    if (battle.Shot.hasAction && ch != battleView.Actor && ((battle.Shot.hurt | battle.Shot.healed) & (1 << ch)) == 0) continue;
                    var (px, py) = Ps2BattleView.PartySpot(p);
                    // (hit where an enemy went for them: they stay there, as the sprite stood)
                    bool hurt = (battleView.PartyHurt & (1 << ch)) != 0;
                    if (hurt && heroHeld[ch & 7].set) (px, py) = (heroHeld[ch & 7].x, heroHeld[ch & 7].y);
                    else heroHeld[ch & 7] = default;
                    var stand = HeroStand("bparty_" + ch);
                    // (one who has struck: still where they struck, till the next page)
                    float guard = lead >= 0 && ch == battleView.Actor && battle.Shot.action.Kind == ActionKind.Defend ? Mathf.Clamp01(t / GuardIn) : 0;
                    bool stays = lead >= 0 && ch == battleView.Actor && meleeShot == battle.ShotNumber && strikeShot[ch & 7] == battle.ShotNumber;
                    int struck = -1;
                    for (int f = 8; f < 16 && struck < 0; f++) if ((battle.Shot.action.targets & (1 << f)) != 0) struck = f - 8;
                    if (stays)
                    {
                        enemies3D.Add(new Ps2Battle3D.Item { hero = true, slot = p, id = ch, x = strikeFrom[ch & 7].x, y = strikeFrom[ch & 7].y + stand.feet, h = stand.tall,
                                                             attack = -1, hurt = -1, slash = true, stay = true, target = struck, runK = 1,
                                                             homeX = px, homeY = py + stand.feet });
                        continue;
                    }
                    enemies3D.Add(new Ps2Battle3D.Item { hero = true, slot = p, id = ch, x = px, y = py + stand.feet, h = stand.tall, attack = -1, guard = guard,
                                                         hurt = hurt ? Mathf.Clamp01((t - battleView.HitAt) / (float)Ps2BattleView.HurtFrames) : -1,
                                                         fallen = game.GetChar(ch).hp == 0 });
                }
            // a gun's shot or a slasher on its way, from the shot ($F5) to the hit
            shots3D.Clear();
            if (hi && e3d && battle.Shot.hasAction && battleView.Actor >= 0 && battleView.Actor < 8 && battleView.ActorScript != null)
            {
                int anim = battleView.ActorAnim, f5 = Array.IndexOf(battleView.ActorScript, (byte)0xF5);
                bool slasher = anim == 9;
                if ((anim == 8 || anim == 11 || slasher) && f5 >= 0)
                {
                    int at = f5 * battleView.ActorTick, hit = Math.Max(at + (slasher ? 8 : 16), battleView.HitAt);
                    float k = (t - at) / (float)(hit - at);
                    int from = -1;
                    for (int p = 0; p <= Math.Min((int)game.Game.party_count_m1, 3); p++) if (game.Game.party[p] == battleView.Actor) from = p;
                    int aimed = battle.Shot.hurt | battle.Shot.healed | battle.Shot.action.targets;
                    if (from >= 0 && k >= 0 && k < (slasher ? 2 : 1))
                        for (int e = 0; e < 8; e++)
                            if ((aimed & (1 << (8 + e))) != 0)
                                shots3D.Add(new Ps2Battle3D.Shot { from = from, to = e, k = k, slasher = slasher, key = battle.ShotNumber });
                }
            }
            // Before each action the camera swings round the fight (one way, then the other) and
            // draws back, so the one acting is in sight where they start; it holds through the action
            // and is back where it was when the action is over.
            // (upright, half as far: the narrow screen would lose the near member and the far enemies)
            float swung = lead >= 0 && !battleView.Finished ? Mathf.SmoothStep(0, 1, lead / (float)Lead3D) : 0;
            float wantSwing = (battle.ShotNumber % 2 == 0 ? 1 : -1) * (BattleTall ? 15 : 30) * swung;
            float wantZoom = 1 + (BattleTall ? 0.6f : 0.45f) * swung;
            // (an action over: the camera stays as it is till the next page, then goes on from there;
            // back only when no action follows - owner 2026-12-11: no snapping back)
            bool actionPage = lead >= 0 && battle.Shot.hasAction;
            if (actionPage && battleView.Finished) { wantSwing = camSwing; wantZoom = camZoom; }
            // (swinging out as timed; back again eased, not in one picture)
            if (swung > 0 && (camSwing == 0 || Mathf.Sign(wantSwing) == Mathf.Sign(camSwing)) && Mathf.Abs(wantSwing) >= Mathf.Abs(camSwing) && Mathf.Abs(wantSwing - camSwing) < 2f && Mathf.Abs(wantZoom - camZoom) < 0.03f)
            { camSwing = wantSwing; camZoom = wantZoom; }
            else
            {
                float k = 1 - Mathf.Exp(-Ps2Art.Dt * 7);
                camSwing = Mathf.Lerp(camSwing, wantSwing, k); camZoom = Mathf.Lerp(camZoom, wantZoom, k);
                if (Mathf.Abs(camSwing) < 0.05f) camSwing = 0;
            }
            battle3D.Swing = camSwing;
            battle3D.Zoom = camZoom;
            battle3D.ActorSlot = -1;
            for (int p = 0; p <= Math.Min((int)game.Game.party_count_m1, 3); p++)
                if (battle.Shot.hasAction && battleView.Actor >= 0 && game.Game.party[p] == battleView.Actor) battle3D.ActorSlot = p;
            // (an enemy acting on a member: the member it hits is the one kept in sight, as the 2D
            // picture shows them before it)
            if (battle3D.ActorSlot < 0 && battle.Shot.hasAction)
            {
                int aimed = battle.Shot.hurt | battle.Shot.healed | battle.Shot.action.targets;
                for (int p = 0; p <= Math.Min((int)game.Game.party_count_m1, 3) && battle3D.ActorSlot < 0; p++)
                    if (game.Game.party[p] < 8 && (aimed & (1 << game.Game.party[p])) != 0) battle3D.ActorSlot = p;
            }
            // (and closes in on the one acting and those it acts on, following them: the enemies in focus)
            {
                int focus = battle.Shot.hasAction ? ((battle.Shot.hurt | battle.Shot.healed | battle.Shot.action.targets) >> 8) & 0xFF : 0;
                if (battle.Shot.hasAction && battleView.Actor >= 8 && battleView.Actor < 16) focus |= 1 << (battleView.Actor - 8);
                battle3D.FocusEnemies = focus;
                battle3D.FollowHold = battleView.Finished;
                bool inAction = lead >= 0 && battle.Shot.hasAction;
                camFollow = Mathf.Lerp(camFollow, inAction ? 1 : 0, 1 - Mathf.Exp(-Ps2Art.Dt * (inAction ? 7 : 6)));
                if (camFollow < 0.002f) camFollow = 0;
                battle3D.Follow = Ps2Battle3D.FollowOn ? camFollow : 0;
            }
            // the models, under the party and the effects, over the whole screen
            // (the models' arena shows the backdrop itself: red as the picture goes while the party is hurt)
            {
                Layout(out var lr, out float ls, out _, out _, out var lext);
                battle3D.View = Ps2Art.FillScreen && ls > 0
                    ? new Rect((lext.x - lr.x) / ls, (lext.y - lr.y) / ls, lext.width / ls, lext.height / ls) : new Rect(0, 0, W, H);
            }
            if (hi && enemies3D.Count > 0 &&
                battle3D.Draw(enemies3D, !Ps2Art.Gen2, (float)Ps2Art.Now, battleView.RedFlash && !g2 ? RedBattleBack() : g2back,
                              battleView.RedFlash && g2 ? new Color(1f, 0.3f, 0.3f, 1f) : Color.white, shots3D) is RenderTexture models3D)
            {
                // (the party's legs go down behind the boxes: with the boxes up, nothing of the figures
                // shows below them - the picture's last rows are the backdrop's)
                models3DTex = models3D; ground3DTex = battle3D.Ground; models3DView = battle3D.View;
                // (the flat effects go where the camera's swing has taken what they are on)
                battleShift = Vector2.zero;
                if (battle3D.Swing != 0)
                {
                    int aim = -1;
                    for (int f = 0; f < 16 && aim < 0; f++) if (((battle.Shot.hurt | battle.Shot.healed | battle.Shot.action.targets) & (1 << f)) != 0) aim = f;
                    Vector2 at;
                    if (aim >= 8) at = new Vector2(Ps2BattleView.EnemyX(game.Game, aim - 8), EnemyFloor - 28);
                    else
                    {
                        int ps = 0;
                        for (int p = 0; p <= Math.Min((int)game.Game.party_count_m1, 3); p++) if (game.Game.party[p] == aim) ps = p;
                        var (sx, sy) = Ps2BattleView.PartySpot(ps);
                        at = new Vector2(sx, sy - 40);
                    }
                    battleShift = battle3D.Shifted(at);
                    for (int i = 0; i < battleHi.Count; i++)
                    {
                        var (tx, uv, r0) = battleHi[i];
                        battleHi[i] = (tx, uv, new Rect(r0.x + battleShift.x, r0.y + battleShift.y, r0.width, r0.height));
                    }
                }
            }
            else battle3D.Hide();
            if (Ps2Art.FillScreen)
            {
                if (motherBrain != null) SetAround(Around.Black);
                else if (Ps2Art.Gen2 && g2back != null)
                    SetAroundBack(g2back, battleView.RedFlash ? new Color(1f, 0.3f, 0.3f, 1f) : Color.white, true);
                else SetAroundBack(battleView.RedFlash ? RedBattleBack() : BackTexture("battle"), Color.white);
            }
            Present();
            if (hi && fadeStage == Fade.None)
            {
                battleHiRes = true;
                // the original's picture goes red as the original does (its colour 0 only); Gen 2's is tinted
                battleBack = battleView.RedFlash && !g2 ? RedBattleBack() : g2back;
                battleRed = battleView.RedFlash && g2;
                for (int y = 0; y < H; y++) Array.Copy(actorsLayer, y * W, pixels, (H - 1 - y) * W, W);
                screen.SetPixels32(pixels);
                screen.Apply(false);
            }
        }

        /// <summary>An enemy's model for its sprite `sp`: the box of the sprite as it stands waiting
        /// (the model's size and place) and of the picture on show now (how its attack changes it),
        /// how far through its attack and through being hit it is, and whether the hit destroys it.</summary>
        Ps2Battle3D.Item EnemyItem3D(BattleSprite sp, int slot, int id, int t)
        {
            Ps2Art.BattleInk(sp, out float ix, out float ifeet, out int iw, out int ih);
            float rx = ix, rfeet = ifeet; int rw = iw, rh = ih;
            if (!Ps2Art.BattleInk(Ps2BattleView.EnemyRest(game.Game, slot), out rx, out rfeet, out rw, out rh) || rw <= 0 || rh <= 0)
                { rx = ix; rfeet = ifeet; rw = iw; rh = ih; }
            // (with Gen 2's graphics, the size of Gen 2's picture of it standing: the sprite's
            // pictures are scaled to that)
            if (Ps2Art.Gen2 && Ps2Gen2Battle.Has(id) && rw > 0 && rh > 0 &&
                Ps2Gen2Battle.Place(id, Ps2Gen2Battle.Pose(id, 0, 0), Ps2BattleView.EnemyX(game.Game, slot), EnemyFloor, out var gat, out _, out _) &&
                gat.width > 0 && gat.height > 0)
            {
                float sx = gat.width / rw, sy = gat.height / rh;
                ix = gat.center.x + (ix - rx) * sx; ifeet = gat.yMax + (ifeet - rfeet) * sy; iw = (int)(iw * sx); ih = (int)(ih * sy);
                rx = gat.center.x; rfeet = gat.yMax; rw = (int)gat.width; rh = (int)gat.height;
            }
            bool acts = battleView.Actor == 8 + slot && t < battleView.ActorEnd;
            bool hurt = (battleView.EnemyHurt & (1 << slot)) != 0;
            return new Ps2Battle3D.Item
            {
                slot = slot, id = id, x = rx, y = rfeet, w = rw, h = rh, nowX = ix, nowY = ifeet, nowW = iw, nowH = ih,
                attack = acts ? t / (float)Math.Max(1, battleView.ActorEnd) : -1,
                strike = acts && battleView.HitAt > 0 ? battleView.HitAt / (float)Math.Max(1, battleView.ActorEnd) : -1,
                hurt = hurt ? Mathf.Clamp01((t - battleView.HitAt) / (float)Ps2BattleView.HurtFrames) : -1,
                fallen = (battleView.EnemyKilled & (1 << slot)) != 0,
            };
        }

        Vector2 battleShift;        // the 3D camera's swing: where the flat effects have moved (game pixels)
        RenderTexture models3DTex, ground3DTex;     // the 3D fight (over models3DView), and its floor and walls alone
        Rect models3DView;
        Texture2D battleBack;
        bool battleRed;
        readonly (int x, int y, bool set)[] heroHeld = new (int, int, bool)[8];     // where a member's sprite last stood, not acting

        /// <summary>A member's standing picture: how far its feet are below the slot's point, and its height.</summary>
        (float feet, float tall) HeroStand(string sheet)
        {
            if (!heroTall.TryGetValue(sheet, out var stand))
                heroTall[sheet] = stand = Ps2Art.BattleInk(new BattleSprite { sheet = sheet, frame = 0, anchor = BattleAnchor.PartyOrigin }, out _, out float fy, out _, out int th) ? (fy, th) : (0f, 64);
            return stand;
        }

        void PaintScene()
        {
            string picture = sceneMenu.Picture;
            bool full = picture == "lutz" || picture == "tyler";
            PaintBack(full ? picture : null);
            var art = full ? null : Ps2Art.Screen(picture);
            bool filled = SceneFilled;                         // the portraits drawn larger (DrawSceneFilled)
            if (art != null && !filled)
            {
                // the portrait's window (asm: PtrWin_*Portrait, 96x96): a frame, the picture inside
                var (px, py) = PortraitPlace(picture);
                Fill(px, py, 96, 96, new Color32(184, 184, 200, 255));
                Fill(px + 2, py + 2, 92, 92, new Color32(90, 90, 115, 255));
                Fill(px + 3, py + 3, 90, 90, new Color32(26, 38, 140, 255));
                Ps2Art.Draw(art, screenTop, W, H, px + 8, py + 8);
                // a companion at Rolf's house: Rolf faces them from the right (WinID_RolfPortrait2, 216, 32)
                if (picture.StartsWith("face_") && picture != "face_0" && Ps2Art.Screen("face_0") is Ps2Image rolf)
                {
                    Fill(216, 32, 96, 96, new Color32(184, 184, 200, 255));
                    Fill(218, 34, 92, 92, new Color32(90, 90, 115, 255));
                    Fill(219, 35, 90, 90, new Color32(26, 38, 140, 255));
                    Ps2Art.Draw(rolf, screenTop, W, H, 224, 40);
                }
            }
            if (Ps2Art.FillScreen)
            {
                if (full) SetAroundBack(Ps2Art.Gen2Texture(picture) ?? BackTexture(picture), Color.white);
                else SetAround(Around.Solid, new Color32(8, 8, 24, 255));
            }
            Present();
            if (fadeStage == Fade.None && !filled)
            {
                if (full && Ps2Art.Gen2Texture(picture) is Texture2D big) hiRes.Add((big, 0, 0, W, H));
                else if (art != null && Ps2Art.Gen2Texture(picture) is Texture2D face)
                {
                    var (px, py) = PortraitPlace(picture);
                    hiRes.Add((face, px + 8, py + 8, art.w, art.h));
                }
                if (!full && picture.StartsWith("face_") && picture != "face_0" && Ps2Art.Gen2Texture("face_0") is Texture2D rolfBig)
                    hiRes.Add((rolfBig, 224, 40, 80, 80));
            }
        }

        /// <summary>The Start menu in the original's windows (asm: PtrWin_PlayerMenu and the rest):
        /// ITEM / STATE / TECH / STRNG / EQP at the top left with the meseta under it, staying up
        /// while what it opens is chosen to its right; the party in a column on the right; the
        /// lines in WinID_ScriptMessage.</summary>
        void DrawMapMenu(Rect r, float scale, Ps2DialogueMenu menu)
        {
            var o = menu.Options;
            bool top = o.Count > 0 && o[0] == "ITEM";
            // SAVE (saving anywhere) is this remake's own sixth line
            string[] labels = { "ITEM", "STATE", "TECH", "STRNG", "EQP", "SAVE", "MAP", "OPTION", "WARP" };   // MAP, OPTION and WARP: this remake's too
            int lines = top ? o.Count : labels.Length, height = 72 + 10 * (lines - 5);
            if (top) Window(r, scale, 8, 8, 80, height, MenuText("", o, menu.Cursor, lines));
            else Window(r, scale, 8, 8, 80, height, Choice + " " + string.Join("\n" + Choice + " ", labels));
            if (top) Window(r, scale, 16, 144, 104, 24, "MST " + Ps2.ps2_get_money(game.Game));   // WinID_MenuMeseta, with the menu itself only
            if (o.Count > 0 && !top)
            {
                string title = menu.Title;
                int rows = Math.Min(o.Count + (title.Length > 0 ? 1 : 0), 12), longest = title.Length;
                foreach (var l in o) longest = Math.Max(longest, l.Length);
                bool party = true;
                for (int i = 0; i < o.Count; i++)
                {
                    bool member = false;
                    for (int p = 0; p < Ps2.ps2_get_party_count(game.Game); p++)
                        if (o[i].StartsWith(game.GetChar(Ps2.ps2_get_party_member(game.Game, p)).Name)) member = true;
                    if (!member && o[i] != "BACK" && o[i] != "DONE") party = false;
                }
                string list = MenuText(title, o, menu.Cursor, 12);
                if (party)
                {
                    // whose items / techniques / equipment: the names under the menu (WinID_MenuItemChar,
                    // 32, 72); on whom: the names on the right (WinID_ChosenItemChar, 248, 72); and
                    // everyone's HP and TP along the bottom (WinID_MenuCharStats, 48, 160, 232x56)
                    var names = new List<string>();
                    foreach (var l in o) { int sp = l.IndexOf(' '); names.Add(sp > 0 ? l.Substring(0, sp) : l); }
                    bool onWhom = o[0].Contains("HP ") || o[0].Contains("/16");
                    Window(r, scale, onWhom ? 248 : 32, 72, 64, 16 + 10 * names.Count, MenuText("", names, menu.Cursor, 8));
                    Window(r, scale, 48, 160, 232, 56, "");
                    if (cellStyle == null) cellStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, font = GameFont, richText = true };
                    cellStyle.fontSize = (int)(8 * scale);
                    cellStyle.normal.textColor = Color.white;
                    int n = Ps2.ps2_get_party_count(game.Game);
                    for (int p = 0; p < n; p++)
                    {
                        var ch = game.GetChar(Ps2.ps2_get_party_member(game.Game, p));
                        float cx = r.x + (56 + p * 56) * scale, cy = r.y + 166 * scale;
                        GUI.Label(new Rect(cx, cy, 56 * scale, 12 * scale), ch.Name, cellStyle);
                        GUI.Label(new Rect(cx, cy + 14 * scale, 56 * scale, 12 * scale), "HP " + ch.hp, cellStyle);
                        GUI.Label(new Rect(cx, cy + 26 * scale, 56 * scale, 12 * scale), "TP " + ch.tp, cellStyle);
                    }
                }
                else if (o[0] == "USE") Window(r, scale, 232, 8, 72, 16 + 10 * rows, list);                 // WinID_ItemAction
                else if (o[0] == "USE") Window(r, scale, 232, 8, 72, 16 + 10 * rows, list);                 // WinID_ItemAction
                else
                {
                    int w = Math.Max(104, Math.Min(224, longest * 8 + 32));
                    Window(r, scale, Math.Min(96, 312 - w), 8, w, 16 + 10 * rows, list);                   // WinID_MenuItemList ...
                }
            }
            if (menu.Message != null) Window(r, scale, 56, 160, 208, 56, Typed(menu.Message));              // WinID_ScriptMessage
        }

        // ---- a scene with fill screen (not in the original) ----------------------------------------
        // The screen around the original's 320 x 224 is used: the portraits larger (at the top when
        // the phone is upright, on the left when sideways) and the windows larger in the rest, their
        // letters too. Upright, the windows go one under another in the original's order (top to
        // bottom), all at one size, as wide as the widest allows; sideways, they keep the original's
        // arrangement, enlarged to fit. The name grid keeps the original's layout.
        bool measuring;
        readonly List<Rect> measured = new List<Rect>();
        List<(float x, float y, float s)> placed;
        int placedAt;

        bool SceneFilled => Ps2Art.FillScreen && sceneMenu != null && sceneMenu.Columns == 0 &&
                            !(sceneMenu.Picture == "lutz" || sceneMenu.Picture == "tyler");

        void DrawSceneFilled(float scale)
        {
            string picture = sceneMenu.Picture;
            var faces = new List<Texture2D>();
            // the portraits' room is kept while the screen fades, so the windows keep one size from
            // the start (they used to fill the screen while it faded in, then shrink)
            if (picture != null && Ps2Art.Screen(picture) != null)
            {
                faces.Add(Ps2Art.Gen2Texture(picture) ?? BackTexture(picture));
                // a companion at Rolf's house: Rolf faces them, on the right
                if (picture.StartsWith("face_") && picture != "face_0") faces.Add(Ps2Art.Gen2Texture("face_0") ?? BackTexture("face_0"));
            }
            var (fadeColour, fadeCover) = MarginFade();
            void Portrait(Texture2D tex, float x, float y, float size)
            {
                if (AroundFrozen) return;                    // still fading out what was before: no picture yet
                PortraitFrame(tex, x, y, size);
                if (fadeCover <= 0) return;                  // fading in: covered as the screen is
                var old = GUI.color;
                GUI.color = new Color(fadeColour.r, fadeColour.g, fadeColour.b, fadeCover);
                GUI.DrawTexture(new Rect(x, y, size, size), Texture2D.whiteTexture);
                GUI.color = old;
            }
            float band = Ps2TouchPad.SideBand;
            var A = new Rect(band, 0, Screen.width - 2 * band, Screen.height - Ps2TouchPad.Height);
            float gap = 8 * scale;
            bool tall = A.height > A.width;
            Rect R = new Rect(A.x + gap, A.y + gap, A.width - 2 * gap, A.height - 2 * gap);
            if (faces.Count > 0)
            {
                int n = faces.Count;
                if (tall)
                {
                    float ps = Mathf.Min((A.width - gap * (n + 1)) / n, A.width * 0.55f, A.height * 0.4f);
                    float x0 = A.x + (A.width - (n * ps + (n - 1) * gap)) / 2, y0 = A.y + 2 * gap;
                    for (int k = 0; k < n; k++) Portrait(faces[k], x0 + k * (ps + gap), y0, ps);
                    R = new Rect(A.x + gap, y0 + ps + gap, A.width - 2 * gap, A.yMax - (y0 + ps + gap) - gap);
                }
                else
                {
                    float ps = Mathf.Min((A.height - gap * (n + 1)) / n, A.width * 0.35f);
                    float x0 = A.x + gap, y0 = A.y + (A.height - (n * ps + (n - 1) * gap)) / 2;
                    for (int k = 0; k < n; k++) Portrait(faces[k], x0, y0 + k * (ps + gap), ps);
                    R = new Rect(x0 + ps + gap, A.y + gap, A.xMax - (x0 + ps + gap) - gap, A.height - 2 * gap);
                }
            }
            // where the windows go: what the original would draw, measured, then placed
            measuring = true; measured.Clear();
            DrawSceneDialogue(new Rect(0, 0, W * scale, H * scale), scale, sceneMenu);
            measuring = false;
            if (measured.Count == 0) return;
            float most = scale * 2.5f;                         // not past 2.5 times the original's size
            var at = new (float x, float y, float s)[measured.Count];
            if (tall)
            {
                var order = new List<int>();
                for (int k = 0; k < measured.Count; k++) order.Add(k);
                order.Sort((p, q) => measured[p].y != measured[q].y ? measured[p].y.CompareTo(measured[q].y) : measured[p].x.CompareTo(measured[q].x));
                float wide = 0, high = 8 * (measured.Count - 1);
                foreach (var m in measured) { wide = Mathf.Max(wide, m.width); high += m.height; }
                float s = Mathf.Min(most, R.width / wide, R.height / high);
                float y = R.y;
                foreach (int k in order)
                {
                    at[k] = (R.x + (R.width - measured[k].width * s) / 2, y, s);
                    y += (measured[k].height + 8) * s;
                }
            }
            else
            {
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = 0, y1 = 0;
                foreach (var m in measured) { x0 = Mathf.Min(x0, m.x); y0 = Mathf.Min(y0, m.y); x1 = Mathf.Max(x1, m.xMax); y1 = Mathf.Max(y1, m.yMax); }
                float s = Mathf.Min(most, R.width / (x1 - x0), R.height / (y1 - y0));
                float ox = R.x + (R.width - (x1 - x0) * s) / 2 - x0 * s, oy = R.y + (R.height - (y1 - y0) * s) / 2 - y0 * s;
                for (int k = 0; k < measured.Count; k++) at[k] = (ox + measured[k].x * s, oy + measured[k].y * s, s);
            }
            placed = new List<(float, float, float)>(at); placedAt = 0;
            DrawSceneDialogue(new Rect(0, 0, W * scale, H * scale), scale, sceneMenu);
            placed = null;
        }

        /// <summary>A portrait in the original's window (asm: PtrWin_*Portrait: 96 x 96, the picture 80
        /// x 80 inside), `size` pixels on the screen.</summary>
        static void PortraitFrame(Texture2D tex, float x, float y, float size)
        {
            float k = size / 96f;
            var old = GUI.color;
            GUI.color = new Color32(184, 184, 200, 255); GUI.DrawTexture(new Rect(x, y, size, size), Texture2D.whiteTexture);
            GUI.color = new Color32(90, 90, 115, 255); GUI.DrawTexture(new Rect(x + 2 * k, y + 2 * k, 92 * k, 92 * k), Texture2D.whiteTexture);
            GUI.color = new Color32(26, 38, 140, 255); GUI.DrawTexture(new Rect(x + 3 * k, y + 3 * k, 90 * k, 90 * k), Texture2D.whiteTexture);
            GUI.color = old;
            if (tex != null) GUI.DrawTexture(new Rect(x + 8 * k, y + 8 * k, 80 * k, 80 * k), tex, ScaleMode.StretchToFill, true);
        }

        /// <summary>Where the original puts a portrait's window (asm: PtrWin_RolfPortrait onwards,
        /// by portrait number): most at (8, 16); the librarian, the Governor and the tower views
        /// further in.</summary>
        static (int x, int y) PortraitPlace(string picture)
        {
            if (picture == null || !picture.StartsWith("portrait_") || !int.TryParse(picture.Substring(9), out int n)) return (8, 16);
            switch (n)
            {
                case 8: case 21: case 22: case 23: case 24: return (80, 16);
                case 25: return (72, 16);
                case 26: return (184, 16);
                case 27: return (112, 16);
                case 28: case 29: return (184, 24);
                default: return (8, 16);
            }
        }

        /// <summary>A building's choices and lines in the original's windows (asm: PtrWin_*): which
        /// window a list goes in is told by what it offers.</summary>
        void DrawSceneDialogue(Rect r, float scale, Ps2DialogueMenu menu)
        {
            if (menu.Columns > 0) { DrawNameGrid(r, scale, menu); if (menu.Message != null) Window(r, scale, 56, 168, 208, 48, Typed(menu.Message)); return; }
            var o = menu.Options;
            bool open = o.Count > 0;
            bool low = false;                                   // the list sits low: the message goes left
            if (open)
            {
                string first = o[0], title = menu.Title;
                string list = MenuText(title.StartsWith("MESETA") ? "" : title, o, menu.Cursor, 10);
                if (title.StartsWith("MESETA")) Window(r, scale, 208, 24, 104, 24, title);          // WinID_StoreMeseta
                int rows = Math.Min(o.Count + (title.Length > 0 && !title.StartsWith("MESETA") ? 1 : 0), 10);
                int longest = 0;
                foreach (var l in o) longest = Math.Max(longest, l.Length);
                if (first == "YES" && o.Count == 2) Window(r, scale, 240, 88, 56, 40, list);                     // WinID_YesNo
                else if (first == "BUY") { Window(r, scale, 224, 160, 72, 48, list); low = true; }               // WinID_BuySell
                else if (first == "HEAL") Window(r, scale, 104, 48, 120, 48, list);                             // WinID_HealCure
                else if (first == "HISTORY") Window(r, scale, 184, 24, 128, 96, list);                          // WinID_LibraryOptions
                else if (first.StartsWith("1  ")) { Window(r, scale, 216, 112, 96, 56, list); low = true; }      // WinID_SaveSlots
                else if (title.StartsWith("MESETA") && longest > 8) Window(r, scale, 104, 48, 176, 16 + 10 * rows, list);   // WinID_StoreInventory
                else
                {
                    int w = Math.Max(96, Math.Min(208, longest * 8 + 32));
                    Window(r, scale, 312 - w, 24, w, 16 + 10 * rows, list);
                }
            }
            if (menu.Message == null) return;
            // the lines: WinID_ScriptMessageBig with nothing else open, WinID_ScriptMessage under a
            // list, WinID_ScriptMessage2 beside one at the bottom right
            if (!open) Window(r, scale, 56, 136, 208, 80, Typed(menu.Message) + (menu.Choosing ? "" :
                    "\n<size=" + (int)(7 * scale) + "><color=#aaaaaa>Z / Space: next</color></size>"));
            else if (o[0] == "HISTORY") Window(r, scale, 56, 136, 208, 80, Typed(menu.Message));   // the library keeps the big one
            else Window(r, scale, 16, 160, 208, 56, Typed(menu.Message));                         // WinID_ScriptMessage2, as the shops
        }

        /// <summary>The name window (asm: PtrWin_NameInput, 112, 8, 168x136): the name so far, then
        /// the letters nine to a row on every other line, then ADV / RUB / END - each on the
        /// original's 8-pixel grid, the cursor in the space before the one chosen.</summary>
        void DrawNameGrid(Rect r, float scale, Ps2DialogueMenu menu)
        {
            const int X = 112, Y = 8;
            Window(r, scale, X, Y, 168, 136, "");
            if (cellStyle == null) cellStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, font = GameFont, richText = true };
            cellStyle.fontSize = (int)(8 * scale);
            cellStyle.normal.textColor = Color.white;
            void At(int col, int row, string s) =>
                GUI.Label(new Rect(r.x + (X + 8 + col * 8) * scale, r.y + (Y + 8 + row * 8) * scale, 64 * scale, 10 * scale), s, cellStyle);
            At(7, 1, menu.Title);
            int w = menu.Columns, letters = Ps2DialogueMenu.NameLetters.Length;
            gridColumns = w; gridCursor = menu.Cursor;
            for (int i = 0; i < menu.Options.Count; i++)
            {
                int col, row;
                if (i < letters) { col = 1 + (i % w) * 2; row = 4 + (i / w) * 3; }
                else { col = 3 + (i - letters) * 5; row = 13; }
                At(col, row, menu.Options[i]);
                if (i == menu.Cursor) At(col - 1, row, ">");
                if (Event.current.type == EventType.Repaint)   // pointing: the letter and the space before it
                    gridCells.Add(ToScreen(new Rect(r.x + (X + 8 + (col - 1) * 8) * scale, r.y + (Y + 8 + row * 8 - 4) * scale,
                                                    (8 + 8 * menu.Options[i].Length) * scale, 16 * scale)));
            }
        }

        void DrawDialogue(Rect r, float scale, Ps2DialogueMenu menu)
        {
            if (menu.Columns > 0) DrawNameGrid(r, scale, menu);
            else if (menu.Options.Count > 0)
                Window(r, scale, 104, 8, 208, 128, MenuText(menu.Title, menu.Options, menu.Cursor, 8));
            messageNext = menu.Message != null && !menu.Choosing;
            if (menu.Message != null)
                Window(r, scale, 16, 142, 288, 74, menu.Message + (menu.Choosing ? "" :
                    "\n<size=" + (int)(7 * scale) + "><color=#aaaaaa>Z / Space: next</color></size>"));
        }

        /// <summary>Menu lines, scrolled so the highlighted one is visible.</summary>
        // The original's choices each have a small box before them (tiles $B4 $B5), the chosen
        // one red (Obj_RedCursor over it). Menu lines start with one of these two marks and the
        // windows draw the box.
        const char Chosen = '\u0001', Choice = '\u0002';

        static string MenuText(string title, IReadOnlyList<string> options, int cursor, int lines)
        {
            if (title.Length > 0) lines--;
            int first = Mathf.Clamp(cursor - lines / 2, 0, Mathf.Max(0, options.Count - lines));
            var menu = new StringBuilder(title.Length > 0 ? "<color=#aaaaaa>" + title + "</color>\n" : "");
            for (int i = first; i < options.Count && i < first + lines; i++)
                menu.Append(i == cursor ? Chosen : Choice).Append(' ').Append(options[i]).Append('\n');
            return menu.ToString();
        }

        // The original's battle windows (asm: PtrWin_Battle*, PtrWin_*Enemy*): place on the 64-cell
        // plane and size in 8-pixel cells, here in pixels.
        static readonly int[] slotBoxX = { 72, 184, 8, 248 };      // WinID_BattleFirst..FourthCharStats, y 168, 64x48

        const int DarkForceId = 125, MotherBrainId = 126;
        Ps2MotherBrain motherBrain;             // Mother Brain's fight: her picture and colours
        int battleFrames;

        void DrawBattle(Rect r, float scale)
        {
            // along the top, each group: its name (8 or 168, 8, 96x32) and the damage it took (104 or 264, 8, 48x32)
            // (not for Dark Force and Mother Brain: asm, formations $102 and up)
            for (int grp = 0; grp < 2 && game.Game.battle.enemy_id[0] < DarkForceId; grp++)
            {
                int id = game.Game.battle.enemy_id[grp], left = 0;
                bool used = id != 0 && (grp == 0 || game.Game.battle.enemy_num[1] >= 0);
                for (int slot = 0; slot < 8; slot++)
                    if (battle.EnemyAlive(slot) && battle.EnemyId(slot) == id) left++;
                Window(r, scale, 8 + grp * 160, 8, 96, 32, used && left > 0 ? Ps2.ps2_enemy_name(id) : "");
                Window(r, scale, 104 + grp * 160, 8, 48, 32, used ? DamageText(shownDamage[grp]) : "");
            }

            // the letter the messages use, under each enemy of a group
            if (tagStyle == null) tagStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, font = GameFont };
            tagStyle.fontSize = (int)(7 * scale);
            tagStyle.normal.textColor = Color.white;
            var pr = r; float ps = scale;                 // the picture (upright in fill screen: larger, Layout)
            if (BattleTall) Layout(out pr, out ps, out _, out _, out _);
            foreach (var (slot, middle) in EnemyPlaces())
            {
                if (measuring || !battle.EnemyAlive(slot)) continue;
                string name = battle.EnemyName(slot), kind = Ps2.ps2_enemy_name(battle.EnemyId(slot));
                // (in 3D, where the camera's swing has taken the enemy)
                var sw = models3DTex != null && battle3D != null ? battle3D.Shifted(new Vector2(middle, EnemyFloor)) : Vector2.zero;
                if (name.Length > kind.Length)
                    GUI.Label(new Rect(pr.x + (middle + sw.x - 12) * ps, pr.y + (EnemyFloor + sw.y + 1) * ps, 24 * scale, 10 * scale),
                              name.Substring(kind.Length + 1), tagStyle);
            }

            // along the bottom: a box per party slot (empty where nobody stands) and, in the middle,
            // FGHT / STGY (WinID_BattleOptions, 136, 168, 48x48)
            // The 3D mode's party stands behind these boxes. While someone acts, is struck or goes
            // down, the boxes are put away so the figures show; the message goes where they were.
            bool clear = Ps2Art.ThreeD && Ps2Battle3D.HeroesShown && battle.Message != null &&
                         (!battleView.Finished || Ps2Battle3D.HeroFalling);
            int members = Ps2.ps2_get_party_count(game.Game);
            for (int i = 0; i < 4 && !clear; i++)
            {
                if (i >= members) { Window(r, scale, slotBoxX[i], 168, 64, 48, ""); continue; }
                int id = Ps2.ps2_get_party_member(game.Game, i);
                var ch = game.GetChar(id);
                Window(r, scale, slotBoxX[i], 168, 64, 48, $"HP {battle.ShownHp(id),3}\nTP {battle.ShownTp(id),3}\n{ch.Name}");
            }
            bool top = battle.ChoosingInBox;
            var labels = battle.BoxLabels;
            // each choice's box on its own line above it (PlaneMap_WinBattleOptions)
            if (!clear) NarrowWindow(r, scale, 136, 168, 48, 48, (top && battle.Cursor == 0 ? Chosen : Choice) + "\n" + labels[0] + "\n" +
                                                     (top && battle.Cursor == 1 ? Chosen : Choice) + "\n" + labels[1]);

            // what is happening: just above the boxes (WinID_BattleMessage is 72, 136, 176x32; wider
            // and taller here, as these pages say more than the original's)
            if (battle.Message != null)
            {
                var parts = battle.Message.Split('\n');
                int longest = 0;
                foreach (var l in parts) longest = Math.Max(longest, l.Length);
                // the original's 160x32 at (80, 136) when the page fits; wider / taller, centred, when not
                int w = Math.Min(304, Math.Max(160, longest * 7 + 24)), h = Math.Max(32, 12 + 10 * parts.Length);
                Window(r, scale, 160 - w / 2, clear ? 216 - h : 168 - h, w, h, Typed(battle.Message));
                return;
            }
            if (top || battle.Options.Count == 0) return;

            // the orders, where the original has its windows; they grow up from the boxes
            int rows = System.Math.Min(battle.Options.Count + (battle.Title.Length > 0 ? 1 : 0), 8), hh = 16 + 10 * rows;
            string text = MenuText(battle.Title, battle.Options, battle.Cursor, 8);
            if (battle.Title == "Which enemies?") Window(r, scale, 168, 166 - hh, 144, hh, text);           // WinID_EnemyGroups (184, 120)
            else if (battle.Title.EndsWith("which item?")) Window(r, scale, 16, 166 - hh, 176, hh, text);  // WinID_BattleItemList (16, 120)
            else if (battle.Title.Contains("technique")) Window(r, scale, 64, 166 - hh, 176, hh, text);    // WinID_BattleTechList (64, 120)
            else Window(r, scale, 32, 166 - hh, 200, hh, text);                                             // WinID_BattleCommands (32, 128)
        }

        // ---- a fight filling an upright screen (not in the original) ---------------------------
        // The windows keep the original's size; the picture is drawn larger. The boxes along the top
        // go on the picture's top edge (the screen's, when it reaches past it), those along the bottom (and the windows above them) to the
        // bottom of the room above the controls; the picture, enlarged as far as the room between
        // them and the screen's width allow (no enemy or party member cut off at the sides), has its
        // party line (168, where gen2's party is cut at the waist) on the bottom boxes' top edge.
        // Its sky and ground carry on above and below it (DrawSkyGround). Sideways the picture
        // takes the full height already: the fight is drawn as the original's.

        bool BattleTall => battle != null && Ps2Art.FillScreen && Screen.height > Screen.width;

        /// <summary>Upright, the bottom boxes' top edge on the screen, for windows of size s0.</summary>
        static float BattleBoxTop(float s0) => Screen.height - Ps2TouchPad.Height - 56 * s0;

        /// <summary>How much larger than s0 the upright fight's picture is drawn.</summary>
        float BattleZoom(float s0)
        {
            if (game.Game.battle.enemy_id[0] >= DarkForceId) return 1f;      // Dark Force, Mother Brain: the whole picture
            float boxTop = BattleBoxTop(s0);
            float high = (boxTop - 40 * s0) / (128 * s0);                    // game rows 40..168 between the boxes
            float half = 0;                                                   // how far from the middle someone stands
            foreach (var (slot, middle) in EnemyPlaces())
                half = Mathf.Max(half, Mathf.Abs(middle - 160) + Mathf.Max(32, Ps2Gen2Battle.StandWidth(battle.EnemyId(slot)) / 2) + 8);
            int members = Ps2.ps2_get_party_count(game.Game);
            for (int i = 0; i < members && i < 4; i++)
                half = Mathf.Max(half, Mathf.Abs(Ps2BattleView.PartySpot(i).x - 160) + 32);
            float wide = half > 0 ? Screen.width / s0 / 2 / half : high;
            return Mathf.Clamp(Mathf.Min(high, wide), 1f, 2.5f);
        }

        void DrawBattleFilled(Rect r, float s0)
        {
            measuring = true; measured.Clear();
            DrawBattle(r, s0);
            measuring = false;
            if (measured.Count == 0) { DrawBattle(r, s0); return; }
            // r (Layout, unzoomed) has the bottom boxes at the bottom of the room; the top ones go on
            // the picture's top edge, as the original's (no higher than the screen's top: when the
            // picture could not be enlarged much, they stay by it, not up across the sky above it)
            Layout(out var picture, out _, out _, out _, out _);
            float topRow = Mathf.Max(0, picture.y);
            var at = new (float x, float y, float s)[measured.Count];
            for (int k = 0; k < measured.Count; k++)
                at[k] = (r.x + measured[k].x * s0, (measured[k].yMax <= 64 ? topRow : r.y) + measured[k].y * s0, s0);
            placed = new List<(float, float, float)>(at); placedAt = 0;
            DrawBattle(r, s0);
            placed = null;
        }

        /// <summary>The damage box (asm: Win_FirstEnemyInfo): the damage the group took, "miss",
        /// or "Heal" over what it recovered; empty before anything has hit.</summary>
        static string DamageText(int d)
        {
            if (d == 0) return "";
            if ((d & 0x8000) != 0) return "\nmiss";
            if ((d & 0x4000) != 0) return "Heal\n" + (d & 0x3FFF);
            return "\n" + d;
        }

        readonly int[] shownDamage = new int[2];
        int damageShot = -1;

        void OnGUI()
        {
            if (game == null || screen == null) return;
            if (Event.current.type == EventType.Repaint) ClearPointing();
            Layout(out var r, out float scale, out int fmx, out int fmy, out var ext);
            bool fill = Ps2Art.FillScreen;
            if (fill && !view3D) DrawAround(r, scale, fmx, fmy, ext);
            bool hiMargins = fill && fieldHiRes && aroundMode == Around.Map && aroundHi;
            if (fieldHiRes && !hiMargins) GUI.DrawTextureWithTexCoords(r, fieldBack, fieldUv, false);
            if (battleHiRes)
            {
                // the backdrop goes red while the party is hurt (the original turns its colour 0 red)
                var was = GUI.color;
                if (battleRed) GUI.color = new Color(1f, 0.3f, 0.3f, 1f);
                GUI.DrawTexture(r, battleBack, ScaleMode.StretchToFill, false);
                GUI.color = was;
                if (models3DTex != null)
                {   // the 3D fight over the whole screen: the figures down to the boxes' foot, the floor alone below
                    var v = models3DView;
                    var all = new Rect(r.x + v.x * scale, r.y + v.y * scale, v.width * scale, v.height * scale);
                    // (with the boxes up - as DrawBattle has them - nothing of the figures below their foot)
                    bool boxesUp = !(Ps2Battle3D.HeroesShown && battle.Message != null && (!battleView.Finished || Ps2Battle3D.HeroFalling));
                    float cut = Mathf.Clamp01(((boxesUp ? 216 : H) - v.y) / v.height);
                    GUI.DrawTextureWithTexCoords(new Rect(all.x, all.y, all.width, all.height * cut), models3DTex, new Rect(0, 1 - cut, 1, cut), true);
                    var below = ground3DTex != null ? ground3DTex : models3DTex;
                    if (cut < 1)
                        GUI.DrawTextureWithTexCoords(new Rect(all.x, all.y + all.height * cut, all.width, all.height * (1 - cut)), below, new Rect(0, 0, 1, 1 - cut), true);
                }
                GUI.BeginGroup(r);
                foreach (var (tex, uv, at) in battleHi)
                    GUI.DrawTextureWithTexCoords(new Rect(at.x * scale, at.y * scale, at.width * scale, at.height * scale), tex, uv, true);
                GUI.EndGroup();
            }
            if (!view3D)
                GUI.DrawTexture(battleHiRes ? new Rect(r.x + battleShift.x * scale, r.y + battleShift.y * scale, r.width, r.height) : r,
                                screen, ScaleMode.StretchToFill, fieldHiRes || battleHiRes);
            else if (veil3D.a > 0)
            {   // the 3D scene shows through; the fade goes over it
                var was3 = GUI.color;
                GUI.color = veil3D;
                GUI.DrawTexture(area3D, Texture2D.whiteTexture);
                GUI.color = was3;
            }
            if (fieldHiRes && partyTex != null)
            {
                // clipped to the game screen (in fill screen, to the whole area)
                var area = hiMargins ? ext : r;
                int ox = hiMargins ? fmx : 0, oy = hiMargins ? fmy : 0;
                GUI.BeginGroup(area);
                foreach (var (tex, uv, x, y, w, h) in hiSprites)
                    GUI.DrawTextureWithTexCoords(new Rect((x + ox) * scale, (y + oy) * scale, w * scale, h * scale), tex, uv, true);
                GUI.EndGroup();
            }
            if (fieldHiRes && fieldTop != null)
            {
                if (hiMargins)
                {
                    float fw = fieldTop.width / 2f, fh = fieldTop.height / 2f;
                    float x0 = Mathf.Max(0, fieldCamX - fmx), y0 = Mathf.Max(0, fieldCamY - fmy);
                    float x1 = Mathf.Min(fw, fieldCamX + W + fmx), y1 = Mathf.Min(fh, fieldCamY + H + fmy);
                    if (x1 > x0 && y1 > y0)
                        GUI.DrawTextureWithTexCoords(new Rect(ext.x + (x0 - (fieldCamX - fmx)) * scale, ext.y + (y0 - (fieldCamY - fmy)) * scale,
                                                              (x1 - x0) * scale, (y1 - y0) * scale), fieldTop,
                                                     new Rect(x0 / fw, 1f - y1 / fh, (x1 - x0) / fw, (y1 - y0) / fh), true);
                }
                else GUI.DrawTextureWithTexCoords(r, fieldTop, fieldUv, true);
            }
            foreach (var (tex, x, y, w, h) in hiRes)
                GUI.DrawTexture(new Rect(r.x + x * scale, r.y + y * scale, w * scale, h * scale), tex, ScaleMode.StretchToFill, true);
            Layout(out r, out scale, out _, out _, out _, false);      // the windows at their own size, whatever the zoom
            Ps2TouchPad.Draw();
            DrawFps();
            DrawBench();

            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
            Ps2.ps2_get_position(game.Game, out int map, out int my, out int mx);
            game.GetActor(0, out var lead);
            var sb = new StringBuilder();
            sb.Append($"map {map}  leader ({lead.x:X},{lead.y:X}) facing {lead.facing} frame {lead.frame}   frame {frames}   last flags {lastFlags}   sound {lastSound:X2}");
            sb.Append($"{(paused ? "   <b>PAUSED</b> (P, N to step)" : "")}\n");
            for (int i = 0; i < Ps2.ps2_get_party_count(game.Game); i++)
            {
                var ch = game.GetChar(Ps2.ps2_get_party_member(game.Game, i));
                sb.Append($"{ch.Name} L{ch.level} HP {ch.hp}/{ch.maxHp} TP {ch.tp}/{ch.maxTp}    ");
            }
            sb.Append($"meseta {Ps2.ps2_get_money(game.Game)}\n");
            foreach (var l in log) sb.Append(l).Append("   ");
            if (!Ps2TouchPad.Shown && !fill && Application.isEditor) GUI.Label(new Rect(8, r.yMax + 6, Screen.width - 16, 130), sb.ToString(), style);   // the controls are there on a phone

            if (naming != null) { DrawDialogue(r, scale, naming); return; }
            if (front != null) { DrawFront(r, scale); return; }
            if (automap != null) { DrawAutomap(r, scale); return; }
            if (battle != null) { if (BattleTall) DrawBattleFilled(r, scale); else DrawBattle(r, scale); return; }
            if (sceneMenu != null) { if (SceneFilled) DrawSceneFilled(scale); else DrawSceneDialogue(r, scale, sceneMenu); return; }
            if (mapMenu != null) { DrawMapMenu(r, scale, mapMenu); return; }

            if (demo) { if (messages.Count > 0) Window(r, scale, 56, 136, 208, 80, Typed(messages.Peek(), DemoFramesPerChar)); return; }   // typed out, as the original does
            string box = overlay ?? (messages.Count > 0 ? messages.Peek() + "\n<size=" + (int)(7 * scale) + "><color=#aaaaaa>" + (messages.Count > 1 ? $"(+{messages.Count - 1} more)  " : "") + (Choosing ? "Up / Down, then Z / Space" : "Z / Space: next") + "</color></size>" : null);
            if (box != null)
            {
                // a message window like the original's: lower part of the screen, white on dark blue
                Window(r, scale, 56, 160, 208, 56, Typed(overlay ?? messages.Peek()));   // WinID_ScriptMessage, as the original's talk
            }

            if (Choosing)
            {
                Window(r, scale, 240, 88, 56, 40, (choiceYes ? Chosen : Choice) + " YES\n" + (choiceYes ? Choice : Chosen) + " NO");
            }
        }
    }
}