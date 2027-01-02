using System;
using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Saving;
using LLASO.Storage;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    // Echo carries the full rolling racks to the container. It learns like Delta: it watches the player bring racks in, and after three
    // good ones in a row it does the job alone. It works in another way, though. Delta pushes one cart. Echo doesn't push:
    //   the rack stands up on its long legs, Echo drives under it, and lifts it with its plate
    //   two racks fit on its back, so it fetches a second one when there is one
    //   a load on its back doesn't slow it down much, and it can go under a rack from both sides
    // It is too wide for the container's door. It puts the racks on the two loading spots, and the rails pull them in.
    //
    // It also does everything that Delta does, as soon as Delta has learned it: the sorted carts (RackRobot.Carts) and the packed CTBs
    // (RackRobot.Ctbs). It is slower than Delta in everything, and takes twice as much at once.
    //
    // ParkedRobot adds this when the game starts, so there is nothing to set up in the scene. EchoBotRemoteControl stays as it
    // is. While somebody steers Echo from the computer, this script keeps its hands off, and the racks stay on its back.
    [DefaultExecutionOrder(217)]
    public partial class RackRobot : MonoBehaviour, ITalkingRobot
    {
        public const int Version = 6;
        public const string Name = "Echo";
        public static RackRobot Instance { get; private set; }

        // ---- the numbers to play with ----
        const int GoodOnesInARow = 3;
        // Three quarters of Delta's speed. Delta: 2.8 alone and with CTBs, 2.1 to 1.4 with a cart
        const float SpeedAlone = 2.1f, SpeedLoaded = 1.9f, SpeedUnder = 0.9f;       // SpeedLoaded: with racks
        const float LeftOvers = 60f;                            // seconds without anything new on a rack: then a half empty one goes too
        const float StraightAway = 6f;                          // seconds for one that is full
        const float LegTime = 0.4f, RiseTime = 1.3f;            // the legs slide out, and push the rack up
        const float PlateSpeed = 0.18f;
        const float Clear = 0.06f, Lift = 0.09f;                // from its back to the rack above it, and how far the plate goes up
        const float Margin = 0.05f, Side = 0.2f;
        const float ToMiddle = 0.3f;
        const float Slot = CargoRack.Width * 0.5f + 0.01f;      // from its middle to the middle of a rack on its back

        // On its back: the front place and the back place. "turned": 1 when the rack's right side is at Echo's front, else -1.
        class Load { public CargoRack rack; public int place, turned; }

        CartStation station;
        LoadingStation racks;
        Transform warehouse;
        EchoBotRemoteControl bot;
        CharacterController body;
        RobotDriver low, high;                                  // the same robot, planned as high as it is alone, and with racks on its back
        RobotSign sign;
        Bounds size;                                            // in metres, seen from the robot
        Pose2 home, wait;
        bool hasWait;
        readonly List<Pose2> noWait = new List<Pose2>();        // it couldn't get there
        float waitFrom, wideness, tallness;

        [Serializable]
        class Memory { public RobotLesson lesson; public List<float> goesAt = new List<float>(); }
        Memory memory = Fresh();

        readonly List<Load> loads = new List<Load>();
        readonly HashSet<CargoRack> counted = new HashSet<CargoRack>();             // the same one twice is no new lesson
        readonly Dictionary<CargoRack, float> later = new Dictionary<CargoRack, float>();       // not before this time
        class Standing { public CargoRack rack; public int spot; }
        readonly List<Standing> standing = new List<Standing>();                    // on their long legs, until Echo is out of the way
        float plate;                                            // metres above where the model has it
        ModelParts parts;
        Transform model;
        Material[] worn;
        readonly List<Renderer> whole = new List<Renderer>();
        bool onBreak, asked;                                    // asked: it has looked for a second rack on this trip
        string doing = "", waitsFor = "";
        float oopsUntil, gladUntil, restAgain, thinks;
        int trips, carried;

        static Memory Fresh() { return new Memory { lesson = new RobotLesson { robot = Name, job = "Carry the racks to the container", need = GoodOnesInARow } }; }

        public RobotLesson Lesson { get { return memory.lesson; } }
        public string Doing { get { return doing; } }
        public RobotDriver Driver { get { return Loaded ? high : low; } }
        public RobotPower Power { get; private set; }
        public int Riding { get { return loads.Count; } }
        public int Trips { get { return trips; } }              // since the game started, and the racks it brought on them
        public int Carried { get { return carried; } }
        public float Plate { get { return plate; } }
        public bool Works { get { return Lesson.known && !onBreak && !Off; } }       // with the racks
        // It does Delta's job too. It knows it from Delta, so the player shows it only once.
        public bool Helps { get { return KnowsCarts && !onBreak && !Off; } }
        static bool KnowsCarts { get { return CartRobot.Instance != null && CartRobot.Instance.Lesson.known; } }
        bool Loaded { get { return loads.Count > 0 || carts.Count > 0 || bags.Count > 0; } }
        public Breakable Health { get; private set; }           // it breaks down now and then (Breakdowns)
        bool Off { get { return bot.IsControlled || Health.Broken || Health.Lifted; } }       // it can't work now

        // How full a rack is when the player rolls it away, from 0 to 1. Echo copies that.
        public float GoesAt
        {
            get
            {
                if (memory.goesAt.Count == 0) return 0.5f;
                float sum = 0f;
                foreach (float f in memory.goesAt) sum += f;
                return Mathf.Clamp(sum / memory.goesAt.Count, 0.1f, 0.85f);
            }
        }

        // ---------------------------------------------------------------- setting up

        // False when there are no rolling racks, or no Echo.
        public static bool StartUp(CartStation station, TMP_FontAsset font)
        {
            EchoBotRemoteControl bot = FindFirstObjectByType<EchoBotRemoteControl>();
            GameObject w = DeliveryManager.Instance != null ? GameObject.Find(DeliveryManager.Instance.warehouseName) : null;
            if (bot == null || w == null || bot.GetComponent<CharacterController>() == null || LoadingStation.Instance == null || FindFirstObjectByType<GridContainer>() == null) return false;
            RackRobot r = station.gameObject.AddComponent<RackRobot>();
            r.station = station;
            r.racks = LoadingStation.Instance;
            r.warehouse = w.transform;
            r.bot = bot;
            r.SetUp(font);
            Instance = r;
            return true;
        }

        void SetUp(TMP_FontAsset font)
        {
            body = bot.GetComponent<CharacterController>();
            NotItself();
            size = ParkedRobot.Measure(bot.transform);
            wideness = body.radius;
            tallness = body.height;
            Power = RobotPower.Add(bot, Name, gameObject, () => Loaded);
            Power.placed = NotItself;                           // Unity forgets it when a collider was off
            Power.keep = KeepState;
            Power.back = BackState;
            home = Power.Station;
            Health = Breakdowns.Add(new Breakable(Name, bot, body, null, size.center, size.size, () => Works || Helps, () => Loaded || standing.Count > 0 || Lifting));
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign = new RobotSign(bot.transform, Name, SignHeight(size), GoodOnesInARow, cube.GetComponent<MeshRenderer>().sharedMaterial, font, transform, true);
            cube.SetActive(false);
            Destroy(cube);
            racks.PlayerMoved += PlayerMoved;
            racks.PlayerStored += PlayerStored;
            RobotTalk.All.Add(this);
        }

        static float SignHeight(Bounds size) { return size.max.y + 0.4f; }

        // LLASO > Transform to Play Mode: its sign.
        public static void ShowInScene(PlayLook show, TMP_FontAsset font)
        {
            EchoBotRemoteControl echo = FindFirstObjectByType<EchoBotRemoteControl>();
            if (echo == null || echo.GetComponent<CharacterController>() == null || FindFirstObjectByType<LoadingStation>() == null || FindFirstObjectByType<GridContainer>() == null) return;
            RobotSign.ShowInScene(show, show.Group(Name), echo.transform, Name, SignHeight(ParkedRobot.Measure(echo.transform)), GoodOnesInARow, font, null, true);
        }

        void Start()
        {
            GameSave.Also(Name, () => JsonUtility.ToJson(memory), Remember);
            StartCoroutine(Alive());
            Debug.Log("Echo: rack lessons version " + Version + " are running. It learns after " + Lesson.need + " good racks in a row.");
        }

        // With an empty text it forgets everything.
        void Remember(string text)
        {
            Memory m = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<Memory>(text);
            memory = m != null && m.lesson != null && m.goesAt != null ? m : Fresh();
            Lesson.need = GoodOnesInARow;
            if (!Lesson.known) Lesson.inARow = Mathf.Clamp(Lesson.inARow, 0, Lesson.need - 1);
        }

        void OnDestroy()
        {
            if (racks != null) { racks.PlayerMoved -= PlayerMoved; racks.PlayerStored -= PlayerStored; }
            if (sign != null) sign.Remove();
            if (parts != null) parts.Remove();
            RobotTalk.All.Remove(this);
            if (Instance == this) Instance = null;
        }

        // All racks are about to be replaced (a saved game, or a new mission).
        public void StartFresh()
        {
            StopAllCoroutines();
            ForgetCarts();
            ForgetCtbs();
            if ((loads.Count > 0 || standing.Count > 0) && !bot.IsControlled)
                Place(home, bot.transform.position.y);          // racks may come where it stands now
            loads.Clear();
            counted.Clear();
            later.Clear();
            standing.Clear();
            asked = false;
            plate = restAgain = oopsUntil = gladUntil = 0f;
            doing = waitsFor = "";
            body.stepOffset = 0.05f;
            if (low != null && low.Map.Ready && high.Map.Ready) { low.Reset(); high.Reset(); Use(low); }
            else                                                // it was still measuring
            {
                low = high = null;
                RobotDriver.Forget(bot.transform);
            }
            hasWait = false;
            noWait.Clear();
            if (isActiveAndEnabled) StartCoroutine(Alive());
        }

        // From a saved game: the rack was on its back. Echo goes back to where it stood with it.
        public void TakeBack(CargoRack r, int place, int turned)
        {
            place = place > 0 ? 1 : -1;
            turned = turned > 0 ? 1 : -1;
            if (bot.IsControlled || loads.Exists(l => l.place == place)) return;
            Pose2 p = Pose2.Of(r.transform);
            p.turn += 90f * turned;
            p = p.Moved(0f, -place * Slot);
            if (loads.Count == 0) Place(new Pose2(p.x, p.z, p.turn), r.transform.position.y);
            r.Carried = true;
            r.Floor = r.transform.position.y;
            r.LetThrough(body);
            racks.EchoHas(r);
            Load l0 = new Load { rack = r, place = place, turned = turned };
            loads.Add(l0);
            Ride(l0);
        }

        void Place(Pose2 p, float y)
        {
            body.enabled = false;
            bot.transform.SetPositionAndRotation(p.At(y), p.Rotation);
            body.enabled = true;
            NotItself();
            foreach (Load l in loads) if (l.rack != null) l.rack.LetThrough(body);
        }

        // It doesn't bump into its own model.
        void NotItself()
        {
            foreach (Collider c in bot.GetComponentsInChildren<Collider>()) if (c != body && c.enabled && body.enabled) Physics.IgnoreCollision(body, c, true);
        }

        // ---------------------------------------------------------------- watching the player

        void PlayerMoved(CargoRack r)
        {
            if (Lesson.known || r.Spot < LoadingStation.BaySpot) return;
            memory.goesAt.Add(Mathf.Clamp01(r.Load / CargoRack.Limit));
            if (memory.goesAt.Count > 8) memory.goesAt.RemoveAt(0);
        }

        void PlayerStored(CargoRack r, bool stuck, int side)
        {
            if (!counted.Add(r) || Lesson.known) return;
            if (stuck)
            {
                Lesson.Mistake();
                oopsUntil = Time.time + 5f;
                station.Tell(Name + " is confused: an earlier day is stuck behind it.", 5f);
                return;
            }
            bool wise = SupplyItem.AnyWise(r);
            if (Lesson.Good(wise))
            {
                gladUntil = Time.time + 5f;
                station.Tell(RobotLesson.By(wise) + Name + " can carry racks now!", 5f);
                AIHelper.Report("Taught the robot " + Name + " to carry the rolling racks to the container.");
            }
            else AIHelper.Report("The robot " + Name + " watched a rack roll into the container (" + Lesson.inARow + " of " + Lesson.need + ")");
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            loads.RemoveAll(l => l.rack == null);
            Slim(!bot.IsControlled);
            if (Time.time > nextRoll) { nextRoll = Time.time + 1f; MakeSpots(); }
            if (low == null) return;
            low.pace = Power.Pace(false);
            float kg = 0f, felt = 0f, lifted = 0f;
            bool inspected = false;
            foreach (Load l in loads)
            {
                kg += l.rack.Load;
                felt += l.rack.Felt;
                lifted += l.rack.Load * l.rack.Lifted;
                inspected |= l.rack.HasInspected;
            }
            high.pace = Power.Pace(true) * (bags.Count > 0 ? CtbUpgrades.Pace(OnItsBack, CtbUpgrades.EchoCtbHalf) : CtbUpgrades.Pace(felt, kg > 0f ? lifted / kg : 0f, CtbUpgrades.EchoHalf));
            if (inspected || HasInspected) Power.Holding();
        }

        // The team's round body for Echo is wider than Echo itself, and almost twice as high. It got caught on things that Echo fits past or
        // under, and Echo stood there for ever. While it drives by itself it looks with its real shape, so the round one can be small.
        void Slim(bool slim)
        {
            if (wideness <= 0f) return;
            float r = slim ? wideness * 0.5f : wideness, h = Mathf.Max(slim ? tallness * 0.5f : tallness, 2f * r);
            if (Mathf.Abs(body.radius - r) < 0.001f && Mathf.Abs(body.height - h) < 0.001f) return;
            body.radius = r;
            body.height = h;
            body.center = new Vector3(0f, h * 0.5f, 0f);
        }

        float nextRoll;

        // Both loading spots have a rack that the player filled, so Echo can't bring its own one. When nobody works on them any more, the
        // fuller one rolls in.
        void MakeSpots()
        {
            if (!Works || (loads.Count == 0 && waitsFor != SpotsInUse) || racks.SpotFree(0) || racks.SpotFree(1) || racks.RackAtDoor || standing.Count > 0) return;
            CargoRack best = null;
            for (int i = 0; i < 2; i++)
            {
                CargoRack r = racks.MayRollIn(i);
                if (r == null || Time.time - r.ChangedAt < 45f || PlayerAway(r.transform.position) < 3.5f) continue;
                if (best == null || r.Load > best.Load) best = r;
            }
            if (best == null) return;
            best.Strap(true);
            racks.RollIn(best);
        }

        void LateUpdate()
        {
            bool steered = bot.IsControlled;
            foreach (Load l in loads) Ride(l);
            RideCarts();
            RideCtbs();
            if (steered && bot.hideBodyWhileControlled) { if (model != null) model.gameObject.SetActive(false); }        // its own camera doesn't see it
            else ShowParts(plate > 0.001f);
            if (parts != null) parts.parts["Lift"].localPosition = Vector3.up * (plate / bot.transform.lossyScale.y);
            sign.Up(SignHeight(size) + (loads.Count > 0 ? CargoRack.Height + Clear : carts.Count > 0 ? 1.1f : bags.Count > 0 ? 0.6f : 0f));
            sign.Hide(steered);
            RobotTalk.Remind(this, Name, onBreak);
            if (!steered) sign.Show(Words(), Time.time < oopsUntil ? -1 : Lesson.inARow, Power);
        }

        // The parts take the place of the one-piece model as long as the plate is up.
        void ShowParts(bool show)
        {
            if (show && parts != null && !model.gameObject.activeSelf && !System.Linq.Enumerable.SequenceEqual(worn, whole[0].sharedMaterials))
            {
                parts.Remove();                                 // it got new paint in the hangar
                Destroy(model.gameObject);
                parts = null;
                whole.Clear();
            }
            if (show && parts == null)
            {
                TextAsset data = Resources.Load<TextAsset>("EchoParts");
                Renderer most = null;
                foreach (MeshRenderer r in bot.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.enabled && r.GetComponent<TextMeshPro>() == null && (most == null || r.bounds.size.sqrMagnitude > most.bounds.size.sqrMagnitude)) most = r;
                if (data == null || most == null) return;
                whole.Add(most);
                worn = most.sharedMaterials;
                model = new GameObject("Echo (lifting, made in Play)").transform;
                model.SetParent(bot.transform, false);
                parts = new ModelParts(data.bytes, most, model, "Echo ");
            }
            if (parts == null) return;
            if (model.gameObject.activeSelf == show && whole.TrueForAll(r => r == null || r.enabled != show)) return;
            model.gameObject.SetActive(show);
            foreach (Renderer r in whole) if (r != null) r.enabled = !show;
        }

        string Words()
        {
            if (Health.Broken) return Health.Words;
            if (RobotDriver.Halted) return "HALTED";
            if (Time.time < oopsUntil) return "Not like that...";
            if (Time.time < gladUntil) return "Got it!";
            RobotDriver d = low == null ? null : low.away ? high : low;
            if (d != null)
            {
                if (d.WaitsForPerson) return "After you!";
                if (d.WaitsForDoor) return "Opening the door";
                if (d.GivesWayTo != null) return RobotPower.AfterYou(d);
                if (d.SomethingInTheWay) return "Something is in the way";
                thinks = d.Planning ? thinks + Time.deltaTime : 0f;
                if (thinks > 0.4f) return "Looking for a way";
            }
            if (doing != "") return doing;
            if (Power.Charging) return "Charging";
            if (!Lesson.known) return "Watching: " + Lesson.inARow + " of " + Lesson.need;
            return onBreak ? "On a break" : waitsFor != "" ? waitsFor : "Ready";
        }

        // How far away Echo is when the player looks at it.
        public float Distance(Ray view, float reach) { return Off ? float.PositiveInfinity : RobotTalk.Distance(bot.transform, size.center, size.size, view, reach + 0.6f); }
        public bool Answers { get { return Lesson.known || KnowsCarts; } }
        public string Prompt { get { return !Answers ? Name + " is watching. Roll a rack into the container." : onBreak ? "Back to work, " + Name : "Take a break, " + Name; } }
        public void Use(bool wantsCart) { if (RobotTalk.Break(this, Name, onBreak)) onBreak = !onBreak; }

        // ---------------------------------------------------------------- its shape, and where things are

        Shape Itself { get { return new Shape(Margin, new Block(new Pose2(size.center.x, size.center.z, 0f), size.size.x, size.size.z)); } }
        float Deck { get { return size.max.y; } }
        float DeckAt(float up) { return bot.transform.position.y + Deck + up; }

        // The floor plan counts for one of the two. The other one isn't in anybody's way.
        void Use(RobotDriver d) { low.away = d != low; high.away = d != high; }

        void Ride(Load l)
        {
            Pose2 p = Pose2.Of(bot.transform).Moved(0f, l.place * Slot);
            p.turn -= 90f * l.turned;                           // the rack's right side looks to Echo's front, or to its back
            l.rack.transform.SetPositionAndRotation(p.At(DeckAt(plate)), p.Rotation);
            l.rack.Floor = bot.transform.position.y;
            l.rack.OnEcho = l.place;
            l.rack.TurnedOnEcho = l.turned;
        }

        bool Mine(Collider c)
        {
            CargoRack r = c.GetComponentInParent<CargoRack>();
            return r != null && ((r.Carried && !standing.Exists(s => s.rack == r && !Under(s))) || r == without || (clearing[0] && r == racks.EmptyAt(0)) || (clearing[1] && r == racks.EmptyAt(1)));
        }

        CargoRack without;                                      // it thinks about the way without this one
        readonly bool[] clearing = new bool[2];                 // the empty racks there will be gone when it comes

        // A rack stands on its long legs for it, but isn't on its back yet.
        bool Lifting { get { foreach (CargoRack r in racks.Racks) if (r != null && r.Carried) return true; return false; } }

        // The floor plans are only measured when it needs them.
        IEnumerator Prepare()
        {
            if (low == null)
            {
                Bounds around = new Bounds(bot.transform.position, Vector3.zero);
                foreach (string n in new[] { "PackingArea", "LoadingArea" })
                {
                    Transform area = warehouse.Find(n);
                    if (area != null) foreach (Transform t in area) around.Encapsulate(t.position);
                }
                around.Encapsulate(racks.Container.position);
                around.Encapsulate(home.At(around.center.y));
                around.Expand(new Vector3(20f, 0f, 20f));
                Bounds far = around;
                RobotPower.AddPlaces(ref far);
                Func<List<Block>> carts = () => { List<Block> all = ParkedRobot.CartBlocks(station, false); if (planned.HasValue) all.Add(planned.Value); return all; };
                RobotDriver a = new RobotDriver(bot.transform, body, new RobotMap(far, warehouse.position.y, Deck + 0.05f), Itself) { others = carts, ignore = Mine };
                RobotDriver b = new RobotDriver(bot.transform, body, new RobotMap(around, warehouse.position.y, Deck + CargoRack.Height + Clear + 0.08f), Itself) { others = carts, ignore = Mine, away = true };
                Power.Driver = a;
                low = a;
                high = b;
            }
            if (!low.Map.Ready) yield return low.Map.Measure();
            if (!high.Map.Ready) yield return high.Map.Measure();
            if (!hasWait) yield return FindWaitPlace();
        }

        // In the hall, where it sees the container's door and isn't in anybody's way. When things stand on all of the good places, it takes
        // any other one near there.
        IEnumerator FindWaitPlace()
        {
            yield return low.Look();
            waitFrom = Time.time;
            Transform c = racks.Container;                      // its +X goes out of the door
            var places = new List<Vector2> { new Vector2(7.6f, 4.2f), new Vector2(7.6f, -4.2f), new Vector2(8.6f, 5.2f), new Vector2(8.6f, -5.2f), new Vector2(6.6f, 6f), new Vector2(6.6f, -6f), new Vector2(10f, 3f), new Vector2(10f, -3f), new Vector2(5f, 7f), new Vector2(5f, -7f) };
            for (float far = 6f; far < 20f; far += 1f) for (float side = 0f; side < 17f; side += 1f) { places.Add(new Vector2(far, side)); places.Add(new Vector2(far, -side)); }
            Pose2 me = low.At;
            low.Map.Spread(me.x, me.z, low.Alone.Slim * 0.9f);  // where it can get to from here
            foreach (Vector2 p in places)
            {
                Vector3 at = c.TransformPoint(new Vector3(p.x, 0f, p.y));
                if (low.Map.Room(at.x, at.z) < low.Alone.Reach + 0.2f || noWait.Exists(w => w.Distance(new Pose2(at.x, at.z, 0f)) < 2f) || !low.Map.Reached(at.x, at.z)) continue;
                wait = new Pose2(at.x, at.z, 0f);
                wait.turn = Toward(wait, c.TransformPoint(new Vector3(2f, 0f, 0f)));
                hasWait = true;
                yield break;
            }
            wait = home;                                        // it looks again in a moment
            hasWait = true;
            noWait.Clear();
        }

        static float Toward(Pose2 p, Vector3 to) { return Mathf.Atan2(to.x - p.x, to.z - p.z) * Mathf.Rad2Deg; }
        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }
        static float PlayerAway(Vector3 at) { Camera cam = Camera.main; return cam != null ? Flat(cam.transform.position - at) : 100f; }
        static IEnumerator Pause(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

        // ---------------------------------------------------------------- its day

        // An error in the middle of a job would leave it standing there for the rest of the game. So it is written in the Console, and Echo
        // starts its day again.
        IEnumerator Alive()
        {
            while (true)
            {
                var steps = new Stack<IEnumerator>();
                steps.Push(Life());
                while (steps.Count > 0)
                {
                    object next = null;
                    bool more;
                    try
                    {
                        more = steps.Peek().MoveNext();
                        if (more) next = steps.Peek().Current;
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e, this);
                        break;
                    }
                    if (!more) { steps.Pop(); continue; }
                    IEnumerator inner = next as IEnumerator;
                    if (inner != null) steps.Push(inner);
                    else yield return next;
                }
                without = null;
                planned = puts = null;
                clearing[0] = clearing[1] = asked = false;
                for (int i = 0; i < 2; i++) if (!standing.Exists(s => s.spot == i)) racks.KeepNot(i);
                foreach (CargoRack r in racks.Racks)            // the one it was about to lift
                    if (r != null && r.Carried && r.OnEcho == 0 && !standing.Exists(s => s.rack == r)) SetDown(r, -1);
                yield return Pause(2f);
            }
        }

        IEnumerator Life()
        {
            yield return null;                                  // the racks and the saved game first
            yield return Prepare();
            int turn = -1;
            while (true)
            {
                if (turn == Time.frameCount) yield return null;         // never twice in one frame: that would freeze the whole game
                turn = Time.frameCount;
                doing = "";
                low.polite = false;
                if (Off) { yield return null; continue; }
                Standing over = standing.Find(Under);
                if (over != null) { yield return GetOut(over.rack); continue; }
                if (loads.Count > 0)
                {
                    yield return Prepare();
                    // a second one, when it is ready too
                    CargoRack more = loads.Count == 1 && !asked && Works && racks.SpotFree(0) && racks.SpotFree(1) ? Choose() : null;
                    asked = true;
                    if (more != null) { yield return Fetch(more); continue; }
                    yield return Deliver();
                    continue;
                }
                if (carts.Count > 0) { yield return WithCarts(); continue; }
                if (bags.Count > 0) { yield return BringCtbs(); continue; }
                if (Power.Lost)
                {
                    Alone();
                    yield return Power.FindBack(low, SpeedAlone, () => Off, s => doing = s);
                    body.stepOffset = 0.05f;
                    continue;
                }
                if (Power.HasErrand)
                {
                    doing = "On my way";
                    yield return Prepare();
                    Alone();
                    yield return Power.Errand(low, SpeedAlone, () => Off, s => doing = s);
                    body.stepOffset = 0.05f;
                    continue;
                }
                if (Works)
                {
                    CargoRack next = Choose();
                    if (next != null)
                    {
                        yield return Prepare();
                        asked = false;
                        yield return Fetch(next);
                        continue;
                    }
                }
                if (Helps)
                {
                    SupplyCart cart = NextCart();
                    if (cart != null)
                    {
                        yield return Prepare();
                        oneMore = true;
                        yield return FetchCart(cart);
                        continue;
                    }
                    if (CtbsWait()) { yield return GetCtbs(); continue; }
                }
                something = false;                              // what it thought of a moment ago isn't there any more
                yield return Rest();
            }
        }

        void Alone()
        {
            Use(low);
            low.shape = low.Alone;
            low.speed = SpeedAlone;
            low.stop = () => Off;
            body.stepOffset = 0.2f;                             // over the door sills
        }

        void WithLoad(float speed)
        {
            Use(high);
            high.heavy = true;                                  // the others let it through
            high.shape = high.Alone;
            high.speed = speed;
            high.stop = () => Off;
            body.stepOffset = 0.2f;
        }

        // It waits where it sees the container's door, from the start of the game. It only goes to its station for a break.
        IEnumerator Rest()
        {
            bool stay = !onBreak;
            Pose2 now = Pose2.Of(bot.transform);
            if (stay && Time.time - waitFrom > 15f && wait.Distance(home) < 0.1f) hasWait = false;        // there was no place
            if (!hasWait) yield return Prepare();
            if (now.Distance(stay ? wait : home) < 0.6f) low.Settled();
            if (Time.time < restAgain || low.Aside || now.Distance(stay ? wait : home) < 0.6f)
            {
                low.polite = true;
                if (!low.Asked) { yield return Pause(0.5f); yield break; }
                Alone();
                low.stop = () => Off || Power.HasErrand;
                doing = "Making room";
                yield return low.MakeRoom();
                low.polite = false;
                body.stepOffset = 0.05f;
                yield break;
            }
            Alone();
            doing = !stay ? "Going to my station" : Lesson.known ? "Going to the container" : "Coming to watch";
            low.stop = () => Off || Power.HasErrand || stay == onBreak || (Works && Choose() != null) || SomethingForDelta();
            if (stay) yield return low.GoTo(wait);
            else yield return Power.Park(low);
            body.stepOffset = 0.05f;
            if (low.Result == Trip.Arrived) noWait.Clear();
            if (low.Result != Trip.NoWay) yield break;
            restAgain = Time.time + 4f;
            if (!stay) yield break;
            if (noWait.Count > 9) noWait.Clear();
            noWait.Add(wait);                                   // something stands there now. It waits somewhere else
            hasWait = false;
        }

        // ---------------------------------------------------------------- which rack

        const string SpotsInUse = "Both spots are in use";

        // The later the day, the farther in it goes, so that one comes first.
        CargoRack Choose()
        {
            CargoRack best = null;
            waitsFor = "";
            foreach (CargoRack r in new List<CargoRack>(later.Keys)) if (r == null || later[r] < Time.time) later.Remove(r);
            int room = racks.RoomInside - loads.Count;
            foreach (CargoRack r in racks.Racks)
            {
                if (!racks.CanTake(r)) continue;
                if (room <= 0 && !racks.StaysOut(r)) { waitsFor = "The container is full"; continue; }
                if (!IsReady(r)) { if (waitsFor == "") waitsFor = "Waiting for a full rack"; continue; }
                if (later.ContainsKey(r)) { waitsFor = "I can't get under a rack"; continue; }
                if (!racks.SpotFree(0) && !racks.SpotFree(1)) { waitsFor = SpotsInUse; continue; }
                if (best == null || r.FirstDay > best.FirstDay || (r.FirstDay == best.FirstDay && (r.HasAdaptive != best.HasAdaptive ? r.HasAdaptive : r.Load > best.Load))) best = r;
            }
            return best;
        }

        // As full as the player lets it get, or nothing new comes any more.
        bool IsReady(CargoRack r)
        {
            float quiet = Time.time - r.ChangedAt;
            if (PlayerAway(r.transform.position) < 3f) return false;
            bool bay = r.Spot == LoadingStation.BaySpot;
            BobCrane bob = bay ? BobCrane.Instance : null;
            if (bob != null && !bob.NothingToDo) return false;  // he is about to put something on it
            if (r.Load >= GoesAt * 0.95f * CargoRack.Limit || (bob != null && bob.RackFull)) return quiet > StraightAway;
            return quiet > LeftOvers && !racks.TooEmpty(r);
        }

        // ---------------------------------------------------------------- getting a rack

        // One way to go under it: which way Echo looks, and on which place on its back the rack ends up.
        struct Way { public Load load; public Pose2 before; public float metres; }

        Way WayTo(CargoRack r, int place, int turned)
        {
            Way w = new Way { load = new Load { rack = r, place = place, turned = turned } };
            Pose2 stands = Pose2.Of(r.transform), under = stands;
            under.turn += 90f * turned;
            under = under.Moved(0f, -place * Slot);
            float nose = End(place);
            w.metres = place * (CargoRack.Width * 0.5f + nose + 0.22f - Slot);
            w.before = under.Moved(0f, -w.metres);
            return w;
        }

        // Is there room for the four legs, and for Echo between them?
        bool Stands(CargoRack r)
        {
            Pose2 p = Pose2.Of(r.transform);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Pose2 leg = p.Moved(x * (CargoRack.Width * 0.5f - 0.09f), z * RackLook.Legs.Out);
                    if (low.Map.Room(leg.x, leg.z) < 0.08f) return false;
                }
            return true;
        }

        // The front place counts as a detour, so a single rack leaves room for the hat.
        static float Costs(Way w, Pose2 from) { return w.before.Distance(from) + (w.load.place > 0 ? 5f : 0f); }

        IEnumerator Fetch(CargoRack r)
        {
            bool second = Riding > 0;
            RobotDriver d = second ? high : low;
            if (second) WithLoad(SpeedLoaded); else Alone();
            doing = second ? "One more" : "Getting a rack";
            d.stop = () => Off || r == null || !racks.CanTake(r);
            var ways = new List<Way>();
            foreach (int place in new[] { -1, 1 })
                if (!loads.Exists(l => l.place == place)) foreach (int turned in new[] { 1, -1 }) ways.Add(WayTo(r, place, turned));
            Pose2 me = d.At;
            ways.Sort((a, b) => Costs(a, me).CompareTo(Costs(b, me)));
            Way way = new Way();
            bool found = false;
            foreach (Way w in ways)
            {
                without = r;
                yield return low.Look();
                if (r == null) { without = null; yield break; }
                bool fits = Stands(r) && low.Alone.Fits(low.Map, w.before.Moved(0f, w.metres)) && low.Alone.Fits(low.Map, w.before.Moved(0f, w.metres * 0.5f)) && low.Alone.Fits(low.Map, w.before);
                if (fits)
                {
                    yield return high.Look();
                    // could it get away with it? To the container, for example
                    fits = high.Alone.Fits(high.Map, w.before) && high.Alone.Fits(high.Map, w.before.Moved(0f, w.metres));
                    if (fits) { clearing[0] = clearing[1] = true; yield return high.Check(high.Alone, w.before, Outside(1, w.load.place, false)); if (high.Result == Trip.NoWay) yield return high.Check(high.Alone, w.before, Outside(0, w.load.place, false)); fits = high.Result == Trip.Arrived; clearing[0] = clearing[1] = false; }
                }
                without = null;
                if (Off || r == null || !racks.CanTake(r)) yield break;
                if (!fits) continue;
                yield return d.GoTo(w.before);
                if (d.Result == Trip.Stopped || r == null) yield break;
                if (d.Result != Trip.Arrived) continue;
                way = w;
                found = true;
                break;
            }
            if (!found) { later[r] = Time.time + 15f; yield break; }

            while (BobCrane.Instance != null && !BobCrane.Instance.ClearOf(r.transform.position)) { doing = "After you, " + BobCrane.Name; yield return null; if (Off || r == null) yield break; }
            if (!racks.EchoTakes(r)) yield break;
            d.stop = () => Off || r == null;
            doing = "Up you go!";
            r.LetThrough(body);
            float floor = r.Floor, up = DeckAt(Clear) - floor;
            yield return Legs(r, floor, 1f, up);
            yield return Drive(d, way.before.Moved(0f, way.metres), SpeedUnder);
            if (r == null) yield break;
            if (!there || Off) { SetDown(r, -1); yield return Drive(d, way.before, SpeedUnder); yield break; }

            // the plate takes it, and the legs fold up
            yield return PlateTo(Clear);
            if (r == null) yield break;
            loads.Add(way.load);
            r.Strap(true);
            StartCoroutine(MakeRoom(r));
            yield return PlateTo(Lift);
            yield return FoldLegs(r);
            yield return PlateTo(0f);
            if (r == null || Off) yield break;
            WithLoad(SpeedLoaded);
            yield return Drive(high, way.before, 1.2f);
        }

        // As soon as Echo has left its old place, a new empty one can come there.
        IEnumerator MakeRoom(CargoRack r)
        {
            Block old = new Block(Pose2.Of(r.transform), CargoRack.Width, CargoRack.Depth);
            while (r != null && r.Carried && Over(old)) yield return null;
            if (r != null && r.Carried) racks.EchoHas(r);
        }

        // ---------------------------------------------------------------- the legs and the plate

        // Out first and then up, or down first and then in.
        IEnumerator Legs(CargoRack r, float floor, float reach, float up)
        {
            bool rise = reach > 0f;
            float had = r.transform.position.y - floor;
            if (rise) for (float t = 0f; t < LegTime && r != null; t += Step()) { r.Stretch(Mathf.Clamp01(t / LegTime), had); yield return null; }
            for (float t = 0f; t < RiseTime && r != null; t += Step())
            {
                float h = Mathf.Lerp(had, up, Mathf.SmoothStep(0f, 1f, t / RiseTime));
                r.Stretch(1f, h);
                At(r, floor + h);
                yield return null;
            }
            if (!rise) for (float t = 0f; t < LegTime && r != null; t += Step()) { At(r, floor + up); r.Stretch(1f - Mathf.Clamp01(t / LegTime), up); yield return null; }
            if (r == null) yield break;
            At(r, floor + up);
            r.Stretch(reach, up);
        }

        static void At(CargoRack r, float y) { Vector3 p = r.transform.position; p.y = y; r.transform.position = p; }

        // Nothing moves while the halt button is pressed.
        float Step() { return RobotDriver.Halted ? 0f : Time.deltaTime * Power.Pace(true) * Power.Boost; }

        IEnumerator PlateTo(float to)
        {
            while (Mathf.Abs(plate - to) > 0.0005f) { plate = Mathf.MoveTowards(plate, to, PlateSpeed * Step()); yield return null; }
            plate = to;
        }

        // While it rides, the feet come up from the floor and go in under the rack.
        IEnumerator FoldLegs(CargoRack r) { return RidingLegs(r, false); }

        IEnumerator RidingLegs(CargoRack r, bool down)
        {
            for (float t = 0f; t < 1f && r != null; t += Step() / (LegTime + RiseTime * 0.6f))
            {
                float k = down ? t : 1f - t;
                r.Stretch(Mathf.Clamp01(k * 3f), Mathf.Clamp01((k - 1f / 3f) * 1.5f) * (DeckAt(plate) - bot.transform.position.y));
                yield return null;
            }
            if (r != null) r.Stretch(down ? 1f : 0f, down ? DeckAt(plate) - bot.transform.position.y : 0f);
        }

        // Exactly straight, and again when something was in between.
        bool there;

        IEnumerator Drive(RobotDriver d, Pose2 to, float speed)
        {
            there = false;
            for (int i = 0; i < 40; i++)
            {
                Pose2 at = d.At;
                float metres = Vector3.Dot(to.At(0f) - at.At(0f), at.Forward);
                if (Mathf.Abs(metres) < 0.01f) { there = true; yield break; }
                yield return d.Straight(metres, speed);
                if (d.Result == Trip.Stopped) yield break;
                if (d.Result == Trip.NoWay) yield return Pause(0.5f);
            }
        }

        // The rack stands on its long legs now, and Echo leaves. Spot -1: just down on the floor again.
        void SetDown(CargoRack r, int spot)
        {
            r.OnEcho = 0;
            Standing s = new Standing { rack = r, spot = spot };
            standing.Add(s);
            StartCoroutine(Down(s));
        }

        IEnumerator Down(Standing s)
        {
            CargoRack r = s.rack;
            while (r != null && Under(s)) yield return null;
            if (r != null) yield return Legs(r, r.Floor, 0f, 0f);
            while (r != null && s.spot >= 0 && InTheLane(s.spot)) yield return null;
            standing.Remove(s);
            if (r == null) yield break;
            if (s.spot >= 0) { racks.EchoBrings(r, s.spot); yield break; }
            racks.EchoLeaves(r);
            later[r] = Time.time + 15f;
        }

        bool Under(Standing s) { return s.rack != null && Over(new Block(Pose2.Of(s.rack.transform), CargoRack.Width, CargoRack.Depth)); }
        bool Over(Block b) { return Block.Gap(b, low.Alone.boxes[0].For(low.At)) < 0.05f; }

        // From the loading spot to the door: there the rack is going to roll.
        bool InTheLane(int spot)
        {
            Transform c = racks.Container;
            Vector3 at = c.InverseTransformPoint(racks.SpotAt(spot));
            Pose2 middle = Pose2.Of(c.TransformPoint(new Vector3(at.x * 0.7f, 0f, at.z * 0.5f)), c.forward);
            return Over(new Block(middle, at.x * 0.6f + CargoRack.Depth, Mathf.Abs(at.z) + CargoRack.Width));
        }

        // The player let go of Echo while it was still between the legs of a rack.
        IEnumerator GetOut(CargoRack r)
        {
            doing = "Out of the way";
            Alone();
            Pose2 me = low.At;
            float ahead = Vector3.Dot(r.transform.position - me.At(0f), me.Forward) > 0f ? -1f : 1f;
            yield return low.Straight(ahead * 0.3f, SpeedUnder);
            if (low.Result == Trip.NoWay) yield return Pause(1f);
        }

        // ---------------------------------------------------------------- bringing them to the container

        // Echo comes straight in from the hall, with the end toward the container that has the rack. "under": the rack is over its
        // loading spot, else Echo stands right in front of it. A bit to the middle, because things stand on the sides. The rails put
        // the rack straight and turn it, with its open side to the hall.
        Pose2 Outside(int spot, int place, bool under)
        {
            Transform c = racks.Container;
            Vector3 at = c.InverseTransformPoint(racks.SpotAt(spot));
            Pose2 p = Pose2.Of(c.TransformPoint(new Vector3(at.x, 0f, at.z - ToMiddle * Mathf.Sign(at.z))), c.right);          // looks into the hall
            p = p.Moved(0f, under ? Slot : CargoRack.Width * 0.5f + End(place) + Side);
            if (place > 0) p.turn += 180f;
            return p;
        }

        float End(int place) { return place > 0 ? size.max.z : -size.min.z; }

        IEnumerator Deliver()
        {
            WithLoad(SpeedLoaded);
            doing = Bringing();
            // the one for the later day goes in first, so it is farther in
            var order = new List<Load>(loads);
            order.Sort((a, b) => b.rack.FirstDay.CompareTo(a.rack.FirstDay));
            foreach (Load l in order)
            {
                int near = Outside(0, l.place, false).Distance(high.At) < Outside(1, l.place, false).Distance(high.At) ? 0 : 1;
                for (int i = 0; i < 2; i++)
                {
                    int spot = i == 0 ? near : 1 - near;
                    if (l.rack == null || standing.Exists(s => s.spot == spot) || !racks.SpotFree(spot)) continue;
                    yield return Bring(Outside(spot, l.place, false), spot);
                    if (Off) yield break;
                    if (!arrived || l.rack == null) continue;
                    while (!Off && (racks.RackAtDoor || standing.Count > 0)) { doing = "Waiting for the rails"; yield return null; }        // the last one is still on its way in
                    if (Off || l.rack == null) { racks.KeepNot(spot); yield break; }
                    yield return Drive(high, Outside(spot, l.place, true), SpeedUnder);
                    if (!there) { racks.KeepNot(spot); yield break; }
                    yield return PutDown(l, spot);
                    if (loads.Contains(l)) yield break;
                    if (loads.Count == 0) { Alone(); trips++; }
                    yield return Drive(Driver, Outside(spot, l.place, false), 1.2f);
                    body.stepOffset = 0.05f;
                    yield break;
                }
            }
            doing = !racks.SpotFree(0) && !racks.SpotFree(1) ? SpotsInUse : "I can't get through";
            yield return Pause(2f);
            if (doing != SpotsInUse && WalledIn()) yield return ComesOut();
        }

        // ---- something stands around it, and what it has on its back can't get past. Then it is put where it waits, with its load.
        const float WalledInAfter = 75f;                        // seconds
        float stuckFrom, stuckLast = -100f;

        // Ask this every time there was no way.
        bool WalledIn()
        {
            if (Time.time - stuckLast > 45f || Time.time < stuckLast) stuckFrom = Time.time;       // it did get through in between
            stuckLast = Time.time;
            return hasWait && Time.time - stuckFrom > WalledInAfter;
        }

        IEnumerator ComesOut()
        {
            Power.PutNear(wait, Power.Ground);
            high.Reset();
            low.Reset();
            stuckLast = -100f;
            noPlace = 0;
            CartStation.Instance.Tell(Name + " was walled in. It's back at the container.", 4f);
            yield return Pause(1f);
        }

        string Bringing() { return loads.Count > 1 ? "Two racks for the Moon" : "A rack for the Moon"; }

        bool arrived;

        // To the front of a loading spot. The empty rack there folds away just before it comes.
        IEnumerator Bring(Pose2 to, int spot)
        {
            arrived = false;
            clearing[spot] = true;
            const float close = 5f;
            if (high.At.Distance(to) > close)
            {
                high.stop = () => Off || high.At.Distance(to) < close;
                yield return high.GoTo(to, false);
                high.stop = () => Off;
            }
            bool kept = !Off && high.At.Distance(to) <= close && racks.Keep(spot);              // not when the player started to fill it
            if (kept) { yield return high.GoTo(to); arrived = high.Result == Trip.Arrived; }
            clearing[spot] = false;
            if (kept && !arrived) racks.KeepNot(spot);
        }

        // The plate goes up, the legs go down, and the rack stands by itself. When the player takes over, it stays on Echo's back.
        IEnumerator PutDown(Load l, int spot)
        {
            doing = "There you go!";
            yield return PlateTo(Lift);
            yield return RidingLegs(l.rack, true);
            if (l.rack == null) yield break;
            if (Off) { yield return RidingLegs(l.rack, false); yield return PlateTo(0f); racks.KeepNot(spot); yield break; }
            loads.Remove(l);
            SetDown(l.rack, spot);
            carried++;
            AIHelper.Report(Name + " brought a rack to the cargo container");
            yield return PlateTo(0f);
        }
    }
}
