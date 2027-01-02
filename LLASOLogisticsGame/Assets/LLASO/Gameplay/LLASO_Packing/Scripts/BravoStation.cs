using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.PlayMode;
using LLASO.Robots;
using LLASO.Saving;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace LLASO.Packing
{
    // Bravo inspects the CTBs on the packing belt. As long as it doesn't know a size, the CTB stops under it and the player does the
    // check, with E on Bravo: find what is wrong on its six sides, then lock its latches. After three CTBs of one size Bravo does that
    // size alone. Every size counts for itself. Picking a side that is fine doesn't take anything away, but that CTB doesn't count.
    // The faults are only on Bravo's screen: the CTB itself and what is in it never change.
    //
    // PackingBelt moves the CTBs and asks "Passes" when one was scanned. PackingStation adds this when the game starts.
    [DefaultExecutionOrder(60)]
    public class BravoStation : MonoBehaviour, ITalkingRobot
    {
        public static BravoStation Instance { get; private set; }

        public const int Version = 4;
        public const string Name = "Bravo";

        // ---- the numbers to play with ----
        const int GoodOnes = 3;
        const float SayRight = 1f, SayDone = 1.2f, SayLearned = 2.2f;       // seconds
        const float LightSpeed = 0.6f, Faster = 0.1f;                       // bars per second, and how much more for every latch
        public const float GreenPart = 0.2f;                                // of the bar
        static readonly Vector3 Size = new Vector3(3.2f, 2.64f, 1.15f);     // of the machine, for the player's view
        const float SignHeight = 3f;

        enum Step { Empty, Looking, Right, Locking, Done }

        public enum Fault { None, TornStrap, Hole, WrongDay, WrongLabel, Crooked, UpsideDown }

        // One side of the CTB as the scanner sees it.
        public class Side
        {
            public string name;
            public bool straps, label;                          // what a good one has on this side
            public Fault fault;
            public bool found, tried;                           // mended by the player, or picked although it was fine
            public float turn, where;                           // of a crooked label, and of a hole or a torn strap (0 to 1)
            public bool second;                                 // the right strap, or a hole below the label
            public string text;                                 // on the label
            public int day;
            public bool Bad { get { return fault != Fault.None && !found; } }
        }

        // Labels that no storeroom ever had.
        static readonly string[] Silly = { "PIZZA", "CATS", "MIKU", "SOCKS", "HOMEWORK", "SNACKS" };

        readonly List<RobotLesson> lessons = new List<RobotLesson>();       // one for every size, in the order of CtbKinds.All
        readonly List<Behaviour> lookedAway = new List<Behaviour>();
        PackingBelt belt;
        TMP_FontAsset font;
        ComputerFocus focus;
        Transform place;                                        // the machine
        RobotSign sign;
        BravoScreen screen;
        ItemStage stage;
        GameObject copy;                                        // the CTB in the picture

        Step step;
        CtbBag bag;
        RobotLesson last;                                       // the lights on the sign show this one
        bool wrong;                                             // the player picked a side that was fine
        int locked;
        float until, glad;
        float light, way = 1f, green = 0.5f;                    // where the light is on the bar, 0 to 1, and the middle of the green part
        string says = "";
        Tone tone;
        bool open;
        int wantsOpen = -1;                                      // the frame in which the player pressed E
        int closedFrame = -1;
        float openedAt;

        // The upgrade "nah, imma do my own thing": the player checks every CTB, whatever Bravo learned.
        public bool AlwaysAsks { get { return CtbUpgrades.OwnThing; } }
        float blockedFor;

        // The same places on the screen every time. The straps go around the front, top, back and bottom.
        public readonly Side[] sides =
        {
            new Side { name = "FRONT", straps = true, label = true }, new Side { name = "BACK", straps = true, label = true },
            new Side { name = "LEFT", label = true }, new Side { name = "RIGHT", label = true },
            new Side { name = "TOP", straps = true, label = true }, new Side { name = "BOTTOM", straps = true },
        };
        public bool IsOpen { get { return open; } }
        public bool IsAsking { get { return step == Step.Looking; } }
        public int FaultsLeft { get { int n = 0; foreach (Side s in sides) if (s.Bad) n++; return n; } }
        public bool IsLocking { get { return step == Step.Locking; } }
        public CtbBag Bag { get { return bag; } }
        public int Locked { get { return locked; } }
        public float Light { get { return light; } }
        public float Green { get { return green; } }
        public IReadOnlyList<RobotLesson> Lessons { get { return lessons; } }
        public int Known { get { int n = 0; foreach (CtbKind k in CtbKinds.All) if (Knows(k)) n++; return n; } }

        // ---- for the research tree
        [NonSerialized] public bool knowsAll;                   // no more lessons. What the player taught stays as it is
        [NonSerialized] public float faster = 1f;               // 1.5 scans 50% faster

        // How fast the scanner works. Charlie makes it faster when it is close.
        public float Speed { get { return faster * (place != null ? SupportRobot.Boost(place.position) : 1f) * (CharlieDoesIt ? 1f : StationPower.Factor(Name)); } }
        // One for All: Charlie is close, and checks every size.
        bool CharlieDoesIt { get { return place != null && CharlieHands.Covers(place.position); } }

        // It knows that size. That it inspects it alone is another question: AlwaysAsks.
        public bool Knows(CtbKind kind) { return knowsAll || LessonOf(kind).known; }

        public RobotLesson LessonOf(CtbKind kind) { return lessons[Array.IndexOf(CtbKinds.All, CtbKinds.Like(kind))]; }     // an Adaptive one counts as the size that is most like it

        // How many latches the player locks. The big ones have some on the back too.
        public static int Latches(CtbKind kind) { return kind.Units > 3 ? 4 : 2; }

        // ---------------------------------------------------------------- setting up

        public static void StartUp(GameObject on, PackingBelt belt, TMP_FontAsset font)
        {
            BravoStation b = on.AddComponent<BravoStation>();
            b.belt = belt;
            b.font = font;
            b.Forget();
            belt.Approved += b.Passed;
            Instance = b;
        }

        void Forget()
        {
            lessons.Clear();
            foreach (CtbKind k in CtbKinds.All) lessons.Add(new RobotLesson { robot = Name, job = k.name, need = GoodOnes });
            last = null;
        }

        void Start()
        {
            if (DeliveryManager.Instance != null) focus = DeliveryManager.Instance.GetComponent<ComputerFocus>();
            place = belt.Machine;
            if (place == null)                                  // E works there anyway
            {
                place = new GameObject("Bravo's Place").transform;
                place.SetParent(transform, false);
                place.SetPositionAndRotation(new Vector3(belt.Scanner.x, transform.position.y, belt.Scanner.z), Quaternion.LookRotation(belt.Along));
            }
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign = new RobotSign(place, Name, SignHeight, GoodOnes, cube.GetComponent<MeshRenderer>().sharedMaterial, font, transform);
            cube.SetActive(false);
            Destroy(cube);
            RobotTalk.All.Add(this);
            GameSave.Also(Name, Save, Load);
            Debug.Log("Bravo: CTB check version " + Version + " is running. It learns every size after " + GoodOnes + " CTBs.");
        }

        // LLASO > Transform to Play Mode: its sign, as it is when nobody taught it anything yet.
        public static void ShowInScene(PlayLook look, Transform machine, TMP_FontAsset font)
        {
            RobotSign.ShowInScene(look, look.Group("Bravo's Sign"), machine, Name, SignHeight, GoodOnes, font, Knowledge(0));
        }

        void OnDisable()
        {
            Close();
            if (closedFrame >= 0) GiveKeysBack();
        }

        void OnDestroy()
        {
            RobotTalk.All.Remove(this);
            if (belt != null) belt.Approved -= Passed;
            if (stage != null) stage.Remove();
            if (sign != null) sign.Remove();
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- saved games

        [Serializable] class Memory { public List<RobotLesson> sizes = new List<RobotLesson>(); }

        string Save() { return JsonUtility.ToJson(new Memory { sizes = lessons }); }

        // An empty text makes it forget everything.
        void Load(string text)
        {
            Memory m = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<Memory>(text);
            Forget();
            if (m != null && m.sizes != null)
                foreach (RobotLesson l in lessons)
                {
                    RobotLesson was = m.sizes.Find(x => x.job == l.job);
                    if (was == null) continue;
                    l.known = was.known;
                    l.inARow = Mathf.Clamp(was.inARow, 0, l.known ? GoodOnes : GoodOnes - 1);
                }
            Reset();
        }

        // ---------------------------------------------------------------- the check

        // The belt asks this in every frame, as long as a scanned CTB stands under the machine. True lets it go on.
        public bool Passes(CtbBag b)
        {
            if (b == bag && step == Step.Done) return Time.time >= until;
            if (!AlwaysAsks && (Knows(b.Kind) || CharlieDoesIt)) return true;
            if (b != bag) Ask(b);
            return false;
        }

        void Ask(CtbBag b)
        {
            bag = b;
            last = LessonOf(b.Kind);
            wrong = false;
            missed = 0;
            locked = 0;
            Spoil();
            step = Step.Looking;
            Say(Left() + " on this CTB. Can you find " + (FaultsLeft == 1 ? "it?" : "them?"), Tone.Question);
            ShowBag();
            if (!open && CartStation.Instance != null) CartStation.Instance.Tell(Name + " needs you: a CTB is waiting for its check.", 5f);
        }

        string Left() { int n = FaultsLeft; return n + (n == 1 ? " fault" : " faults"); }

        // One or two faults on a small CTB, two or three on a big one. Never the same kind twice, and never two on one side.
        void Spoil()
        {
            foreach (Side s in sides)
            {
                s.fault = Fault.None;
                s.found = s.tried = false;
                s.turn = 0f;
                s.day = bag.Day;
                s.text = bag.Cargo.name.ToUpper();
            }
            var kinds = new List<Fault> { Fault.TornStrap, Fault.Hole, Fault.WrongDay, Fault.WrongLabel, Fault.Crooked, Fault.UpsideDown };
            int most = bag.Kind.Units > 3 ? 3 : 2;
            for (int n = Random.Range(most - 1, most + 1); n > 0; n--)
            {
                Fault f = kinds[Random.Range(0, kinds.Count)];
                kinds.Remove(f);
                List<Side> free = new List<Side>(sides).FindAll(x => x.fault == Fault.None && (f == Fault.Hole || (f == Fault.TornStrap ? x.straps : x.label)));
                Break(free[Random.Range(0, free.Count)], f);
            }
        }

        void Break(Side s, Fault f)
        {
            s.fault = f;
            s.where = Random.value;
            s.second = Random.value < 0.5f;
            if (f == Fault.UpsideDown) s.turn = 180f;
            if (f == Fault.Crooked) s.turn = s.second ? 9f : -9f;
            if (f == Fault.WrongDay)
            {
                s.day = Random.Range(1, 14);                    // one of the thirteen other days
                if (s.day >= bag.Day) s.day++;
            }
            if (f == Fault.WrongLabel)
            {
                List<CargoKind> others = new List<CargoKind>(CargoKind.All).FindAll(x => x != bag.Cargo);
                s.text = s.where < 0.35f ? Silly[Random.Range(0, Silly.Length)] : others[Random.Range(0, others.Count)].name.ToUpper();
            }
        }

        static string Mended(Fault f)
        {
            switch (f)
            {
                case Fault.TornStrap: return "Strap mended!";
                case Fault.Hole: return "Hole patched!";
                case Fault.WrongDay: return "Wrong day, fixed!";
                case Fault.WrongLabel: return "Wrong label, fixed!";
                default: return "Label straightened!";
            }
        }

        // The six sides on the screen, and the keys 1 to 6.
        public void Pick(int side)
        {
            if (step != Step.Looking) return;
            Side s = sides[side];
            if (s.found || s.tried) return;
            if (!s.Bad)
            {
                s.tried = wrong = true;
                belt.Wrong();
                Say("That side is fine! " + Left() + " left.", Tone.Bad);
                return;
            }
            s.found = true;
            s.turn = 0f;
            s.day = bag.Day;
            s.text = bag.Cargo.name.ToUpper();
            if (FaultsLeft > 0)
            {
                Say(Mended(s.fault) + " " + Left() + " left.", Tone.Good);
                return;
            }
            step = Step.Right;
            until = Time.time + SayRight;
            Say(Mended(s.fault) + " Now lock it.", Tone.Good);
        }

        void NextLatch()
        {
            step = Step.Locking;
            float was = green;
            do green = Random.Range(GreenPart, 1f - GreenPart); while (Mathf.Abs(green - was) < 0.15f);       // never the same place twice
        }

        const float AfterMiss = 0.6f;                           // seconds a latch sticks after a miss
        const int TooMany = 4;                                  // misses on one CTB: then it is no lesson for Bravo
        float jammedUntil;
        int missed;

        // Space, Enter or the mouse button: is the light in the green part?
        public void Lock()
        {
            if (step != Step.Locking || Time.time < jammedUntil) return;
            if (Mathf.Abs(light - green) > GreenPart * 0.5f)
            {
                belt.Wrong();
                jammedUntil = Time.time + AfterMiss;
                if (++missed >= TooMany) wrong = true;
                Say(missed >= TooMany ? "Missed again! This one won't count as a lesson." : "Missed! Wait for the green.", Tone.Bad);
                return;
            }
            locked++;
            bag.ShowLatches(locked);
            if (copy != null) CtbLook.ShowLatches(copy.transform, locked);
            int all = Latches(bag.Kind);
            if (locked < all)
            {
                Say("Click! " + (all - locked) + " to go.", Tone.Good);
                NextLatch();
                return;
            }
            Finish();
        }

        void Finish()
        {
            step = Step.Done;
            bool wise = SupplyItem.AnyWise(bag), learned = !AlwaysAsks && !wrong && last.Good(wise);
            until = Time.time + (learned ? SayLearned : SayDone);
            string size = last.job;
            Say(learned ? RobotLesson.By(wise) + "I can do " + size + " CTBs alone now!" :
                AlwaysAsks ? "All secure! 1.5x points for this one." :
                wrong ? "It's safe now. But this one doesn't count." : "All secure! " + size + ": " + last.inARow + " of " + last.need + ".", Tone.Good);
            AIHelper.Report(learned ? "Taught the robot " + Name + " to check " + size + " CTBs (" + Known + " of " + lessons.Count + " sizes)" :
                "Checked and secured a " + size + " CTB with the robot " + Name + " (" + last.inARow + " of " + last.need + ")");
        }

        // The belt let one through.
        void Passed(CtbBag b)
        {
            last = LessonOf(b.Kind);
            glad = Time.time + 2f;
            if (b != bag) return;
            Reset();
            if (open && !belt.MoreToCheck) Close();
        }

        void Reset()
        {
            if (bag != null && !bag.Scanned) bag.ShowLatches(0);
            bag = null;
            step = Step.Empty;
            Say("Next one, please.", Tone.Normal);
            ShowBag();
        }

        void Update()
        {
            if (bag != null && !belt.Has(bag)) Reset();         // somebody took it off the belt, or the mission was cleared
            if (step == Step.Right && Time.time >= until)
            {
                NextLatch();
                Say("Press Space when the light is in the green.", Tone.Question);
            }
            if (wantsOpen >= 0 && Time.frameCount > wantsOpen) Open();      // CartStation still holds the keys in the frame of the E
            else if (open) ReadKeys();
            else if (closedFrame >= 0 && Time.frameCount > closedFrame + 1) GiveKeysBack();
            if (step == Step.Locking && open) MoveLight();
            float before = blockedFor;
            blockedFor = belt.Blocked && !CtbRide.SomebodyComes ? blockedFor + Time.deltaTime : 0f;
            if (before < 4f && blockedFor >= 4f && CartStation.Instance != null) CartStation.Instance.Tell(Name + " waits: take away the CTB in front of it first.", 5f);
            sign.Show(Words(), last == null ? 0 : Knows(CtbKinds.Named(last.job)) ? GoodOnes : last.inARow);
        }

        void MoveLight()
        {
            light += way * (LightSpeed + Faster * locked) * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (light >= 1f) { light = 1f; way = -1f; }
            if (light <= 0f) { light = 0f; way = 1f; }
            screen.MoveLight(light);
        }

        string Words()
        {
            if (step == Step.Done || Time.time < glad) return "Approved!";
            if (bag != null) return "Check this CTB, please!";
            if (StationPower.Empty(Name) && !CharlieDoesIt) return StationPower.Words;
            if (belt.Blocked) return "Take that CTB away, please!";
            return belt.Scanning ? "Scanning..." : AlwaysAsks ? "You do your own thing" : Knowledge(Known);
        }

        static string Knowledge(int sizes) { return "Knows " + sizes + " of " + CtbKinds.All.Length + " sizes"; }

        // ---------------------------------------------------------------- E (CartStation asks all the robots)

        // Only when it needs the player. Otherwise that E is for the CTBs around it.
        public float Distance(Ray view, float reach)
        {
            if (bag == null || open || place == null) return float.PositiveInfinity;
            return RobotTalk.Distance(place, new Vector3(0f, Size.y * 0.5f, 0f), Size, view, reach);
        }

        // For a battery: also when it doesn't need the player.
        public float Away(Ray view, float reach) { return open || place == null ? float.PositiveInfinity : RobotTalk.Distance(place, new Vector3(0f, Size.y * 0.5f, 0f), Size, view, reach); }

        public bool Answers { get { return true; } }
        public string Prompt { get { return "Check it with " + Name; } }
        public void Use(bool wantsCart) { wantsOpen = Time.frameCount; }

        // ---------------------------------------------------------------- the screen

        void Open()
        {
            wantsOpen = -1;
            if (open) return;
            try
            {
                if (screen == null) screen = new BravoScreen(transform, font, this);
                if (stage == null) stage = new ItemStage("Bravo CTB Picture (made in Play)", 380f);
                screen.Show(true, stage.Picture);
                open = true;
                ShowBag();
                Draw();
            }
            catch (Exception e)
            {
                open = false;
                if (screen != null) screen.Show(false, null);
                Debug.LogException(e);
                if (CartStation.Instance != null) CartStation.Instance.Tell("Bravo's screen couldn't open: " + e.Message, 15f);
                return;
            }
            openedAt = Time.unscaledTime;
            closedFrame = -1;
            TabletToggle tablet = FindFirstObjectByType<TabletToggle>();
            if (tablet != null) tablet.SetOut(false);
            if (focus != null) focus.ToolsOff();
            AIHelper.IsChatOpen = true;                         // the team's switch for "no walking and no keys now"
            foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                if (b.enabled && b.GetType().Name == "CinemachineInputAxisController")      // the mouse moves the pointer, not the head
                {
                    b.enabled = false;
                    lookedAway.Add(b);
                }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close()
        {
            wantsOpen = -1;
            if (!open) return;
            open = false;
            closedFrame = Time.frameCount;
            screen.Show(false, null);
            stage.Clear();
            copy = null;
            foreach (Behaviour b in lookedAway) if (b != null) b.enabled = true;
            lookedAway.Clear();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Not in the same frame, or the player's hands would react to the same E.
        void GiveKeysBack()
        {
            closedFrame = -1;
            AIHelper.IsChatOpen = false;
            if (focus != null) focus.ToolsOn();
        }

        void ShowBag()
        {
            if (!open) return;
            copy = bag != null ? stage.ShowCopy(bag.ClosedLook, bag.Kind.size) : null;
            if (bag == null) stage.Clear();
            else CtbLook.ShowLatches(copy.transform, locked);
        }

        void Say(string text, Tone how)
        {
            says = text;
            tone = how;
            Draw();
        }

        void Draw()
        {
            if (open) screen.Draw(bag, says, tone, step == Step.Looking || step == Step.Right, step == Step.Locking || step == Step.Done);
        }

        void ReadKeys()
        {
            stage.Turn();
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            bool click = m != null && m.leftButton.wasPressedThisFrame;
            if (k != null)
            {
                if (k.escapeKey.wasPressedThisFrame || (k.eKey.wasPressedThisFrame && Time.unscaledTime > openedAt + 0.25f)) { Close(); return; }
                click |= k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) Pick(0);
                else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) Pick(1);
                else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) Pick(2);
                else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) Pick(3);
                else if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) Pick(4);
                else if (k.digit6Key.wasPressedThisFrame || k.numpad6Key.wasPressedThisFrame) Pick(5);
            }
            if (click) Lock();                                  // the light is still where the player saw it
        }
    }
}
