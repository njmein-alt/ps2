// Ps2TouchPad.cs - on-screen controls for phones: a d-pad at the bottom left, A / B / C at
// the bottom right and Start between them, under the game screen (portrait); held sideways
// (landscape) the picture takes the full height and the controls sit either side of it: the
// d-pad low on the left, A, B and C rising to the right, Start small under the picture.
//
//   Buttons held = keyboard | gamepad | Ps2TouchPad.Held();   // once per Update
//   Ps2TouchPad.Draw();                                         // in OnGUI
//
// Shown on phones and tablets, or once the screen has been touched. Uses the legacy input
// manager (Input.touches), as the rest of the test scene does.
using System.Collections.Generic;
using UnityEngine;

namespace PhantasyStar2
{
    public static class Ps2TouchPad
    {
        static bool touched;
        static Buttons last;
        // fingers put down away from the controls (fingerId), and the pinch two of them make
        static readonly HashSet<int> free = new HashSet<int>();
        static float pinchWas;

        /// <summary>How much two fingers on the open screen moved apart this frame (1: not at
        /// all, or no pinch), and whether a pinch is going on.</summary>
        public static float Pinch { get; private set; } = 1;
        public static bool Pinching { get; private set; }

        // the 3D map's camera (not in the original): two fingers on the open screen also turn it
        // (Twist, degrees this frame); one finger drags it about (Drag, pixels this frame, the
        // screen's way up); two quick taps put it back (DoubleTap, this frame)
        public static float Twist { get; private set; }
        public static Vector2 Drag { get; private set; }
        public static bool DoubleTap { get; private set; }
        static float angleWas = float.NaN, lastTap = -1;
        static Vector2 lastTapAt;

        public static bool Shown => Application.isMobilePlatform || touched;

        /// <summary>Shows the controls without a touch (checking a desktop build: -ps2touch).</summary>
        public static void Show() => touched = true;

        /// <summary>The phone is held sideways: the controls go beside the picture, not under it.</summary>
        public static bool Landscape => Screen.width > Screen.height;

        /// <summary>Sideways: how far in from each side the controls reach (none upright: they are
        /// below the picture, Height).</summary>
        public static float SideBand => Shown && Landscape ? Unit * 3.4f : 0;

        /// <summary>The height the controls take at the bottom of the screen, in pixels
        /// (none when sideways: they are beside the picture).</summary>
        public static float Height => Shown && !Landscape ? Unit * 4.2f : 0;

        // sideways smaller, to keep within the room beside the picture (and leave the battle
        // boxes room to grow, Ps2TestScene.DrawBattleFilled)
        static float Unit => Mathf.Min(Screen.width, Screen.height) / (Landscape ? 9.5f : 7.5f);

        // centres in GUI coordinates (top left origin)
        // sideways (as the owner's example): the d-pad low on the left; A, B and C in a line
        // rising to the right at the bottom right; Start small, under the middle of the picture
        static Vector2 Pad => Landscape ? new Vector2(Unit * 2.2f, Screen.height - Unit * 1.8f)
                                        : new Vector2(Unit * 1.9f, Screen.height - Unit * 2.35f);
        static float PadRadius => Unit * (Landscape ? 1.45f : 1.55f);
        static Vector2 A => Landscape ? new Vector2(Screen.width - Unit * 5.0f, Screen.height - Unit * 0.95f)
                                      : new Vector2(Screen.width - Unit * 3.2f, Screen.height - Unit * 1.4f);
        static Vector2 B => Landscape ? new Vector2(Screen.width - Unit * 3.0f, Screen.height - Unit * 1.55f)
                                      : new Vector2(Screen.width - Unit * 2.0f, Screen.height - Unit * 2.15f);
        static Vector2 C => Landscape ? new Vector2(Screen.width - Unit * 1.0f, Screen.height - Unit * 2.15f)
                                      : new Vector2(Screen.width - Unit * 0.8f, Screen.height - Unit * 2.9f);
        static Vector2 Start => Landscape ? new Vector2(Screen.width * 0.5f, Screen.height - Unit * 0.6f)
                                          : new Vector2(Screen.width * 0.5f, Screen.height - Unit * 0.4f);
        static Vector2 StartSize => Landscape ? new Vector2(Unit * 1.3f, Unit * 0.45f) : new Vector2(Unit * 1.4f, Unit * 0.5f);
        static float ButtonRadius => Unit * 0.62f;

        /// <summary>Where Start is drawn (GUI coordinates), or an empty rect when the controls are not shown.</summary>
        public static Rect StartRect
        {
            get
            {
                if (!Shown) return Rect.zero;
                float w = StartSize.x, h = StartSize.y;
                return new Rect(Start.x - w / 2, Start.y - h / 2, w, h);
            }
        }

        /// <summary>The buttons the fingers on the screen hold now.</summary>
        public static Buttons Held()
        {
            Buttons b = Buttons.None;
            // the fingers that started away from the controls: two of them pinch
            Vector2 p0 = default, p1 = default;
            int n = 0;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                var at = new Vector2(t.position.x, Screen.height - t.position.y);
                if (t.phase == TouchPhase.Began && At(at) == Buttons.None) free.Add(t.fingerId);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { free.Remove(t.fingerId); continue; }
                if (free.Contains(t.fingerId)) { if (n == 0) p0 = t.position; else if (n == 1) p1 = t.position; n++; }
            }
            Pinching = n >= 2;
            Pinch = 1;
            Twist = 0;
            if (Pinching)
            {
                float d = Vector2.Distance(p0, p1);
                if (pinchWas > 0 && d > 0) Pinch = d / pinchWas;
                pinchWas = d;
                float ang = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
                if (!float.IsNaN(angleWas)) Twist = Mathf.DeltaAngle(angleWas, ang);
                angleWas = ang;
            }
            else { pinchWas = 0; angleWas = float.NaN; }
            Drag = Vector2.zero;
            DoubleTap = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (!free.Contains(t.fingerId)) continue;
                if (n == 1 && t.phase == TouchPhase.Moved) Drag = t.deltaPosition;
                if (t.phase == TouchPhase.Began && n == 1)
                {
                    if (Time.unscaledTime - lastTap < 0.35f && (t.position - lastTapAt).magnitude < Unit) { DoubleTap = true; lastTap = -1; }
                    else { lastTap = Time.unscaledTime; lastTapAt = t.position; }
                }
            }
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                touched = true;
                if (Pinching && free.Contains(t.fingerId)) continue;     // a pinch presses nothing
                b |= At(new Vector2(t.position.x, Screen.height - t.position.y));
            }
            last = b;
            return b;
        }

        /// <summary>A point (GUI coordinates, top left origin) is on one of the controls.</summary>
        public static bool OnControls(Vector2 p) => Shown && At(p) != Buttons.None;

        static Buttons At(Vector2 p)
        {
            Vector2 d = p - Pad;
            if (d.magnitude <= PadRadius * 1.3f && d.magnitude >= PadRadius * 0.18f)
            {
                // eight ways: a direction counts once it is a good part of the push
                Buttons b = Buttons.None;
                float x = d.x / d.magnitude, y = d.y / d.magnitude;
                if (x < -0.38f) b |= Buttons.Left; else if (x > 0.38f) b |= Buttons.Right;
                if (y < -0.38f) b |= Buttons.Up; else if (y > 0.38f) b |= Buttons.Down;
                return b;
            }
            float r = ButtonRadius * 1.25f;
            if ((p - A).magnitude <= r) return Buttons.A;
            if ((p - B).magnitude <= r) return Buttons.B;
            if ((p - C).magnitude <= r) return Buttons.C;
            if (Mathf.Abs(p.x - Start.x) <= StartSize.x * 0.6f && Mathf.Abs(p.y - Start.y) <= StartSize.y * 0.9f) return Buttons.Start;
            return Buttons.None;
        }

        static GUIStyle label;

        public static void Draw()
        {
            if (!Shown) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            var old = GUI.color;

            // the d-pad: a round base, a cross on it, an arrow on each arm
            Disc(Pad, PadRadius * 1.05f, new Color(0.12f, 0.14f, 0.2f, 0.55f));
            float arm = PadRadius * 0.62f;
            Arm(Pad + new Vector2(0, -PadRadius * 0.66f), arm, (last & Buttons.Up) != 0, "▲");
            Arm(Pad + new Vector2(0, PadRadius * 0.66f), arm, (last & Buttons.Down) != 0, "▼");
            Arm(Pad + new Vector2(-PadRadius * 0.66f, 0), arm, (last & Buttons.Left) != 0, "◀");
            Arm(Pad + new Vector2(PadRadius * 0.66f, 0), arm, (last & Buttons.Right) != 0, "▶");

            Round(A, (last & Buttons.A) != 0, "A");
            Round(B, (last & Buttons.B) != 0, "B");
            Round(C, (last & Buttons.C) != 0, "C");
            Round(Start, (last & Buttons.Start) != 0, "START", 0.8f);
            GUI.color = old;
        }

        // light pads, brighter while held, on a dark backing with dark-shadowed letters, so they
        // show on a bright picture (gen2's title) as well as on black
        static void DrawPad(Rect r, bool down, string text, int fontSize)
        {
            float e = Mathf.Max(2f, r.width * 0.04f);
            GUI.color = new Color(0, 0, 0, 0.35f);
            GUI.DrawTexture(new Rect(r.x - e, r.y - e, r.width + 2 * e, r.height + 2 * e), Texture2D.whiteTexture);
            GUI.color = down ? new Color(0.85f, 0.85f, 0.85f, 0.6f) : new Color(0.3f, 0.3f, 0.34f, 0.45f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            label.fontSize = fontSize;
            float o = Mathf.Max(1f, fontSize * 0.08f);
            GUI.color = new Color(0, 0, 0, 0.8f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, label);
            GUI.color = new Color(1, 1, 1, down ? 1f : 0.9f);
            GUI.Label(r, text, label);
        }

        static void Arm(Vector2 c, float size, bool down, string text) =>
            DrawPad(new Rect(c.x - size / 2, c.y - size / 2, size, size), down, text, (int)(Unit * 0.32f));

        static void Round(Vector2 c, bool down, string text, float size = 1f)
        {
            if (size < 1f)                                          // Start: wide and low
            {
                float w = StartSize.x, h = StartSize.y;
                DrawPad(new Rect(c.x - w / 2, c.y - h / 2, w, h), down, text, (int)(h * 0.42f));
                return;
            }
            // round: a dark rim, the button lighter while held
            Disc(c, ButtonRadius * 1.08f, new Color(0, 0, 0, 0.4f));
            Disc(c, ButtonRadius, down ? new Color(0.85f, 0.87f, 0.95f, 0.65f) : new Color(0.22f, 0.25f, 0.32f, 0.6f));
            label.fontSize = (int)(Unit * 0.5f);
            var r = new Rect(c.x - ButtonRadius, c.y - ButtonRadius, ButtonRadius * 2, ButtonRadius * 2);
            float o = Mathf.Max(1f, label.fontSize * 0.08f);
            GUI.color = new Color(0, 0, 0, 0.8f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, label);
            GUI.color = new Color(1, 1, 1, down ? 1f : 0.9f);
            GUI.Label(r, text, label);
        }

        static Texture2D disc;

        /// <summary>A filled circle (soft edged, a little lighter at the top), tinted.</summary>
        static void Disc(Vector2 c, float radius, Color tint)
        {
            if (disc == null)
            {
                const int N = 128;
                disc = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01((1 - d) * N / 3f);
                        float v = Mathf.Lerp(0.8f, 1f, (dy + 1) / 2) * (d > 0.86f ? 1.15f : 1f);
                        px[y * N + x] = new Color(Mathf.Min(1, v), Mathf.Min(1, v), Mathf.Min(1, v), a);
                    }
                disc.SetPixels32(px);
                disc.Apply(true, true);
            }
            GUI.color = tint;
            GUI.DrawTexture(new Rect(c.x - radius, c.y - radius, radius * 2, radius * 2), disc);
        }
    }
}
