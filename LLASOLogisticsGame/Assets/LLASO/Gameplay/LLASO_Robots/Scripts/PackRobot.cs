using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    // Hotel learns to pack CTBs. It counts every CTB that the player packs and sends through the inspection, and after three of
    // them it does the job alone: it takes the supplies out of the carts in the packing area, gets the smallest CTB that holds
    // them, packs it on a free bench and pushes it onto the belt.
    //
    // CartStation adds this when the game starts, so there is nothing to set up in the scene. HotelBotRemoteControl stays as it is.
    // While somebody steers Hotel from the computer, this script keeps its hands off.
    [DefaultExecutionOrder(210)]
    public partial class PackRobot : MonoBehaviour, ITalkingRobot
    {
        public const int Version = 8;
        public const string Name = "Hotel";
        public static PackRobot Instance { get; private set; }

        // ---- the numbers to play with ----
        const int GoodOnes = 3;
        const float Speed = 2.2f, SpeedLoaded = 1.5f;
        const float CartReach = 7f;                             // metres from a bench: a cart that stands there is there to be packed
        const float WaitForMore = 25f;                          // seconds without a new supply: then it packs what is there
        const float WaitLonger = 75f;                           // the same when more for that CTB is already in the building
        const float Margin = 0.05f, CartGap = 0.2f, BenchGap = 0.14f;
        const float WayIn = 6.5f;                               // metres of free way from the benches to the open floor

        CartStation station;
        PackingStation packing;
        PackingBelt belt;
        TMP_FontAsset font;
        HotelBotRemoteControl bot;
        CharacterController body;
        RobotDriver driver;
        RobotSign sign;
        RobotArms arms;
        Transform warehouse;
        float front = 0.9f, wide = 1.46f, length = 1.82f, high = 2.82f, deck = 1.67f, deckBack = 0.09f;
        Pose2 home, watch;
        bool hasWatch, listens;

        [SerializeField] RobotLesson lesson = NewLesson();

        CtbBag bag;                                             // the one it is packing
        bool onBreak, steered;
        string doing = "", noWay = "";
        float gladUntil, noWayUntil, restAgain;

        public RobotLesson Lesson { get { return lesson; } }
        public RobotDriver Driver { get { return driver; } }
        public string Doing { get { return doing; } }
        public CtbBag Bag { get { return bag; } }
        public bool Works { get { return lesson.known && !onBreak && bot != null && !Off; } }
        public Breakable Health { get; private set; }           // it breaks down now and then (Breakdowns)
        public RobotPower Power { get; private set; }           // its battery
        bool errand;                                            // it goes to charge, or to a station in the hangar
        bool Off { get { return bot.IsControlled || (Health != null && (Health.Broken || Health.Lifted)); } }       // it can't work now

        static RobotLesson NewLesson() { return new RobotLesson { robot = Name, job = "Pack CTBs", need = GoodOnes }; }

        // For saved games (LLASO_Save). Load with an empty text makes it forget everything.
        [System.Serializable] class Memory { public RobotLesson lesson; public bool picksSizes; }
        // It packs everything in Adaptive CTBs once those are researched, unless the player says no on the CTB screen.
        public bool PicksSizes { get; set; }
        bool Adaptive { get { return CtbUpgrades.Adaptive && !PicksSizes; } }
        public string Save() { return JsonUtility.ToJson(new Memory { lesson = lesson, picksSizes = PicksSizes }); }
        public void Load(string text)
        {
            Memory m = string.IsNullOrEmpty(text) ? new Memory { lesson = NewLesson() } : JsonUtility.FromJson<Memory>(text);
            if (m == null || m.lesson == null) return;
            lesson = m.lesson;
            PicksSizes = m.picksSizes;
            lesson.need = GoodOnes;
            if (!lesson.known) lesson.inARow = Mathf.Clamp(lesson.inARow, 0, GoodOnes - 1);
            StartFresh();
        }

        // The carts and the CTBs are about to be replaced.
        public void StartFresh()
        {
            bag = null;
            finds = null;
            seen.Clear();
            left.Clear();
            notNow.Clear();
            lies.Clear();
            flying.Clear();
            later.Clear();
            pushing = null;
            reaching = null;
            doing = "";
            noWayUntil = gladUntil = restAgain = 0f;
            lastCount = -1;
            if (driver == null) return;
            StopAllCoroutines();
            LetGo();
            driver.Reset();
            StartCoroutine(Life());
        }

        // ---------------------------------------------------------------- setting up

        public static void StartUp(CartStation station, TMP_FontAsset font)
        {
            if (station.GetComponent<PackRobot>() != null) return;
            PackRobot r = station.gameObject.AddComponent<PackRobot>();
            r.station = station;
            r.font = font;
        }

        void Start()
        {
            bot = FindFirstObjectByType<HotelBotRemoteControl>();
            body = bot != null ? bot.GetComponent<CharacterController>() : null;
            GameObject w = DeliveryManager.Instance != null ? GameObject.Find(DeliveryManager.Instance.warehouseName) : null;
            if (body == null || w == null)
            {
                Debug.LogWarning("Hotel: no robot with HotelBotRemoteControl was found, so nobody learns to pack CTBs.");
                return;
            }
            warehouse = w.transform;
            MeasureRobot();
            arms = new RobotArms(bot.transform);
            Power = RobotPower.Add(bot, Name, gameObject, () => bag != null || finds != null);
            Power.keep = s => s.onBreak = onBreak;
            Power.back = s => onBreak = s.onBreak;
            home = Power.Station;

            Bounds around = new Bounds(bot.transform.position, Vector3.zero);
            Transform area = warehouse.Find("PackingArea");
            if (area != null) foreach (Transform t in area) around.Encapsulate(t.position);
            foreach (SupplyCart c in station.Carts) around.Encapsulate(c.transform.position);
            around.Encapsulate(home.At(around.center.y));
            around.Expand(new Vector3(20f, 0f, 20f));
            RobotPower.AddPlaces(ref around);
            if (CartRobot.Instance != null)                     // Delta's floor plan has the way out of the hangar
            {
                RobotMap m = CartRobot.Instance.Driver.Map;
                around.Encapsulate(new Vector3(m.left, around.center.y, m.bottom));
                around.Encapsulate(new Vector3(m.left + m.wide * RobotMap.Cell, around.center.y, m.bottom + m.deep * RobotMap.Cell));
            }
            else around.Expand(new Vector3(30f, 0f, 10f));
            driver = new RobotDriver(bot.transform, body, new RobotMap(around, warehouse.position.y, high), new Shape(Margin, Itself())) { others = CartBlocks };
            Power.Driver = driver;

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign = new RobotSign(bot.transform, Name, high + 0.4f, GoodOnes, cube.GetComponent<MeshRenderer>().sharedMaterial, font, transform, true);
            cube.SetActive(false);
            Destroy(cube);
            Instance = this;
            RobotTalk.All.Add(this);
            Health = Breakdowns.Add(new Breakable(Name, bot, body, driver, new Vector3(0f, high * 0.5f, front - length * 0.5f), new Vector3(wide, high, length), () => Works));
            StartCoroutine(Life());
            Debug.Log("Hotel: packing lessons version " + Version + " are running. It learns after watching " + GoodOnes + " CTBs.");
        }

        // LLASO > Transform to Play Mode: the sign above Hotel.
        public static void ShowInScene(PlayLook show, TMP_FontAsset font)
        {
            HotelBotRemoteControl hotel = FindFirstObjectByType<HotelBotRemoteControl>();
            if (hotel == null) return;
            PackRobot r = show.Group(Name).gameObject.AddComponent<PackRobot>();        // only to measure the robot
            r.bot = hotel;
            r.MeasureRobot();
            RobotSign.ShowInScene(show, r.transform, hotel.transform, Name, r.high + 0.4f, GoodOnes, font, null, true);
            PlayLook.Discard(r);
        }

        // From the model itself, so it stays right when the robot gets another size. The arms fold away over its own body.
        void MeasureRobot()
        {
            Vector3 low = Vector3.one * 1000f, top = -low;
            float up = 0f, hull = 0f, neck = -10f;
            foreach (MeshFilter f in bot.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                bool arm = false, turret = f.name == "Turret" || (f.transform.parent != null && f.transform.parent.name == "Turret" && !f.name.StartsWith("Arm"));
                for (Transform t = f.transform; t != null && t != bot.transform; t = t.parent) if (t.name == "Turret") arm = true;
                Bounds b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    p = Vector3.Scale(bot.transform.InverseTransformPoint(p), bot.transform.lossyScale);
                    up = Mathf.Max(up, p.y);
                    if (turret) neck = Mathf.Max(neck, p.z);
                    if (arm) continue;
                    hull = Mathf.Max(hull, p.y);
                    low = Vector3.Min(low, p);
                    top = Vector3.Max(top, p);
                }
            }
            if (top.x - low.x < 0.3f || top.x - low.x > 4f) return;     // no model, keep the known size
            wide = 2f * Mathf.Max(top.x, -low.x);
            length = top.z - low.z;
            front = top.z;
            high = Mathf.Clamp(up, 1.5f, 3.4f);
            deck = hull;
            deckBack = neck > -front && neck < front - 0.3f ? neck : 0.09f;
        }

        void OnDestroy()
        {
            if (belt != null && listens) belt.Approved -= Watched;
            if (sign != null) sign.Remove();
            RobotTalk.All.Remove(this);
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- shapes

        Block Itself() { return new Block(new Pose2(0f, front - length * 0.5f, 0f), wide, length); }

        List<Block> CartBlocks()
        {
            var all = new List<Block>(RackRobot.PutsDown);
            foreach (SupplyCart c in station.Carts) if (!station.RobotHolds(c) || c == station.RobotHas) all.Add(BlockOf(c));
            return all;
        }

        static Block BlockOf(SupplyCart c)
        {
            return new Block(Pose2.Of(c.transform).Moved(0f, SupplyCart.HandleOut * 0.5f), c.Made.Outside.x, c.Made.Outside.z + SupplyCart.HandleOut);
        }

        // Right in front of a bench, looking at the bag. When a cart is in the way: a bit aside, or a bit farther off.
        Pose2 AtBench(int i, float aside = 0f, float farther = 0f)
        {
            Transform b = packing.BenchAt(i);
            Vector3 way = Quaternion.Euler(0f, aside, 0f) * b.forward;
            float corner = Mathf.Abs(Mathf.Sin(aside * Mathf.Deg2Rad)) * wide * 0.5f;       // turned, a corner of it is nearest to the bench
            Vector3 at = b.TransformPoint(new Vector3(packing.onBench.x, 0f, 0.36f)) + way * (BenchGap + front + corner + farther);
            return Pose2.Of(at, -way);
        }

        // Where it can stand to work, and how far back from there it stops first when it has no room to turn right there.
        struct Stand { public Pose2 at; public float back; public Pose2 First { get { return at.Moved(0f, -back); } } }

        Shape tight;

        // Ask after driver.Look.
        void AddIfFree(List<Stand> all, Pose2 p, float apart)
        {
            if (tight == null) tight = new Shape(0f, Itself());
            if (!tight.FitsWalls(driver.Map, p)) return;
            foreach (float back in new[] { 0f, 0.15f, 0.3f, 0.45f })
            {
                Stand s = new Stand { at = p, back = back };
                if (!driver.Alone.Fits(driver.Map, s.First)) continue;
                if (!all.Exists(o => o.at.Distance(p) < apart)) all.Add(s);
                return;
            }
        }

        // The places where it can work at this bench now, the best ones first.
        IEnumerator FindPlacesAt(int bench, List<Stand> all)
        {
            all.Clear();
            yield return driver.Look();
            foreach (float farther in new[] { 0f, 0.3f, 0.6f })
                foreach (float aside in new[] { 0f, 20f, -20f, 40f, -40f, 60f, -60f })
                {
                    Pose2 p = AtBench(bench, aside, farther);
                    if (!HitsCart(p, null)) AddIfFree(all, p, 0.35f);
                }
        }

        // The places around a cart, looking at it.
        IEnumerator FindPlacesAt(SupplyCart c, List<Stand> all)
        {
            all.Clear();
            yield return driver.Look();
            if (c == null) yield break;
            Block cart = BlockOf(c);
            for (int i = 0; i < 16; i++)
            {
                Pose2 p = new Pose2(cart.at.x, cart.at.z, cart.at.turn + 90f + i * 22.5f);
                float d = front + Mathf.Min(cart.halfWide, cart.halfLong);
                while (Block.Touch(BodyAt(p.Moved(0f, -d)), cart, CartGap)) d += 0.05f;
                p = p.Moved(0f, -d);
                if (!HitsCart(p, c)) AddIfFree(all, p, 0.6f);
            }
            Pose2 me = driver.At;
            all.Sort((a, b) => a.at.Distance(me).CompareTo(b.at.Distance(me)));
        }

        Block BodyAt(Pose2 p) { return new Block(p.Moved(0f, front - length * 0.5f), wide, length); }

        bool HitsCart(Pose2 p, SupplyCart except)
        {
            Block me = BodyAt(p);
            foreach (SupplyCart c in station.Carts) if (c != except && (!station.RobotHolds(c) || c == station.RobotHas) && Block.Touch(me, BlockOf(c), 0.06f)) return true;
            return false;
        }

        // Is there a way to one of these? The answer is in "found".
        IEnumerator AnyWay(List<Stand> places)
        {
            found = false;
            for (int k = 0; k < places.Count && k < 4 && !found; k++)
            {
                yield return driver.Check(driver.Alone, driver.At, places[k].First);
                if (Off) yield break;
                found = driver.Result == Trip.Arrived;
            }
        }

        // Drives to the first of these that it can get to. The answer is in "found".
        IEnumerator DriveToOne(List<Stand> places)
        {
            found = false;
            for (int k = 0; k < places.Count && k < 4; k++)
            {
                yield return driver.GoTo(places[k].First);
                if (driver.Result == Trip.Stopped) yield break;
                if (driver.Result != Trip.Arrived) continue;
                found = true;
                stands = places[k];
                yield break;
            }
        }

        bool found;
        Stand stands;

        // Delta asks this before it parks a cart: does Hotel need that place to get to the benches?
        public bool NeedsFree(Pose2 cart, Vector3 size)
        {
            if (!Works || packing == null || !packing.Ready || belt == null) return false;
            float r = Mathf.Max(size.x, size.z) * 0.5f;
            int near = 0;                                       // the bench closest to the way in, past the inspection machine
            for (int i = 0; i < packing.Benches; i++)
            {
                if (belt.At(packing.BenchAt(i).position) > belt.At(packing.BenchAt(near).position)) near = i;
                Pose2 p = AtBench(i).Moved(0f, front - length * 0.5f - 0.45f);
                if (new Block(p, wide + 0.3f, length + 0.9f).Away(cart.x, cart.z) < r) return true;
            }
            Vector3 mid = AtBench(near).Moved(0f, -1.05f).At(0f) + belt.Along * (WayIn * 0.5f);
            return new Block(Pose2.Of(mid, belt.Along), wide + 0.3f, WayIn).Away(cart.x, cart.z) < Mathf.Min(size.x, size.z) * 0.5f;
        }

        // ---------------------------------------------------------------- watching the player

        void Watched(CtbBag b)
        {
            if (b.ByRobot) return;
            if (lesson.known) return;
            bool wise = SupplyItem.AnyWise(b);
            if (lesson.Good(wise))
            {
                station.Tell(RobotLesson.By(wise) + Name + " can pack CTBs now!", 5f);
                AIHelper.Report("Taught the robot " + Name + " to pack CTBs.");
            }
            else
            {
                gladUntil = Time.time + 3f;
                station.Tell("Approved! " + Name + ": " + lesson.inARow + " of " + lesson.need + ".", 4f);
                AIHelper.Report("The robot " + Name + " watched a CTB being packed (" + lesson.inARow + " of " + lesson.need + ")");
            }
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (driver == null) return;
            steered = bot.IsControlled;
            body.stepOffset = steered ? 0.05f : 0.2f;               // by itself it may roll over a door sill
            sign.Hide(steered);
            RobotTalk.Remind(this, Name, onBreak);
            if (!steered) sign.Show(Words(), lesson.inARow, Power);
            driver.pace = Power.Pace(bag != null && bag.Carried().Count > 0);
            arms.pace = Power.Pace(true);
        }

        void LateUpdate()
        {
            if (driver == null) return;
            if (!RobotDriver.Halted) MoveHands(Step);
            LookAround();
            CarryAlong();
            CarryFind();
        }

        string Words()
        {
            if (Health != null && Health.Broken) return Health.Words;
            if (RobotDriver.Halted) return "HALTED";
            if (Time.time < gladUntil) return "I saw that!";
            if (!lesson.known) return doing == "" ? "Watching: " + lesson.inARow + " of " + lesson.need : doing;
            if (driver.WaitsForPerson) return "After you!";
            if (driver.WaitsForDoor) return "Opening the door";
            if (driver.GivesWayTo != null) return RobotPower.AfterYou(driver);
            if (driver.SomethingInTheWay) return "Something is in the way";
            if (onBreak && bag == null && !errand) return "On a break";
            return doing == "" ? "Ready" : doing;
        }

        public float Distance(Ray view, float reach)
        {
            if (driver == null || steered || Health.Broken) return float.PositiveInfinity;
            return RobotTalk.Distance(bot.transform, new Vector3(0f, high * 0.5f, front - length * 0.5f), new Vector3(wide, high, length), view, reach);
        }

        public bool Answers { get { return lesson.known; } }

        public string Prompt
        {
            get
            {
                if (!lesson.known) return Name + " is watching. Pack a CTB and put it on the belt.";
                return onBreak ? "Back to work, " + Name : bag != null ? "Take a break after this one, " + Name : "Take a break, " + Name;
            }
        }

        public void Use(bool wantsCart) { if (RobotTalk.Break(this, Name, onBreak)) onBreak = !onBreak; }

        // ---------------------------------------------------------------- what it holds

        class Flying { public Vector3 from; public Quaternion turn; public float t; public float time; }

        readonly Dictionary<SupplyItem, Flying> flying = new Dictionary<SupplyItem, Flying>();      // on its way from the cart into the stack
        SupplyItem dropping;                                    // on its way from the stack into the bag
        float dropped;                                          // 0 to 1
        Vector3? reaching;                                      // one hand goes there
        CtbBag pushing;                                         // the closed CTB it moves to the belt

        // The supplies lie on the front of its hull, in front of the arms, the way they will lie in the bag. So with a load it
        // needs no more room than without one.
        void Stack(out Vector3 middle, out Quaternion turn)
        {
            Vector3 s = bag.Kind.size;
            middle = bot.transform.position + bot.transform.rotation * new Vector3(0f, deck + 0.01f + s.y * 0.5f, Mathf.Max(front - 0.02f - s.z * 0.5f, deckBack + 0.01f + s.z * 0.5f));
            turn = bot.transform.rotation * Quaternion.Euler(0f, 180f, 0f);         // face to face with the bag
        }

        void CarryAlong()
        {
            if (bag == null || !bag.IsOpen) return;
            List<SupplyItem> held = bag.Carried();
            if (held.Count == 0) return;
            Vector3 middle;
            Quaternion turn;
            Stack(out middle, out turn);
            foreach (SupplyItem i in held)
            {
                Vector3 place;
                Quaternion lies;
                bag.PlaceOf(i, out place, out lies);
                Vector3 at = middle + turn * place;
                Quaternion q = turn * lies;
                Flying f;
                if (i == dropping)
                {
                    Vector3 to = bag.transform.TransformPoint(place), over = to;
                    over.y = Mathf.Max(at.y, to.y);
                    float k = dropped;
                    at = k < 0.4f ? Vector3.Lerp(at, over, Mathf.SmoothStep(0f, 1f, k / 0.4f)) : Vector3.Lerp(over, to, Mathf.SmoothStep(0f, 1f, (k - 0.4f) / 0.6f));
                    q = Quaternion.Slerp(q, bag.transform.rotation * lies, k);
                }
                else if (flying.TryGetValue(i, out f))
                {
                    if (!RobotDriver.Halted) f.t += Step / f.time;
                    float k = Mathf.SmoothStep(0f, 1f, f.t);
                    at = Vector3.Lerp(f.from, at, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.12f);
                    q = Quaternion.Slerp(f.turn, q, k);
                    if (f.t >= 1f) flying.Remove(i);
                }
                i.transform.SetPositionAndRotation(at, q);
            }
        }

        void MoveHands(float dt)
        {
            Vector3 sideways = bot.transform.right, ahead = bot.transform.forward;
            if (pushing != null)                                // flat against the box
            {
                Vector3 s = pushing.Kind.size, near = pushing.transform.position - ahead * (s.z * 0.5f);
                arms.Reach(near - sideways * (s.x * 0.3f), near + sideways * (s.x * 0.3f));
            }
            else if (bag != null && bag.IsOpen && (reaching != null || bag.Carried().Count > 0))
            {
                Vector3 middle, half = bag.Kind.size * 0.5f;
                Quaternion turn;
                Stack(out middle, out turn);
                Vector3 l = middle - sideways * (half.x + 0.02f) - Vector3.up * (half.y * 0.6f), r = middle + sideways * (half.x + 0.02f) - Vector3.up * (half.y * 0.6f);
                if (reaching != null) { if (arms.IsRight(reaching.Value)) r = reaching.Value; else l = reaching.Value; }
                arms.Reach(l, r);
            }
            else if (finds != null) arms.Reach(finds.position - sideways * 0.25f, finds.position + sideways * 0.25f);
            else arms.Reach(null, null);
            arms.Move(dt);
        }

        // Somebody steers it now, or it can't go on. What it holds goes into the bag, and the bag is the player's.
        void HandOver()
        {
            if (bag != null)
            {
                bag.ReleaseAll();
                bag.ByRobot = false;
                left.Add(bag);                                  // it comes back to it when the player doesn't
                if (bag.IsOpen && bag.Count == 0) packing.PutAway(bag);
                else if (!bag.IsOpen && !belt.Has(bag)) bag.Body.isKinematic = false;
            }
            Finished();
        }

        void Finished()
        {
            bag = null;
            pushing = null;
            reaching = null;
            dropping = null;
            flying.Clear();
        }

        // ---------------------------------------------------------------- its day

        IEnumerator Life()
        {
            driver.stop = () => Off;
            yield return null;                                  // when a game is loaded, the carts and CTBs come right after this
            while (packing == null || !packing.Ready) { packing = PackingStation.Instance; yield return null; }
            belt = PackingBelt.Instance;
            if (belt == null) { Debug.LogWarning("Hotel: there is no packing belt, so it stays where it is."); yield break; }
            if (!listens) belt.Approved += Watched;
            listens = true;
            while (CartRobot.Instance != null && !CartRobot.Instance.Driver.Map.Ready) yield return null;       // one at a time, for the frame rate
            if (!driver.Map.Ready) yield return driver.Map.Measure();
            yield return driver.Look();
            if (!hasWatch) FindWatchPlace();
            int turn = -1;
            while (true)
            {
                if (turn == Time.frameCount) yield return null;         // never twice in one frame: that would freeze the whole game
                turn = Time.frameCount;
                doing = "";
                errand = driver.polite = false;
                driver.speed = Speed;
                driver.stop = () => Off;
                if (Off) { yield return null; continue; }
                if (Power.Lost) { yield return Power.FindBack(driver, Speed, () => Off, s => doing = s); continue; }
                CtbBag begun = lesson.known ? Begun() : null;
                if (begun == null && lesson.known && !onBreak && (begun = Forgotten()) != null) begun.ByRobot = true;
                if (begun == null && Power.HasErrand)
                {
                    errand = true;
                    yield return Power.Errand(driver, Speed, () => Off, s => doing = s);
                    continue;
                }
                if (!lesson.known) { yield return Watch(); continue; }
                if (begun != null)                              // from the saved game, or nobody works on it any more
                {
                    left.Remove(begun);
                    begun.ReleaseAll();
                    bag = begun;
                    yield return Finish();
                    continue;
                }
                Plan plan = null;
                if (!onBreak)
                {
                    thought = null;
                    yield return Think();
                    plan = thought;
                }
                if (plan != null) yield return Work(plan);
                else if (!onBreak && SomethingLies) yield return Fetch(lies[0]);
                else yield return Rest();
            }
        }

        CtbBag Begun()
        {
            foreach (CtbBag b in packing.Bags)
                if (b != null && b != charlies && b.ByRobot && !b.Scanned && b.Count > 0 && !b.Busy && !belt.Has(b) && b.Body.useGravity && packing.BenchOf(b) >= 0) return b;
            return null;
        }

        // In the door of the supply room behind the benches, where it sees the benches and nobody has to drive around it.
        // When there is no room, by the way to the hall.
        void FindWatchPlace()
        {
            foreach (Vector2 p in new[] { new Vector2(-15f, -7.7f), new Vector2(-2.9f, -5.9f), new Vector2(-2.5f, -6.6f), new Vector2(-2.6f, -8f), new Vector2(-1.8f, -7f), new Vector2(-2.2f, -9.5f), new Vector2(3f, -4f) })
            {
                Vector3 at = warehouse.TransformPoint(new Vector3(p.x, 0f, p.y));
                if (driver.Map.Room(at.x, at.z) < driver.Alone.Reach + 0.1f) continue;
                watch = new Pose2(at.x, at.z, 0f);
                watch.turn = Toward(watch, packing.BenchAt(0).position);
                hasWatch = true;
                return;
            }
            Debug.LogWarning("Hotel: there is no free place to watch from, so it stays where it is.");
        }

        static float Toward(Pose2 p, Vector3 to) { return Mathf.Atan2(to.x - p.x, to.z - p.z) * Mathf.Rad2Deg; }

        // While it works, Charlie makes it faster.
        float Step { get { return Time.deltaTime * Power.Boost; } }
        IEnumerator Hold(float seconds) { for (float t = 0f; t < seconds; t += Step) yield return null; }
        static IEnumerator Pause(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

        // While it only stands there: it makes room when another robot asks for it, and stays aside for a moment.
        IEnumerator StandBy(float seconds)
        {
            driver.polite = true;
            if (driver.Asked)
            {
                doing = "Making room";
                driver.stop = () => Off || Power.HasErrand;
                yield return driver.MakeRoom();
                driver.polite = false;
                yield break;
            }
            yield return Pause(seconds);
        }

        // Before it knows the job: it comes over right away when the game starts.
        IEnumerator Watch()
        {
            if (hasWatch && driver.At.Distance(watch) > 0.8f && Time.time > restAgain && !driver.Aside)
            {
                doing = "Coming to watch";
                driver.stop = () => Off || Power.HasErrand;
                yield return driver.GoTo(watch);
                doing = "";
                if (driver.Result == Trip.NoWay) restAgain = Time.time + 8f;
                yield break;
            }
            yield return StandBy(0.25f);
        }

        // Nothing to do: it waits where it can see the benches. It only goes to its station for a break.
        IEnumerator Rest()
        {
            bool far = onBreak || !hasWatch;
            Pose2 place = far ? home : watch;
            if (driver.At.Distance(place) > 0.8f && Time.time > restAgain && !driver.Aside)
            {
                doing = far ? "Going to my station" : "Going to the benches";
                float look = Time.time + 1.5f;
                bool work = false;
                driver.stop = () =>
                {
                    if (Time.time > look) { look = Time.time + 1.5f; work = !onBreak && (SomethingNew() || SomethingLies || Forgotten() != null); }
                    return Off || work || Power.HasErrand || far != (onBreak || !hasWatch);
                };
                yield return driver.GoTo(place);
                if (driver.Result == Trip.NoWay) restAgain = Time.time + 8f;
                yield break;
            }
            doing = Time.time < noWayUntil ? noWay : waitsForMore ? "Waiting for more" : Power.Charging ? "Charging" : "Waiting for supplies";
            yield return StandBy(0.5f);
        }

        void NoWay(string why) { noWay = why; noWayUntil = Time.time + 14f; }

        // ---------------------------------------------------------------- what to pack next

        class Pick { public SupplyCart cart; public SupplyItem item; }
        class Group { public int day; public CargoKind kind; public readonly List<Pick> picks = new List<Pick>(); public float kg, volume; }
        class Plan { public Group group; public int size, bench; public List<Pick> picks; }

        Plan thought;
        bool waitsForMore;
        int lastCount = -1;
        float lastChange;
        readonly Dictionary<SupplyCart, float> later = new Dictionary<SupplyCart, float>();     // couldn't get there. Not before this time

        bool ByTheBenches(SupplyCart c)
        {
            if (c.Cargo == SupplyCart.Gear || !c.Ready || station.InPlace(c)) return false;
            for (int i = 0; i < packing.Benches; i++)
            {
                Vector3 d = packing.BenchAt(i).position - c.transform.position;
                if (new Vector2(d.x, d.z).magnitude < CartReach) return true;
            }
            return false;
        }

        bool Free(SupplyCart c) { return c != null && c != station.Pushed && !station.RobotHolds(c) && ByTheBenches(c); }

        // Did a cart arrive, or something else change, since it last thought about it?
        bool SomethingNew()
        {
            int n = 0;
            foreach (Group g in Groups(charlies)) n += g.picks.Count;
            return n > lastCount;
        }

        // Everything in the carts by the benches that a CTB still needs, for the first day from day 14 down that needs it.
        // "other" is a CTB that somebody else packs right now: what goes in there is taken care of.
        List<Group> Groups(CtbBag other)
        {
            var all = new List<Group>();
            var left = new Dictionary<string, int[]>();
            foreach (SupplyCart c in station.Carts)
            {
                float until;
                if (!Free(c) || (later.TryGetValue(c, out until) && Time.time < until)) continue;
                foreach (SupplyItem i in c.Items())
                {
                    if (!i.Approved || i.damaged || !i.Supply.NeedsCtb) continue;
                    int[] days;
                    if (!left.TryGetValue(i.id, out days))
                    {
                        left[i.id] = days = new int[MissionDays.Count + 1];
                        for (int d = 1; d <= MissionDays.Count; d++) days[d] = packing.ToPack(i.Supply, d);
                    }
                    int day = System.Array.FindLastIndex(days, n => n > 0);
                    if (day < 1) continue;                      // there are enough of these
                    days[day]--;
                    CargoKind kind = CargoKind.Of(i.Supply);
                    if (other != null && other.IsOpen && other.Day == day && other.Cargo == kind) continue;
                    Group g = all.Find(x => x.day == day && x.kind == kind);
                    if (g == null) all.Add(g = new Group { day = day, kind = kind });
                    g.picks.Add(new Pick { cart = c, item = i });
                    g.kg += i.Supply.mass;
                    g.volume += i.size.x * i.size.y * i.size.z;
                }
            }
            return all;
        }

        IEnumerator Think()
        {
            waitsForMore = false;
            List<Group> groups = Groups(charlies);
            int count = 0;
            foreach (Group g in groups) count += g.picks.Count;
            if (count != lastCount) { lastCount = count; lastChange = Time.time; }
            if (count == 0) yield break;

            // What is complete goes first, or enough for the biggest CTB. The rest waits a little for the next cart. Then day 14 before day 13.
            CtbKind biggest = CtbKinds.All[CtbKinds.All.Length - 1];
            float still = Time.time - lastChange;
            Group best = null;
            bool bestDone = false;
            foreach (Group g in groups)
            {
                bool done = g.picks.Count >= packing.ToPack(g.day, g.kind) || !Adaptive && (g.kg >= biggest.limit || g.volume >= biggest.Volume * 0.7f);
                if (!done && (still < WaitForMore || still < WaitLonger && g.volume < biggest.Volume * 0.35f && MoreOnTheWay(g))) continue;
                if (best != null && (bestDone && !done || (bestDone == done && best.day >= g.day))) continue;
                best = g;
                bestDone = done;
            }
            if (best == null) { waitsForMore = true; yield break; }

            int bench = -1;
            bool anyFree = false;
            var places = new List<Stand>();
            for (int i = packing.Benches - 1; i >= 0 && bench < 0; i--)     // from the far end, so the first one is left for the player
            {
                if (!packing.IsFree(i)) continue;
                anyFree = true;
                yield return FindPlacesAt(i, places);
                yield return AnyWay(places);
                if (Off) yield break;
                if (found) bench = i;
            }
            if (bench < 0) { if (anyFree) driver.Blocked(); NoWay(anyFree ? "Carts block the way to the benches" : "No free bench"); yield break; }
            for (int i = 0; i < best.picks.Count; i++)                      // and to the carts
            {
                SupplyCart c = best.picks[i].cart;
                if (c == null || i > 0 && c == best.picks[i - 1].cart) continue;
                yield return FindPlacesAt(c, places);
                yield return AnyWay(places);
                if (Off || c == null) yield break;
                if (found) continue;
                later[c] = Time.time + 12f;
                driver.Blocked();
                NoWay("I can't reach the " + c.Name);
                yield break;
            }

            Plan plan = new Plan { group = best, bench = bench };
            yield return ChooseSize(plan);
            if (plan.picks != null && plan.picks.Count > 0) thought = plan;
        }

        // The smallest CTB that holds everything, or else the one that holds the most. It tries it out with the same rules as the
        // bag itself, in the order in which it will pack.
        IEnumerator ChooseSize(Plan plan)
        {
            Pose2 me = driver.At;
            var order = new List<Pick>(plan.group.picks);
            var near = new Dictionary<SupplyCart, float>();
            var place = new Dictionary<SupplyCart, int>();
            foreach (Pick p in order)
            {
                near[p.cart] = Pose2.Of(p.cart.transform).Distance(me);
                if (!place.ContainsKey(p.cart)) place[p.cart] = place.Count;
            }
            order.Sort((a, b) =>
            {
                if (a.cart != b.cart) { int c = near[a.cart].CompareTo(near[b.cart]); return c != 0 ? c : place[a.cart].CompareTo(place[b.cart]); }
                return Volume(b.item).CompareTo(Volume(a.item));
            });
            if (Adaptive) { yield return ChooseAdaptive(plan, order); yield break; }
            float most = 0f;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int k = 0; k < CtbKinds.All.Length; k++)
            {
                CtbKind kind = CtbKinds.All[k];
                var fits = new List<Pick>();
                var spots = new List<Spot>();
                var sizes = new List<Vector3>();
                var no = new HashSet<string>();
                float kg = 0f, volume = 0f;
                foreach (Pick p in order)
                {
                    if (p.item == null || no.Count >= 4) break;                 // full enough
                    if (no.Contains(p.item.id)) continue;
                    var next = new List<Spot>();
                    if (kg + p.item.Supply.mass > kind.limit || !BagSpace.Add(kind.size, spots, sizes, p.item.size, next)) no.Add(p.item.id);
                    else
                    {
                        spots = next;
                        sizes.Add(p.item.size);
                        fits.Add(p);
                        kg += p.item.Supply.mass;
                        volume += Volume(p.item);
                    }
                    if (clock.ElapsedMilliseconds < 3) continue;
                    yield return null;
                    clock.Restart();
                }
                if (volume > most * 1.02f)
                {
                    most = volume;
                    plan.picks = fits;
                    plan.size = k;
                }
                if (fits.Count == order.Count) yield break;
            }
        }

        // Everything goes in, as long as it still fits on the shelf of a rolling rack. A player may go on without any limit.
        IEnumerator ChooseAdaptive(Plan plan, List<Pick> order)
        {
            Vector3 size = CtbKinds.All[0].size;
            var spots = new List<Spot>();
            var sizes = new List<Vector3>();
            float kg = 0f;
            plan.size = CtbKinds.All.Length;
            plan.picks = new List<Pick>();
            foreach (Pick p in order)
            {
                if (p.item == null) continue;
                var next = new List<Spot>();
                Vector3 to = CtbGrowth.Add(size, spots, sizes, p.item.size, kg + p.item.Supply.mass, next);
                if (next.Count > spots.Count && (plan.picks.Count == 0 || to.x <= CtbGrowth.Shelf.x + 0.001f && to.y <= CtbGrowth.Shelf.y + 0.001f && to.z <= CtbGrowth.Shelf.z + 0.001f))
                {
                    size = to;
                    spots = next;
                    sizes.Add(p.item.size);
                    kg += p.item.Supply.mass;
                    plan.picks.Add(p);
                }
                yield return null;
            }
        }

        static float Volume(SupplyItem i) { return i == null ? 0f : i.size.x * i.size.y * i.size.z; }

        // ---------------------------------------------------------------- the job

        IEnumerator Work(Plan plan)
        {
            CargoKind kind = plan.group.kind;
            bag = packing.GetBagAt(plan.bench, plan.size, kind, plan.group.day);
            if (bag == null) yield break;
            bag.ByRobot = true;
            for (int i = 0; i < plan.picks.Count;)
            {
                SupplyCart c = plan.picks[i].cart;
                var items = new List<SupplyItem>();
                for (; i < plan.picks.Count && plan.picks[i].cart == c; i++) items.Add(plan.picks[i].item);
                doing = "Getting " + kind.name;
                yield return Fetch(c, items);
                if (Off) { HandOver(); yield break; }
            }
            if (bag == null) yield break;
            if (bag.Count == 0) { HandOver(); yield break; }
            yield return Finish();
        }

        // Drives up to a cart and takes these supplies out of it.
        IEnumerator Fetch(SupplyCart c, List<SupplyItem> items)
        {
            if (!Free(c)) yield break;
            Pose2 cart = Pose2.Of(c.transform);
            driver.speed = bag.Carried().Count == 0 ? Speed : SpeedLoaded;

            var places = new List<Stand>();
            yield return FindPlacesAt(c, places);
            driver.stop = () => Off || !Free(c);           // the player takes it away
            yield return DriveToOne(places);
            driver.stop = () => Off;
            if (driver.Result == Trip.Stopped || c == null) yield break;
            if (!found) { later[c] = Time.time + 15f; driver.Blocked(); NoWay("I can't reach the " + c.Name); yield break; }
            if (Moved(c, cart)) yield break;

            PassThroughCarts();
            yield return Along(stands.back);
            float each = Mathf.Clamp(10f / items.Count, 0.16f, 0.4f);
            foreach (SupplyItem i in items)
            {
                if (Off || Moved(c, cart)) break;
                if (i == null || !c.Items().Contains(i)) continue;      // the player was faster
                doing = "Taking " + i.itemName;
                for (float t = 0f; t < each && i != null; )
                {
                    reaching = i.transform.position + Vector3.up * (i.size.y * 0.5f);
                    if (!RobotDriver.Halted) t += Step;
                    yield return null;
                    if (Off) break;
                }
                if (Off || Moved(c, cart)) break;
                if (i == null || !c.Items().Contains(i)) continue;
                Vector3 from = i.transform.position;
                Quaternion turn = i.transform.rotation;
                c.Take(i);
                if (!bag.PutCarried(i)) { c.Put(i, false); continue; }
                flying[i] = new Flying { from = from, turn = turn, time = each + 0.15f };
            }
            reaching = null;
            if (Off) yield break;
            while (flying.Count > 0) yield return null;
        }

        static bool Moved(SupplyCart c, Pose2 was) { return c == null || Pose2.Of(c.transform).Distance(was) > 0.05f; }

        // Exactly straight, all of it. It waits for as long as somebody stands there.
        IEnumerator Along(float metres)
        {
            Pose2 to = driver.At.Moved(0f, metres);
            for (int tries = 0; tries < 60; tries++)
            {
                Pose2 p = driver.At;
                float left = Vector3.Dot(to.At(0f) - p.At(0f), p.Forward);
                if (Mathf.Abs(left) < 0.02f) yield break;
                yield return driver.Straight(left, 0.7f);
                if (driver.Result != Trip.NoWay) yield break;
            }
        }

        // To the bench, everything into the bag, close it, and onto the belt.
        IEnumerator Finish()
        {
            int bench = packing.BenchOf(bag);
            if (bench < 0) { HandOver(); yield break; }
            string what = bag.Cargo.name;
            bool holds = bag.Carried().Count > 0;
            driver.speed = holds ? SpeedLoaded : Speed;
            bool there = false;
            var places = new List<Stand>();
            for (int tries = 0; tries < 12 && !there; tries++)
            {
                doing = "Day " + bag.Day + " " + what + " to the bench";
                yield return FindPlacesAt(bench, places);
                yield return DriveToOne(places);
                if (Off) { HandOver(); yield break; }
                there = found;
                if (there) break;
                doing = "Carts block the way to the benches";
                driver.Blocked();
                for (float until = Time.time + 4f; Time.time < until && !Off; ) yield return StandBy(0.5f);        // Delta may want to get past it
                driver.polite = false;
                driver.speed = holds ? SpeedLoaded : Speed;
                driver.stop = () => Off;
                if (Off) { HandOver(); yield break; }
            }
            if (!there)
            {
                station.Tell(Name + " can't reach the bench. Finish this CTB.", 5f);
                HandOver();
                yield break;
            }

            PassThroughCarts();
            yield return Along(stands.back);
            if (Off) { HandOver(); yield break; }

            doing = "Packing " + what;
            List<SupplyItem> held = bag.Carried();
            float each = Mathf.Clamp(12f / Mathf.Max(1, held.Count), 0.2f, 0.55f);
            foreach (SupplyItem i in held)
            {
                dropping = i;
                dropped = 0f;
                while (dropped < 1f && i != null && !Off)
                {
                    if (!RobotDriver.Halted) dropped = Mathf.Min(1f, dropped + Step / each);
                    reaching = i.transform.position + Vector3.up * (i.size.y * 0.5f);
                    yield return null;
                }
                if (Off) { HandOver(); yield break; }
                if (i != null) bag.Release(i);
            }
            dropping = null;
            reaching = null;
            yield return Hold(0.35f);

            while (RobotDriver.Halted) yield return null;
            if (bag.IsOpen) bag.Close();
            while (bag != null && bag.IsOpen) yield return null;
            float s = belt.At(bag.transform.position);
            float at = s;
            while (!belt.Room(bag, ref at, 0.3f) || RobotDriver.Halted)
            {
                doing = "Waiting for room on the belt";
                yield return Pause(0.5f);
                at = s;
                if (Off || !bag.Body.useGravity || packing.BenchOf(bag) < 0) { HandOver(); yield break; }      // or somebody took it
            }

            // Both hands behind it, up over the edge, and a good push.
            doing = "Off you go!";
            pushing = bag;
            bag.Body.isKinematic = true;
            Vector3 from = bag.transform.position, way = -packing.BenchAt(bench).forward;
            yield return Hold(0.45f);
            for (float t = 0f; t < 1f && bag != null && !Off && bag.Body.useGravity; )
            {
                if (!RobotDriver.Halted) t = Mathf.Min(1f, t + Step / 0.8f);
                float k = Mathf.SmoothStep(0f, 1f, t);
                Vector3 p = from + way * (0.5f * k) + Vector3.up * (0.12f * Mathf.Sin(Mathf.Min(1f, k * 1.3f) * Mathf.PI * 0.5f));
                bag.Body.position = bag.transform.position = p;
                yield return null;
            }
            if (Off || !bag.Body.useGravity) { HandOver(); yield break; }
            while (!belt.Put(bag, s, 0.4f))                     // one came along in the meantime
            {
                yield return null;
                if (Off || !bag.Body.useGravity) { HandOver(); yield break; }
            }
            AIHelper.Report(Name + " packed the " + bag.name + " (" + CtbBag.Items(bag.Count) + ") and put it on the belt");
            Finished();
        }

        // Its round body is bigger than it looks, and would push against the handles above them.
        void PassThroughCarts()
        {
            foreach (SupplyCart c in station.Carts)
                foreach (Collider k in c.GetComponents<Collider>()) Physics.IgnoreCollision(body, k, true);
        }
    }
}
