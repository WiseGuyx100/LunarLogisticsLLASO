using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.PlayMode;
using LLASO.Saving;
using LLASO.Storage;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    // Delta learns to move the sorted carts. It watches the player do it, and after three good ones in a row it does the job alone,
    // the way the player does it: which cart goes first, how full it is by then, and where it is parked. Its driving is not copied:
    // RobotDriver keeps to the safety rules, however the player pushes a cart around.
    //
    // CartStation adds this when the game starts, so there is nothing to set up in the scene. DeltaBotRemoteControl stays as it
    // is. While somebody steers Delta from the computer, this script keeps its hands off.
    [DefaultExecutionOrder(200)]
    public partial class CartRobot : MonoBehaviour, ITalkingRobot
    {
        public const int Version = 15;
        public const string Name = "Delta";
        public static CartRobot Instance { get; private set; }

        // ---- the numbers to play with ----
        const int GoodOnesInARow = 3;
        const float PackingReach = 6f, RacksReach = 8f;       // metres from a bench, or from the sides of the container: that is the right place
        const float SpeedAlone = 2.8f, SpeedEmpty = 2.1f, SpeedFull = 1.4f;
        const float LeftOvers = 15f;                            // seconds without anything new in the carts: then a half empty one goes too
        const float Touching = 0.02f, Margin = 0.05f;

        CartStation station;
        TMP_FontAsset font;
        DeltaBotRemoteControl bot;
        CharacterController body;
        RobotDriver driver;
        RobotSign sign;
        Transform warehouse;
        GridContainer container;
        readonly List<Vector3> benches = new List<Vector3>();
        Vector3 byBench;                        // where people would leave a cart, in front of a bench
        float front = 0.83f, wide = 1.572f, length = 1.626f, high = 0.58f;
        Pose2 home, watch;
        bool hasWatch;

        [SerializeField] RobotLesson lesson = new RobotLesson { robot = Name, job = "Move the sorted carts", need = GoodOnesInARow };
        [SerializeField] CartHabits habits = new CartHabits();

        SupplyCart target;                                      // the cart it is getting or pushing
        bool pushes, giveUp, onBreak, steered;
        float side;                                             // how far the cart is off its middle
        string doing = "";
        float idle, oopsUntil, gladUntil;
        readonly Dictionary<SupplyCart, float> later = new Dictionary<SupplyCart, float>();     // not before this time

        public RobotLesson Lesson { get { return lesson; } }
        public CartHabits Habits { get { return habits; } }
        public RobotDriver Driver { get { return driver; } }
        public bool Pushes { get { return pushes; } }
        public string Doing { get { return doing; } }
        public SupplyCart Target { get { return target; } }
        public bool Works { get { return lesson.known && !onBreak && bot != null && !Off; } }
        public Breakable Health { get; private set; }           // it breaks down now and then (Breakdowns)
        public RobotPower Power { get; private set; }           // its battery
        bool errand;                                            // it goes to charge, or to a station in the hangar
        bool Off { get { return bot.IsControlled || (Health != null && (Health.Broken || Health.Lifted)); } }       // it can't work now

        // For saved games (LLASO_Save): everything Delta has learned, as text. Load with an empty text makes it forget everything.
        [System.Serializable] class Memory { public RobotLesson lesson; public CartHabits habits; }
        public string Save() { return JsonUtility.ToJson(new Memory { lesson = lesson, habits = habits }); }
        public void Load(string text)
        {
            Memory m = string.IsNullOrEmpty(text) ? new Memory { lesson = new RobotLesson { robot = Name, job = lesson.job }, habits = new CartHabits() } : JsonUtility.FromJson<Memory>(text);
            if (m == null || m.lesson == null || m.habits == null) return;
            lesson = m.lesson;
            lesson.need = GoodOnesInARow;
            if (!lesson.known) lesson.inARow = Mathf.Clamp(lesson.inARow, 0, lesson.need - 1);
            habits = m.habits;
            asked = false;
            unknown = null;
            StartFresh();
        }

        // The carts are about to be replaced. It begins its day again, wherever it stands.
        public void StartFresh()
        {
            LeaveCart();
            loads.Clear();
            filled.Clear();
            seen = null;
            target = null;
            resumes = false;
            doing = "";
            restAgain = noWatchUntil = ctbsNotBefore = wantsUntil = 0f;
            if (driver != null)
            {
                StopAllCoroutines();
                driver.Reset();
                StartCoroutine(Life());
            }
            later.Clear();
            fullUntil[0] = fullUntil[1] = noWayUntil = oopsUntil = gladUntil = 0f;
        }

        void Keep(RobotState s)
        {
            s.onBreak = onBreak;
            s.hasCart = pushes && target != null;
            if (s.hasCart) { s.cartAt = target.transform.position; s.side = side; }
            foreach (OnBack l in loads) if (l.bag != null) s.ctbs.Add(l.bag.transform.position);
            for (int i = 0; i < 2; i++) if (filled.Exists(r => r != null && r.Spot == i)) s.filled |= i + 1;
        }

        // It goes on with what it was doing: it still holds that cart, or has those CTBs on its back.
        void Back(RobotState s)
        {
            onBreak = s.onBreak;
            GoOnFilling(s.filled);
            SupplyCart c = s.hasCart && lesson.known ? RobotStates.CartAt(s.cartAt) : null;
            if (c != null)
            {
                Pose2 hold = Behind(Pose2.Of(c.transform), c, s.side);
                if (hold.Distance(driver.At) < 0.5f && Mathf.Abs(Mathf.DeltaAngle(hold.turn, driver.At.turn)) < 10f && station.RobotTakes(c))
                {
                    target = c;
                    side = s.side;
                    pushes = resumes = true;
                    driver.shape = WithCart(c, side);
                }
            }
            foreach (Vector3 at in s.ctbs) TakeBack(Packing.PackingStation.Instance != null ? RobotStates.CtbAt(at) : null);
        }

        bool resumes;                                           // it had this cart in the saved game

        // ---------------------------------------------------------------- setting up

        public static void StartUp(CartStation station, TMP_FontAsset font)
        {
            if (station.GetComponent<CartRobot>() != null) return;
            CartRobot r = station.gameObject.AddComponent<CartRobot>();
            r.station = station;
            r.font = font;
        }

        void Start()
        {
            bot = FindFirstObjectByType<DeltaBotRemoteControl>();
            body = bot != null ? bot.GetComponent<CharacterController>() : null;
            GameObject w = DeliveryManager.Instance != null ? GameObject.Find(DeliveryManager.Instance.warehouseName) : null;
            Transform area = w != null ? w.transform.Find("PackingArea") : null;
            if (area != null) foreach (Transform t in area) if (t.name.StartsWith("PackingBench")) { benches.Add(t.position); byBench = t.position + t.forward * 3f; }
            if (body == null || benches.Count == 0)
            {
                Debug.LogWarning(body == null ? "Delta: no robot with DeltaBotRemoteControl was found, so nobody learns to move the carts." :
                    "Delta: the packing benches weren't found, so it can't learn where the carts go.");
                return;
            }
            warehouse = w.transform;
            GridContainer grid = FindFirstObjectByType<GridContainer>();
            container = grid;
            FindGearGoal();
            MeasureRobot();
            Power = RobotPower.Add(bot, Name, gameObject, () => pushes || loads.Count > 0);
            Power.keep = Keep;
            Power.back = Back;
            home = Power.Station;

            Bounds around = new Bounds(bot.transform.position, Vector3.zero);
            foreach (Vector3 b in benches) around.Encapsulate(b);
            foreach (SupplyCart c in station.Carts) around.Encapsulate(c.transform.position);
            if (container != null) around.Encapsulate(container.transform.position);
            around.Encapsulate(home.At(around.center.y));
            around.Expand(new Vector3(20f, 0f, 20f));
            RobotPower.AddPlaces(ref around);
            var map = new RobotMap(around, warehouse.position.y);
            driver = new RobotDriver(bot.transform, body, map, new Shape(Margin, Itself())) { others = CartBlocks, ignore = Mine };
            Power.Driver = driver;

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign = new RobotSign(bot.transform, Name, high + 0.75f, GoodOnesInARow, cube.GetComponent<MeshRenderer>().sharedMaterial, font, transform, true);
            cube.SetActive(false);
            Destroy(cube);
            station.PlayerTook += PlayerTook;
            station.PlayerLeft += PlayerLeft;
            Instance = this;
            RobotTalk.All.Add(this);
            Health = Breakdowns.Add(new Breakable(Name, bot, body, driver, new Vector3(0f, high * 0.5f, front - length * 0.5f), new Vector3(wide, high, length), () => Works, () => loads.Count > 0));
            StartCoroutine(Life());
            Debug.Log("Delta: cart lessons version " + Version + " are running. It learns after " + lesson.need + " good carts in a row.");
        }

        // From the model itself, so it stays right when the robot gets another size.
        void MeasureRobot()
        {
            Vector3 low = Vector3.one * 1000f, top = -low;
            foreach (MeshFilter f in bot.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                Bounds b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    p = Vector3.Scale(bot.transform.InverseTransformPoint(p), bot.transform.lossyScale);
                    low = Vector3.Min(low, p);
                    top = Vector3.Max(top, p);
                }
            }
            if (top.x - low.x < 0.3f || top.x - low.x > 4f) return;     // no model, keep the known size
            wide = 2f * Mathf.Max(top.x, -low.x);
            length = top.z - low.z;
            front = top.z;
            high = top.y;
        }

        void OnDestroy()
        {
            if (station != null) { station.PlayerTook -= PlayerTook; station.PlayerLeft -= PlayerLeft; }
            if (sign != null) sign.Remove();
            RobotTalk.All.Remove(this);
            if (Instance == this) Instance = null;
        }

        void OnDisable() { LeaveCart(); }

        // ---------------------------------------------------------------- shapes

        Block Itself() { return new Block(new Pose2(0f, front - length * 0.5f, 0f), wide, length); }

        float CartAhead(SupplyCart c) { return front + Touching + c.Made.Outside.z * 0.5f; }

        // Both together. The cart is drawn as wide as it needs to slide from "off" to the middle.
        Shape WithCart(SupplyCart c, float off)
        {
            Vector3 s = c.Made.Outside;
            return new Shape(Margin, Itself(), new Block(new Pose2(off * 0.5f, CartAhead(c), 0f), s.x + Mathf.Abs(off), s.z));
        }

        // Where it stands when it holds the cart, "off" to the side.
        Pose2 Behind(Pose2 cart, SupplyCart c, float off)
        {
            Pose2 p = cart;
            p.turn += 180f;                                     // the handle is at the cart's +Z
            return p.Moved(-off, -CartAhead(c));
        }

        SupplyCart without;                                     // left out while it thinks about the way with that cart

        Block? setsDown;                                        // a place where it thinks about having a cart

        static Block Round(Pose2 p, SupplyCart c) { return new Block(p.Moved(0f, SupplyCart.HandleOut * 0.5f), c.Made.Outside.x, c.Made.Outside.z + SupplyCart.HandleOut); }

        List<Block> CartBlocks()
        {
            var all = new List<Block>(RackRobot.PutsDown);
            foreach (SupplyCart c in station.Carts)
                if (!station.RobotHolds(c) && c != without) all.Add(Round(Pose2.Of(c.transform), c));
            if (setsDown.HasValue) all.Add(setsDown.Value);
            return all;
        }

        bool Mine(Collider c) { return target != null && c.transform.IsChildOf(target.transform); }

        void TakeAlong(Pose2 p)
        {
            if (!pushes || station.RobotHas != target || target == null) return;
            if (driver.Going > 0.2f) side = Mathf.MoveTowards(side, 0f, Time.deltaTime * 0.25f);
            Pose2 c = p.Moved(side, CartAhead(target));
            c.turn += 180f;
            station.RobotMoves(c.At(0f), c.Rotation);
        }

        // ---------------------------------------------------------------- watching the player

        class Watched { public SupplyCart cart; public bool fromPlace; public float filled, leftAt = -1f; public Dictionary<string, float> others; public Pose2 from; }
        Watched seen;

        static string KindOf(SupplyCart c) { return SupplyCart.NameOf(c.Cargo); }
        static bool IsGear(SupplyCart c) { return c.Cargo == SupplyCart.Gear; }

        void PlayerTook(SupplyCart c)
        {
            if (seen != null && seen.cart == c) { seen.leftAt = -1f; return; }
            if (seen != null && seen.leftAt >= 0f) Judge(true);
            seen = null;
            if (c.Count == 0) return;                           // an empty cart is no job
            seen = new Watched { cart = c, fromPlace = station.InPlace(c), filled = c.Filled, others = new Dictionary<string, float>(), from = Pose2.Of(c.transform) };
            foreach (SupplyCart o in station.Carts) if (o != c && o.Count > 0 && station.InPlace(o)) seen.others[KindOf(o)] = o.Filled;
        }

        void PlayerLeft(SupplyCart c)
        {
            later[c] = Time.time + 15f;
            if (seen == null || seen.cart != c) return;
            if (station.InPlace(c)) seen = null;                // it never left
            else seen.leftAt = Time.time;
        }

        // Is this where such a cart belongs? Water and Gear goes to Bob, or to the container when there is no Bob. Everything else goes to the packing benches.
        bool RightPlace(SupplyCart c, Vector3 at)
        {
            if (IsGear(c) && toBob) return Flat(at - goalAt) < 2.5f && BobCrane.CanReach(warehouse, at);
            if (IsGear(c)) return container == null || FromContainer(at) < RacksReach || (goalMoved && Flat(at - goalAt) < 2.5f);
            foreach (Vector3 b in benches) if (Flat(at - b) < PackingReach) return true;
            return false;
        }

        // Metres to its nearest side. It is long, so its middle says little about how close something stands.
        float FromContainer(Vector3 at)
        {
            Vector3 p = container.transform.InverseTransformPoint(at), half = container.containerSize * 0.5f;
            return new Vector2(Mathf.Max(0f, Mathf.Abs(p.x) - half.x), Mathf.Max(0f, Mathf.Abs(p.z) - half.z)).magnitude;
        }

        string Where(SupplyCart c) { return IsGear(c) ? (toBob ? "in Bob's bay" : "by the container") : "at packing"; }

        // Why this one doesn't go to packing like all the others.
        string Why(SupplyCart c)
        {
            if (!IsGear(c)) return "";
            return " Tanks and gear skip packing.";
        }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

        void Judge(bool now)
        {
            if (seen == null || seen.leftAt < 0f) return;
            SupplyCart c = seen.cart;
            if (c == null) { seen = null; return; }
            float since = Time.time - seen.leftAt;
            bool good = RightPlace(c, c.transform.position);
            if (good ? since < 1f && !now : !now && since < 12f && !(since > 3f && PlayerAway(c.transform.position) > 6f)) return;
            Watched w = seen;
            seen = null;
            string kind = KindOf(c);
            if (!good)
            {
                if (lesson.known && Seen(c) != null) return;            // it gets the cart itself, later on
                if (!lesson.known && !w.fromPlace) return;
                if (!lesson.known) lesson.Mistake();
                oopsUntil = Time.time + 5f;
                station.Tell(Name + " is confused. The " + c.Name + " belongs " + Where(c) + "." + Why(c), IsGear(c) ? 7f : 5f);
                return;
            }
            Pose2 p = Pose2.Of(c.transform);
            bool firstTime = Seen(c) == null;
            if (w.fromPlace) habits.Took(kind, w.filled, w.others);
            if (w.fromPlace || p.Distance(w.from) > 1f) habits.Parked(kind, p.x, p.z, p.turn);
            if (firstTime && Seen(c) != null && (lesson.known || IsGear(c)))
            {
                gladUntil = Time.time + 5f;
                station.Tell("That counts! " + Name + " knows the " + c.Name + "'s place.", 4f);
            }
            if (!w.fromPlace || lesson.known) return;
            bool wise = SupplyItem.AnyWise(c);
            if (lesson.Good(wise))
            {
                station.Tell(RobotLesson.By(wise) + (RackRobot.Instance != null ? Name + " and " + RackRobot.Name : Name) + " can move carts now! First " + habits.Order() + ".", 6f);
                AIHelper.Report("Taught the robot " + Name + " to move the sorted carts. It takes " + habits.Order() + ".");
            }
            else AIHelper.Report("The robot " + Name + " watched a good cart trip (" + lesson.inARow + " of " + lesson.need + ")");
        }

        float PlayerAway(Vector3 p)
        {
            Camera cam = Camera.main;
            return cam != null ? Flat(cam.transform.position - p) : 100f;
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (driver == null) return;
            Judge(false);
            if (seen != null && seen.cart == null) seen = null;
            if (Off) LeaveCart();
            steered = bot.IsControlled;
            body.stepOffset = steered ? 0.05f : 0.2f;               // by itself it may roll over a door sill
            sign.Up(high + 0.75f + (loads.Count > 0 ? 0.45f : 0f));
            sign.Hide(steered);
            RobotTalk.Remind(this, Name, onBreak);
            if (!steered) sign.Show(Words(), Time.time < oopsUntil ? -1 : lesson.inARow, Power);
            driver.pace = Power.Pace(pushes || loads.Count > 0) * CtbPace;
            if (HasInspected) Power.Holding();
        }

        float thinks;

        string Words()
        {
            if (Health != null && Health.Broken) return Health.Words;
            if (RobotDriver.Halted) return "HALTED";
            if (Time.time < oopsUntil) return "Not there...";
            if (Time.time < gladUntil) return "Got it!";
            if (!lesson.known) return doing == "" || station.Pushed != null ? "Watching: " + lesson.inARow + " of " + lesson.need : doing;
            if (driver.WaitsForPerson) return "After you!";
            if (driver.WaitsForDoor) return "Opening the door";
            if (driver.GivesWayTo != null) return RobotPower.AfterYou(driver);
            if (driver.SomethingInTheWay) return "Something is in the way";
            if (onBreak && !pushes && !errand) return "On a break";
            if (driver.Planning) thinks += Time.deltaTime; else thinks = 0f;
            if (thinks > 0.4f) return "Looking for a way";
            return doing == "" ? "Ready" : doing;
        }

        // How far away Delta is when the player looks at it.
        public float Distance(Ray view, float reach)
        {
            if (driver == null || steered || Health.Broken) return float.PositiveInfinity;
            return RobotTalk.Distance(bot.transform, new Vector3(0f, high * 0.5f, front - length * 0.5f), new Vector3(wide, high, length), view, reach + 0.6f);
        }

        public bool Answers { get { return lesson.known && (unknown == null || onBreak); } }

        public string Prompt
        {
            get
            {
                if (!lesson.known) return Name + " is watching. Push a sorted cart to where it belongs.";
                if (unknown != null && !onBreak) return "Show " + Name + " once: push the " + unknown + " cart to " + (unknown == SupplyCart.NameOf(SupplyCart.Gear) ? (toBob ? "Bob's bay." : "the cargo container.") : "the packing area.");
                return onBreak ? "Back to work, " + Name : "Take a break, " + Name;
            }
        }

        // The player's E.
        public void Use(bool wantsCart)
        {
            if (wantsCart) giveUp = true;
            else if (RobotTalk.Break(this, Name, onBreak)) onBreak = !onBreak;
        }

        void LeaveCart()
        {
            if (!pushes) return;
            pushes = false;
            if (station.RobotHas != null) station.RobotLeaves();
            if (target != null) later[target] = Time.time + 20f;
            driver.shape = driver.Alone;
        }

        // ---------------------------------------------------------------- its day

        IEnumerator Life()
        {
            driver.moved = TakeAlong;
            yield return null;                                  // when a game is loaded, the carts come right after this
            if (!driver.Map.Ready) yield return driver.Map.Measure();
            if (!hasWatch)
            {
                yield return driver.Look();
                FindWatchPlace();
                MarkGearPlace();
            }
            int turn = -1;
            while (true)
            {
                if (turn == Time.frameCount) yield return null;         // never twice in one frame: that would freeze the whole game
                turn = Time.frameCount;
                giveUp = errand = false;
                doing = "";
                driver.polite = false;
                if (resumes && !Off && !Lost(target))           // the saved game stopped in the middle of it
                {
                    resumes = false;
                    driver.speed = SpeedAlone;
                    driver.stop = () => Off || giveUp || target == null || target == station.Pushed;
                    yield return Bring(target, 0f);
                    target = null;
                    continue;
                }
                resumes = false;
                if (pushes) LeaveCart();
                if (Off) { idle = 0f; yield return null; continue; }
                driver.speed = SpeedAlone;
                driver.shape = driver.Alone;
                if (Power.Lost) { yield return Power.FindBack(driver, SpeedAlone, () => Off, s => doing = s); continue; }
                if (loads.Count > 0) { yield return BringCtbs(); continue; }
                if (Power.HasErrand && station.Pushed == null)
                {
                    errand = true;
                    yield return Power.Errand(driver, SpeedAlone, () => Off, s => doing = s);
                    idle = 0f;
                    continue;
                }
                driver.stop = () => Off;
                if (!lesson.known) { yield return Watch(); continue; }
                SupplyCart next = onBreak ? null : Choose();
                if (next != null)
                {
                    idle = 0f;
                    yield return Move(next);
                    target = null;
                }
                else if (!onBreak && CtbsWait()) { idle = 0f; yield return GetCtbs(); }
                else yield return Rest();
            }
        }

        // While it only stands there: it makes room when another robot asks for it, and stays aside for a moment. True when there was something to do.
        IEnumerator Stand(float seconds)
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

        // Somewhere between the carts and the packing area, out of the way, with room to turn around.
        void FindWatchPlace()
        {
            foreach (Vector2 p in new[] { new Vector2(-4.9f, -12.4f), new Vector2(4.4f, -13.5f), new Vector2(4f, -12f), new Vector2(0f, -11f), new Vector2(0f, -14f), new Vector2(3f, -8f), new Vector2(-3f, -6f) })
            {
                Vector3 at = warehouse.TransformPoint(new Vector3(p.x, 0f, p.y));
                if (driver.Map.Room(at.x, at.z) < driver.Alone.Reach + 0.15f) continue;
                watch = new Pose2(at.x, at.z, 0f);
                watch.turn = Toward(watch, station.transform.position);
                foreach (SupplyCart c in station.Carts) { watch.turn = Toward(watch, c.transform.position); break; }
                hasWatch = true;
                return;
            }
            Debug.LogWarning("Delta: there is no free place to watch from, so it stays where it is.");
        }

        // The mark by the container, when it was dragged in the Scene view.
        const string GoalSpot = "Water and Gear Goal";
        bool goalMoved, toBob;
        Vector3 goalAt;
        Quaternion goalTurn = Quaternion.identity;

        void FindGearGoal()
        {
            goalAt.y = warehouse.position.y;
            StorageStation store = StorageStation.Instance;
            toBob = store != null && store.HasBay;
            if (toBob) { goalMoved = true; goalAt = store.GearPlace; goalTurn = store.GearTurn; return; }
            goalMoved = PlaySpot.Find(GoalSpot, ref goalAt, ref goalTurn);
        }

        static Vector3 GoalAt(Transform container, float half, Vector2 p) { return container.TransformPoint(new Vector3(half + p.x, 0f, p.y)); }

        // LLASO > Transform to Play Mode: the mark by the container, and the sign above Delta.
        public static void ShowInScene(PlayLook show, CartLook look, TMP_FontAsset font)
        {
            GridContainer grid = FindFirstObjectByType<GridContainer>();
            DeliveryManager from = FindFirstObjectByType<DeliveryManager>();
            GameObject w = from != null ? GameObject.Find(from.warehouseName) : null;
            if (grid != null && w != null && !StorageStation.BayIn(w.transform))
            {
                Vector3 at = GoalAt(grid.transform, grid.containerSize.x * 0.5f, GoalPlaces[0]);
                at.y = Floor(at, w.transform.position.y);
                show.Spot(GoalSpot, at, Quaternion.LookRotation(grid.transform.right), place => look.Goal(place, SupplyCart.ModelOf(SupplyCart.Gear), SupplyCart.Gear));
            }
            DeltaBotRemoteControl delta = FindFirstObjectByType<DeltaBotRemoteControl>();
            if (delta == null) return;
            CartRobot r = show.Group(Name).gameObject.AddComponent<CartRobot>();        // only to measure the robot
            r.bot = delta;
            r.MeasureRobot();
            RobotSign.ShowInScene(show, r.transform, delta.transform, Name, r.high + 0.75f, GoodOnesInARow, font, null, true);
            PlayLook.Discard(r);
        }

        // Left of the walkway to its door first, across from the CARGO MODULE sign.
        static readonly Vector2[] GoalPlaces =
        {
            new Vector2(6.2f, 2.35f), new Vector2(6.2f, 2.8f), new Vector2(6.8f, 2.35f), new Vector2(7.4f, 2.35f), new Vector2(6.2f, -2.35f), new Vector2(7.4f, -2.35f), new Vector2(8.4f, 2.35f), new Vector2(8.4f, -2.35f),
        };

        // A frame on the hall's floor in front of the container, where the cart stands free and Delta can get behind it.
        void MarkGearPlace()
        {
            if (goalMoved)
            {
                goalAt.y = Floor(goalAt, driver.Map.floor);
                station.MarkGoal(SupplyCart.Gear, goalAt, goalTurn);
                return;
            }
            if (container == null) return;
            Vector3 size = SupplyCart.ModelOf(SupplyCart.Gear).Outside;
            var cart = new Shape(0.2f, new Block(new Pose2(0f, SupplyCart.HandleOut * 0.5f, 0f), size.x, size.z + SupplyCart.HandleOut));
            float half = container.containerSize.x * 0.5f;                              // its +X goes out of the door
            List<Bounds> signs = FloorSigns();
            foreach (Vector2 p in GoalPlaces)
            {
                Vector3 at = GoalAt(container.transform, half, p);
                Pose2 place = Pose2.Of(at, container.transform.right), hold = place;
                hold.turn += 180f;
                hold = hold.Moved(0f, -(front + Touching + size.z * 0.5f));
                if (!cart.Fits(driver.Map, place) || !driver.Alone.Fits(driver.Map, hold)) continue;
                if (signs.Exists(b => b.SqrDistance(new Vector3(at.x, b.center.y, at.z)) < 1.44f)) continue;
                station.MarkGoal(SupplyCart.Gear, place.At(Floor(at, driver.Map.floor)), place.Rotation);
                return;
            }
        }

        // The hall's floor isn't exactly as high as the warehouse's.
        public static float Floor(Vector3 at, float floor)
        {
            RaycastHit hit;
            at.y = floor + 0.5f;
            if (Physics.Raycast(new Ray(at, Vector3.down), out hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - floor) < 0.1f) return hit.point.y;
            return floor;
        }

        // Signs that lie on the floor have no collider, so the floor plan doesn't know them.
        List<Bounds> FloorSigns()
        {
            var all = new List<Bounds>();
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                Bounds b = r.bounds;
                if (r.enabled && b.max.y > driver.Map.floor - 0.05f && b.max.y < driver.Map.floor + 0.2f && Mathf.Max(b.size.x, b.size.z) < 5f) all.Add(b);
            }
            return all;
        }

        static float Toward(Pose2 p, Vector3 to) { return Mathf.Atan2(to.x - p.x, to.z - p.z) * Mathf.Rad2Deg; }

        // Before it knows the job. It comes over right away when the game starts, and keeps its front to the player with the cart.
        IEnumerator Watch()
        {
            if (hasWatch && driver.At.Distance(watch) > 1.5f && !driver.Aside)
            {
                doing = "Coming to watch";
                driver.stop = () => Off || Power.HasErrand;
                yield return driver.GoTo(watch);
                doing = "";
                if (driver.Result == Trip.NoWay) yield return Pause(3f);
                yield break;
            }
            SupplyCart pushed = station.Pushed;
            if (pushed != null)
            {
                Pose2 p = driver.At;
                float to = Toward(p, pushed.transform.position);
                if (Mathf.Abs(Mathf.DeltaAngle(p.turn, to)) > 12f && driver.Map.Ready && Roomy(p)) { yield return driver.Face(to); yield break; }
            }
            yield return Stand(0.25f);
        }

        bool Roomy(Pose2 p)
        {
            foreach (Block b in CartBlocks()) if (b.Away(p.x, p.z) < driver.Alone.Reach + 0.2f) return false;
            return driver.Map.Room(p.x, p.z) > driver.Alone.Reach + 0.05f;
        }

        // Nothing to do: it waits where it can see the carts. Only a break is spent at its station.
        IEnumerator Rest()
        {
            idle += 0.5f;
            RollFilled();
            bool far = onBreak || !hasWatch || Time.time < noWatchUntil;
            Pose2 place = far ? home : watch;
            if (driver.At.Distance(place) > 0.6f && Time.time > restAgain && !driver.Aside)
            {
                doing = far ? "Going to my station" : "On my way back";
                bool rest = onBreak;
                driver.stop = () => Off || Power.HasErrand || onBreak != rest || (!onBreak && (Choose() != null || CtbsWait()));
                yield return driver.GoTo(place);
                if (driver.Result == Trip.NoWay && far) restAgain = Time.time + 20f;
                else if (driver.Result == Trip.NoWay)
                {
                    restAgain = Time.time + 20f;
                    if (driver.At.Distance(home) < driver.At.Distance(watch)) { noWatchUntil = Time.time + 60f; restAgain = 0f; }        // it is in the hangar: not in somebody's way there
                }
                yield break;
            }
            doing = Time.time < noWayUntil ? noWay : unknown != null ? "Where does this go? " + unknown : Power.Charging ? "Charging" : somethingLeft ? "Filling up the carts" : "Waiting for carts";
            yield return Stand(0.5f);
        }

        float restAgain, noWayUntil, noWatchUntil;
        readonly float[] fullUntil = new float[2];      // no place for another cart: in the packing area, at the racks
        bool asked;                             // the player has read what it wants to be shown
        bool somethingLeft;                     // carts that it will take when they are fuller
        string unknown, noWay;                  // what the player should know while it waits

        static IEnumerator Pause(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

        // ---------------------------------------------------------------- the job

        // A place for this kind that it has seen, or for one that goes to the same area.
        CartHabits.Spot Seen(SupplyCart c)
        {
            CartHabits.Spot s = habits.SpotOf(KindOf(c));
            if (s != null && IsGear(c) && toBob && !RightPlace(c, new Vector3(s.x, goalAt.y, s.z)))       // it learned the old place, by the container
                return new CartHabits.Spot { cart = s.cart, x = goalAt.x, z = goalAt.z, turn = goalTurn.eulerAngles.y };
            if (s != null || IsGear(c)) return s;
            string gear = SupplyCart.NameOf(SupplyCart.Gear);
            return habits.spots.FindLast(x => x.cart != gear);
        }

        // With parts from Alpha's "Mainframe" in it, nobody has to show it where a cart goes.
        bool WorkOut(SupplyCart c)
        {
            if (IsGear(c) ? !(toBob || goalMoved) : benches.Count == 0) return false;
            Vector3 at = IsGear(c) ? goalAt : byBench;           // it takes the first free place around it
            habits.Parked(KindOf(c), at.x, at.z, IsGear(c) ? goalTurn.eulerAngles.y : 0f);
            gladUntil = Time.time + 5f;
            station.Tell(RobotLesson.By(true) + Name + " knows the " + c.Name + "'s place.", 4f);
            return true;
        }

        // The cart that the player would take now, or null when they would still wait.
        SupplyCart Choose()
        {
            SupplyCart best = null;
            float most = 0f;
            unknown = null;
            somethingLeft = false;
            bool quiet = Time.time - station.LastDrop > LeftOvers;
            if (later.Count > 0) foreach (SupplyCart c in new List<SupplyCart>(later.Keys)) if (c == null || later[c] < Time.time) later.Remove(c);
            foreach (SupplyCart c in station.Carts)
            {
                if (c.Count == 0 || !c.Ready || c == station.Pushed || station.RobotHolds(c) || Echos(c) || later.ContainsKey(c)) continue;
                if (Time.time < fullUntil[IsGear(c) ? 1 : 0]) continue;
                float score = habits.Score(KindOf(c), c.Filled);
                if (station.InPlace(c))
                {
                    bool full = station.IsFull(c);
                    if (full) score += 2f;                                          // Alpha is waiting
                    else if (station.Expects(c) || (c.Filled < habits.GoesAt * 0.95f && !quiet)) { somethingLeft = true; continue; }
                }
                else
                {
                    if (RightPlace(c, c.transform.position) || PlayerAway(c.transform.position) < 5f) continue;
                    score += 1f;                                                    // somebody left it on the way
                }
                if (Seen(c) == null && !(SupplyItem.AnyWise(c) && WorkOut(c)))
                {
                    unknown = KindOf(c);
                    if (!asked) station.Tell("Show " + Name + " the " + c.Name + "'s place: " + Where(c) + "." + Why(c), IsGear(c) ? 7f : 5f);
                    asked = true;
                    continue;
                }
                if (best != null && score <= most) continue;
                best = c;
                most = score;
            }
            return best;
        }

        IEnumerator Move(SupplyCart c)
        {
            target = c;
            driver.stop = () => Off || giveUp || c == null || c == station.Pushed || (c != station.RobotHas && station.RobotHolds(c));
            yield return driver.Look();
            if (c == null) yield break;

            // how it can get hold of it: in the middle if possible, else a bit to the side
            Pose2 cart = Pose2.Of(c.transform);
            bool inPlace = station.InPlace(c), found = false;
            float wait = SupplyCart.HandleOut + 0.3f, outAgain = inPlace ? c.Made.Outside.z + 0.32f : 0f;
            Pose2 before = cart;
            List<Pose2> goals = Places(c);
            if (goals.Count == 0) { later[c] = fullUntil[IsGear(c) ? 1 : 0] = Time.time + 6f; NoWay(IsGear(c) ? (toBob ? "Bob's bay is full" : "No room at the container") : "Packing is full"); yield break; }
            doing = "Getting " + KindOf(c);
            var offs = new List<float> { 0f, 0.2f, -0.2f, 0.4f, -0.4f, 0.55f, -0.55f, 0.7f, -0.7f };
            Pose2 middle = Behind(cart, c, 0f), me = driver.At;
            if (Mathf.Abs(Mathf.DeltaAngle(middle.turn, me.turn)) < 5f && me.Distance(middle) < 2f)     // right behind it already
                offs.Insert(0, Mathf.Clamp(-Vector3.Dot(me.At(0f) - middle.At(0f), middle.Rotation * Vector3.right), -0.7f, 0.7f));
            float since = Time.time;
            foreach (float off in offs)
            {
                if (Time.time - since > 20f) break;             // it thought about it long enough. Another cart first
                Pose2 hold = Behind(cart, c, off);
                before = hold.Moved(0f, -wait);
                if (!driver.Alone.Fits(driver.Map, before) || (inPlace && !driver.Alone.Fits(driver.Map, hold.Moved(0f, -outAgain - 0.05f)))) continue;
                without = c;
                if (!inPlace)                                   // somebody left it: back out just as far as it needs to get going
                {
                    yield return driver.Look();
                    Shape both = WithCart(c, off);
                    for (outAgain = 0f; outAgain < 2f; outAgain += 0.2f) if (both.Fits(driver.Map, hold.Moved(0f, -outAgain))) break;
                    if (outAgain >= 2f || !driver.Alone.Fits(driver.Map, hold.Moved(0f, -outAgain - 0.05f))) { without = null; yield return driver.Look(); continue; }
                }
                // first: could it get away with the cart?
                foreach (Pose2 p in goals)
                {
                    yield return driver.Check(WithCart(c, off), hold.Moved(0f, -outAgain), Behind(p, c, 0f));
                    if (driver.Result != Trip.NoWay) break;
                }
                without = null;
                if (driver.Result == Trip.NoWay) { yield return driver.Look(); continue; }
                side = off;
                yield return driver.GoTo(before);
                if (driver.Result == Trip.Stopped || c == null) yield break;
                found = driver.Result == Trip.Arrived;
                if (found) break;                               // else it fits there, but there is no way in
                yield return driver.Look();
            }
            if (!found) { NotNow(c); if (IsStuck(c)) yield return SetFree(c, goals); yield break; }
            stuck.Remove(c);
            if (c == null || c == station.Pushed || Pose2.Of(c.transform).Distance(cart) > 0.05f) yield break;

            PassThroughCarts();
            yield return driver.Straight(wait);
            if (driver.Result != Trip.Arrived || !station.RobotTakes(c)) { yield return BackOff(wait + 0.2f); yield break; }
            noWayUntil = 0f;
            pushes = true;
            yield return Bring(c, outAgain);
        }

        // It holds the cart, and brings it where it belongs.
        IEnumerator Bring(SupplyCart c, float outAgain)
        {
            driver.speed = Mathf.Lerp(SpeedEmpty, SpeedFull, c.Filled);
            string bringing = IsGear(c) ? (toBob ? "Gear to Bob" : "Gear to the container") : KindOf(c) + " to packing";
            doing = bringing;
            if (outAgain > 0f) yield return driver.Straight(-outAgain, 0.8f);
            if (Lost(c)) { yield return HandOver(c); yield break; }

            driver.shape = WithCart(c, side);
            for (int tries = 0; ; tries++)
            {
                yield return driver.Look(tries % 2 == 1);
                List<Pose2> places = Places(c);
                foreach (Pose2 p in places)
                {
                    yield return driver.GoTo(Behind(p, c, 0f), false);
                    if (driver.Result != Trip.NoWay) break;
                    yield return driver.Look();
                }
                if (Lost(c)) { yield return HandOver(c); yield break; }
                if (places.Count > 0 && driver.Result == Trip.Arrived) break;
                doing = places.Count == 0 ? "No room for this cart" : "I can't get through";
                yield return Pause(3f);
                if (Lost(c)) { yield return HandOver(c); yield break; }
                doing = bringing;
                if (tries < 7) continue;
                LeaveCart();                                    // it doesn't wait here forever. It gets the cart again later, or the player does
                NoWay("I can't get through");
                yield return BackOff(0.7f);
                yield break;
            }
            pushes = false;
            station.RobotLeaves();
            driver.shape = driver.Alone;
            AIHelper.Report(Name + " brought the " + c.Name + " (" + Packing.CtbBag.Items(c.Count) + ") " + (IsGear(c) ? (toBob ? "to Bob's bay" : "to the cargo container") : "to the packing area"));
            doing = "There you go!";
            yield return BackOff(0.7f);
        }

        void NoWay(string why) { noWay = why; noWayUntil = Time.time + 13f; driver.Blocked(); }

        // It can't get there now, maybe later.
        void NotNow(SupplyCart c)
        {
            later[c] = Time.time + 12f;
            NoWay("I can't reach " + KindOf(c));
        }

        // How often it couldn't reach a cart that stands somewhere on the way.
        readonly Dictionary<SupplyCart, int> stuck = new Dictionary<SupplyCart, int>();

        bool IsStuck(SupplyCart c)
        {
            if (c == null || station.InPlace(c)) return false;
            int n;
            stuck.TryGetValue(c, out n);
            stuck[c] = ++n;
            return n >= 3 && PlayerAway(c.transform.position) > 5f && c != station.Pushed && !station.RobotHolds(c);
        }

        // Nobody can get behind it, between the other carts and a wall. It goes to the closest place from where Delta can push it away.
        IEnumerator SetFree(SupplyCart c, List<Pose2> goals)
        {
            without = c;
            yield return driver.Look();
            Pose2 was = Pose2.Of(c.transform);
            Shape both = WithCart(c, 0f), roomy = new Shape(0.06f, new Block(new Pose2(0f, 0f, 0f), c.Made.Outside.x, c.Made.Outside.z));
            driver.Map.Spread(driver.At.x, driver.At.z, driver.Alone.Slim * 0.95f);
            var all = new List<KeyValuePair<float, Pose2>>();
            for (int turned = 0; turned < 4; turned++)
                for (int i = -16; i <= 16; i++)
                    for (int k = -16; k <= 16; k++)
                    {
                        Pose2 p = was.Moved(i * 0.25f, k * 0.25f);
                        p.turn += turned * 90f;
                        all.Add(new KeyValuePair<float, Pose2>(was.Distance(p) + (turned == 0 ? 0f : 0.5f), p));
                    }
            all.Sort((a, b) => a.Key.CompareTo(b.Key));
            var maybe = new List<Pose2>();
            foreach (KeyValuePair<float, Pose2> t in all)
            {
                if (was.Distance(t.Value) < 0.3f || maybe.Exists(m => m.Distance(t.Value) < 0.45f && Mathf.Abs(Mathf.DeltaAngle(m.turn, t.Value.turn)) < 5f)) continue;
                Pose2 hold = Behind(t.Value, c, 0f), before = hold.Moved(0f, -SupplyCart.HandleOut - 0.3f);
                if (!driver.Map.Reached(before.x, before.z) || !driver.Alone.Fits(driver.Map, before) || !roomy.Fits(driver.Map, t.Value) || !both.Fits(driver.Map, hold)) continue;
                maybe.Add(t.Value);
                if (maybe.Count >= 10) break;
            }
            bool free = false;
            Pose2 goes = was;
            foreach (Pose2 p in maybe)
            {
                Pose2 hold = Behind(p, c, 0f);
                setsDown = Round(p, c);                         // would it get to the handle there, with the cart in the way?
                yield return driver.Check(driver.Alone, driver.At, hold.Moved(0f, -SupplyCart.HandleOut - 0.3f));
                setsDown = null;
                if (driver.Result == Trip.NoWay) continue;
                foreach (Pose2 g in goals)
                {
                    yield return driver.Check(both, hold, Behind(g, c, 0f));
                    free = driver.Result != Trip.NoWay;
                    if (free) break;
                }
                goes = p;
                if (free) break;
            }
            without = null;
            if (free && c != null && !Off && c != station.Pushed && !station.RobotHolds(c) && !station.InPlace(c) && Pose2.Of(c.transform).Distance(was) < 0.05f && PlayerAway(c.transform.position) > 5f && PlayerAway(goes.At(0f)) > 2f)
            {
                c.transform.SetPositionAndRotation(goes.At(c.transform.position.y), goes.Rotation);
                Physics.SyncTransforms();
                stuck.Remove(c);
                later.Remove(c);
                station.Tell("The " + c.Name + " was stuck between the others. It's free again.", 5f);
            }
            yield return driver.Look();
        }

        // Somebody took the cart, or took Delta.
        bool Lost(SupplyCart c) { return giveUp || c == null || Off || station.RobotHas != c; }

        // "Take over from Delta": it lets go and makes room at the handle.
        IEnumerator HandOver(SupplyCart c)
        {
            bool asked = giveUp;
            LeaveCart();
            if (!asked || Off) yield break;
            doing = "All yours!";
            yield return BackOff(1.6f);
            yield return Pause(1.5f);
        }

        // Straight back, as far as there is room.
        IEnumerator BackOff(float metres)
        {
            driver.stop = () => Off;
            driver.shape = driver.Alone;
            yield return driver.Look();
            float free = 0f;
            Pose2 p = driver.At;
            while (free < metres && (free < 0.35f || driver.Alone.Fits(driver.Map, p.Moved(0f, -free - 0.1f)))) free += 0.1f;
            yield return driver.Straight(-free, 0.8f);
        }

        // Its round body is bigger than it looks, and would push against the handles above it.
        void PassThroughCarts()
        {
            foreach (SupplyCart c in station.Carts)
                foreach (Collider k in c.GetComponents<Collider>()) Physics.IgnoreCollision(body, k, true);
        }

        // Where the cart may go: where the player put it, or right beside that when it is taken. The best one first.
        List<Pose2> Places(SupplyCart c)
        {
            var best = new List<Pose2>();
            if (Seen(c) == null) return best;
            Shape both = WithCart(c, 0f), roomy = new Shape(0.2f, new Block(new Pose2(0f, 0f, 0f), c.Made.Outside.x, c.Made.Outside.z));
            driver.Map.Spread(driver.At.x, driver.At.z, driver.Alone.Slim * 0.95f);
            foreach (KeyValuePair<float, Pose2> t in Around(c))
            {
                Pose2 p = t.Value, hold = Behind(p, c, 0f);
                if (PackRobot.Instance != null && PackRobot.Instance.NeedsFree(p, c.Made.Outside)) continue;      // it works there
                if (!RightPlace(c, p.At(0f)) || !driver.Map.Reached(hold.x, hold.z) || best.Exists(b => b.Distance(p) < 0.9f)) continue;
                if (t.Key > 0.01f && !roomy.Fits(driver.Map, p)) continue;
                if (!both.Fits(driver.Map, hold) || !driver.Alone.Fits(driver.Map, hold.Moved(0f, -0.6f))) continue;
                best.Add(p);
                if (best.Count == 6) break;
            }
            return best;
        }

        // Where the player put such a cart, and everything around that, with how far off it is. The closest first.
        List<KeyValuePair<float, Pose2>> Around(SupplyCart c)
        {
            CartHabits.Spot s = Seen(c);
            var tries = new List<KeyValuePair<float, Pose2>>();
            if (s == null) return tries;
            Pose2 spot = new Pose2(s.x, s.z, s.turn);
            for (int turned = 0; turned < 4; turned++)
                for (int i = -14; i <= 14; i++)
                    for (int k = -14; k <= 14; k++)
                    {
                        Pose2 p = spot.Moved(i * 0.3f, k * 0.3f);
                        p.turn += turned * 90f;
                        tries.Add(new KeyValuePair<float, Pose2>(spot.Distance(p) + turned * 1.5f, p));
                    }
            tries.Sort((a, b) => a.Key.CompareTo(b.Key));
            return tries;
        }
    }
}
