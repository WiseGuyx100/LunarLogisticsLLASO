using System;
using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.PlayMode;
using LLASO.Saving;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    // Golf works inside the cargo container. Its rail hangs across the container on two runners, so its arm gets everywhere.
    // It watches the player install racks: roll one in, and lock it. After three good ones in a row it does this alone:
    //   it takes a rack behind the door, from the player or from Echo, pushes it to its place and locks it
    //   it locks racks that the player rolled in and left unlocked
    //   when there is no place for another rack, it carries the boxes of the racks outside in, one by one (GolfRobot.Boxes.cs)
    //   it brings a rack to another row when an earlier day got stuck behind it, or when everything is loaded and one side is too heavy
    // Before that it only keeps out of the way. It gets its power from the rail, so it has no battery.
    //
    // The scene's own Golf hangs outside, at twice the size. LoadingStation starts this, and that one is switched off in Play.
    [DefaultExecutionOrder(-185)]           // after LoadingStation
    public partial class GolfRobot : MonoBehaviour, ITalkingRobot
    {
        public const int Version = 5;
        public const string Name = "Golf";
        public static GolfRobot Instance { get; private set; }

        // ---- the numbers to play with ----
        const int GoodOnesInARow = 3;
        const float Along = 1.4f, Across = 1.1f, Arm = 0.9f, Turning = 220f, Lifting = 0.4f;       // metres and degrees a second
        const float PersonNear = 0.5f;                          // metres to somebody's middle: then it waits
        const float Settled = 2f;                               // seconds until it locks a rack that the player left

        // From the middle of a rack to its column: the arm is comfortable then, and its fingertips touch the green bar on the rack's side.
        const float Behind = 1.10f, BarHigh = 1.02f + Rails.Deck, Side = 0.10f;
        const float Grip = Behind - (CargoRack.Width * 0.5f - 0.0015f) - GolfRig.HandLong, Back = Grip - 0.11f;
        const float CornerX = -0.72f, FrontX = 0.5f;            // out of the way, and the way around a rack that stands at the back

        LoadingStation station;
        GolfRig rig;
        RobotSign sign;
        Transform signAt;

        [Serializable]
        class Memory { public RobotLesson lesson; }
        Memory memory = Fresh();

        readonly HashSet<CargoRack> counted = new HashSet<CargoRack>(), wrong = new HashSet<CargoRack>();
        GolfPose goal;
        float closed, closeTo;
        bool onBreak, person;
        string doing = "";
        const string Room = "Making room";
        bool hurry;
        float waited;
        float oopsUntil, gladUntil, leftAlone, notAgain;
        int installed, moved;

        static Memory Fresh() { return new Memory { lesson = new RobotLesson { robot = Name, job = "Install the racks in the container", need = GoodOnesInARow } }; }

        public RobotLesson Lesson { get { return memory.lesson; } }
        public bool Works { get { return Lesson.known && !onBreak; } }
        public string Doing { get { return doing; } }
        public GolfRig Rig { get { return rig; } }
        public Vector3 Place { get { return station.Container.TransformPoint(new Vector3(rig.Now.x, 0f, rig.Now.z)); } }
        float Boost { get { return SupportRobot.Boost(Place) * StationPower.Factor(Name); } }      // Charlie is close to the container
        public int Installed { get { return installed; } }      // since the game started
        public int Moved { get { return moved; } }

        // ---------------------------------------------------------------- setting up

        // False when there is no Golf in the scene.
        public static bool StartUp(LoadingStation station, TMP_FontAsset font)
        {
            GameObject outside;
            GolfRig rig = GolfRig.Make(GolfRig.InTheScene(out outside), station.Container, station.transform);
            if (rig == null) { Debug.LogWarning("Golf: the robot or its parts weren't found, so the rails install the racks."); return false; }
            GolfRobot g = station.gameObject.AddComponent<GolfRobot>();
            g.station = station;
            g.rig = rig;
            outside.SetActive(false);         // it works inside now
            g.SetUp(font);
            Instance = g;
            return true;
        }

        void SetUp(TMP_FontAsset font)
        {
            signAt = new GameObject("Golf's Sign Place").transform;
            signAt.SetParent(transform, false);
            signAt.position = OutsideSign(station.Container);
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign = new RobotSign(signAt, Name, 0f, GoodOnesInARow, cube.GetComponent<MeshRenderer>().sharedMaterial, font, transform);
            sign.where = () => Place;
            cube.SetActive(false);
            Destroy(cube);
            goal = Rest(-1);
            rig.Set(goal, 0f);
            station.PlayerStored += PlayerStored;
            station.PlayerLocked += PlayerLocked;
            RobotTalk.All.Add(this);
        }

        // Above the screen over the door. Inside, it is on the back wall across from the door.
        static Vector3 OutsideSign(Transform container) { return container.TransformPoint(new Vector3(1.4f, 2.86f, 0f)); }
        static Vector3 InsideSign(Transform container) { return container.TransformPoint(new Vector3(-1.08f, 1.3f, 0f)); }

        // LLASO > Transform to Play Mode: Golf in its corner, and its sign. False when there is no Golf.
        public static bool ShowInScene(PlayLook show, Transform container, TMP_FontAsset font)
        {
            GameObject outside;
            GolfRig rig = GolfRig.Make(GolfRig.InTheScene(out outside), container, show.Group(Name));
            if (rig == null) return false;
            show.After(rig.Remove);
            show.Hide(outside);
            rig.Set(Rest(-1), 0f);
            Transform at = show.Group("Golf's Sign Place");
            at.position = OutsideSign(container);
            RobotSign.ShowInScene(show, show.Group("Golf's Sign"), at, Name, 0f, GoodOnesInARow, font);
            return true;
        }

        void Start()
        {
            GameSave.Also(Name, () => JsonUtility.ToJson(memory), Remember);
            StartCoroutine(Life());
            Debug.Log("Golf: rack installing version " + Version + " is running. It learns after " + Lesson.need + " good racks in a row.");
        }

        // With an empty text it forgets everything.
        void Remember(string text)
        {
            Memory m = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<Memory>(text);
            memory = m != null && m.lesson != null ? m : Fresh();
            Lesson.need = GoodOnesInARow;
            if (!Lesson.known) Lesson.inARow = Mathf.Clamp(Lesson.inARow, 0, Lesson.need - 1);
        }

        void OnDestroy()
        {
            if (station != null) { station.PlayerStored -= PlayerStored; station.PlayerLocked -= PlayerLocked; }
            if (sign != null) sign.Remove();
            if (rig != null) rig.Remove();
            RobotTalk.All.Remove(this);
            if (Instance == this) Instance = null;
        }

        // All racks are about to be replaced (a saved game, or a new mission).
        public void StartFresh()
        {
            StopAllCoroutines();
            counted.Clear();
            wrong.Clear();
            closed = closeTo = 0f;
            oopsUntil = gladUntil = leftAlone = notAgain = 0f;
            doing = "";
            person = false;
            inHand = null;
            goal = Rest(-1);
            rig.Set(goal, 0f);
            if (isActiveAndEnabled) StartCoroutine(Life());
        }

        // ---------------------------------------------------------------- watching the player

        void PlayerStored(CargoRack r, bool stuck, int side)
        {
            leftAlone = 0f;
            if (Lesson.known || counted.Contains(r)) return;
            if (!stuck) { wrong.Remove(r); return; }
            wrong.Add(r);
            Lesson.Mistake();
            oopsUntil = Time.time + 5f;
            if (RackRobot.Instance == null || RackRobot.Instance.Lesson.known) Tell(Name + " is confused: an earlier day is stuck behind it.", 5f);
        }

        void PlayerLocked(CargoRack r)
        {
            if (Lesson.known || wrong.Contains(r) || !counted.Add(r)) return;
            bool wise = SupplyItem.AnyWise(r);
            if (Lesson.Good(wise))
            {
                gladUntil = Time.time + 5f;
                Tell(RobotLesson.By(wise) + Name + " can install racks now! Let go at the door.", 6f);
                AIHelper.Report("Taught the robot " + Name + " to install the racks in the container.");
            }
            else AIHelper.Report("The robot " + Name + " watched a rack being installed (" + Lesson.inARow + " of " + Lesson.need + ")");
        }

        static void Tell(string text, float seconds) { if (CartStation.Instance != null) CartStation.Instance.Tell(text, seconds); }

        // ---------------------------------------------------------------- every frame

        void LateUpdate()
        {
            if (!RobotDriver.Halted) closed = Mathf.MoveTowards(closed, closeTo, Time.deltaTime * Boost * 5f);
            rig.Set(rig.Now, closed);
            HoldBox();
            Camera cam = Camera.main;
            Vector3 p = cam != null ? station.Container.InverseTransformPoint(cam.transform.position) : new Vector3(9f, 0f, 0f);
            bool inside = p.x < 1.2f && p.x > -1.3f && Mathf.Abs(p.z) < 6.2f && p.y < 2.6f && p.y > -0.5f;
            signAt.position = inside ? InsideSign(station.Container) : OutsideSign(station.Container);
            sign.Hide(inside && station.InTheMiddle != null);       // it would stand in the rack
            RobotTalk.Remind(this, Name, onBreak);
            sign.Show(Words(), Time.time < oopsUntil ? -1 : Lesson.inARow);
        }

        string Words()
        {
            if (RobotDriver.Halted) return "HALTED";
            if (Time.time < oopsUntil) return "Not like that...";
            if (Time.time < gladUntil) return "Got it!";
            if (person) return "After you!";
            if (StationPower.Empty(Name)) return StationPower.Words;
            if (doing != "") return doing;
            if (!Lesson.known) return "Watching: " + Lesson.inARow + " of " + Lesson.need;
            return onBreak ? "On a break" : "Ready";
        }

        // How far away Golf is when the player looks at it.
        public float Distance(Ray view, float reach) { return RobotTalk.Distance(rig.Column, new Vector3(0f, -0.3f, 0.16f), new Vector3(0.5f, 0.9f, 0.6f), view, reach); }
        public bool Answers { get { return Lesson.known; } }
        public string Prompt { get { return !Lesson.known ? Name + " is watching. Roll a rack in and lock it." : onBreak ? "Back to work, " + Name : "Take a break, " + Name; } }
        public void Use(bool wantsCart) { if (RobotTalk.Break(this, Name, onBreak)) onBreak = !onBreak; }

        // ---------------------------------------------------------------- where it stands

        // side: 1 is right, -1 is left, as seen from the hall.
        static GolfPose Rest(int side, bool front = false) { return new GolfPose { z = side * Behind, x = front ? FrontX : CornerX, turn = 90f, reach = 0.2f, high = 1.45f, hand = 90f, lift = GolfRig.MaxLift }; }

        // Behind a rack that has to go to "side", with its hand on the bar or just in front of it.
        static GolfPose At(Vector3 rack, int side, float reach)
        {
            return new GolfPose { z = rack.z - side * Behind, x = GolfRig.ClampX(rack.x - Side), turn = side > 0 ? 0f : 180f, reach = reach, high = BarHigh, hand = 0f, lift = 0f };
        }

        // The arm close to the column, for driving.
        static GolfPose Folded(GolfPose p) { p.reach = 0.16f; p.high = 1.35f; p.hand = 90f; p.lift = GolfRig.MaxLift; return p; }

        // No rack that goes into this row can touch it. "room": the player walks behind that rack, and needs some too.
        public bool OutOfTheWay(Lane row, bool room = true) { return rig.Now.z * row.side <= -(Behind - 0.12f) && (!room || Mathf.Abs(rig.Now.x - Aside(row).x) < 0.35f); }

        // The player comes behind the rack that they push, in the same row. So it keeps to the other row.
        GolfPose Aside(Lane comes) { return Rest(-comes.side, comes.back); }

        // Where the player stands, in the space of the container. False when they aren't in it.
        bool Player(out Vector3 at)
        {
            Camera cam = Camera.main;
            at = cam != null ? station.Container.InverseTransformPoint(cam.transform.position) : Vector3.zero;
            return cam != null && at.x < 1.8f && at.x > -1.3f && Mathf.Abs(at.z) < 6.2f && at.y < 2.6f && at.y > -0.5f;
        }

        // It has nothing to do, and the player stands under it: the corner that is farthest from them.
        bool Crowded(out GolfPose better)
        {
            Vector3 at;
            better = rig.Now;
            if (!Player(out at) || GolfRig.Away(rig.Now, at) > PersonNear) return false;
            float most = 0f;
            for (int i = 0; i < 4; i++)
            {
                GolfPose p = Rest(i < 2 ? 1 : -1, i % 2 == 1);
                float away = GolfRig.Away(p, at);
                if (away <= most) continue;
                most = away;
                better = p;
            }
            return true;
        }

        int Where { get { return rig.Now.z >= 0f ? 1 : -1; } }

        // ---------------------------------------------------------------- moving

        // One step to "goal". True when it is there.
        bool Step(GolfPose to)
        {
            GolfPose p = rig.Now;
            float dt = RobotDriver.Halted ? 0f : Time.deltaTime * Boost;
            to.x = GolfRig.ClampX(to.x);
            GolfPose next = p;
            next.z = Mathf.MoveTowards(p.z, to.z, Along * dt);
            next.x = Mathf.MoveTowards(p.x, to.x, Across * dt);
            next.turn = Mathf.MoveTowardsAngle(p.turn, to.turn, Turning * dt);
            next.reach = Mathf.MoveTowards(p.reach, to.reach, Arm * dt);
            next.high = Mathf.MoveTowards(p.high, to.high, Arm * dt);
            next.hand = Mathf.MoveTowards(p.hand, to.hand, Turning * dt);
            next.lift = Mathf.MoveTowards(p.lift, to.lift, Lifting * dt);
            person = InItsWay(p, next, to);
            waited = person ? waited + dt : 0f;
            if (waited > 3f && doing == Room) hurry = true;     // they wait for each other: it squeezes past
            if (!person) rig.Set(next, closed);
            p = rig.Now;
            return Mathf.Abs(p.z - to.z) + Mathf.Abs(p.x - to.x) + Mathf.Abs(p.reach - to.reach) + Mathf.Abs(p.high - to.high) + Mathf.Abs(p.lift - to.lift) < 0.002f &&
                   Mathf.Abs(Mathf.DeltaAngle(p.turn, to.turn)) + Mathf.Abs(p.hand - to.hand) < 0.1f;
        }

        // Somebody stands where it wants to go. It never comes closer, but it can always go away from them.
        bool InItsWay(GolfPose now, GolfPose next, GolfPose to)
        {
            Vector3 at;
            if (hurry || !Player(out at)) return false;
            Vector3 way = GolfRig.TipOf(to) - GolfRig.TipOf(now);
            Vector3 ahead = new Vector3(Mathf.Clamp(way.x, -0.25f, 0.25f), 0f, Mathf.Clamp(way.z, -0.25f, 0.25f));
            float before = GolfRig.Away(now, at), after = GolfRig.Away(next, at);
            return after < before - 0.00001f && GolfRig.Away(next, at - ahead) < PersonNear;
        }

        IEnumerator To(GolfPose to, Func<bool> stop = null)
        {
            while (!Step(to) && (stop == null || !stop())) yield return null;
            person = false;
        }

        // There, without touching a rack: with a folded arm, out of the row, over to the right side behind or in front of a rack in the
        // middle, and then into the row.
        IEnumerator Go(GolfPose to, Func<bool> stop = null)
        {
            int side = to.z * Where > 0f || Mathf.Abs(to.z) < 0.2f ? Where : -Where;
            GolfPose p = Folded(rig.Now);
            bool row = Mathf.Abs(rig.Now.z) > Behind + 0.1f, sameRow = side == Where && Mathf.Abs(rig.Now.x - to.x) < 0.05f && Mathf.Abs(Mathf.DeltaAngle(rig.Now.turn, to.turn)) < 1f;
            if (sameRow && Mathf.Abs(rig.Now.z - to.z) < 0.3f) { yield return To(to, stop); yield break; }
            GolfPose fold = rig.Now;                            // the hand comes back first
            fold.reach = Mathf.Min(fold.reach, Back);
            yield return To(fold, stop);
            yield return To(p, stop);
            if (stop != null && stop()) yield break;
            if (!sameRow)
            {
                if (row) { p.z = Where * Behind; yield return To(p, stop); }
                p.x = Mathf.Clamp(p.x, CornerX, FrontX);        // there is no room to turn at the walls
                yield return To(p, stop);
                if (Mathf.Abs(Mathf.DeltaAngle(p.turn, to.turn)) > 91f) { p.turn = 90f; yield return To(p, stop); }
                if (stop != null && stop()) yield break;
                if (side != Where)
                {
                    CargoRack r = station.InTheMiddle;
                    Vector3 at;
                    bool front = Player(out at) && at.x < -0.1f;
                    p.x = r != null ? (station.In(r).x < 0f ? FrontX : CornerX) : front ? FrontX : CornerX;
                    p.turn = 90f;
                    yield return To(p, stop);
                    if (stop != null && stop()) yield break;
                    p.z = Mathf.Abs(to.z) < Behind ? to.z : side * Behind;
                    yield return To(p, stop);
                }
                if (stop != null && stop()) yield break;
                p.turn = to.turn;
                yield return To(p, stop);
                p.x = to.x;
                yield return To(p, stop);
            }
            if (stop != null && stop()) yield break;
            p.z = to.z;
            yield return To(p, stop);
            if (stop != null && stop()) yield break;
            GolfPose before = to;                               // down first, and only then ahead
            before.reach = Mathf.Min(to.reach, Back);
            yield return To(before, stop);
            yield return To(to, stop);
        }

        // ---------------------------------------------------------------- its day

        IEnumerator Life()
        {
            yield return null;                                  // the racks and the saved game first
            int turn = -1;
            while (true)
            {
                if (turn == Time.frameCount) yield return null;         // never twice in one frame: that would freeze the whole game
                turn = Time.frameCount;
                doing = "";
                person = false;
                hurry = false;
                waited = 0f;
                Lane comes = station.ComesTo;
                CargoRack next = Works ? station.ForGolf : null;
                if (next != null) { yield return Install(next); continue; }
                if (comes != null && !OutOfTheWay(comes)) { doing = Room; yield return Go(Aside(comes)); continue; }
                if (Works && comes == null)
                {
                    CargoRack open = station.ToLock;
                    leftAlone = open != null ? leftAlone + Time.deltaTime : 0f;
                    if (open != null && leftAlone > Settled) { yield return LockUp(open); leftAlone = 0f; continue; }
                    CargoRack r;
                    Lane to;
                    if (open == null && Time.time > notAgain && station.BetterPlace(out r, out to)) { yield return Bring(r, to); continue; }
                    Rigidbody box;
                    CargoRack from, into;
                    int shelf;
                    if (open == null && station.BoxToCarry(out box, out from, out into, out shelf)) { yield return Carry(box, from, into, shelf); continue; }
                }
                GolfPose better;
                if (comes == null && Crowded(out better)) { yield return Go(better, () => station.ComesTo != null); continue; }
                if (!Resting && comes == null) { yield return Go(Rest(Where, rig.Now.x > 0f), () => station.ComesTo != null || (Works && station.ForGolf != null)); continue; }
                yield return null;
            }
        }

        bool Resting
        {
            get
            {
                GolfPose a = rig.Now, b = Rest(Where);
                return Mathf.Min(Mathf.Abs(a.x - CornerX), Mathf.Abs(a.x - FrontX)) + Mathf.Abs(a.z - b.z) + Mathf.Abs(a.high - b.high) + Mathf.Abs(a.reach - b.reach) < 0.01f;
            }
        }

        // ---------------------------------------------------------------- a new rack

        IEnumerator Install(CargoRack r)
        {
            int side = r.Lane.side;
            Func<bool> off = () => r == null || !Works || station.ForGolf != r || r.Lane == null || r.Lane.side != side;
            doing = "A rack is coming";
            Vector3 at = station.WaitsForGolf(r) ? station.In(r) : new Vector3(0.89f, 0f, 0f);      // where the rails leave it
            yield return Go(At(at, side, Back), off);
            while (!off() && !station.WaitsForGolf(r)) yield return null;
            if (off()) yield break;
            yield return To(At(station.In(r), side, Grip), off);
            if (off() || !station.GolfTakes(r)) yield break;
            closeTo = 1f;
            yield return Pause(0.2f);
            doing = "In you go!";
            yield return Push(r, side);
            if (r == null) yield break;
            installed++;
            yield return Bolt(r, side);
        }

        // The rack moves at its own pace, and the hand stays on it.
        IEnumerator Push(CargoRack r, int side)
        {
            while (r != null)
            {
                string why = null;
                bool there = !RobotDriver.Halted && station.GolfPushes(out why);
                person = why != null && why.StartsWith("You");
                if (r != null) rig.Set(At(station.In(r), side, Grip), closed);
                if (there) break;
                yield return null;
            }
            person = false;
        }

        // It lets go, and gives the rack a last push: the bolts go down.
        IEnumerator Bolt(CargoRack r, int side)
        {
            doing = "Locking it";
            closeTo = 0f;
            Vector3 at = station.In(r);
            yield return To(At(at, side, Grip - 0.06f));
            yield return To(At(at, side, Grip));
            if (r != null && r.Parked) station.Lock(r);
            yield return Pause(0.35f);
            yield return To(At(at, side, Back));
        }

        IEnumerator Pause(float seconds) { for (float t = 0f; t < seconds; t += RobotDriver.Halted ? 0f : Time.deltaTime * Boost) yield return null; }

        // ---------------------------------------------------------------- the other jobs

        // The player rolled it in and left. Another one that comes goes first.
        IEnumerator LockUp(CargoRack r)
        {
            int side = r.Lane.side;
            Func<bool> off = () => r == null || !Works || !r.Parked || r.Locked || station.ToLock != r || station.ComesTo != null;
            doing = "Locking a rack";
            yield return Go(At(station.In(r), side, Back), off);
            if (off()) yield break;
            yield return Bolt(r, side);
        }

        // To another row. For the other side it has to walk around the rack in the middle.
        IEnumerator Bring(CargoRack r, Lane to)
        {
            int side = r.Lane.side;
            Func<bool> off = () => r == null || !Works || !r.Parked || station.OnTheRails;
            doing = "This one belongs over there";
            yield return Go(At(station.In(r), side, Back), off);
            if (!off()) yield return To(At(station.In(r), side, Grip), off);
            if (off() || !station.GolfTakesOut(r, to)) { notAgain = Time.time + 5f; yield break; }
            closeTo = 1f;
            yield return Pause(0.3f);
            while (r != null)
            {
                string why = null;
                bool there = !RobotDriver.Halted && station.GolfPulls(to, out why);
                person = why != null && why.StartsWith("You");
                rig.Set(At(station.In(r), side, Grip), closed);
                if (there) break;
                yield return null;
            }
            person = false;
            if (r == null) yield break;
            bool turns = station.Spinning;                      // the open side of a rack always faces the aisle
            if (turns)
            {
                closeTo = 0f;
                yield return Pause(0.2f);
                yield return To(At(station.In(r), side, Back - 0.14f));
                while (r != null && station.Spinning)
                {
                    person = !RobotDriver.Halted && !station.GolfSpins(Time.deltaTime * Boost);
                    yield return null;
                }
                person = false;
                if (r == null) yield break;
            }
            if (to.side != side || turns)
            {
                closeTo = 0f;
                yield return Pause(0.2f);
                yield return Go(At(station.In(r), to.side, Back));
                yield return To(At(station.In(r), to.side, Grip));
                closeTo = 1f;
                yield return Pause(0.2f);
            }
            yield return Push(r, to.side);
            if (r == null) yield break;
            moved++;
            yield return Bolt(r, to.side);
        }
    }
}
