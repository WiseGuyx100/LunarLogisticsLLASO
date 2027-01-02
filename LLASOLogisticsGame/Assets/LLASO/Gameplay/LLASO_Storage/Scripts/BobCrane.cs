using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Saving;
using LLASO.Robots;
using TMPro;
using UnityEngine;

namespace LLASO.Storage
{
    // Bob, the crane under the warehouse roof. He lifts what nobody can carry: spacesuits and really full CTBs. He also empties the Water and Gear carts.
    //
    // The player drives him first, from his control post or from the office computer (BobDriving), and puts the heavy things on the rolling rack that stands under him.
    // After three of them he does it alone. He empties the Water and Gear carts in his bay, takes the heavy CTBs from the green
    // rollers behind the packing benches, and picks up what is too heavy for a person from the floor. The player rolls the rack to the
    // container (LoadingStation), and an empty one comes.
    //
    // The other CTBs on the green rollers go on Delta's or Echo's back when one of them stands under him (CtbRide), or else on his own rack, which Echo brings away.
    //
    // He is also the rescue crane: when a robot breaks down under him (Breakdowns), he lifts it onto the rescue pad, and Foxtrot
    // brings it to the repair dock. The player shows him that too, twice.
    [DefaultExecutionOrder(210)]            // after Delta and Hotel
    public partial class BobCrane : MonoBehaviour, ITalkingRobot, IRemoteRobot, IComputerLinkRobot
    {
        public const int Version = 9;
        public const string Name = "Bob";
        public static BobCrane Instance { get; private set; }

        // ---- the numbers to play with ----
        const int GoodOnesInARow = 3, GoodRescues = 2;
        const float Fast = 3.2f, Lifting = 2.2f, Lowering = 1.6f, Push = 3f;    // metres a second, and how quickly he gets there
        const float FlyTip = 6.26f;                             // how high his fingertips are while he goes somewhere
        const float Rope = 0.35f, LowestTip = 1.2f;             // from the top of a thing to his fingertips, and how low they go
        const float LongArm = 3.3f, ShortArm = 2.75f;           // how far he reaches out, high up and near the floor
        const float ForDelta = 14f;                             // seconds that a CTB waits on the rollers for Delta, Echo or the player, before it goes on his own rack
        const float LeaveAlone = 5f;                            // seconds that something lies on the floor before he takes it
        const float GoHomeAfter = 25f;

        CartStation station;
        StorageStation store;
        BobRig rig;
        StoreLook.Slings slings;
        StoreLook.Mark mark;
        readonly List<StoreLook.Mark> marks = new List<StoreLook.Mark>();       // on everything he can lift
        Transform plumb;
        RobotSign sign;
        Transform warehouse, post;
        float floor;
        CharacterController[] people = new CharacterController[0];

        const string Job = "Lift the heavy cargo";
        [SerializeField] RobotLesson lesson = new RobotLesson { robot = Name, job = Job, need = GoodOnesInARow };
        const string Rescue = "Rescue broken robots";
        [SerializeField] RobotLesson rescue = new RobotLesson { robot = Name, job = Rescue, need = GoodRescues };

        const float WaitsNear = 7f, WaitsFor = 12f;             // metres and seconds: he keeps his hand free for a robot that comes for CTBs

        // the machine
        Vector3 tip, speed;
        float side, sideGoal, arm, hand, handGoal, closed, closedGoal, ropes;
        HeavyThing hoisted;
        Quaternion hoistedTurn = Quaternion.identity;           // of the thing, seen from the hand
        float hang;                                             // from its middle to his fingertips
        Vector3 slideFrom;                                      // from a rack it slides out to the front first
        float slide;
        bool fromRack;
        bool homing, waitsForPerson;

        bool onBreak;
        string doing = "";
        float idle, gladUntil;
        readonly HashSet<Rigidbody> counted = new HashSet<Rigidbody>();          // the same one twice is no new lesson
        readonly Dictionary<Rigidbody, float> later = new Dictionary<Rigidbody, float>();           // not before this time

        public RobotLesson Lesson { get { return lesson; } }
        public BobRig Rig { get { return rig; } }
        public HeavyThing Hoisted { get { return hoisted; } }
        public string Doing { get { return doing; } }
        public RobotLesson RescueLesson { get { return rescue; } }
        public bool KnowsRescue { get { return rescue.known && !onBreak; } }
        public bool Works { get { return lesson.known && !onBreak && !driven; } }
        public Vector3 Hook { get { return tip; } }
        public bool RackFull { get { return rackFull; } }                       // what is left doesn't fit on his rack
        public bool NothingToDo { get { return !busy && hoisted == null && (!Works || job == null); } }
        // Is his arm out of the way there? Something as high as a rack on Echo passes under him when he flies.
        public bool ClearOf(Vector3 at) { return Flat(tip - at) > 2.6f || (hoisted == null && tip.y > 3.9f); }

        // ---------------------------------------------------------------- saved games (LLASO_Save)

        [System.Serializable] class Memory { public RobotLesson lesson, rescue; public bool onBreak; }
        public string Save() { return JsonUtility.ToJson(new Memory { lesson = lesson, rescue = rescue, onBreak = onBreak }); }

        // With an empty text he forgets everything. What he learned about storing carts, in his first version, is another job.
        public void Load(string text)
        {
            Memory m = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<Memory>(text);
            if (m == null || m.lesson == null || m.lesson.job != Job) m = new Memory { lesson = new RobotLesson { robot = Name, job = Job }, rescue = m != null ? m.rescue : null };
            rescue = m.rescue != null && m.rescue.job == Rescue ? m.rescue : new RobotLesson { robot = Name, job = Rescue };
            rescue.need = GoodRescues;
            if (!rescue.known) rescue.inARow = Mathf.Clamp(rescue.inARow, 0, rescue.need - 1);
            lesson = m.lesson;
            lesson.need = GoodOnesInARow;
            if (!lesson.known) lesson.inARow = Mathf.Clamp(lesson.inARow, 0, lesson.need - 1);
            onBreak = m.onBreak;
            StartFresh();
        }

        // Everything in the warehouse is about to be replaced.
        public void StartFresh()
        {
            StopAllCoroutines();
            hoisted = roped = null;
            later.Clear();
            counted.Clear();
            closedGoal = closed = ropes = idle = gladUntil = nextJob = 0f;
            job = null;
            rackFull = false;
            doing = "";
            speed = Vector3.zero;
            busy = waitsForPerson = byPlayer = false;
            carrier = null;
            if (rig != null && isActiveAndEnabled) StartCoroutine(Life());
        }

        // Where he is, for the saved game. What hangs from him is on the floor then, and he picks it up again.
        public RobotState Where() { return new RobotState { name = Name, at = tip, turn = hand }; }

        public void StandAt(RobotState s)
        {
            if (driven || hoisted != null || homing && Flat(s.at - rig.RestAt) < 0.5f) return;
            tip = InReach(new Vector3(s.at.x, 0f, s.at.z));
            tip.y = FlyHeight;
            hand = handGoal = 0f;
            arm = LongArm;
            homing = false;
            sideGoal = 0f;
            PointFor(tip);
            side = sideGoal;
        }

        // Where a thing is saved. What hangs from him is saved on the floor.
        public static Vector3 PlaceToSave(Transform t)
        {
            BobCrane b = Instance;
            Vector3 at;
            if (b == null || b.hoisted == null || b.hoisted.body == null || b.hoisted.body.transform != t) return t.position;
            Vector3 size = b.hoisted.Extents(t.rotation) * 2f;
            b.FreeFloor(b.tip, size, out at);
            return at + Vector3.up * (t.position.y - b.hoisted.Bottom + 0.02f);
        }

        // ---------------------------------------------------------------- setting up

        public static void StartUp(CartStation station, StorageStation store, Transform warehouse, Transform bob, Transform post, StoreLook look, Material plain, TMP_FontAsset font)
        {
            Transform crane = warehouse.Find("CraneAndRails");
            GameObject group = new GameObject("Bob");
            group.transform.SetParent(station.transform, false);
            BobRig rig = BobRig.Make(bob, crane != null ? crane.Find("CraneBridge") : null, crane != null ? crane.Find("CraneRunway") : null, group.transform);
            if (rig == null) { Debug.LogWarning("Bob: his model or Resources/BobParts is missing, so he can't move."); return; }
            BobCrane c = group.AddComponent<BobCrane>();
            c.station = station;
            c.store = store;
            c.rig = rig;
            c.warehouse = warehouse;
            c.post = post;
            c.floor = warehouse.position.y;
            c.slings = look.MakeSlings(group.transform);
            c.mark = look.MakeMark(group.transform);
            for (int i = 0; i < 14; i++) c.marks.Add(look.MakeSmallMark(group.transform));
            c.plumb = look.MakePlumb(group.transform);
            c.sign = new RobotSign(post, Name, StoreLook.SignHeight, GoodOnesInARow, plain, font, group.transform);
            c.sign.where = () => c.tip;
            c.tip = rig.RestAt;
            c.arm = c.RestArm;
            c.homing = true;
            rig.Show(true);
            Instance = c;
            RobotTalk.All.Add(c);
            group.AddComponent<BobOnComputer>();
        }

        void Start()
        {
            people = FindObjectsByType<CharacterController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            StartCoroutine(Life());
            Debug.Log("Bob: crane version " + Version + " is running. He learns after " + lesson.need + " heavy things on the rack.");
        }

        public static void SignInScene(PlayLook show, Transform post, TMP_FontAsset font)
        {
            RobotSign.ShowInScene(show, post, post, Name, StoreLook.SignHeight, GoodOnesInARow, font);
        }

        void OnDisable() { Release(); }

        void OnDestroy()
        {
            if (sign != null) sign.Remove();
            if (rig != null) rig.Remove();
            RobotTalk.All.Remove(this);
            if (Instance == this) Instance = null;
        }

        float RestArm { get { return 7.1882f * rig.Scale; } }
        float FlyHeight { get { return floor + FlyTip; } }

        // ---------------------------------------------------------------- where he can go

        // Seen from the warehouse: z runs along the hall, x across it.
        static Vector3 Inside(Vector3 p)
        {
            p.z = Mathf.Clamp(p.z, -23f, -3.2f);
            p.x = Mathf.Clamp(p.x, -5.4f, 6.95f);
            return p;
        }

        public static bool CanReach(Transform warehouse, Vector3 at, float over = 0.05f)
        {
            Vector3 p = warehouse.InverseTransformPoint(at), q = Inside(p);
            return new Vector2(p.x - q.x, p.z - q.z).magnitude < over;
        }

        Vector3 InReach(Vector3 at)
        {
            Vector3 p = warehouse.TransformPoint(Inside(warehouse.InverseTransformPoint(at)));
            p.y = at.y;
            return p;
        }

        // His arm points to Alpha's side, or to packing when the bridge would run into the end of its rails.
        void PointFor(Vector3 at)
        {
            float z = warehouse.InverseTransformPoint(at).z;
            if (z > -8.6f && sideGoal == 0f) sideGoal = Vector3.Dot(at - rig.Root.position, rig.Root.right) > 0f ? 180f : -180f;
            else if (z < -14f) sideGoal = 0f;
        }

        // ---------------------------------------------------------------- moving

        void Update()
        {
            if (rig == null) return;
            float dt = Time.deltaTime * Boost;
            if (!RobotDriver.Halted)
            {
                closed = Mathf.MoveTowards(closed, closedGoal, dt * 2f);
                hand = Mathf.MoveTowards(hand, handGoal, dt * 90f);
                side = Mathf.MoveTowards(side, sideGoal, dt * 80f);
                float reach = homing ? RestArm : Mathf.Lerp(ShortArm, LongArm, Mathf.InverseLerp(floor + LowestTip, FlyHeight, tip.y));
                arm = Mathf.MoveTowards(arm, reach, dt * 1.2f);
                ropes = Mathf.MoveTowards(ropes, closedGoal, dt * 2.5f);
            }
            rig.Reach(tip, arm, side, hand, closed);
            if (driven) { Look(); ShowMarks(); }
            else HideMarks();
            if (hoisted != null) Carry();
            DrawSlings();
            RobotTalk.Remind(this, Name, onBreak);
            sign.Show(Words(), lesson.inARow);
        }

        void Carry()
        {
            if (hoisted.body == null) { hoisted = null; closedGoal = 0f; return; }
            slide = Mathf.MoveTowards(slide, 0f, Time.deltaTime * Boost * 1.6f);
            Quaternion turn = Quaternion.Euler(0f, hand, 0f) * hoistedTurn;
            hoisted.Stand(tip + Vector3.down * hang + slideFrom * Mathf.SmoothStep(0f, 1f, slide), turn);
        }

        HeavyThing roped;
        readonly Vector3[] corners = new Vector3[4];

        // From his fingers to the top corners, whichever way it is turned.
        void DrawSlings()
        {
            if (hoisted != null) roped = hoisted;
            if (roped == null || roped.body == null || ropes <= 0.01f) { slings.Hide(); return; }
            Transform t = roped.body.transform;
            Vector3 half = roped.Extents(t.rotation), middle = roped.Middle;
            float turn = Quarter(t.eulerAngles.y);
            Quaternion way = Quaternion.Euler(0f, turn, 0f);
            Vector3 mine = roped.Extents(Quaternion.Inverse(way) * t.rotation);
            for (int i = 0; i < 4; i++) corners[i] = middle + way * new Vector3(((i & 1) * 2 - 1) * mine.x, 0f, ((i & 2) - 1) * mine.z) + Vector3.up * half.y;
            slings.Show(rig.Tip + Vector3.up * 0.06f, way, corners, ropes);
        }

        // Straight there. He speeds up and slows down, and stands still while the robots are halted.
        IEnumerator Go(Vector3 to, float fastest)
        {
            while (true)
            {
                Vector3 way = to - tip;
                float dt = Time.deltaTime * Boost * Haul, far = way.magnitude;
                if (far < 0.004f) break;
                if (RobotDriver.Halted) { speed = Vector3.zero; yield return null; continue; }
                if (homing && Called) { speed = Vector3.zero; yield return null; yield break; }
                Vector3 want = way / far * Mathf.Min(fastest, Mathf.Sqrt(2f * Push * far) * 0.9f + 0.03f), change = want - speed;
                speed += Vector3.ClampMagnitude(change, Push * 2f * dt);
                Vector3 step = speed * dt;
                if (step.magnitude >= far) break;
                tip += step;
                yield return null;
            }
            tip = to;
            speed = Vector3.zero;
        }

        // Up first, then over there.
        IEnumerator Over(Vector3 at)
        {
            at = InReach(at);
            at.y = FlyHeight;
            homing = false;
            if (Flat(at - tip) > 0.02f && tip.y < FlyHeight - 0.05f) yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            PointFor(at);
            yield return Go(at, Fast);
            while (Mathf.Abs(hand - handGoal) > 0.5f || Mathf.Abs(side - sideGoal) > 1f || Mathf.Abs(rig.Tip.y - tip.y) > 0.05f) yield return null;
        }

        // Down, but never onto somebody. "at" is for his fingertips. False when it isn't free there any more.
        IEnumerator Down(Vector3 at, float under, System.Func<bool> stillGood)
        {
            went = false;
            Vector3 above = at;
            above.y = Mathf.Min(FlyHeight, Mathf.Max(at.y, floor + 2.4f + under));       // from here on people could be hit
            if (above.y < tip.y) yield return Go(above, Lowering);
            float waited = 0f;
            while (SomebodyAt(at))
            {
                waitsForPerson = true;
                waited += Time.deltaTime;
                if (!byPlayer) RobotDriver.MakeRoomAt(at);
                if (!stillGood() || waited > (byPlayer ? 8f : 25f)) { waitsForPerson = false; yield break; }
                yield return null;
            }
            waitsForPerson = false;
            if (!stillGood()) yield break;
            yield return Go(at, Lowering);
            went = stillGood();
        }

        bool went;

        bool SomebodyAt(Vector3 at)
        {
            foreach (CharacterController p in people)
                if (p != null && p.enabled && p.gameObject.activeInHierarchy && !IsBroken(p) && !Gets(p) && Flat(p.transform.position - at) < 0.85f + p.radius * p.transform.lossyScale.x && Mathf.Abs(p.transform.position.y - floor) < 2.5f) return true;
            return false;
        }

        // Delta or Echo stands there because he puts something on its back.
        bool Gets(CharacterController p) { return carrier != null && carrier.Body == p; }

        // The one he is lifting isn't in its own way.
        static bool IsBroken(CharacterController p) { Breakable b = Breakdowns.Broken; return b != null && b.body == p; }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

        // ---------------------------------------------------------------- picking up and putting down

        bool busy;                              // between grabbing and letting go
        bool byPlayer;                          // the player pressed E for this one

        IEnumerator Grab(HeavyThing t)
        {
            if (hoisted != null || !t.Free) yield break;
            busy = true;
            CargoRack rack = t.rack;
            PackingBelt rollers = t.belt;
            Vector3 at = rack != null ? InFront(rack, t) : t.Middle, was = t.Middle;
            handGoal = hand + Quarter(t.body.transform.eulerAngles.y - hand);       // his fingers line up with it, whichever way is closest
            yield return Over(at);
            at = InReach(at);
            at.y = Mathf.Max(t.Top + Rope, floor + LowestTip);
            yield return Down(at, 0f, () => t.Free && (t.Middle - was).magnitude < 0.05f);
            if (went)
            {
                roped = t;
                closedGoal = 1f;
                yield return Wait(0.6f);
                if (t.Free && (t.Middle - was).magnitude < 0.05f)
                {
                    Vector3 middle = t.Middle;
                    fromRack = rack != null;
                    t.Take();
                    hang = tip.y - middle.y;
                    slideFrom = middle - (tip + Vector3.down * hang);
                    slide = fromRack || new Vector2(slideFrom.x, slideFrom.z).magnitude > 0.06f ? 1f : 0f;
                    hoistedTurn = Quaternion.Inverse(Quaternion.Euler(0f, hand, 0f)) * t.body.transform.rotation;
                    hoisted = t;
                    while (slide > 0f) yield return null;
                    if (rollers != null)                        // out from under the edge of the inspection machine first
                    {
                        yield return Go(tip + Vector3.up * 0.55f, Lifting);
                        yield return Go(tip + rollers.Along * 0.65f, Lifting);
                    }
                }
                else closedGoal = 0f;
            }
            yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            busy = false;
        }

        // From -45 to 45: what is left of an angle after whole quarter turns.
        static float Quarter(float a) { return Mathf.Repeat(a + 45f, 90f) - 45f; }

        // Over the floor, where something slides on and off the rack.
        static Vector3 InFront(CargoRack rack, HeavyThing t)
        {
            Transform r = rack.transform;
            Vector3 p = r.InverseTransformPoint(t.Middle), half = t.Extents(Quaternion.Inverse(r.rotation) * t.body.transform.rotation);
            return r.TransformPoint(new Vector3(Mathf.Clamp(p.x, -0.3f, 0.3f), p.y, CargoRack.Depth * 0.5f + half.z + 0.08f));
        }

        // The shelf where it goes, from the lowest up.
        static Fit ShelfFor(CargoRack rack, HeavyThing t, out int shelf)
        {
            Fit why = Fit.NoRoom;
            shelf = -1;
            if (t.robot != null) return Fit.TooBig;
            for (shelf = 0; shelf < rack.Cells; shelf++)
            {
                List<Boxed> places;
                bool fold;
                Fit fit = rack.Check(t.body, shelf, out places, out fold);
                if (fit == Fit.Yes) return fit;
                if (shelf == 0 || (fit != Fit.TooBig && fit != Fit.SmallLocker)) why = fit;
            }
            shelf = -1;
            return why;
        }

        // On a rack: down in front of it, and then in.
        IEnumerator PutOn(CargoRack rack)
        {
            HeavyThing t = hoisted;
            int shelf;
            if (t == null || rack == null || ShelfFor(rack, t, out shelf) != Fit.Yes) yield break;
            busy = true;
            Transform r = rack.transform;
            handGoal = hand + Quarter(r.eulerAngles.y - (Quaternion.Euler(0f, hand, 0f) * hoistedTurn).eulerAngles.y);
            Vector3 stood = r.position;
            Quaternion turned = Quaternion.Euler(0f, handGoal, 0f) * hoistedTurn;
            Vector3 half = t.Extents(Quaternion.Inverse(r.rotation) * turned);
            Vector3 at = r.TransformPoint(new Vector3(rack.Kind.cells[shelf].Middle.x, rack.Kind.cells[shelf].min.y + 0.02f + half.y, CargoRack.Depth * 0.5f + half.z + 0.08f));
            yield return Over(at);
            int now = shelf;
            yield return Down(at + Vector3.up * hang, hang + half.y, () => t.body != null && rack != null && LoadingStation.Instance != null && LoadingStation.Instance.BayRack == rack && (r.position - stood).magnitude < 0.02f && ShelfFor(rack, t, out now) == Fit.Yes);
            if (went && hoisted == t)
            {
                hoisted = null;
                t.Leave();
                bool on = rack.Put(t.body, now);
                closedGoal = 0f;
                yield return Wait(0.45f);
                if (on)
                {
                    AIHelper.Report((byPlayer ? "Lifted" : Name + " lifted") + " the " + t.Name + " onto a rolling rack");
                    Loaded(t);
                }
            }
            yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            busy = false;
        }

        // ---- the CTBs for Delta and Echo

        ICtbCarrier carrier;                    // what he gets, or has, is for this one
        public bool BringsTo(ICtbCarrier c) { return c != null && carrier == c && !driven && (busy || hoisted != null); }
        public bool BringsToSomebody { get { return BringsTo(carrier); } }
        public bool CanLift(CtbBag b) { return b != null && !later.ContainsKey(b.Body) && CanReach(warehouse, b.transform.position); }

        // On its back, the long side across.
        IEnumerator PutOnCarrier()
        {
            HeavyThing t = hoisted;
            ICtbCarrier to = carrier;
            Vector3 at;
            float turn;
            if (t == null || t.ctb == null || to == null) yield break;
            for (float wait = 8f; wait > 0f && t.body != null && hoisted == t && to.ComesForCtbs && !to.Takes(t.ctb, out at, out turn); wait -= 0.5f) yield return Pause(0.5f);       // the racks are just changing places
            if (t.body == null || hoisted != t || !to.Takes(t.ctb, out at, out turn)) yield break;
            busy = true;
            handGoal = hand + Mathf.Repeat(turn - (Quaternion.Euler(0f, hand, 0f) * hoistedTurn).eulerAngles.y + 90f, 180f) - 90f;
            Vector3 half = t.Extents(Quaternion.Euler(0f, turn, 0f)), stood = at;
            yield return Over(at);
            yield return Down(at + Vector3.up * hang, hang + half.y, () => t.body != null && to.Body != null && to.Takes(t.ctb, out at, out turn) && (at - stood).magnitude < 0.05f);
            if (went && hoisted == t)
            {
                hoisted = null;
                to.Gets(t.ctb);                              // it stays in somebody's hands
                closedGoal = 0f;
                yield return Wait(0.45f);
                AIHelper.Report(Name + " put the " + t.Name + " on " + to.Called + "'s back");
            }
            yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            busy = false;
        }

        // A broken robot on the rescue pad, with its face to the side where Foxtrot comes.
        IEnumerator PutOnPad()
        {
            HeavyThing t = hoisted;
            Breakdowns pad = Breakdowns.Instance;
            if (t == null || t.robot == null || pad == null) yield break;
            busy = true;
            Pose2 place = pad.PadPlace(t.robot);
            handGoal = hand + Mathf.DeltaAngle((Quaternion.Euler(0f, hand, 0f) * hoistedTurn).eulerAngles.y, place.turn);
            Vector3 half = t.Extents(place.Rotation), at = place.At(pad.PadHeight + half.y) + place.Rotation * new Vector3(t.robot.middle.x, 0f, t.robot.middle.z);
            yield return Over(at);
            yield return Down(at + Vector3.up * hang, hang + half.y, () => t.body != null && pad.PadFree);
            if (went && hoisted == t)
            {
                hoisted = null;
                t.Stand(at, place.Rotation);
                t.robot.Is(Stands.OnThePad);
                closedGoal = 0f;
                yield return Wait(0.45f);
                AIHelper.Report((byPlayer ? "Lifted" : Name + " lifted") + " the broken robot " + t.Name + " onto the rescue pad");
                Rescued(t);
            }
            yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            busy = false;
        }

        IEnumerator PutDown(Vector3 at)
        {
            HeavyThing t = hoisted;
            if (t == null) yield break;
            busy = true;
            yield return Over(at);
            Quaternion turn = Quaternion.Euler(0f, handGoal, 0f) * hoistedTurn;
            Vector3 half = t.Extents(turn);
            at.y = floor + half.y + 0.01f;
            yield return Down(at + Vector3.up * hang, hang + half.y, () => t.body != null && IsFree(at, half));
            if (went && hoisted == t)
            {
                hoisted = null;
                t.Stand(at, turn);
                t.Leave();
                later[t.body] = Time.time + 20f;
                closedGoal = 0f;
                yield return Wait(0.45f);
            }
            yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            busy = false;
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; ) { yield return null; if (!RobotDriver.Halted) t += Time.deltaTime * Boost; }
        }

        // Is there room on the floor? "half" is half its size there.
        bool IsFree(Vector3 at, Vector3 half)
        {
            Vector3 middle = new Vector3(at.x, floor + 0.06f + half.y, at.z);
            foreach (Collider c in Physics.OverlapBox(middle, new Vector3(half.x + 0.04f, half.y, half.z + 0.04f), Quaternion.identity))
                if (!c.isTrigger) return false;
            return true;
        }

        // A free place on the floor that he reaches, close to "near".
        public bool FreeFloor(Vector3 near, Vector3 size, out Vector3 at)
        {
            near = warehouse.InverseTransformPoint(InReach(near));
            at = warehouse.TransformPoint(new Vector3(2.5f, 0f, -9f));
            at.y = floor;
            float best = float.PositiveInfinity;
            for (float x = -4.8f; x <= 6.6f; x += 0.6f)
                for (float z = -18f; z <= -6f; z += 0.6f)
                {
                    if (x > 4f && z > -9f) continue;                            // that is where the rack stands
                    float far = new Vector2(x - near.x, z - near.z).magnitude;
                    if (far >= best) continue;
                    Vector3 p = warehouse.TransformPoint(new Vector3(x, 0f, z));
                    p.y = floor;
                    if (!IsFree(p, size * 0.5f)) continue;
                    best = far;
                    at = p;
                }
            return !float.IsPositiveInfinity(best);
        }

        // ---------------------------------------------------------------- learning

        void Loaded(HeavyThing t)
        {
            if (!byPlayer || fromRack || lesson.known || !counted.Add(t.body)) return;
            gladUntil = Time.time + 4f;
            bool wise = SupplyItem.AnyWise(t.body);
            if (lesson.Good(wise))
            {
                station.Tell(RobotLesson.By(wise) + Name + " can lift heavy cargo now!", 5f);
                AIHelper.Report("Taught the crane " + Name + " to lift the heavy cargo onto a rolling rack.");
            }
            else AIHelper.Report("The crane " + Name + " learned from a good lift (" + lesson.inARow + " of " + lesson.need + ")");
        }

        void Rescued(HeavyThing t)
        {
            if (!byPlayer || rescue.known) { if (byPlayer) station.Tell(RescueRobot.Name + " takes " + t.Name + " to the hangar.", 4f); return; }
            gladUntil = Time.time + 4f;
            if (rescue.Good())
            {
                station.Tell(Name + " can rescue robots now!", 5f);
                AIHelper.Report("Taught the crane " + Name + " to rescue broken robots.");
            }
            else
            {
                station.Tell("Good rescue! " + RescueRobot.Name + " takes it from here.", 5f);
                AIHelper.Report("The crane " + Name + " learned from a rescue (" + rescue.inARow + " of " + rescue.need + ")");
            }
        }

        // A CTB weighs him down a little, he is very strong.
        float Haul { get { return hoisted != null && hoisted.ctb != null ? CtbUpgrades.Pace(new[] { hoisted.ctb }, CtbUpgrades.BobHalf) : 1f; } }

        // Charlie stands under him: faster, as long as nobody drives him.
        float Boost { get { return StationPower.Factor(Name) * (driven ? 1f : SupportRobot.Boost(tip)); } }

        // Charlie called him to a broken robot. He doesn't go home first.
        bool Called
        {
            get
            {
                Breakable b = Breakdowns.Broken;
                return b != null && b.Alerted && !b.Lame && !b.taken && !b.mending && b.Where == Stands.OnTheFloor && !driven && hoisted == null && KnowsRescue && b.Handle != null && !later.ContainsKey(b.Handle) && CanReach(warehouse, b.Middle) && Breakdowns.Instance.PadFree;
            }
        }

        // The broken robot that he can lift now, or null.
        HeavyThing BrokenOne()
        {
            Breakable b = Breakdowns.Broken;
            if (b == null || b.Lame || b.taken || b.mending || b.Where != Stands.OnTheFloor) return null;
            HeavyThing t = new HeavyThing(b);
            return CanReach(warehouse, t.Middle) ? t : null;
        }

        string Words()
        {
            if (RobotDriver.Halted) return "HALTED";
            if (waitsForPerson) return "Step aside, please";
            if (Time.time < gladUntil) return "Got it!";
            if (StationPower.Empty(Name)) return StationPower.Words;
            if (driven) return "You drive";
            if (BrokenOne() != null && !rescue.known) return Breakdowns.Broken.name + " needs help";
            if (!lesson.known && doing == "") return "Watching: " + lesson.inARow + " of " + lesson.need;
            if (doing != "") return doing;
            if (onBreak) return "On a break";
            return rackFull ? "This rack is full" : "Ready";
        }

        // ---------------------------------------------------------------- the control post, with E

        public float Distance(Ray view, float reach)
        {
            if (driven || post == null) return float.PositiveInfinity;
            return RobotTalk.Distance(post, new Vector3(0f, StoreLook.PostSize.y * 0.5f, 0f), StoreLook.PostSize + Vector3.one * 0.06f, view, reach);
        }

        public bool Answers { get { return true; } }
        public string Prompt { get { return "Drive " + Name; } }
        public void Use(bool wantsCart) { TakeControl(); }

        // ---------------------------------------------------------------- his day

        IEnumerator Life()
        {
            int turn = -1;
            while (true)
            {
                if (turn == Time.frameCount) yield return null;         // never twice in one frame: that would freeze the whole game
                turn = Time.frameCount;
                doing = "";
                if (driven) { yield return Drive(); continue; }
                if (!onBreak && hoisted == null && rescue.known)
                {
                    HeavyThing b = BrokenOne();
                    if (b != null && Breakdowns.Instance.PadFree && !later.ContainsKey(b.body))
                    {
                        idle = 0f;
                        doing = "Rescuing " + b.Name;
                        yield return Grab(b);
                        if (hoisted == null && b.body != null) later[b.body] = Time.time + 8f;
                        else if (!driven) yield return PutOnPad();
                        continue;
                    }
                    foreach (Rigidbody l in new List<Rigidbody>(later.Keys)) if (l == null || later[l] < Time.time) later.Remove(l);
                }
                if ((!lesson.known && (hoisted == null || hoisted.robot == null || !rescue.known)) || onBreak)
                {
                    if (hoisted == null) yield return GoHome();
                    else yield return Pause(0.25f);                              // it hangs there until somebody comes back
                    continue;
                }
                if (hoisted != null) { yield return Finish(); continue; }
                carrier = null;
                if (FindJob())
                {
                    HeavyThing t = job;
                    idle = 0f;
                    doing = "Getting " + t.Name;
                    yield return Grab(t);
                    if (hoisted != t) { NotYet(t.body); continue; }
                    missed.Remove(t.body);
                    if (driven) continue;
                    if (carrier != null)
                    {
                        doing = "Here you are, " + carrier.Called;
                        yield return PutOnCarrier();
                        carrier = null;
                        continue;                                               // when that didn't work, it goes on his own rack
                    }
                    doing = "Loading " + t.Name;
                    yield return PutOn(LoadingStation.Instance != null ? LoadingStation.Instance.BayRack : null);
                }
                else
                {
                    idle += 0.5f;
                    if (idle > GoHomeAfter) yield return GoHome();
                    else yield return Pause(0.5f);
                }
            }
        }

        // Something still hangs from him: the player left, or the rack was pushed away.
        IEnumerator Finish()
        {
            if (hoisted.robot != null)
            {
                doing = "Rescuing " + hoisted.Name;
                if (Breakdowns.Instance.PadFree) yield return PutOnPad();
                else yield return Pause(1f);
                yield break;
            }
            CargoRack rack = LoadingStation.Instance != null ? LoadingStation.Instance.BayRack : null;
            int shelf;
            if (rack != null && ShelfFor(rack, hoisted, out shelf) == Fit.Yes)
            {
                doing = "Loading " + hoisted.Name;
                yield return PutOn(rack);
                if (hoisted == null) yield break;
            }
            else if (rack != null)                                               // it has to go somewhere
            {
                Vector3 at;
                doing = "Putting it down";
                if (FreeFloor(tip, hoisted.Extents(hoisted.body.transform.rotation) * 2f, out at)) yield return PutDown(at);
                yield break;
            }
            doing = "Waiting for a rack";
            yield return Pause(1f);
        }

        // Back to where he hangs in the scene.
        IEnumerator GoHome()
        {
            Vector3 home = rig.RestAt;
            if (homing && (tip - home).magnitude < 0.01f) { yield return Pause(0.5f); yield break; }
            doing = lesson.known && !onBreak ? "On my way back" : "";
            handGoal = hand + Mathf.DeltaAngle(hand, 0f);
            if (tip.y < FlyHeight - 0.05f) yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            sideGoal = 0f;
            homing = true;
            yield return Go(new Vector3(home.x, FlyHeight, home.z), Fast);
            while (!driven && !Called && (Mathf.Abs(arm - RestArm) > 0.01f || Mathf.Abs(side) > 0.5f)) yield return null;
            if (!driven) yield return Go(home, Lowering);
            if (Called) yield break;
            hand = handGoal = 0f;
        }

        IEnumerator Pause(float seconds) { for (float t = 0f; t < seconds && !driven; t += Time.deltaTime) yield return null; }

        // ---------------------------------------------------------------- what there is to lift

        // Everything under him that he can take now, the player's choice or his own.
        public List<HeavyThing> Things()
        {
            var all = new List<HeavyThing>();
            foreach (SupplyCart c in station.Carts)
            {
                if (c.Cargo != SupplyCart.Gear || !c.Ready || c == station.Pushed || station.RobotHolds(c) || !CanReach(warehouse, c.transform.position)) continue;
                List<SupplyItem> items = c.Items();
                foreach (SupplyItem i in items)
                {
                    HeavyThing t = new HeavyThing(i.Body) { cart = c };
                    if (!t.Covered(items)) all.Add(t);
                }
            }
            PackingBelt belt = PackingBelt.Instance;
            if (belt != null) foreach (CtbBag b in belt.Waiting) if (belt.StandsStill(b)) all.Add(new HeavyThing(b.Body) { belt = belt });
            CargoRack rack = LoadingStation.Instance != null ? LoadingStation.Instance.BayRack : null;
            if (rack != null) foreach (Rigidbody b in rack.Bodies) all.Add(new HeavyThing(b) { rack = rack });
            HeavyThing broken = BrokenOne();
            if (broken != null) all.Add(broken);
            LookForLoose();
            foreach (Rigidbody b in loose) if (HeavyThing.IsLoose(b)) all.Add(new HeavyThing(b));
            all.RemoveAll(t => !CanReach(warehouse, t.Middle, t.cart != null ? 0.6f : 0.05f));          // a cart at the edge: its things slide under his hook
            return all;
        }

        // He didn't get it. Every time he waits longer before he tries that one again, so he never chases one for good.
        readonly Dictionary<Rigidbody, int> missed = new Dictionary<Rigidbody, int>();
        void NotYet(Rigidbody b)
        {
            if (b == null) return;
            int n;
            missed.TryGetValue(b, out n);
            missed[b] = ++n;
            later[b] = Time.time + (n < 3 ? 8f : 45f);
            if (missed.Count > 50) missed.Clear();
        }

        readonly List<Rigidbody> loose = new List<Rigidbody>();
        readonly Dictionary<Rigidbody, float> looseSince = new Dictionary<Rigidbody, float>();
        float nextLook;

        void LookForLoose()
        {
            if (Time.time < nextLook) return;
            nextLook = Time.time + 0.5f;
            loose.Clear();
            foreach (SupplyItem i in FindObjectsByType<SupplyItem>(FindObjectsSortMode.None)) if (i.Approved && !i.damaged && !i.Supply.NeedsCtb && HeavyThing.IsLoose(i.Body)) loose.Add(i.Body);
            if (PackingStation.Instance != null) foreach (CtbBag b in PackingStation.Instance.Bags) if (b != null && !b.IsOpen && HeavyThing.IsLoose(b.Body)) loose.Add(b.Body);
            foreach (Rigidbody b in new List<Rigidbody>(looseSince.Keys)) if (b == null || !loose.Contains(b)) looseSince.Remove(b);
            foreach (Rigidbody b in loose) if (!looseSince.ContainsKey(b)) looseSince[b] = Time.time;
        }

        HeavyThing job;
        float nextJob;
        bool rackFull, toldFull;

        // What he would take now, if there is a place for it on the rack. The heaviest first, so it stands low.
        bool FindJob()
        {
            job = null;
            foreach (Rigidbody b in new List<Rigidbody>(later.Keys)) if (b == null || later[b] < Time.time) later.Remove(b);
            PackingBelt belt = PackingBelt.Instance;
            if (belt != null)
                foreach (ICtbCarrier c in CtbRide.Carriers)
                    foreach (CtbBag b in CtbUpgrades.InOrder(belt.Waiting))
                    {
                        Vector3 at;
                        float turn;
                        if (!belt.StandsStill(b) || !CanLift(b) || !c.Takes(b, out at, out turn)) continue;
                        job = new HeavyThing(b.Body) { belt = belt };
                        carrier = c;
                        return true;
                    }
            if (SomebodyIsNear(belt)) return false;
            CargoRack rack = LoadingStation.Instance != null ? LoadingStation.Instance.BayRack : null;
            if (rack == null) { rackFull = false; toldFull = false; return false; }
            bool left = false;
            var things = Things();
            WaitOnTheRollers(belt);
            things.Sort((a, b) =>
            {
                if (a.ctb != null && b.ctb != null && a.belt != null && b.belt != null && a.ctb.Day == b.ctb.Day && a.ctb.Kind.adaptive != b.ctb.Kind.adaptive) return a.ctb.Kind.adaptive ? -1 : 1;
                return b.body.mass.CompareTo(a.body.mass);
            });
            var tried = new HashSet<string>();
            foreach (HeavyThing t in things)
            {
                if (t.robot != null || t.rack != null || later.ContainsKey(t.body) || !t.Free) continue;
                if (t.cart != null && station.InPlace(t.cart)) continue;        // Alpha still fills it. He empties it in his own bay
                float waited;
                if (t.belt != null && (CtbRide.SomebodyComes || !waits.TryGetValue(t.body, out waited) || Time.time - waited < (TooHeavy.Is(t.body) ? 3f : ForDelta) || PlayerAway(t.Middle) < 2.2f)) continue;
                if (t.cart == null && t.belt == null && !TooHeavy.Is(t.body)) continue;            // people carry those
                float since;
                if (t.cart == null && t.belt == null && (!looseSince.TryGetValue(t.body, out since) || Time.time - since < LeaveAlone || PlayerAway(t.Middle) < 1.6f)) continue;
                left = true;
                if (t.supply != null && !tried.Add(t.supply.id)) continue;       // the same kind doesn't fit either
                int shelf;
                if (ShelfFor(rack, t, out shelf) != Fit.Yes) continue;
                job = t;
                break;
            }
            rackFull = left && job == null;
            if (rackFull && !toldFull) station.Tell(Name + "'s rack is full. Roll it out.", 5f);
            toldFull = rackFull;
            return job != null;
        }

        // Delta or Echo comes for a CTB that stands on the rollers, and is nearly there. Then he doesn't begin anything else.
        bool SomebodyIsNear(PackingBelt belt)
        {
            CtbBag next = belt != null ? CtbRide.OnTheRollers() : null;
            bool near = false;
            if (next != null) foreach (ICtbCarrier c in CtbRide.Carriers) near |= c.ComesForCtbs && Flat(c.Body.transform.position - next.transform.position) < WaitsNear;
            if (!near) { nearSince = Time.time; return false; }
            return Time.time - nearSince < WaitsFor;
        }
        float nearSince;

        // Since when does each of them stand on the green rollers?
        readonly Dictionary<Rigidbody, float> waits = new Dictionary<Rigidbody, float>();

        void WaitOnTheRollers(PackingBelt belt)
        {
            List<CtbBag> all = belt != null ? belt.Waiting : new List<CtbBag>();
            foreach (Rigidbody b in new List<Rigidbody>(waits.Keys)) if (b == null || !all.Exists(x => x.Body == b)) waits.Remove(b);
            foreach (CtbBag b in all) if (!waits.ContainsKey(b.Body)) waits[b.Body] = Time.time;
        }

        static float PlayerAway(Vector3 at)
        {
            Camera cam = Camera.main;
            return cam != null ? Flat(cam.transform.position - at) : 100f;
        }
    }
}
