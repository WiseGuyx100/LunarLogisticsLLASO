using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Robots;
using LLASO.Saving;
using TMPro;
using UnityEngine;

namespace LLASO.Storage
{
    // Bob, the crane under the warehouse roof. He lifts whole sorted carts to the tops of the red racks, and brings them back.
    //
    // The player drives him first, from his control post (BobDriving). After three carts in the storage he does it alone:
    //   - a cart with nothing that packing needs now goes up, so it isn't in the way
    //   - as soon as packing needs something from it, or has nothing left to do, it comes down again next to the benches
    // He uses the racks the way the player did. Nobody has to use the storage: Delta takes every cart that Bob doesn't want.
    [DefaultExecutionOrder(210)]            // after Delta and Hotel
    public partial class BobCrane : MonoBehaviour, ITalkingRobot, IRemoteRobot
    {
        public const int Version = 1;
        public const string Name = "Bob";
        public static BobCrane Instance { get; private set; }

        // ---- the numbers to play with ----
        const int GoodOnesInARow = 3;
        const float Fast = 3.2f, Lifting = 2.2f, Lowering = 1.6f, Push = 3f;    // metres a second, and how quickly he gets there
        const float Hang = 1.21f;                               // from the floor of a cart to his fingertips
        const float FlyUnder = 5.05f;                           // metres under a hanging cart: over the STORE sign and the racks
        const float LongArm = 3.3f, ShortArm = 2.75f;           // how far he reaches out, high up and near the floor
        const float Quiet = 15f;                                // seconds without anything new in a cart, then it goes
        const float NothingToPack = 20f;                        // seconds without work at the benches, then he brings something
        const float GoHomeAfter = 25f;
        const float BenchReach = 6.8f, GoodBenchReach = 5.9f;   // metres. Hotel takes supplies from carts this close

        CartStation station;
        StorageStation store;
        BobRig rig;
        StoreLook.Slings slings;
        StoreLook.Mark mark;
        RobotSign sign;
        Transform warehouse, post;
        float floor;
        readonly List<Vector3> benches = new List<Vector3>();
        CharacterController[] people = new CharacterController[0];

        [SerializeField] RobotLesson lesson = new RobotLesson { robot = Name, job = "Store the sorted carts", need = GoodOnesInARow };
        [SerializeField] StoreHabits habits = new StoreHabits();

        // the machine
        Vector3 tip, speed;
        float side, sideGoal, arm, hand, handGoal, closed, closedGoal, ropes;
        SupplyCart hoisted;
        float hoistedTurn;                                      // of the cart, seen from the hand
        Vector3 cameFrom;                                       // where he got it
        Quaternion cameFromTurn = Quaternion.identity;
        CartPlace cameFromPlace;
        bool homing, waitsForPerson;

        bool onBreak;
        string doing = "";
        float idle, benchesEmpty, gladUntil;
        SupplyCart lastGood;
        readonly Dictionary<SupplyCart, float> later = new Dictionary<SupplyCart, float>();         // not before this time

        public RobotLesson Lesson { get { return lesson; } }
        public StoreHabits Habits { get { return habits; } }
        public BobRig Rig { get { return rig; } }
        public SupplyCart Hoisted { get { return hoisted; } }
        public string Doing { get { return doing; } }
        public bool Works { get { return lesson.known && !onBreak && !driven; } }
        public Vector3 Hook { get { return tip; } }

        // Which carts went where. Bob copies it.
        [System.Serializable]
        public class StoreHabits
        {
            [System.Serializable] public class Choice { public string cart, place; }
            public List<Choice> choices = new List<Choice>();
            public void Stored(string cart, string place) { choices.RemoveAll(c => c.cart == cart); choices.Add(new Choice { cart = cart, place = place }); }
            public string PlaceOf(string cart) { Choice c = choices.Find(x => x.cart == cart); return c != null ? c.place : ""; }
        }

        // ---------------------------------------------------------------- saved games (LLASO_Save)

        [System.Serializable] class Memory { public RobotLesson lesson; public StoreHabits habits; public bool onBreak; }
        public string Save() { return JsonUtility.ToJson(new Memory { lesson = lesson, habits = habits, onBreak = onBreak }); }

        // With an empty text he forgets everything.
        public void Load(string text)
        {
            Memory m = string.IsNullOrEmpty(text) ? new Memory { lesson = new RobotLesson { robot = Name, job = lesson.job }, habits = new StoreHabits() } : JsonUtility.FromJson<Memory>(text);
            if (m == null || m.lesson == null || m.habits == null) return;
            lesson = m.lesson;
            lesson.need = GoodOnesInARow;
            if (!lesson.known) lesson.inARow = Mathf.Clamp(lesson.inARow, 0, lesson.need - 1);
            habits = m.habits;
            onBreak = m.onBreak;
            StartFresh();
        }

        // The carts are about to be replaced.
        public void StartFresh()
        {
            StopAllCoroutines();
            hoisted = lastGood = null;
            cameFromPlace = null;
            if (station != null) station.CraneWants = null;
            later.Clear();
            closedGoal = closed = ropes = idle = benchesEmpty = gladUntil = 0f;
            doing = "";
            speed = Vector3.zero;
            busy = waitsForPerson = byPlayer = false;
            if (rig != null && isActiveAndEnabled) StartCoroutine(Life());
        }

        // A cart that hangs in the air is saved where he got it.
        public void WriteCart(SupplyCart c, CartState state)
        {
            if (c != hoisted) return;
            if (cameFromPlace != null) state.stored = cameFromPlace.id;
            state.at = cameFrom;
            state.turn = cameFromTurn;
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
            c.sign = new RobotSign(post, Name, StoreLook.SignHeight, GoodOnesInARow, plain, font, group.transform);
            c.tip = rig.RestAt;
            c.arm = c.RestArm;
            c.homing = true;
            Transform area = warehouse.Find("PackingArea");
            if (area != null) foreach (Transform t in area) if (t.name.StartsWith("PackingBench")) c.benches.Add(t.position);
            rig.Show(true);
            Instance = c;
            RobotTalk.All.Add(c);
        }

        void Start()
        {
            people = FindObjectsByType<CharacterController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            StartCoroutine(Life());
            Debug.Log("Bob: crane version " + Version + " is running. He learns after " + lesson.need + " carts in the storage.");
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
        float FlyHeight { get { return floor + FlyUnder + Hang; } }

        // ---------------------------------------------------------------- where he can go

        // Seen from the warehouse: z runs along the hall, x across it. Low signs hang in front of the cold store.
        static Vector3 Inside(Vector3 p)
        {
            p.z = Mathf.Clamp(p.z, -23f, -5.9f);
            p.x = Mathf.Clamp(p.x, p.z > -17.4f && p.z < -8f ? -3.5f : -5.4f, 6.95f);
            return p;
        }

        public static bool CanReach(Transform warehouse, Vector3 at)
        {
            Vector3 p = warehouse.InverseTransformPoint(at), q = Inside(p);
            return new Vector2(p.x - q.x, p.z - q.z).magnitude < 0.05f;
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
            float dt = Time.deltaTime;
            if (!RobotDriver.Halted)
            {
                closed = Mathf.MoveTowards(closed, closedGoal, dt * 2f);
                hand = Mathf.MoveTowards(hand, handGoal, dt * 90f);
                side = Mathf.MoveTowards(side, sideGoal, dt * 80f);
                float reach = homing ? RestArm : Mathf.Lerp(ShortArm, LongArm, Mathf.InverseLerp(floor + Hang, FlyHeight, tip.y));
                arm = Mathf.MoveTowards(arm, reach, dt * 1.2f);
                ropes = Mathf.MoveTowards(ropes, closedGoal, dt * 2.5f);
            }
            rig.Reach(tip, arm, side, hand, closed);
            if (driven) Look();
            else mark.Hide();
            if (hoisted != null) Carry();
            DrawSlings();
            sign.Show(Words(), lesson.inARow);
        }

        void Carry()
        {
            hoisted.transform.SetPositionAndRotation(tip + Vector3.down * Hang, Quaternion.Euler(0f, hand + hoistedTurn, 0f));
        }

        SupplyCart roped;
        readonly Vector3[] corners = new Vector3[4];

        void DrawSlings()
        {
            if (hoisted != null) roped = hoisted;
            if (roped == null || ropes <= 0.01f) { slings.Hide(); return; }
            Vector3 s = roped.Made.Outside * 0.5f;
            for (int i = 0; i < 4; i++) corners[i] = roped.transform.TransformPoint(new Vector3(((i & 1) * 2 - 1) * s.x, roped.Made.rim, ((i & 2) - 1) * s.z));
            slings.Show(rig.Tip + Vector3.up * 0.06f, roped.transform.rotation, corners, ropes);
        }

        // Straight there. He speeds up and slows down, and stands still while the robots are halted.
        IEnumerator Go(Vector3 to, float fastest)
        {
            while (true)
            {
                Vector3 way = to - tip;
                float dt = Time.deltaTime, far = way.magnitude;
                if (far < 0.004f) break;
                if (RobotDriver.Halted) { speed = Vector3.zero; yield return null; continue; }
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

        // Down, but never onto somebody. False when it isn't free there any more.
        IEnumerator Down(Vector3 at, System.Func<bool> stillGood)
        {
            went = false;
            at.y += Hang;
            Vector3 above = at;
            above.y = Mathf.Max(at.y, floor + 2.6f + Hang);                     // from here on people could be hit
            if (above.y < tip.y) yield return Go(above, Lowering);
            float waited = 0f;
            while (at.y < floor + 2.6f && SomebodyAt(at))
            {
                waitsForPerson = true;
                waited += Time.deltaTime;
                if (!stillGood() || waited > 25f) { waitsForPerson = false; yield break; }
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
                if (p != null && p.gameObject.activeInHierarchy && Flat(p.transform.position - at) < 1.15f + p.radius * p.transform.lossyScale.x && Mathf.Abs(p.transform.position.y - floor) < 2.5f) return true;
            return false;
        }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

        // ---------------------------------------------------------------- picking up and putting down

        bool busy;                              // between grabbing and letting go
        bool byPlayer;                          // the player pressed E for this one

        static bool Fits(SupplyCart c) { return c.Cargo != SupplyCart.Gear; }

        bool CanTake(SupplyCart c)
        {
            return c != null && c.Ready && c != station.Pushed && c != station.RobotHas;
        }

        IEnumerator Grab(SupplyCart c)
        {
            if (hoisted != null || !CanTake(c)) yield break;
            busy = true;
            station.CraneWants = c;
            Vector3 at = c.transform.position;
            float turn = c.transform.eulerAngles.y;
            handGoal = hand + Quarter(turn - hand);                             // his fingers line up with the cart, whichever way is closest
            yield return Over(at);
            yield return Down(at, () => CanTake(c) && Flat(c.transform.position - at) < 0.03f);
            if (went)
            {
                roped = c;
                closedGoal = 1f;
                yield return Wait(0.6f);
                cameFrom = c != null ? c.transform.position : at;
                cameFromPlace = c != null ? store.PlaceOf(c) : null;
                if (CanTake(c) && Flat(c.transform.position - at) < 0.03f && station.CraneTakes(c))
                {
                    cameFromTurn = c.transform.rotation;
                    hoistedTurn = Mathf.DeltaAngle(hand, turn);
                    if (cameFromPlace != null) cameFromPlace.cart = null;
                    hoisted = c;
                }
                else closedGoal = 0f;
            }
            station.CraneWants = null;
            yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            busy = false;
        }

        // From -45 to 45: what is left of an angle after whole quarter turns.
        static float Quarter(float a) { return Mathf.Repeat(a + 45f, 90f) - 45f; }

        // "place" is null for the floor.
        IEnumerator PutDown(Vector3 at, float turn, CartPlace place)
        {
            SupplyCart c = hoisted;
            if (c == null) yield break;
            busy = true;
            handGoal = hand + Mathf.DeltaAngle(hand + hoistedTurn, turn);
            yield return Over(at);
            yield return Down(at, () => c != null && (place != null ? place.cart == null : IsFree(at, turn)));
            if (went && hoisted == c)
            {
                c.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
                hoisted = null;
                if (place != null) place.cart = c;
                else station.CraneLeaves(c);
                bool wasStored = cameFromPlace != null;
                cameFromPlace = null;
                closedGoal = 0f;
                yield return Wait(0.5f);
                AIHelper.Report((byPlayer ? "Put" : Name + " put") + " the " + c.Name + " (" + CtbBag.Items(c.Count) + ") " + (place != null ? "on top of a red rack" : "down on the warehouse floor"));
                if (place != null) Stored(c, place, wasStored);
            }
            yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            busy = false;
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; ) { yield return null; if (!RobotDriver.Halted) t += Time.deltaTime; }
        }

        // Is there room for a cart on the floor?
        bool IsFree(Vector3 at, float turn)
        {
            Vector3 size = SupplyCart.Small.Outside;
            Quaternion way = Quaternion.Euler(0f, turn, 0f);
            Vector3 middle = at + way * new Vector3(0f, 0.58f, SupplyCart.HandleOut * 0.5f);
            foreach (Collider c in Physics.OverlapBox(middle, new Vector3(size.x * 0.5f + 0.04f, 0.45f, (size.z + SupplyCart.HandleOut) * 0.5f + 0.04f), way))
                if (!c.isTrigger && (hoisted == null || !c.transform.IsChildOf(hoisted.transform))) return false;
            return true;
        }

        // ---------------------------------------------------------------- learning

        // The player put a cart in the storage.
        void Stored(SupplyCart c, CartPlace place, bool wasStored)
        {
            if (!byPlayer) return;
            habits.Stored(KindOf(c), place.id);
            if (wasStored || c == lastGood || lesson.known) return;             // the same cart again doesn't count
            lastGood = c;
            gladUntil = Time.time + 4f;
            if (lesson.Good())
            {
                station.Tell(Name + " has learned to store carts! He brings them back when packing needs them.", 9f);
                AIHelper.Report("Taught the crane " + Name + " to store the sorted carts on the red racks.");
            }
            else AIHelper.Report("The crane " + Name + " learned from a stored cart (" + lesson.inARow + " of " + lesson.need + ")");
        }

        static string KindOf(SupplyCart c) { return SupplyCart.NameOf(c.Cargo); }

        string Words()
        {
            if (RobotDriver.Halted) return "HALTED";
            if (waitsForPerson) return "Step aside, please";
            if (Time.time < gladUntil) return "Got it!";
            if (driven) return "You drive";
            if (!lesson.known) return "Watching: " + lesson.inARow + " of " + lesson.need;
            if (doing != "") return doing;
            if (onBreak) return "On a break";
            int n = 0;
            foreach (CartPlace p in store.Places) if (p.cart != null) n++;
            return n == 0 ? "Ready" : n == 1 ? "1 cart stored" : n + " carts stored";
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
            while (true)
            {
                doing = "";
                if (driven) { yield return Drive(); continue; }
                if (!lesson.known || onBreak)
                {
                    if (hoisted == null) yield return GoHome();
                    else yield return Pause(0.25f);                              // it hangs there until somebody comes back
                    continue;
                }
                if (hoisted != null) { yield return Finish(); continue; }
                SupplyCart cart;
                CartPlace place;
                Vector3 at;
                float turn;
                if (ToBring(out cart, out at, out turn))
                {
                    idle = 0f;
                    doing = "Getting " + KindOf(cart);
                    yield return Grab(cart);
                    if (hoisted != cart) { later[cart] = Time.time + 10f; continue; }
                    doing = KindOf(cart) + " to packing";
                    if (!driven) yield return PutDown(at, turn, null);
                    benchesEmpty = 0f;
                    if (hoisted != null) yield return Pause(1f);
                }
                else if (ToStore(out cart, out place))
                {
                    idle = 0f;
                    doing = "Getting " + KindOf(cart);
                    yield return Grab(cart);
                    if (hoisted != cart) { later[cart] = Time.time + 10f; continue; }
                    doing = "Storing " + KindOf(cart);
                    if (!driven) yield return PutDown(place.at, place.turn.eulerAngles.y, place);
                }
                else
                {
                    idle += 0.5f;
                    if (idle > GoHomeAfter) yield return GoHome();
                    else yield return Pause(0.5f);
                }
            }
        }

        // Something still hangs from him: the player left, or the place was taken.
        IEnumerator Finish()
        {
            CartPlace p = PlaceFor(hoisted);
            if (p != null)
            {
                doing = "Storing " + KindOf(hoisted);
                yield return PutDown(p.at, p.turn.eulerAngles.y, p);
                yield break;
            }
            Vector3 at;
            float turn;
            doing = "No room for this cart";
            if (ByTheBenches(out at, out turn)) yield return PutDown(at, turn, null);
            else if (IsFree(cameFrom, cameFromTurn.eulerAngles.y)) yield return PutDown(cameFrom, cameFromTurn.eulerAngles.y, null);
            yield return Pause(2f);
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
            while (!driven && (Mathf.Abs(arm - RestArm) > 0.01f || Mathf.Abs(side) > 0.5f)) yield return null;
            if (!driven) yield return Go(home, Lowering);
            hand = handGoal = 0f;
        }

        IEnumerator Pause(float seconds) { for (float t = 0f; t < seconds && !driven; t += Time.deltaTime) yield return null; }

        // ---------------------------------------------------------------- what goes up, and what comes down

        PackingStation Packing_ { get { return PackingStation.Instance != null && PackingStation.Instance.Ready && PackingStation.Instance.KnowsDays ? PackingStation.Instance : null; } }

        bool NearBenches(Vector3 at)
        {
            foreach (Vector3 b in benches) if (Flat(at - b) < BenchReach + 0.4f) return true;
            return false;
        }

        // How many of each supply packing is waiting for now: for the first day that isn't done, and for every open CTB.
        // What stands by the benches already, or is on its way there, isn't missed.
        readonly Dictionary<string, int> missed = new Dictionary<string, int>();
        readonly HashSet<int> days = new HashSet<int>();
        float countAgain;

        void CountMissed()
        {
            if (Time.time < countAgain) return;
            countAgain = Time.time + 0.5f;
            missed.Clear();
            days.Clear();
            PackingStation packing = Packing_;
            if (packing == null) return;
            foreach (int d in MissionDays.InOrder) if (packing.ToPack(d) > 0) { days.Add(d); break; }
            foreach (CtbBag b in packing.Bags) if (b != null && b.IsOpen) days.Add(b.Day);
            foreach (SupplyCart c in station.Carts)
                if (c == station.RobotHas || c == station.Pushed || NearBenches(c.transform.position))
                    foreach (SupplyItem i in c.Items()) { int n; missed.TryGetValue(i.id, out n); missed[i.id] = n - 1; }
        }

        int Missed(SupplyItem i)
        {
            PackingStation packing = Packing_;
            if (packing == null || !i.Approved || i.damaged) return 0;
            int n;
            missed.TryGetValue(i.id, out n);
            foreach (int d in days) n += packing.ToPack(i.Supply, d);
            return n;
        }

        int Useful(SupplyCart c)
        {
            CountMissed();
            int n = 0;
            foreach (SupplyItem i in c.Items()) if (Missed(i) > 0) n++;
            return n;
        }

        // Delta asks this: does this cart go to the storage?
        public bool Keeps(SupplyCart c) { return Works && c != hoisted && ForStorage(c) && PlaceFor(c) != null; }

        bool ForStorage(SupplyCart c)
        {
            if (c == null || c.Count == 0 || !Fits(c) || Packing_ == null || !CanReach(warehouse, c.transform.position) || NearBenches(c.transform.position)) return false;
            return Useful(c) == 0;
        }

        // The place where the player puts this kind, or one in the same rack, or the first free one.
        CartPlace PlaceFor(SupplyCart c)
        {
            string like = habits.PlaceOf(KindOf(c));
            CartPlace best = null;
            float least = 0f;
            foreach (CartPlace p in store.Places)
            {
                if (p.cart != null) continue;
                float far = p.id == like ? 0f : (like != "" && p.id.Split(' ')[0] == like.Split(' ')[0] ? 1f : 100f) + Flat(p.at - c.transform.position) * 0.1f;
                if (best != null && far >= least) continue;
                best = p;
                least = far;
            }
            return best;
        }

        bool ToStore(out SupplyCart cart, out CartPlace place)
        {
            cart = null;
            place = null;
            if (later.Count > 0) foreach (SupplyCart c in new List<SupplyCart>(later.Keys)) if (c == null || later[c] < Time.time) later.Remove(c);
            bool quiet = Time.time - station.LastDrop > Quiet;
            float most = -1f;
            foreach (SupplyCart c in station.Carts)
            {
                if (!CanTake(c) || later.ContainsKey(c) || (CartRobot.Instance != null && CartRobot.Instance.Target == c) || !ForStorage(c)) continue;
                float score = c.Filled;
                if (station.InPlace(c))
                {
                    if (station.IsFull(c)) score += 2f;                         // Alpha is waiting
                    else if (station.Expects(c) || !quiet) continue;
                }
                else if (PlayerAway(c.transform.position) < 4f) continue;       // the player is busy with it
                if (score <= most) continue;
                CartPlace p = PlaceFor(c);
                if (p == null) continue;
                cart = c;
                place = p;
                most = score;
            }
            return cart != null;
        }

        static float PlayerAway(Vector3 at)
        {
            Camera cam = Camera.main;
            return cam != null ? Flat(cam.transform.position - at) : 100f;
        }

        // Something in the storage that packing waits for. Or, when there is nothing to pack at all, what comes next.
        bool ToBring(out SupplyCart cart, out Vector3 at, out float turn)
        {
            cart = null;
            at = Vector3.zero;
            turn = 0f;
            bool work = false;
            foreach (SupplyCart c in station.Carts) if (c.Count > 0 && Fits(c) && (NearBenches(c.transform.position) || c == station.RobotHas || c == station.Pushed)) work = true;
            benchesEmpty = work ? 0f : benchesEmpty + 0.5f;
            int most = 0;
            foreach (CartPlace p in store.Places)
            {
                if (p.cart == null || later.ContainsKey(p.cart)) continue;
                int n = Useful(p.cart) * 100;
                if (n == 0 && benchesEmpty > NothingToPack) n = NextDay(p.cart);
                if (n <= most) continue;
                most = n;
                cart = p.cart;
            }
            return cart != null && ByTheBenches(out at, out turn);
        }

        // The first day, from day 14 down, that still needs something from this cart. 0 when none does.
        int NextDay(SupplyCart c)
        {
            PackingStation packing = Packing_;
            if (packing != null)
                foreach (int d in MissionDays.InOrder)
                    foreach (SupplyItem i in c.Items()) if (packing.ToPack(i.Supply, d) > 0) return d;
            return 0;
        }

        // A free place on the floor that he reaches, as close to the packing benches as possible.
        bool ByTheBenches(out Vector3 at, out float turn)
        {
            at = Vector3.zero;
            turn = 0f;
            float best = float.PositiveInfinity;
            for (float x = -5.4f; x <= -1f; x += 0.4f)
                for (float z = -8f; z <= -5.9f; z += 0.35f)
                {
                    Vector3 p = warehouse.TransformPoint(new Vector3(x, 0f, z));
                    float near = float.PositiveInfinity;
                    foreach (Vector3 b in benches) near = Mathf.Min(near, Flat(p - b));
                    if (near > BenchReach) continue;
                    float score = Mathf.Max(near, GoodBenchReach - 0.5f);
                    if (score >= best) continue;
                    float t = warehouse.eulerAngles.y + 90f;                    // the handle to the hall, where there is room to push it
                    if (!IsFree(p, t)) continue;
                    if (PackRobot.Instance != null && PackRobot.Instance.NeedsFree(new Pose2(p.x, p.z, t), SupplyCart.Small.Outside)) continue;
                    if (Crowded(p)) continue;
                    best = score;
                    at = p;
                    turn = t;
                }
            return !float.IsPositiveInfinity(best);
        }

        // Carts need some air, so Delta and Hotel can get in between.
        bool Crowded(Vector3 at)
        {
            foreach (SupplyCart c in station.Carts) if (Flat(c.transform.position - at) < 1.35f) return true;
            return false;
        }
    }
}
