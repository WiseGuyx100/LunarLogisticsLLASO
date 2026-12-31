using System.Collections.Generic;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Robots
{
    // What the player presses in this frame.
    public struct RepairKeys
    {
        public bool hold;                                       // Space or the mouse button is down
        public bool press;                                      // Space, right now
        public bool left, right, up, down;                      // A D W S or the arrows are down
        public Vector2Int step;                                 // the same, right now, one step
        public int number;                                      // 1 to 9, else 0
    }

    // One of the little games on RepairStation's screen. Every robot has its own, about the part that breaks on it. Nobody can lose:
    // a mistake costs a bit of what is done already.
    public abstract class RepairGame
    {
        public const float W = 1136f, H = 560f;                 // the part of the screen that a game draws in

        public string job, keys, says = "";
        public Tone tone = Tone.Normal;
        public bool Done { get; protected set; }

        public abstract void Build(Transform area, TMP_FontAsset font);
        public abstract void Tick(float dt, RepairKeys k);

        protected void Say(string text, Tone how) { says = text; tone = how; }
        protected void Finish(string text) { Done = true; Say(text, Tone.Good); }

        public static RepairGame For(string robot)
        {
            if (robot == PackRobot.Name) return new CableGame();
            if (robot == RackRobot.Name) return new LiftGame();
            if (robot == SupportRobot.Name) return new SignalGame();
            if (robot == RescueRobot.Name) return new HoseGame();
            return new WheelGame();
        }

        protected static Image Middle(string name, Transform parent, float x, float y, float w, float h, Color c)       // measured from its middle
        {
            Image i = Look.Box(name, parent, x, y, w, h, c);
            i.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return i;
        }

        protected static void Put(Graphic g, float x, float y, float w, float h)
        {
            g.rectTransform.anchoredPosition = new Vector2(x, -y);
            g.rectTransform.sizeDelta = new Vector2(w, h);
        }

        protected static Button Clickable(Image image)
        {
            image.raycastTarget = true;
            Button b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            Navigation n = b.navigation;
            n.mode = Navigation.Mode.None;                      // or Space would press the last button again
            b.navigation = n;
            return b;
        }
    }

    // Delta: tighten five wheel nuts. The pressure rises faster and faster, and it has to stop in the green part.
    public class WheelGame : RepairGame
    {
        public const int Nuts = 5;
        const float Slow = 0.3f, Fast = 0.7f;                   // of the gauge each second, when it starts and how much more at the end
        const float WideFirst = 0.17f, WideLast = 0.10f;        // the green part
        static readonly int[] Star = { 0, 2, 4, 1, 3 };         // the way wheels are really tightened: always the one across

        public int Tight { get; private set; }
        public float Gauge { get; private set; }
        public float From { get; private set; }                 // the green part
        public float To { get { return From + Mathf.Lerp(WideFirst, WideLast, Tight / (Nuts - 1f)); } }
        bool turning;

        readonly Image[] nuts = new Image[Nuts];
        readonly TextMeshProUGUI[] texts = new TextMeshProUGUI[Nuts];
        Image fill, green;
        const float BarH = 480f;

        public WheelGame()
        {
            job = "Tighten the wheel nuts";
            keys = "Hold Space, let go in the green";
            Next();
        }

        void Next() { From = Random.Range(0.5f, 0.82f); }

        public override void Build(Transform area, TMP_FontAsset font)
        {
            const float x = 380f, y = 280f;
            for (int i = 0; i < 4; i++) Turned(Middle("Tyre", area, x, y, 520f, 215f, new Color32(40, 36, 58, 255)), i * 45f);
            for (int i = 0; i < 4; i++) Turned(Middle("Rim", area, x, y, 400f, 166f, Look.Purple), i * 45f);
            for (int i = 0; i < 4; i++) Turned(Middle("Hub", area, x, y, 110f, 46f, Look.Panel), i * 45f);
            for (int i = 0; i < Nuts; i++)
            {
                float a = i * Mathf.PI * 2f / Nuts;
                nuts[i] = Middle("Nut " + (i + 1), area, x + Mathf.Sin(a) * 132f, y - Mathf.Cos(a) * 132f, 74f, 74f, Look.Dim);
                texts[i] = Look.Text("Text", nuts[i].transform, font, 0f, 0f, 74f, 74f, "", 50f, Color.white, TextAlignmentOptions.Center);
            }
            Look.Box("Bar Edge", area, 844f, 34f, 132f, BarH + 12f, Look.Soft);
            Transform bar = Look.Box("Bar", area, 850f, 40f, 120f, BarH, Look.Black).transform;
            green = Look.Box("Green Part", bar, 0f, 0f, 120f, 10f, Look.Green);
            fill = Look.Box("Pressure", bar, 30f, 0f, 60f, 10f, Color.white);
        }

        static void Turned(Image i, float by) { i.rectTransform.localRotation = Quaternion.Euler(0f, 0f, by); }

        public override void Tick(float dt, RepairKeys k)
        {
            if (!Done)
            {
                if (k.press || (turning && k.hold))
                {
                    turning = true;
                    Gauge += (Slow + Fast * Gauge) * dt;
                    if (Gauge >= 1f) Slipped();
                }
                else if (turning)
                {
                    turning = false;
                    if (Gauge > To) Slipped();
                    else if (Gauge < From) { Say("Still loose. A bit more!", Tone.Question); Gauge = 0f; }
                    else
                    {
                        Tight++;
                        Gauge = 0f;
                        if (Tight == Nuts) Finish("The wheel is on!");
                        else { Say("Tight! " + (Nuts - Tight) + " to go.", Tone.Good); Next(); }
                    }
                }
            }
            Draw();
        }

        // Too much: this one jumps off, and the one before gets loose too.
        void Slipped()
        {
            Say(Tight > 0 ? "Too tight! It slipped, and the last nut is loose again." : "Too tight! It slipped.", Tone.Bad);
            turning = false;
            Gauge = 0f;
            Tight = Mathf.Max(0, Tight - 1);
            Next();
        }

        void Draw()
        {
            if (fill == null) return;
            for (int i = 0; i < Nuts; i++)
            {
                Image n = nuts[Star[i]];
                bool now = i == Tight;
                n.color = i < Tight ? Look.Green : now ? Look.Blue : Look.Dim;
                n.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i < Tight ? 45f : now ? -Gauge * 300f : 0f);
                texts[Star[i]].text = i < Tight ? "" : (i + 1).ToString();
            }
            float to = Mathf.Min(1f, To);
            green.enabled = !Done;
            Put(green, 0f, (1f - to) * BarH, 120f, (to - From) * BarH);
            Put(fill, 30f, (1f - Gauge) * BarH, 60f, Gauge * BarH);
            fill.color = Gauge > To ? Look.Warning : Color.white;
        }
    }

    // Hotel: turn the pieces of cable until power reaches both arms and the camera.
    public class CableGame : RepairGame
    {
        public const int Wide = 7, High = 4;
        const float Cell = 128f, Gap = 6f;
        static readonly Vector2Int[] Ways = { new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0) };    // up, right, down, left

        public readonly int[] ends = new int[Wide * High];      // one bit for every way that the cable goes
        public readonly int[] turns = new int[Wide * High];     // how often it has to be turned until it is right
        public readonly bool[] power = new bool[Wide * High];
        public readonly int source;
        public readonly int[] lamps = new int[3];
        static readonly string[] Names = { "ARM", "CAMERA", "ARM" };
        int at;
        Image choice;

        class Tile { public Image back, middle; public readonly Image[] arms = new Image[4]; }
        readonly Tile[] tiles = new Tile[Wide * High];

        public CableGame()
        {
            job = "Bring power to both arms and the camera";
            keys = "Click a cable, or arrows and Space";
            at = source = Wide * (High / 2);
            lamps[0] = Wide - 1;
            lamps[1] = Wide * 2 - 1 + Wide * Random.Range(0, 2);
            lamps[2] = Wide * High - 1;
            // a cable that reaches everything without a circle, so there is always a way
            var open = new List<int> { source };
            var used = new HashSet<int> { source };
            while (open.Count > 0)
            {
                int from = open[Random.value < 0.75f ? open.Count - 1 : Random.Range(0, open.Count)];
                var free = new List<int>();
                for (int w = 0; w < 4; w++) { int n = Next(from, w); if (n >= 0 && !used.Contains(n)) free.Add(w); }
                if (free.Count == 0) { open.Remove(from); continue; }
                int way = free[Random.Range(0, free.Count)], to = Next(from, way);
                ends[from] |= 1 << way;
                ends[to] |= 1 << (way + 2) % 4;
                used.Add(to);
                open.Add(to);
            }
            do
                for (int i = 0; i < ends.Length; i++)
                    for (int n = Random.Range(0, 4); n > 0; n--) Turn(i);
            while (Lit > 0);
        }

        static int Next(int i, int way)
        {
            int x = i % Wide + Ways[way].x, y = i / Wide + Ways[way].y;
            return x < 0 || y < 0 || x >= Wide || y >= High ? -1 : y * Wide + x;
        }

        public int Lit { get { int n = 0; foreach (int l in lamps) if (power[l]) n++; return n; } }

        public void Turn(int i)
        {
            if (Done) return;
            ends[i] = (ends[i] << 1 | ends[i] >> 3) & 15;
            turns[i] = (turns[i] + 3) % 4;
            Flow();
        }

        void Flow()
        {
            System.Array.Clear(power, 0, power.Length);
            var go = new Queue<int>();
            go.Enqueue(source);
            power[source] = true;
            while (go.Count > 0)
            {
                int i = go.Dequeue();
                for (int w = 0; w < 4; w++)
                {
                    int n = Next(i, w);
                    if (n < 0 || power[n] || (ends[i] & 1 << w) == 0 || (ends[n] & 1 << (w + 2) % 4) == 0) continue;
                    power[n] = true;
                    go.Enqueue(n);
                }
            }
        }

        // The player's: it turns, and the screen says how far they are.
        public void Pick(int i)
        {
            if (Done) return;
            at = i;
            int before = Lit;
            Turn(i);
            if (Lit == lamps.Length) Finish("Everything has power!");
            else if (Lit > before) Say("Power! " + (lamps.Length - Lit) + " to go.", Tone.Good);
            else if (Lit < before) Say("Oh no, that one was right.", Tone.Bad);
        }

        public override void Build(Transform area, TMP_FontAsset font)
        {
            const float left = 100f, top = 27f;
            choice = Look.Box("Choice", area, 0f, 0f, Cell + 4f, Cell + 4f, Color.white);
            for (int i = 0; i < tiles.Length; i++)
            {
                int n = i;
                float x = left + i % Wide * Cell, y = top + i / Wide * Cell;
                Tile t = tiles[i] = new Tile { back = Look.Box("Cable " + (i + 1), area, x, y, Cell - Gap, Cell - Gap, Look.Panel) };
                Clickable(t.back).onClick.AddListener(() => Pick(n));
                const float s = Cell - Gap, thick = 24f, half = (s - thick) * 0.5f;
                t.arms[0] = Look.Box("Up", t.back.transform, half, 0f, thick, half, Look.Dim);
                t.arms[1] = Look.Box("Right", t.back.transform, half + thick, half, half, thick, Look.Dim);
                t.arms[2] = Look.Box("Down", t.back.transform, half, half + thick, thick, half, Look.Dim);
                t.arms[3] = Look.Box("Left", t.back.transform, 0f, half, half, thick, Look.Dim);
                t.middle = Look.Box("Middle", t.back.transform, half, half, thick, thick, Look.Dim);
            }
            float sy = top + source / Wide * Cell;
            Look.Box("Battery", area, 16f, sy + 26f, 78f, 70f, Look.Green);
            Look.Text("Text", area, font, 16f, sy + 26f, 78f, 70f, "BATT", 40f, Look.Black, TextAlignmentOptions.Center);
            for (int i = 0; i < lamps.Length; i++)
            {
                float y = top + lamps[i] / Wide * Cell;
                marks[i] = Look.Box("Lamp", area, left + Wide * Cell, y + 26f, 132f, 70f, Look.Dim);
                words[i] = Look.Text("Text", marks[i].transform, font, 0f, 0f, 132f, 70f, Names[i], 44f, Color.white, TextAlignmentOptions.Center);
            }
        }

        readonly Image[] marks = new Image[3];
        readonly TextMeshProUGUI[] words = new TextMeshProUGUI[3];

        public override void Tick(float dt, RepairKeys k)
        {
            if (!Done && k.step != Vector2Int.zero)
            {
                int x = Mathf.Clamp(at % Wide + k.step.x, 0, Wide - 1), y = Mathf.Clamp(at / Wide - k.step.y, 0, High - 1);
                at = y * Wide + x;
            }
            if (k.press) Pick(at);
            if (choice == null) return;
            Put(choice, 100f + at % Wide * Cell - 5f, 27f + at / Wide * Cell - 5f, Cell + 4f, Cell + 4f);
            for (int i = 0; i < tiles.Length; i++)
            {
                Color c = power[i] ? Look.Green : Look.Soft;
                for (int w = 0; w < 4; w++) { tiles[i].arms[w].enabled = (ends[i] & 1 << w) != 0; tiles[i].arms[w].color = c; }
                tiles[i].middle.color = c;
            }
            for (int i = 0; i < lamps.Length; i++)
            {
                marks[i].color = power[lamps[i]] ? Look.Green : Look.Dim;
                words[i].color = power[lamps[i]] ? Look.Black : Color.white;
            }
        }
    }

    // Echo: hold its lift level while it settles. It always wants to tip over, and something pushes it.
    public class LiftGame : RepairGame
    {
        const float Need = 8f;                                  // seconds in the green
        public const float Level = 0.25f;                       // that is the green. 1 is tipped over
        const float Falls = 1.3f, Push = 4.2f, Gust = 1.1f, Drag = 1.2f, Loses = 0.4f;

        public float Tilt { get; private set; }
        public float Speed { get; private set; }
        public float Held { get; private set; }
        float gust, until;

        Transform plate;
        Image bubble, green, bar;

        public LiftGame()
        {
            job = "Hold the lift level";
            keys = "A and D";
            Tilt = Random.value < 0.5f ? -0.3f : 0.3f;
        }

        public override void Build(Transform area, TMP_FontAsset font)
        {
            Look.Box("Echo", area, 268f, 430f, 600f, 90f, Look.Purple);
            Look.Box("Wheel", area, 308f, 500f, 90f, 50f, Look.Dim);
            Look.Box("Wheel", area, 738f, 500f, 90f, 50f, Look.Dim);
            Look.Box("Leg", area, 538f, 350f, 60f, 80f, Look.Soft);
            plate = Middle("Plate", area, 568f, 338f, 640f, 28f, Color.white).transform;
            for (int i = 0; i < 3; i++) Look.Box("Rack", plate, 170f + i * 102f, -160f, 96f, 156f, i == 1 ? Look.Blue : Look.Dim);
            Look.Box("Level", area, 268f, 30f, 600f, 56f, Look.Dim);
            green = Look.Box("Green Part", area, 568f - 300f * Level, 30f, 600f * Level, 56f, Look.Green);
            bubble = Look.Box("Bubble", area, 0f, 0f, 44f, 72f, Color.white);
            Look.Box("Time Back", area, 268f, 100f, 600f, 20f, Look.Dim);
            bar = Look.Box("Time", area, 268f, 100f, 0f, 20f, Look.Green);
        }

        public override void Tick(float dt, RepairKeys k)
        {
            if (!Done)
            {
                until -= dt;
                if (until <= 0f)
                {
                    until = Random.Range(0.8f, 1.6f);
                    gust = Random.Range(-Gust, Gust);
                }
                float hand = (k.right ? Push : 0f) - (k.left ? Push : 0f);
                Speed += (Falls * Tilt + gust + hand - Drag * Speed) * dt;
                Tilt += Speed * dt;
                bool level = Mathf.Abs(Tilt) < Level;
                Held = Mathf.Max(0f, Held + (level ? dt : -Loses * dt));
                if (Mathf.Abs(Tilt) >= 1f)
                {
                    Tilt = Speed = gust = 0f;
                    until = 0.8f;
                    Held *= 0.5f;
                    Say("It tipped over! Once more.", Tone.Bad);
                }
                else if (Held >= Need) Finish("Level! Echo can lift again.");
                else if (level) Say("Good, hold it there.", Tone.Good);
                else if (tone != Tone.Bad || Held > 0.5f) Say(Tilt > 0f ? "It leans to the right." : "It leans to the left.", Tone.Question);
            }
            if (plate == null) return;
            plate.localRotation = Quaternion.Euler(0f, 0f, -Tilt * 16f);
            Put(bubble, 568f + Mathf.Clamp(Tilt, -1f, 1f) * 278f - 22f, 22f, 44f, 72f);
            green.color = Mathf.Abs(Tilt) < Level ? Look.Green : new Color32(6, 110, 0, 255);
            Put(bar, 268f, 100f, 600f * Mathf.Clamp01(Held / Need), 20f);
        }
    }

    // Charlie: tune its antenna. Its wave has to lie on the wave of the others, three times. The later ones don't hold still.
    public class SignalGame : RepairGame
    {
        public const int Waves = 3;
        const float Near = 0.065f, Hold = 1.2f;                 // how close, and for how many seconds
        const float Tap = 0.1f, Turning = 0.4f, Ramp = 0.6f;    // of the whole dial, each second: a tap is slow, holding the key gets faster
        const int Dots = 71;
        const float Step = 16f, MidY = 280f, Tall = 210f;

        public int Found { get; private set; }
        public Vector2 Mine { get; private set; }               // x: how many waves, y: how high. 0 to 1
        public Vector2 Theirs { get { return new Vector2(goal.x + Drift(0.9f, 0f), goal.y + Drift(0.7f, 2f)); } }
        Vector2 goal;
        float time, held, pushX, pushY;
        readonly Image[] mine = new Image[Dots], theirs = new Image[Dots];
        Image bar;

        public SignalGame()
        {
            job = "Tune in to the others";
            keys = "A D  waves     W S  height";
            Mine = new Vector2(0.5f, 0.5f);
            Next();
        }

        float Drift(float fast, float from) { return Found == 0 ? 0f : Mathf.Sin(time * fast + from) * 0.045f * Found; }

        void Next()
        {
            held = 0f;
            do goal = new Vector2(Random.Range(0.12f, 0.88f), Random.Range(0.2f, 0.88f)); while (Mathf.Abs(goal.x - Mine.x) < 0.25f || Mathf.Abs(goal.y - Mine.y) < 0.15f);
        }

        public bool Matches { get { Vector2 d = Theirs - Mine; return Mathf.Abs(d.x) < Near && Mathf.Abs(d.y) < Near; } }

        public override void Build(Transform area, TMP_FontAsset font)
        {
            Look.Box("Back", area, 0f, 40f, W, 480f, Look.Black);
            Look.Box("Middle", area, 0f, MidY - 1f, W, 2f, Look.Dim);
            for (int i = 0; i < Dots; i++) theirs[i] = Look.Box("Theirs", area, 0f, 0f, 14f, 22f, Look.Purple);
            for (int i = 0; i < Dots; i++) mine[i] = Look.Box("Mine", area, 0f, 0f, 10f, 10f, Color.white);
            Look.Box("Time Back", area, 0f, 536f, W, 20f, Look.Dim);
            bar = Look.Box("Time", area, 0f, 536f, 0f, 20f, Look.Green);
        }

        public override void Tick(float dt, RepairKeys k)
        {
            if (!Done)
            {
                time += dt;
                Vector2 by = new Vector2(Turn(ref pushX, (k.right ? 1 : 0) - (k.left ? 1 : 0), dt), Turn(ref pushY, (k.up ? 1 : 0) - (k.down ? 1 : 0), dt));
                Mine = new Vector2(Mathf.Clamp01(Mine.x + by.x), Mathf.Clamp01(Mine.y + by.y));
                bool on = Matches;
                held = on ? held + dt : Mathf.Max(0f, held - dt * 2f);
                if (held >= Hold)
                {
                    Found++;
                    if (Found == Waves) Finish("Loud and clear!");
                    else { Say("Got it! " + (Waves - Found) + " to go.", Tone.Good); Next(); }
                }
                else if (on) Say("Hold it there.", Tone.Good);
                else if (tone == Tone.Good && held <= 0f) Say(Found > 0 ? "This one moves. Follow it." : "Match the purple wave.", Tone.Question);
            }
            if (bar == null) return;
            Draw(theirs, Done ? Mine : Theirs, 14f, 22f);
            Draw(mine, Mine, 10f, 10f);
            Color c = Done || Matches ? Look.Green : Color.white;
            foreach (Image i in mine) i.color = c;
            Put(bar, 0f, 536f, W * (Done ? 1f : Mathf.Clamp01(held / Hold)), 20f);
        }

        // How far a key turns the dial now. "push": how long it is held.
        static float Turn(ref float push, int way, float dt)
        {
            push = way == 0 ? 0f : push + dt;
            return way * Mathf.Lerp(Tap, Turning, Mathf.Clamp01(push / Ramp)) * dt;
        }

        void Draw(Image[] dots, Vector2 wave, float w, float h)
        {
            float waves = Mathf.Lerp(1.5f, 6f, wave.x), high = Tall * wave.y;
            for (int i = 0; i < Dots; i++)
            {
                float p = i / (Dots - 1f);
                Put(dots[i], i * Step + 8f - w * 0.5f, MidY - Mathf.Sin(p * waves * Mathf.PI * 2f + time * 1.5f) * high - h * 0.5f, w, h);
            }
        }
    }

    // Foxtrot: nine joints of its oil hoses. Close the ones that leak, while the pressure comes back.
    public class HoseGame : RepairGame
    {
        public const int Joints = 9;
        const float Rises = 0.10f, Leaks = 0.085f, Wrong = 0.05f, Start = 0.25f;
        const float Soonest = 0.5f, Latest = 1.15f;             // seconds until the next leak

        public float Pressure { get; private set; }
        public readonly float[] open = new float[Joints];       // seconds that it has been leaking, or -1
        float next = 0.8f;
        readonly Image[] boxes = new Image[Joints], drops = new Image[Joints];
        readonly TextMeshProUGUI[] texts = new TextMeshProUGUI[Joints];
        Image bar;
        TextMeshProUGUI percent;

        public HoseGame()
        {
            job = "Close the leaks until the pressure is back";
            keys = "Keys 1 to 9, or click";
            Pressure = Start;
            for (int i = 0; i < Joints; i++) open[i] = -1f;
        }

        public int Open { get { int n = 0; foreach (float f in open) if (f >= 0f) n++; return n; } }

        public override void Build(Transform area, TMP_FontAsset font)
        {
            const float left = 60f, top = 30f, across = 230f, down = 176f;
            for (int i = 0; i < 3; i++)
            {
                Look.Box("Hose", area, left - 40f, top + 56f + i * down, across * 3f, 26f, Look.Purple);
                Look.Box("Hose", area, left + 62f + i * across, top - 20f, 26f, down * 3f, Look.Purple);
            }
            for (int i = 0; i < Joints; i++)
            {
                int n = i;
                boxes[i] = Look.Box("Joint " + (i + 1), area, left + i % 3 * across, top + i / 3 * down, 150f, 138f, Look.Panel);
                Clickable(boxes[i]).onClick.AddListener(() => Close(n));
                texts[i] = Look.Text("Text", boxes[i].transform, font, 0f, 0f, 150f, 138f, (i + 1).ToString(), 80f, Color.white, TextAlignmentOptions.Center);
                drops[i] = Look.Box("Oil", boxes[i].transform, 65f, 138f, 20f, 0f, new Color32(255, 210, 60, 255));
            }
            Look.Box("Bar Edge", area, 844f, 34f, 132f, 492f, Look.Soft);
            Look.Box("Bar", area, 850f, 40f, 120f, 480f, Look.Black);
            bar = Look.Box("Pressure", area, 850f, 40f, 120f, 0f, Look.Green);
            percent = Look.Text("Percent", area, font, 990f, 240f, 146f, 80f, "", 64f, Color.white, TextAlignmentOptions.Center);
        }

        public void Close(int i)
        {
            if (Done) return;
            if (open[i] < 0f)
            {
                Pressure = Mathf.Max(0f, Pressure - Wrong);
                Say("That one was fine!", Tone.Bad);
                return;
            }
            open[i] = -1f;
            if (Open == 0) Say("Closed! The pressure rises.", Tone.Good);
        }

        public override void Tick(float dt, RepairKeys k)
        {
            if (!Done)
            {
                if (k.number > 0) Close(k.number - 1);
                next -= dt;
                if (next <= 0f)
                {
                    next = Random.Range(Soonest, Latest);
                    var tight = new List<int>();
                    for (int i = 0; i < Joints; i++) if (open[i] < 0f) tight.Add(i);
                    if (tight.Count > 0) open[tight[Random.Range(0, tight.Count)]] = 0f;
                }
                for (int i = 0; i < Joints; i++) if (open[i] >= 0f) open[i] += dt;
                int n = Open;
                if (n > 0 && tone != Tone.Bad) Say(n == 1 ? "A leak!" : n + " leaks!", Tone.Question);
                Pressure = Mathf.Clamp01(Pressure + (Rises - Leaks * n) * dt);
                if (Pressure >= 1f)
                {
                    for (int i = 0; i < Joints; i++) open[i] = -1f;
                    Finish("Full pressure!");
                }
            }
            if (bar == null) return;
            for (int i = 0; i < Joints; i++)
            {
                bool leak = open[i] >= 0f;
                boxes[i].color = leak ? Look.Warning : Look.Panel;
                texts[i].color = leak ? Look.Black : Color.white;
                drops[i].enabled = leak;
                Put(drops[i], 65f, 138f, 20f, leak ? 12f + Mathf.Repeat(open[i] * 60f, 26f) : 0f);
            }
            Put(bar, 850f, 40f + (1f - Pressure) * 480f, 120f, Pressure * 480f);
            percent.text = Mathf.FloorToInt(Pressure * 100f) + "%";
        }
    }
}
