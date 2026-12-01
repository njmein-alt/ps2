// Ps2PlayCheck.cs - presses Play on the test scene, walks Rolf with scripted input,
// saves screenshots and logs what happened, then quits the editor.
//
//   Unity -projectPath unity -executeMethod PhantasyStar2.EditorTools.Ps2PlayCheck.Run -ps2shots <folder> [-ps2gen2]
//
// (Not batch mode: the Game view has to draw for the screenshots.)
// Logic() runs the same walk headlessly and can be used from batch mode.
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    [InitializeOnLoad]
    public static class Ps2PlayCheck
    {
        const string KeyDir = "ps2playcheck.dir";
        static double t0 = -1;
        static int phase;
        static readonly StringBuilder log = new StringBuilder();

        static Ps2PlayCheck()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(KeyDir, ""))) return;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            string dir = Path.GetFullPath("PlayCheck");
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-ps2shots") dir = a[i + 1];
            // -ps2gen2: the whole check in the Gen 2 graphics mode (else in the original's)
            PhantasyStar2.Ps2Art.Gen2 = Array.IndexOf(a, "-ps2gen2") >= 0;
            PhantasyStar2.Ps2Art.FillScreen = Array.IndexOf(a, "-ps2fill") >= 0;     // -ps2fill: in fill screen
            Directory.CreateDirectory(dir);
            SessionState.SetString(KeyDir, dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Ps2Test.unity");
            var gv = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            gv.maximized = true;
            gv.Focus();
            EditorApplication.EnterPlaymode();
        }

        static void Note(string s) { log.Append(s).Append('\n'); Debug.Log("[ps2 play] " + s); }

        static string Where(Ps2TestScene s)
        {
            var g = s.Session;
            Ps2.ps2_get_position(g.Game, out int map, out _, out _);
            g.GetActor(0, out var lead);
            return $"mode {g.Mode}, map {map}, leader ({lead.x},{lead.y}) facing {lead.facing}, overlay: {(s.Overlay ?? "none").Split('\n')[0]}, music {s.MusicPlaying:X}";
        }

        static int introPhase;
        static double pressUntil = -1, nextPress, shotAt;
        static bool namedShot, openingShot, demoDone, creditsShot;
        static int endPage;
        static double demoAt, demoShot, demoStart = -1;
        static string demoText;
        static int demoShots;
        static int lastShot = -1, pageShots;
        static Buttons pressButton;
        /// <summary>Holds a button long enough for the game to see it (one editor tick can be missed).</summary>
        static void Press(Buttons b, double t) { pressButton = b; pressUntil = t + 0.3; }

        static string SceneText(Ps2TestScene s) => s.SceneMenu == null ? "no scene screen" :
            $"scene {s.SceneMenu.Scene}, page '{s.SceneMenu.Message?.Replace('\n', ' ')}', choices [{string.Join(", ", s.SceneMenu.Options)}]";

        // the overworld, the Biosystems lab, a dam, a Dezolis map, and Climatrol
        static readonly int[] MapTour = { Ids.MAP_MOTA_OVERWORLD, Ids.MAP_BIOSYSTEMS_LAB_B1, Ids.MAP_GREEN_DAM_F1,
                                          Ids.MAP_DEZOLIS_SKURE, Ids.MAP_CLIMATROL_F1 };
        static int mapShot;

        static void Visit(Ps2TestScene s, int map)
        {
            var g = s.Session.Game;
            int y = 0x200, x = 0x200;
            // where some door or stair in the game puts the party on this map
            byte[] t = Ps2.ps2_map_transitions;
            bool found = false;
            for (int from = 0; from < Consts.PS2_MAP_COUNT && !found; from++)
                for (int k = Ps2.ps2_maps[from].transitions; k + 5 < t.Length && t[k] != 0xFF; k += 6)
                    if (t[k + 2] == 0 && t[k + 3] == map) { y = t[k + 4] << 4; x = t[k + 5] << 4; found = true; break; }
            if (map == Ids.MAP_MOTA_OVERWORLD) { y = Ps2.ps2_overworld_exits[0][1] << 4; x = Ps2.ps2_overworld_exits[0][2] << 4; }
            g.map = (ushort)map; g.map_y = (ushort)y; g.map_x = (ushort)x;
            g.game_mode = (byte)Ids.GAMEMODE_MAP;
            s.Session.BeginMap();
        }

        static void Shot(string dir, string name) => ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));

        static void Tick()
        {
            string dir = SessionState.GetString(KeyDir, "");
            if (!EditorApplication.isPlaying) return;
            var s = UnityEngine.Object.FindFirstObjectByType<Ps2TestScene>();
            if (s == null || s.Session == null) return;
            if (t0 < 0) t0 = EditorApplication.timeSinceStartup;
            double t = EditorApplication.timeSinceStartup - t0;

            Buttons held = Buttons.None;
            // the title and the narration come first
            if (introPhase < 4 || introPhase == 31)
            {
                if (introPhase == 0 && t > 3) { Note("front: " + (s.Front == null ? "none" : s.Front.Kind + " [" + string.Join(", ", s.Front.Options) + "]")); Shot(dir, "0-title.png"); introPhase = 1; nextPress = t + 1; }
                else if (introPhase == 1 && t > nextPress)
                {
                    // choose NEW GAME (CONTINUE is highlighted when a save exists)
                    if (s.Front != null && s.Front.Waiting) { Press(Buttons.Start, t); nextPress = t + 0.8; }
                    else if (s.Front != null && s.Front.Options.Count > 1 && s.Front.Cursor == 1) { Press(Buttons.Down, t); nextPress = t + 0.8; }
                    else { Press(Buttons.A, t); introPhase = 2; nextPress = t + 1.5; }
                }
                // the hero's name: B leaves the name window with the name kept
                else if (introPhase == 2 && t > nextPress && s.Naming != null)
                {
                    if (s.Naming.Columns > 0 && !namedShot) { Note("naming: " + s.Naming.Message?.Replace('\n', ' ') + " [" + s.Naming.Title + "]"); Shot(dir, "0-name.png"); namedShot = true; nextPress = t + 0.8; }
                    else { Press(s.Naming.Columns > 0 ? Buttons.B : Buttons.A, t); nextPress = t + 0.8; }
                }
                else if (introPhase == 2 && t > nextPress) { Note("intro: " + s.Front?.Message?.Replace('\n', ' ')); Shot(dir, "0-intro.png"); introPhase = 3; nextPress = t + 1; }
                else if (introPhase == 3 && t > nextPress)
                {
                    // press B until the narration closes, then start the walk on a fresh clock
                    if (s.Front != null) { Press(Buttons.B, t); nextPress = t + 1; }
                    else { introPhase = 31; nextPress = t + 1; }
                }
                else if (introPhase == 31 && t > nextPress)
                {
                    // the opening: the walk to the tower, the Governor, the walk home, Nei - read through it
                    var g = s.Session.Game;
                    if (!openingShot && s.SceneMenu != null) { Note("opening: " + SceneText(s)); Shot(dir, "0-governor.png"); openingShot = true; nextPress = t + 0.5; }
                    else if (s.SceneMenu != null || g.cutscene_flag != 0 || s.PendingMessages > 0 || s.Session.Mode != GameMode.Map) { Press(Buttons.A, t); nextPress = t + 0.5; }
                    else
                    {
                        Note($"after the opening: {Where(s)}, party {g.party_count_m1 + 1}");
                        if (Ps2Art.Gen2 && Array.IndexOf(Environment.GetCommandLineArgs(), "-ps2opening") >= 0)
                        {
                            // -ps2opening: only the opening (the walk after it follows the original's streets)
                            Shot(dir, "0-after-opening.png");
                            File.WriteAllText(Path.Combine(dir, "playcheck.txt"), log.ToString());
                            SessionState.EraseString(KeyDir);
                            EditorApplication.update -= Tick;
                            EditorApplication.Exit(0);
                            return;
                        }
                        introPhase = 4; t0 = -1; pressUntil = -1;
                    }
                }
                Buttons front = t < pressUntil ? pressButton : Buttons.None;
                s.scriptedInput = () => front;
                return;
            }
            if (phase == 0 && t > 3) { Note("start: " + Where(s)); Shot(dir, "1-paseo-start.png"); phase = 1; }
            // north into Rolf's house, then leave it with B
            else if (phase == 1) { held = Buttons.Up; if (s.SceneMenu != null || t > 15) { Note("after walking north: " + Where(s)); phase = 2; nextPress = t + 1; } }
            else if (phase == 2 && t > nextPress) { Note("house: " + SceneText(s)); Shot(dir, "2-rolf-house.png"); nextPress = t + 1; phase = 3; }
            else if (phase == 3 && t > nextPress)
            {
                if (s.SceneMenu != null && t < 60) { Press(Buttons.B, t); nextPress = t + 0.6; }
                else { Note("left the house: " + Where(s)); phase = 4; t0 = EditorApplication.timeSinceStartup; pressUntil = -1; }
            }
            else if (phase == 4 && t > 0.5) { phase = 5; }
            else if (phase == 5) { held = t < 5 ? Buttons.Down : t < 9 ? Buttons.Left : Buttons.None; if (t > 10) { Note("after A, down, left: " + Where(s)); Shot(dir, "3-walk.png"); phase = 6; } }
            else if (phase == 6 && t > 12) { Press(Buttons.A, t); phase = 7; }
            else if (phase == 7 && t > 13) { Note("after A: " + Where(s) + $", messages waiting {s.PendingMessages}"); Shot(dir, "4-after-a.png"); phase = 8; }
            // A closes that message, then a real question: the dungeon piano's event, queued as the engine does it
            else if (phase == 8 && t > 15) { Press(Buttons.A, t); phase = 9; }
            else if (phase == 9 && t > 16)
            {
                s.Session.Game.interaction_type = 0x0007;
                s.Session.Game.interaction_pending = true;
                phase = 10;
            }
            else if (phase == 10 && t > 17.5) { Note($"first page: waiting {s.Session.WaitingForAnswer}, choice window {s.Choosing}, pages left {s.PendingMessages}"); Press(Buttons.A, t); phase = 101; }
            else if (phase == 101 && t > 19) { Note($"asked: waiting {s.Session.WaitingForAnswer}, choice window {s.Choosing}"); Shot(dir, "5-question.png"); phase = 11; }
            else if (phase == 11 && t > 20) { Press(Buttons.Down, t); phase = 12; }
            else if (phase == 12 && t > 21) { Shot(dir, "6-no-selected.png"); phase = 13; }
            else if (phase == 13 && t > 23) { Press(Buttons.A, t); phase = 14; }
            else if (phase == 14 && t > 25) { Note($"answered NO: waiting {s.Session.WaitingForAnswer}, {Where(s)}, messages waiting {s.PendingMessages}"); Shot(dir, "7-answered.png"); phase = 15; }
            // a battle, set up the way a random encounter does it
            else if (phase == 15 && t > 27)
            {
                s.Session.Game.battle.formation = 1;
                s.Session.Game.game_mode = (byte)Ids.GAMEMODE_BATTLE;
                phase = 151;
            }
            else if (phase == 151 && t > 27.2) { Shot(dir, "7b-battle-fade.png"); phase = 16; }     // the fade to white
            else if (phase == 16 && t > 29)
            {
                Note($"battle started: {s.Battle != null}, page: {s.Battle?.Message?.Replace('\n', ' ')}, music {s.MusicPlaying:X}");
                Shot(dir, "8-battle-start.png"); nextPress = t + 1; phase = 17;
            }
            else if (phase == 17)                    // read the pages until the menu shows
            {
                if (s.Battle != null && s.Battle.Message != null) { if (t > nextPress) { Press(Buttons.A, t); nextPress = t + 0.8; } }
                else if (t > nextPress) { Shot(dir, "9-battle-menu.png"); nextPress = t + 1; phase = 18; }
            }
            else if (phase == 18 && t > nextPress) { Press(Buttons.A, t); nextPress = t + 1.5; shotAt = t; phase = 181; }      // FIGHT
            // the first action's animation, early and late
            else if (phase == 181 && t > shotAt + 0.3) { Shot(dir, "10a-action-early.png"); Note("early: " + s.BattleInfo); phase = 182; }
            else if (phase == 182 && t > shotAt + 0.7) { Shot(dir, "10b-action-late.png"); Note("late: " + s.BattleInfo); phase = 19; }
            else if (phase == 19 && t > nextPress)
            {
                Note($"after FIGHT: rounds {s.Battle?.Rounds}, page: {s.Battle?.Message?.Replace('\n', ' ')}, pages {s.Battle?.PendingPages}");
                Shot(dir, "10-battle-round.png"); nextPress = t + 1; phase = 20;
            }
            else if (phase == 20)                    // keep fighting until it ends
            {
                if (s.Battle == null) { nextPress = t + 1; phase = 21; }
                else
                {
                    // a shot early in each of the first pages: the actions' animations
                    if (s.Battle.ShotNumber != lastShot) { lastShot = s.Battle.ShotNumber; shotAt = t; pageShots++; }
                    if (pageShots <= 8 && shotAt > 0 && t > shotAt + 0.25)
                    {
                        Shot(dir, $"12-page-{pageShots}.png");
                        Note($"page {pageShots}: {s.Battle.Message?.Replace('\n', ' ')} | {s.BattleInfo}");
                        shotAt = -1;
                    }
                    if (t > nextPress) { Press(Buttons.A, t); nextPress = t + 1.2; }
                }
                if (t > 120) { Note("battle did not end in time"); phase = 21; }
            }
            else if (phase == 21 && t > nextPress)
            {
                Note("after the battle: " + Where(s));
                Shot(dir, "11-after-battle.png"); nextPress = t + 2; phase = 22;
            }
            else if (phase == 22 && t > nextPress)
            {
                var g = s.Session.Game;
                g.scene = (ushort)Ids.SCENE_ITEM_STORE; g.portrait = 12; g.scene_param[0] = 4; g.scene_param[1] = 0;
                g.game_mode = (byte)Ids.GAMEMODE_SCENE;
                phase = 23; nextPress = t + 1.5;
            }
            else if (phase == 23 && t > nextPress) { Note("shop: " + SceneText(s) + $", music {s.MusicPlaying:X}"); Shot(dir, "12-shop.png"); nextPress = t + 1; phase = 24; }
            else if (phase == 24 && t > nextPress) { Press(Buttons.A, t); nextPress = t + 1.2; phase = 25; }     // BUY
            else if (phase == 25 && t > nextPress) { Note("shop stock: " + SceneText(s)); Shot(dir, "13-shop-stock.png"); nextPress = t + 1; phase = 26; }
            else if (phase == 26 && t > nextPress) { Press(Buttons.A, t); nextPress = t + 1.2; phase = 27; }     // first item
            else if (phase == 27 && t > nextPress) { Press(Buttons.A, t); nextPress = t + 1.2; phase = 28; }     // for Rolf
            else if (phase == 28 && t > nextPress)
            {
                Note($"bought: money {s.Session.Game.money}, {SceneText(s)}"); Shot(dir, "14-bought.png"); nextPress = t + 1; phase = 29;
            }
            else if (phase == 29 && t > nextPress)
            {
                if (s.SceneMenu != null && t < 200) { Press(Buttons.B, t); nextPress = t + 0.6; }
                else { Note("left the shop: " + Where(s)); phase = 30; nextPress = t + 2; }
            }
            else if (phase == 30 && t > nextPress) { Press(Buttons.C, t); nextPress = t + 1.5; phase = 31; }
            else if (phase == 31 && t > nextPress)
            {
                Note($"map menu: open {s.MapMenu != null}, choices [{(s.MapMenu == null ? "" : string.Join(", ", s.MapMenu.Options))}]");
                Shot(dir, "15-map-menu.png"); nextPress = t + 1; phase = 32;
            }
            // TECH: whose techniques, with everyone's HP and TP along the bottom
            else if (phase == 32 && t > nextPress) { Press(Buttons.Down, t); nextPress = t + 0.6; phase = 321; }
            else if (phase == 321 && t > nextPress) { Press(Buttons.Down, t); nextPress = t + 0.6; phase = 322; }
            else if (phase == 322 && t > nextPress) { Press(Buttons.A, t); nextPress = t + 1; phase = 323; }
            else if (phase == 323 && t > nextPress) { Note("tech: " + string.Join(", ", s.MapMenu?.Options ?? new string[0])); Shot(dir, "15b-map-tech.png"); nextPress = t + 0.5; phase = 324; }
            else if (phase == 324 && t > nextPress) { Press(Buttons.B, t); nextPress = t + 0.8; phase = 325; }
            else if (phase == 325 && t > nextPress) { Press(Buttons.B, t); nextPress = t + 1.2; phase = 33; }
            // the overworld and some dungeons, each where a door puts the party
            else if (phase == 33 && t > nextPress) { mapShot = 0; phase = 34; }
            else if (phase == 34 && t > nextPress)
            {
                if (mapShot >= MapTour.Length) { phase = 40; nextPress = t + 1; }
                else
                {
                    Visit(s, MapTour[mapShot]);
                    phase = 35; nextPress = t + 1.5;
                }
            }
            else if (phase == 35 && t > nextPress)
            {
                Note($"tour: map {MapTour[mapShot]}, {Where(s)}");
                Shot(dir, $"2{mapShot}-map-{MapTour[mapShot]:X2}.png");
                mapShot++; phase = 34; nextPress = t + 1;
            }
            // a new companion at Rolf's door, and the name window: YES, then "AD"
            else if (phase == 40 && t > nextPress)
            {
                var g = s.Session.Game;
                g.party_joined = 1; g.party_join_next = 2;
                g.map = (ushort)Ids.MAP_PASEO; g.scene = 1; g.game_mode = (byte)Ids.GAMEMODE_SCENE;
                phase = 41; nextPress = t + 2;
            }
            else if (phase == 41 && t > nextPress)
            {
                var m = s.SceneMenu;
                if (m == null || (m.Done && m.Message == null)) { Note("name: no scene opened"); phase = 49; }
                else if (!m.Choosing) { Press(Buttons.A, t); nextPress = t + 0.5; }
                else if (m.Columns == 0) { Note("name: asked " + SceneText(s)); Press(Buttons.A, t); nextPress = t + 1; }   // YES
                else { Press(Buttons.A, t); nextPress = t + 0.5; phase = 42; }                                               // A
            }
            else if (phase == 42 && t > nextPress) { Press(Buttons.Right, t); nextPress = t + 0.4; phase = 43; }
            else if (phase == 43 && t > nextPress) { Press(Buttons.Right, t); nextPress = t + 0.4; phase = 44; }
            else if (phase == 44 && t > nextPress) { Press(Buttons.Right, t); nextPress = t + 0.4; phase = 45; }
            else if (phase == 45 && t > nextPress) { Press(Buttons.A, t); nextPress = t + 0.8; phase = 46; }                // D
            else if (phase == 46 && t > nextPress) { Note("name: " + s.SceneMenu?.Title); Shot(dir, "16-name-window.png"); nextPress = t + 0.5; phase = 49; }
            // the title left alone: the demo, then Start back to the title
            else if (phase == 49 && t > nextPress && !demoDone) { s.BackToTitle(); demoAt = t; phase = 50; }
            // the demo from the title, whole: each narration line logged with its time, then the end
            else if (phase == 50 && s.Demo)
            {
                if (demoStart < 0) { demoStart = t; Note($"demo started after {t - demoAt:F0} s on the title"); }
                string now = s.MessageNow;
                if (now != null && now != demoText) { Note($"demo {t - demoStart:F0} s: {now.Replace('\n', ' ')}"); if (demoShots < 2) Shot(dir, $"0-demo-{++demoShots}.png"); }
                demoText = now;
            }
            else if (phase == 50 && demoStart >= 0 && !s.Demo) { Note($"demo ended after {t - demoStart:F0} s: {s.Front?.Kind}"); phase = 52; nextPress = t + 1; }
            else if (phase == 50 && demoStart < 0 && t > demoAt + 45) { Note("demo: did not start"); phase = 52; }
            else if (phase == 50 && t > demoAt + 300) { Note("demo: still going after 5 minutes"); phase = 51; }
            else if (phase == 51) { Press(Buttons.Start, t); nextPress = t + 1.5; phase = 52; }
            else if (phase == 52 && t > nextPress) { Note($"after Start: demo {s.Demo}, title {s.Front?.Kind}"); demoDone = true; s.ShowEnding(); endPage = 0; phase = 53; nextPress = t + 1; }
            // the ending: Kain's last words (the third page) and the first screen of credits
            else if (phase == 53 && t > nextPress)
            {
                if (s.Front == null || s.Front.Kind != FrontKind.Ending) { phase = 49; nextPress = t; }
                else if (endPage == 2) { Note("ending: " + s.Front.Message?.Replace('\n', ' ')); Shot(dir, "30-ending-kain.png"); endPage++; nextPress = t + 0.5; }
                else if (s.Front.Credits && !creditsShot) { Note("credits: " + s.Front.Message?.Replace('\n', ' ')); Shot(dir, "31-credits.png"); creditsShot = true; nextPress = t + 0.5; }
                else if (creditsShot) { phase = 49; nextPress = t; }
                else { Press(Buttons.A, t); endPage++; nextPress = t + 0.6; }
            }
            else if (phase == 49 && t > nextPress)
            {
                File.WriteAllText(Path.Combine(dir, "playcheck.txt"), log.ToString());
                SessionState.EraseString(KeyDir);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
                return;
            }
            if (t < pressUntil) held = pressButton;
            Buttons h = held;
            s.scriptedInput = () => h;
        }

        /// <summary>The handoff's checks, run on the engine without a scene.</summary>
        [MenuItem("PS2/Logic Check")]
        public static void Logic()
        {
            var sb = new StringBuilder();
            var game = new Ps2Session(0x2A6D365A);
            int messages = 0;
            game.Message += _ => messages++;
            game.BeginMap();
            game.GetActor(0, out var start);
            sb.Append($"start: map {Map(game)} leader ({start.x},{start.y})\n");
            int lastY = start.y, lastChange = -1;
            var steps = new StringBuilder();
            for (int f = 0; f < 1200; f++)
            {
                Buttons dir = f < 96 ? Buttons.Down : Buttons.Up;    // 96 frames down (6 tiles at 16 frames), then back north
                var fl = game.MapFrame(dir, (f == 0 || f == 96) ? dir : Buttons.None, false);
                game.GetActor(0, out var a);
                if (f < 96 && a.y != lastY && a.y % 16 == 0) { if (lastChange >= 0) steps.Append(f - lastChange).Append(' '); lastChange = f; }
                lastY = a.y;
                if (f == 95) sb.Append($"after 96 frames south: leader ({a.x},{a.y})\n");
                if (game.Mode != GameMode.Map || (fl & FrameFlags.MapChanged) != 0)
                {
                    sb.Append($"frame {f}: mode {game.Mode}, flags {fl}, scene {Ps2.ps2_get_scene(game.Game, out _, out _, out _)}, map {Map(game)}\n");
                    break;
                }
            }
            sb.Append("frames per tile walking south: ").Append(steps).Append('\n');
            sb.Append($"messages so far: {messages}\n");
            string text = sb.ToString();
            Debug.Log("[ps2 logic]\n" + text);
            string[] a2 = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a2.Length; i++) if (a2[i] == "-ps2shots") File.WriteAllText(Path.Combine(a2[i + 1], "logic.txt"), text);
        }

        static int Map(Ps2Session g) { Ps2.ps2_get_position(g.Game, out int m, out _, out _); return m; }
    }
}
