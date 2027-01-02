using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.PlayMode;
using LLASO.Saving;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    // Foxtrot, the team's lift bot, on rescue duty: it fetches a broken robot from the rescue pad and brings it to the repair dock
    // in the hangar, or takes one off the floor where Bob can't reach it. It does this by itself. When it breaks down itself, nobody can
    // carry it, so it limps to its station. Its model is one piece, so while it works Resources/FoxtrotParts takes its place, which has the
    // same triangles with the forks and the clamp apart.
    [DefaultExecutionOrder(215)]            // after the other robots
    public class RescueRobot : MonoBehaviour
    {
        public const string Name = "Foxtrot";
        public static RescueRobot Instance { get; private set; }

        // ---- the numbers to play with ----
        const float Speed = 1.7f, SpeedLoaded = 1.3f, ForkSpeed = 0.35f;
        const float Margin = 0.05f;
        const float Travel = 0.12f, Lift = 0.14f;               // how high the forks are when it drives with a load, and how far it lifts it off the pad
        const int Tries = 5;
        const float LimpAfter = 25f, Limp = 0.6f;               // when it is broken itself: seconds that it waits for the player, then it goes home that slowly

        // from the model, in its own space
        const float Plate = 1.14f, ForkTop = 0.093f, ForkBottom = 0.03f, ClampBottom = 0.93f, ClampTop = 1.13f, Tip = 2.1f, Back = -1.352f, Wide = 1.53f, Tall = 2.17f;

        CartStation station;
        Transform warehouse;
        FoxtrotBotRemoteControl bot;
        CharacterController body;
        RobotDriver driver;
        RobotSign sign;
        Pose2 home;
        float scale;
        int toDock;                                             // tries to get to the repair dock

        ModelParts parts;
        Transform model;
        readonly List<Renderer> whole = new List<Renderer>();
        float forks, clamp;                                     // metres above where the model has them
        Breakable load;                                         // on the forks
        float loadDrop;                                         // while it is set down, how far it is lower than the forks
        string doing = "";
        int failed;
        float notBefore;
        const float Rush = 1.4f;                                // how much faster it drives when Charlie called it
        float stoodBy;                                          // how long it has waited at the pad
        const float StandBy = 180f;                             // seconds, then it goes home again until the robot is on the pad

        public string Doing { get { return doing; } }
        public Breakable Load { get { return load; } }
        public RobotPower Power { get; private set; }
        public RobotDriver Driver { get { return driver; } }
        public float Forks { get { return forks; } }
        public Breakable Health { get; private set; }           // it breaks down too (Breakdowns)
        bool Off { get { return bot.IsControlled || Health.Broken || Health.Lifted; } }       // it can't work now
        public bool GaveUp { get { return failed >= Tries; } }

        public static void StartUp(CartStation station, Transform warehouse, Material plain, TMP_FontAsset font)
        {
            RescueRobot r = station.gameObject.AddComponent<RescueRobot>();
            r.station = station;
            r.warehouse = warehouse;
            r.SetUp(plain, font);
            Instance = r;
        }

        void SetUp(Material plain, TMP_FontAsset font)
        {
            bot = FindFirstObjectByType<FoxtrotBotRemoteControl>();
            body = bot != null ? bot.GetComponent<CharacterController>() : null;
            if (body == null) { Debug.LogWarning("Foxtrot: no robot with FoxtrotBotRemoteControl was found, so broken robots are repaired in the warehouse."); return; }
            Center();
            NotItself();
            scale = bot.transform.lossyScale.x;
            Power = RobotPower.Add(bot, Name, gameObject, () => load != null);
            Power.placed = NotItself;                           // Unity forgets it when a collider was off
            home = Power.Station;
            Vector3 its = new Vector3(Wide, Tall, Tip - Back) * scale;            // up to the end of its forks
            Health = Breakdowns.Add(new Breakable(Name, bot, body, null, new Vector3(0f, Tall * 0.5f, (Tip + Back) * 0.5f) * scale, its, () => !Off, () => load != null || forks != 0f || clamp != 0f));
            sign = new RobotSign(bot.transform, Name, SignHeight(bot.transform), 0, plain, font, transform, true);
        }

        // It doesn't bump into its own model.
        void NotItself()
        {
            foreach (Collider c in bot.GetComponentsInChildren<Collider>()) if (c != body && c.enabled && body.enabled) Physics.IgnoreCollision(body, c, true);
        }

        // In the scene its model stands 3 m in front of its own zero, where the CharacterController is. Now it turns on the spot, and
        // nothing looks different.
        void Center()
        {
            MeshRenderer r = bot.GetComponentInChildren<MeshRenderer>();
            if (r == null || r.transform == bot.transform) return;
            Vector3 off = bot.transform.InverseTransformPoint(r.transform.position);
            off.y = 0f;
            if (r.transform.parent != bot.transform || off.magnitude < 0.02f) return;
            bool was = body.enabled;
            body.enabled = false;
            Vector3 at = bot.transform.TransformPoint(off);
            r.transform.localPosition -= off;
            bot.transform.position = at;
            body.enabled = was;
        }

        static float SignHeight(Transform bot) { return Tall * bot.lossyScale.y + 0.4f; }

        // LLASO > Transform to Play Mode: its sign.
        public static void ShowInScene(PlayLook show, TMP_FontAsset font)
        {
            FoxtrotBotRemoteControl foxtrot = FindFirstObjectByType<FoxtrotBotRemoteControl>();
            if (foxtrot == null) return;
            MeshRenderer r = foxtrot.GetComponentInChildren<MeshRenderer>();        // see Center()
            RobotSign.ShowInScene(show, show.Group(Name), r != null ? r.transform : foxtrot.transform, Name, SignHeight(foxtrot.transform), 0, font, "Ready", true);
        }

        void Start() { if (body != null) StartCoroutine(Life()); }

        void OnDestroy()
        {
            if (sign != null) sign.Remove();
            if (parts != null) parts.Remove();
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- its size

        Block Itself(float front) { return new Block(new Pose2(0f, (front + Back * scale) * 0.5f, 0f), Wide * scale, front - Back * scale); }

        Shape Alone { get { return new Shape(Margin, Itself(Tip * scale)); } }

        // How far a robot's own zero is in front of Foxtrot's, when its front touches the fork plate.
        float Ahead(Breakable b) { return Plate * scale + 0.03f + b.size.z * 0.5f + b.middle.z * Side; }
        float Side { get { return backwards ? -1f : 1f; } }
        bool backwards;                                         // it has that robot from behind, so both look the same way

        Shape With(Breakable b)
        {
            float end = Ahead(b) - b.middle.z * Side + b.size.z * 0.5f;
            Shape one = new Shape(Margin, Itself(Mathf.Max(end, Tip * scale)));
            return b.size.x <= Wide * scale ? one : new Shape(Margin, Itself(Tip * scale), new Block(new Pose2(0f, end - b.size.z * 0.5f, 0f), b.size.x, b.size.z));
        }

        // ---------------------------------------------------------------- the forks

        // The parts take the place of the model as long as the forks aren't where the model has them.
        void ShowParts(bool show)
        {
            if (show && parts == null)
            {
                TextAsset data = Resources.Load<TextAsset>("FoxtrotParts");
                Renderer most = null;
                foreach (MeshRenderer r in bot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.enabled || r.GetComponent<TextMeshPro>() != null) continue;
                    whole.Add(r);
                    if (most == null || r.bounds.size.sqrMagnitude > most.bounds.size.sqrMagnitude) most = r;
                }
                if (data == null || most == null) return;
                model = new GameObject("Foxtrot (moving, made in Play)").transform;
                model.SetParent(bot.transform, false);
                parts = new ModelParts(data.bytes, most, model, "Foxtrot ");
            }
            if (parts == null) return;
            if (model.gameObject.activeSelf == show && whole.TrueForAll(r => r == null || r.enabled != show)) return;
            model.gameObject.SetActive(show);
            foreach (Renderer r in whole) if (r != null) r.enabled = !show;
        }

        IEnumerator Forks_(float to, float clampTo)
        {
            while (Mathf.Abs(forks - to) > 0.001f || Mathf.Abs(clamp - clampTo) > 0.001f)
            {
                if (!RobotDriver.Halted && !Off)
                {
                    float step = ForkSpeed * Power.Pace(true) * Power.Boost * Time.deltaTime;
                    forks = Mathf.MoveTowards(forks, to, step);
                    clamp = Mathf.MoveTowards(clamp, clampTo, step * 2.5f);
                }
                yield return null;
            }
        }

        // The clamp stays with the forks, unless the robot on them is taller.
        float ClampFor(Breakable b, float at) { return b == null ? at : Mathf.Max(at, at + ForkTop * scale + b.size.y + 0.06f - ClampBottom * scale); }

        void LateUpdate()
        {
            if (sign == null) return;
            bool steered = bot.IsControlled;
            sign.Hide(steered);
            if (!steered) sign.Show(Words(), 0, Power);
            if (steered && bot.hideBodyWhileControlled) { if (model != null) model.gameObject.SetActive(false); }       // its own camera doesn't see it
            else ShowParts(forks != 0f || clamp != 0f || load != null);
            if (parts != null)
            {
                parts.parts["Carriage"].localPosition = Vector3.up * (forks / scale);
                parts.parts["Clamp"].localPosition = Vector3.up * (clamp / scale);
            }
            if (load == null) return;
            Pose2 p = Pose2.Of(bot.transform).Moved(0f, Ahead(load));
            if (!backwards) p.turn += 180f;
            load.Stand(p.At(bot.transform.position.y + ForkTop * scale + forks - loadDrop - load.FromFeet), p.Rotation);
        }

        string Words()
        {
            if (Health.Broken) return Health.Where == Stands.OnTheFloor && !Health.mending && doing != "" ? doing : Health.Words;
            if (RobotDriver.Halted) return "HALTED";
            if (driver != null)
            {
                if (driver.WaitsForPerson) return "After you!";
                if (driver.WaitsForDoor) return "Opening the door";
                if (driver.GivesWayTo != null) return RobotPower.AfterYou(driver);
                if (driver.SomethingInTheWay) return "Something is in the way";
            }
            return doing == "" ? "Ready" : doing;
        }

        // ---------------------------------------------------------------- its day

        IEnumerator Life()
        {
            float idle = 2f;
            yield return null;
            yield return Prepare();
            int turn = -1;
            while (true)
            {
                if (turn == Time.frameCount) yield return null;         // never twice in one frame: that would freeze the whole game
                turn = Time.frameCount;
                doing = "";
                driver.polite = false;
                Breakable b = Breakdowns.Broken;
                if (Health.Broken && !bot.IsControlled) { yield return LimpHome(); idle = 0f; continue; }
                if (Off) { yield return null; continue; }
                if (load != null && Time.time >= notBefore) { yield return Deliver(load); idle = 0f; continue; }
                if (load == null && b != null && Calls(b) && !GaveUp && Time.time - b.Since > (b.Where == Stands.OnThePad ? 1.5f : 3f) && Time.time >= notBefore)
                {
                    yield return Prepare();
                    if (Breakdowns.Broken == b && Calls(b)) yield return b.Where == Stands.OnThePad ? Fetch(b) : FetchFromFloor(b);
                    idle = 0f;
                    continue;
                }
                if (load == null && Power.Lost)
                {
                    body.stepOffset = 0.2f;
                    yield return Power.FindBack(driver, Speed, () => Off, s => doing = s);
                    body.stepOffset = 0.05f;
                    continue;
                }
                if (load == null && Power.HasErrand && (!Calls(b) || GaveUp))       // a rescue goes first, also in the seconds before it leaves
                {
                    if (forks != 0f || clamp != 0f) yield return Forks_(0f, 0f);
                    yield return Prepare();
                    driver.pace = Power.Pace(false);
                    body.stepOffset = 0.2f;
                    yield return Power.Errand(driver, Speed, () => Off || Calls(Breakdowns.Broken), s => doing = s);
                    body.stepOffset = 0.05f;
                    idle = 0f;
                    continue;
                }
                // Charlie called: it waits next to the pad while Bob is still lifting
                if (b == null) stoodBy = 0f;
                if (load == null && b != null && b.Alerted && !b.Lame && !Breakdowns.Instance.ForFoxtrot(b) && !GaveUp && stoodBy < StandBy && (b.Where == Stands.OnTheFloor || b.Where == Stands.OnTheHook))
                {
                    idle = 0f;
                    Pose2 wait = Breakdowns.Instance.PadEdge.Moved(0f, Tip * scale + 0.35f);
                    wait.turn += 180f;
                    yield return Prepare();
                    if ((driver.At.Distance(wait) > 0.4f || Mathf.Abs(Mathf.DeltaAngle(driver.At.turn, wait.turn)) > 5f) && Time.time >= notBefore)
                    {
                        doing = "Coming for " + b.name;
                        yield return Drive(wait);
                        if (driver.Result == Trip.NoWay) notBefore = Time.time + 4f;
                    }
                    doing = "Waiting for " + b.name;
                    for (float t = 0f; t < 0.25f; t += Time.deltaTime) { stoodBy += Time.deltaTime; yield return null; }
                    continue;
                }
                idle += 0.25f;
                if (load == null && (forks != 0f || clamp != 0f)) yield return Forks_(0f, 0f);
                if (load == null && idle > 2f && Time.time >= notBefore && !driver.Aside)
                {
                    if (!hasPost && !noPost) yield return FindPost();
                    Pose2 to = hasPost ? post : home;
                    if (driver.At.Distance(to) > 0.6f)
                    {
                        doing = hasPost ? "Going to the rescue pad" : "On my way back";
                        yield return Drive(to);
                        if (driver.Result == Trip.NoWay)
                        {
                            notBefore = Time.time + 4f;
                            if (hasPost) { hasPost = false; bad.Add(post); noPost = bad.Count > 6; }
                        }
                        idle = 0f;
                        continue;
                    }
                }
                driver.polite = load == null && !Off;
                if (driver.polite && driver.Asked)
                {
                    doing = "Making room";
                    body.stepOffset = 0.2f;
                    yield return driver.MakeRoom();
                    body.stepOffset = 0.05f;
                    continue;
                }
                for (float t = 0f; t < 0.25f; t += Time.deltaTime) yield return null;
            }
        }

        // Where it stands by: close to the rescue pad, at the edge of the hall and not in Bob's bay or in front of the pad.
        Pose2 post;
        bool hasPost, noPost;
        readonly List<Pose2> bad = new List<Pose2>();           // it couldn't get there

        IEnumerator FindPost()
        {
            yield return driver.Look();
            driver.Map.Spread(driver.At.x, driver.At.z, driver.Alone.Slim);
            Vector3 pad = Breakdowns.Instance.PadMiddle;
            Pose2 front = Breakdowns.Instance.PadEdge.Moved(0f, Tip * scale + 0.35f);
            float best = float.PositiveInfinity;
            var busy = new List<Vector3>();                     // the carts, the racks and the cart under Bob, and the racks at the ramp
            foreach (SupplyCart c in station.Carts) busy.Add(c.transform.position);
            if (LLASO.Storage.StorageStation.Instance != null && LLASO.Storage.StorageStation.Instance.HasBay) busy.Add(LLASO.Storage.StorageStation.Instance.GearPlace);
            LLASO.Loading.LoadingStation racks = LLASO.Loading.LoadingStation.Instance;
            if (racks != null && racks.Ready) for (int i = 0; i <= LLASO.Loading.LoadingStation.BaySpot; i++) busy.Add(racks.SpotAt(i));
            for (float x = -18f; x <= 18f; x += 0.5f)
                for (float z = -18f; z <= 18f; z += 0.5f)
                {
                    Pose2 p = new Pose2(pad.x + x, pad.z + z, 0f);
                    float far = new Vector2(x, z).magnitude, room = driver.Map.Room(p.x, p.z);
                    if (far < 4.2f || p.Distance(front) < 4.2f || room < driver.Alone.Slim + 0.1f || !driver.Map.Reached(p.x, p.z) || bad.Exists(b => b.Distance(p) < 3f)) continue;
                    if (PackRobot.Instance != null && PackRobot.Instance.NeedsFree(p, new Vector3(4f, 1f, 4f))) continue;
                    if (busy.Exists(b => new Vector2(b.x - p.x, b.z - p.z).magnitude < 5f)) continue;
                    float score = far + room * 3f;              // the middle of the hall is for the others
                    if (score >= best) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        p.turn = warehouse.eulerAngles.y + k * 90f;
                        if (!driver.Alone.Fits(driver.Map, p)) continue;
                        best = score;
                        post = p;
                        hasPost = true;
                        break;
                    }
                }
            noPost = !hasPost;
        }

        // Its floor plan is measured when the game starts. It is taller than the others, so it can't use theirs.
        IEnumerator Prepare()
        {
            doing = "On my way";
            if (driver == null)
            {
                Bounds around = new Bounds(bot.transform.position, Vector3.zero);
                around.Encapsulate(Breakdowns.Instance.PadMiddle);
                around.Encapsulate(home.At(around.center.y));
                foreach (string n in new[] { "PackingArea", "LoadingArea" })
                {
                    Transform area = warehouse.Find(n);
                    if (area != null) foreach (Transform t in area) around.Encapsulate(t.position);
                }
                around.Expand(new Vector3(20f, 0f, 20f));
                foreach (RobotDriver other in new[] { CartRobot.Instance != null ? CartRobot.Instance.Driver : null, PackRobot.Instance != null ? PackRobot.Instance.Driver : null })
                {
                    if (other == null) continue;                // they know the way out of the hangar
                    RobotMap m = other.Map;
                    around.Encapsulate(new Vector3(m.left, around.center.y, m.bottom));
                    around.Encapsulate(new Vector3(m.left + m.wide * RobotMap.Cell, around.center.y, m.bottom + m.deep * RobotMap.Cell));
                }
                RobotPower.AddPlaces(ref around);
                driver = new RobotDriver(bot.transform, body, new RobotMap(around, warehouse.position.y, Tall * scale + 0.05f), Alone) { others = () => ParkedRobot.CartBlocks(station), stop = () => Off };
            }
            Power.Driver = driver;
            if (!driver.Map.Ready) yield return driver.Map.Measure();
        }

        IEnumerator Drive(Pose2 to, System.Func<bool> stop = null)
        {
            driver.stop = stop ?? (() => Off);
            driver.shape = load != null ? With(load) : driver.Alone;
            driver.speed = load != null ? SpeedLoaded : Speed;
            driver.pace = Power.Pace(load != null) * (Breakdowns.Broken != null && Breakdowns.Broken.Alerted ? Rush : 1f);
            body.stepOffset = 0.2f;                             // over the door sills
            yield return driver.GoTo(to);
            driver.stop = () => Off;
            body.stepOffset = 0.05f;
        }

        // Exactly straight, and again when something was in between.
        IEnumerator Slowly(Pose2 to)
        {
            for (int i = 0; i < 40; i++)
            {
                Pose2 at = driver.At;
                float metres = Vector3.Dot(to.At(0f) - at.At(0f), at.Forward);
                if (Mathf.Abs(metres) < 0.01f) { slowly = true; yield break; }
                yield return driver.Straight(metres, 0.45f);
                if (driver.Result == Trip.Stopped) break;
                if (driver.Result == Trip.NoWay) for (float t = 0f; t < 0.5f; t += Time.deltaTime) yield return null;
            }
            slowly = false;
        }

        bool slowly;

        // Does that one wait for Foxtrot now?
        bool Calls(Breakable b) { return b != null && !b.mending && (b.Where == Stands.OnThePad || Breakdowns.Instance.ForFoxtrot(b)); }

        static readonly Vector2[] Around = { Vector2.zero, new Vector2(0.2f, 0f), new Vector2(-0.2f, 0f), new Vector2(0f, -0.3f) };

        // Is there room for Foxtrot in front of that robot or behind it? For Breakdowns, before one breaks down.
        public bool HasRoom(Breakable b)
        {
            if (!Here || driver == null || !driver.Map.Ready) return false;
            bool was = backwards, found = false;
            for (int i = 0; i < 2 && !found; i++)
            {
                backwards = i == 1;
                Pose2 under, before;
                ToFloor(b, out under, out before);
                Shape both = With(b);
                found = both.Fits(driver.Map, under);           // to get away with it, and with some room to steer
                foreach (Vector2 q in Around) found = found && driver.Alone.Fits(driver.Map, before.Moved(q.x, q.y)) && both.Fits(driver.Map, before.Moved(q.x, q.y));
            }
            backwards = was;
            return found;
        }

        // Where it stands with its forks under a robot on the floor, and where it comes from.
        void ToFloor(Breakable b, out Pose2 under, out Pose2 before)
        {
            Pose2 stands = Pose2.Of(b.robot);
            if (backwards) stands.turn += 180f;
            under = stands.Moved(0f, Ahead(b));
            before = under.Moved(0f, Tip * scale - Plate * scale + 0.4f);
            under.turn = before.turn = stands.turn + 180f;
        }

        // Off the floor, from the front or from behind. The forks slide under it the way they come out from under it at the dock.
        IEnumerator FetchFromFloor(Breakable b)
        {
            doing = "Fetching " + b.name;
            Pose2 under, before;
            backwards = false;
            ToFloor(b, out under, out before);
            Pose2 me = driver.At;
            bool nearer = Vector3.Dot(me.At(0f) - b.Middle, Pose2.Of(b.robot).Forward) < 0f;         // it comes from behind
            bool there = false;
            for (int i = 0; i < 2 && !there; i++)
            {
                backwards = nearer == (i == 0);
                ToFloor(b, out under, out before);
                yield return Drive(before, () => Off || !Calls(b));
                if (driver.Result == Trip.Stopped || !Calls(b)) yield break;
                there = driver.Result == Trip.Arrived;
            }
            if (!there) { Failed(b); yield break; }
            yield return Forks_(0f, ClampFor(b, 0f));
            if (Off || !Calls(b)) yield break;
            b.Take();
            yield return Slowly(under);
            if (slowly && !Off && b.Broken && b.Where == Stands.OnTheFloor)
            {
                load = b;
                loadDrop = ForkTop * scale;                     // it still stands on its wheels
                b.Is(Stands.OnTheForks);
                failed = toDock = 0;
                while (loadDrop > 0f)
                {
                    if (!RobotDriver.Halted) loadDrop = Mathf.Max(0f, loadDrop - 0.15f * Time.deltaTime);
                    yield return null;
                }
                yield return Forks_(Travel, ClampFor(b, Travel));
                yield break;
            }
            if (!Off) yield return Slowly(before);
            if (b.Broken && b.Where == Stands.OnTheFloor) b.Is(Stands.OnTheFloor);            // solid again, and for the others in their way
        }

        // It is broken itself. The player has a moment to repair it, and then it goes to its station, very slowly.
        IEnumerator LimpHome()
        {
            doing = "";
            if (Health.Where != Stands.OnTheFloor || Health.mending || driver == null || !driver.Map.Ready || Time.time - Health.Since < LimpAfter || Time.time < notBefore) { yield return null; yield break; }
            doing = "Limping home";
            driver.shape = driver.Alone;
            driver.speed = Limp;
            driver.pace = 1f;
            driver.stop = () => !Health.Broken || Health.mending || bot.IsControlled;
            body.stepOffset = 0.2f;
            yield return Power.Park(driver);
            body.stepOffset = 0.05f;
            driver.stop = () => Off;
            doing = "";
            if (!Health.Broken || Health.mending || driver.Result == Trip.Stopped) yield break;
            if (driver.Result == Trip.NoWay && ++limped < 3) { notBefore = Time.time + 5f; yield break; }
            limped = 0;
            Health.Is(Stands.AtHome);                           // or repaired where it stands, when there is no way
        }

        int limped;

        IEnumerator Fetch(Breakable b)
        {
            backwards = false;
            Pose2 stands = Pose2.Of(b.robot), edge = Breakdowns.Instance.PadEdge;
            Pose2 under = stands.Moved(0f, Ahead(b)), before = edge.Moved(0f, Tip * scale + 0.35f);
            under.turn = before.turn = stands.turn + 180f;
            before.x = under.x + stands.Forward.x * Vector3.Dot(before.At(0f) - under.At(0f), stands.Forward);        // on one line
            before.z = under.z + stands.Forward.z * Vector3.Dot(before.At(0f) - under.At(0f), stands.Forward);
            doing = "Fetching " + b.name;
            yield return Drive(before, () => Off || b.mending);
            if (driver.Result != Trip.Arrived)
            {
                if (driver.Result == Trip.NoWay) Failed(b);
                yield break;
            }
            if (!Calls(b)) yield break;
            b.taken = true;                                     // from here on the player leaves it to Foxtrot
            // under it, between the blocks of the pad
            float deck = Breakdowns.Instance.PadHeight - bot.transform.position.y, enter = deck - Breakdowns.BlockHigh * 0.5f - (ForkTop + ForkBottom) * 0.5f * scale;
            yield return Forks_(enter, ClampFor(b, enter + 0.2f));
            yield return Slowly(under);
            if (slowly && !Off && b.Where == Stands.OnThePad)
            {
                float touch = deck - ForkTop * scale;
                yield return Forks_(touch, ClampFor(b, touch));
                if (b.Where == Stands.OnThePad)
                {
                    loadDrop = 0f;
                    load = b;
                    b.Is(Stands.OnTheForks);
                    failed = toDock = 0;
                    yield return Forks_(touch + Lift, ClampFor(b, touch + Lift));
                }
            }
            if (load != null) yield break;
            b.taken = false;
            yield return Slowly(before);
        }

        IEnumerator Deliver(Breakable b)
        {
            // off the pad first, if it is still over it
            Pose2 edge = Breakdowns.Instance.PadEdge;
            float over = edge.Distance(driver.At) < 6f ? Tip * scale + 0.35f + Mathf.Max(0f, Ahead(b) - b.middle.z + b.size.z * 0.5f - Tip * scale) - Vector3.Dot(driver.At.At(0f) - edge.At(0f), edge.Forward) : 0f;
            if (forks > Travel + 0.01f)
            {
                doing = "Got you, " + b.name;
                if (over > 0f && Mathf.Abs(Mathf.DeltaAngle(driver.At.turn, edge.turn + 180f)) < 5f)
                {
                    yield return Slowly(driver.At.Moved(0f, -over));
                    if (!slowly) yield break;
                }
                yield return Forks_(Travel, ClampFor(b, Travel));
            }
            Pose2 place;
            bool dock = Breakdowns.DockFor(b, out place) && toDock < 2;     // else its own bay
            if (!dock) place = b.home;
            Pose2 to = place.Moved(0f, b.middle.z - b.middle.z * Side);      // from behind it looks the other way there, with its middle in the same place
            Pose2 there = to.Moved(0f, Ahead(b)), before = to.Moved(0f, Ahead(b) + 1.6f);
            there.turn = before.turn = place.turn + 180f;
            doing = "Bringing " + b.name + (dock ? " to the dock" : " home");
            yield return Drive(before);
            if (driver.Result != Trip.Arrived)
            {
                if (driver.Result != Trip.NoWay) yield break;
                if (dock) toDock++;
                else Failed(b);
                yield break;
            }
            yield return Slowly(there);
            if (!slowly) yield break;
            yield return SetDown(b);
            yield return Slowly(before);
        }

        // The last centimetres it slides off the forks.
        IEnumerator SetDown(Breakable b)
        {
            yield return Forks_(0f, ClampFor(b, 0f));
            while (loadDrop < ForkTop * scale)
            {
                if (!RobotDriver.Halted) loadDrop += 0.15f * Time.deltaTime;
                yield return null;
            }
            load = null;
            loadDrop = 0f;
            Pose2 p = Pose2.Of(b.robot);
            b.StandAt(p);
            b.Is(Stands.AtHome);
        }

        void Failed(Breakable b)
        {
            notBefore = Time.time + 8f;
            if (++failed < Tries) return;
            station.Tell(b.name + " is repaired right here.", 5f);
            load = null;
            loadDrop = 0f;
            failed = 0;
            backwards = false;
            Breakdowns.Instance.RepairHere(b);
        }

        public void StartFresh()
        {
            load = null;
            loadDrop = failed = toDock = 0;
            backwards = false;
            notBefore = 0f;
            if (bot == null || !isActiveAndEnabled) return;
            StopAllCoroutines();
            if (driver != null) driver.Reset();
            StartCoroutine(Life());
        }

        public bool Here { get { return body != null && bot != null && bot.gameObject.activeInHierarchy; } }
    }
}
