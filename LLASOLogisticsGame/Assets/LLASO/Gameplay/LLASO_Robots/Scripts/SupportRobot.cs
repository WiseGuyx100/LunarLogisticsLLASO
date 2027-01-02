using System;
using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Saving;
using LLASO.Sorting;
using LLASO.Storage;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    // Charlie looks after the other robots:
    //   robots near it work 1.5 times as fast (they don't drive faster). A ring on the floor shows how far that reaches
    //   a robot whose battery is running out gets some of Charlie's own power
    //   its camera finds out what is wrong with a broken robot, which makes the repair twice as fast
    // Its branch of the research tree changes a lot of that: CharlieUpgrades has the numbers.
    // When a robot breaks down, it calls Bob and Foxtrot from anywhere. So Foxtrot already waits at the rescue pad when Bob gets there.
    //
    // By itself it drives to where it is needed most, and stands where nobody has to drive around it. It also helps while
    // the player steers it. ParkedRobot adds this when the game starts, so there is nothing to set up in the scene.
    [DefaultExecutionOrder(218)]
    public class SupportRobot : MonoBehaviour, ITalkingRobot
    {
        public const int Version = 5;
        public const string Name = "Charlie";
        public static SupportRobot Instance { get; private set; }

        // ---- the numbers to play with ----
        public const float Near = CharlieUpgrades.Near;         // metres around it where the others work faster, without upgrades
        public const float Close = 6f;                          // metres: from here it lends power, and its camera sees what is wrong
        const float LendBelow = 0.3f, LendUpTo = 0.8f;          // a battery that low gets power, until it is that full
        const float LendSpeed = 0.25f;                          // of a normal battery, each second
        const float Battery = 2f;                               // its own battery holds twice as much
        const float Keep = 0.3f;                                // it doesn't give away the last of it, and charges then
        const float CallAfter = 0.8f, LookFor = 2.5f;           // seconds until it calls for help, and until it knows what is wrong
        const float Patience = 40f;                             // seconds that a robot waits for its power, then it goes to charge as usual
        const float StuckFor = 15f;                             // seconds until it says that a robot can't get through
        const float Speed = 2.8f, Margin = 0.05f;
        const float WaitFirst = 4f;                             // seconds without anything to look after: then it waits where the next work will be
        const int Memory = 90;                                  // seconds that it remembers where the others worked

        CartStation station;
        Transform warehouse, robot;
        CharacterController body;
        RobotDriver driver;
        RobotSign sign;
        Bounds size;                                            // in metres, seen from the robot
        Ring ring;
        Stream power, look;
        bool onBreak;
        string doing = "";

        public RobotPower Power { get; private set; }
        public RobotDriver Driver { get { return driver; } }
        public string Doing { get { return doing; } }
        public bool OnBreak { get { return onBreak; } }
        public RobotPower LendsTo { get; private set; }         // right now
        public Breakable LooksAt { get; private set; }
        public float Lent { get; private set; }                 // since the game started, in full batteries
        public Breakable Health { get; private set; }           // it breaks down now and then (Breakdowns)
        bool Off { get { return Power.Steered || Health.Broken; } }       // it can't work now

        // Is it there for the others? Also while the player steers it.
        public bool Helps { get { return robot != null && robot.gameObject.activeInHierarchy && !Health.Broken && (!onBreak || Power.Steered) && Power.Level > 0.02f && !RobotDriver.Halted; } }

        // Is that place close enough to Charlie, and does it help right now?
        public static bool Covers(Vector3 at) { return Instance != null && Instance.Helps && Flat(at - Instance.robot.position) < CharlieUpgrades.Reach; }

        // How fast a robot works that stands there. Every robot asks this. It is about work only, nobody drives faster because of it.
        public static float Boost(Vector3 at) { return Instance == null ? 1f : CharlieUpgrades.Alone * (Covers(at) ? CharlieUpgrades.Work(Instance.Crew) : 1f); }

        // How fast a robot drives, times its usual speed. "What doesn't kill you...": the emptier its battery, the faster.
        public static float Haste(Transform who)
        {
            if (!CharlieUpgrades.Kill || Instance == null || who == Instance.robot || !Covers(who.position)) return 1f;
            foreach (RobotPower p in RobotPower.All) if (p.Robot == who) return 1f + CharlieUpgrades.Desperate * (1f - Mathf.Clamp01(p.Own));
            return 1f;
        }

        // Major: nobody breaks down next to it.
        public static bool Protects(Vector3 at) { return CharlieUpgrades.Major && Covers(at); }

        // How many robots are near it, busy or not. For LLASO Company.
        public int Crew { get; private set; }
        float nextCount;

        void CountCrew()
        {
            if (Time.time < nextCount || workers == null) return;
            nextCount = Time.time + 0.25f;
            Crew = 0;
            foreach (Worker w in workers) if (w.there() && Covers(w.at())) Crew++;
        }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

        // ---------------------------------------------------------------- setting up

        public static bool StartUp(CartStation station, TMP_FontAsset font)
        {
            InspectorBotRemoteControl bot = FindFirstObjectByType<InspectorBotRemoteControl>();
            GameObject w = DeliveryManager.Instance != null ? GameObject.Find(DeliveryManager.Instance.warehouseName) : null;
            CharacterController body = bot != null ? bot.GetComponent<CharacterController>() : null;
            if (body == null || w == null) return false;
            GameObject g = new GameObject(Name + "'s Work");
            g.transform.SetParent(station.transform, false);
            SupportRobot r = g.AddComponent<SupportRobot>();
            r.station = station;
            r.warehouse = w.transform;
            r.robot = bot.transform;
            r.body = body;
            r.SetUp(bot, font);
            Instance = r;
            Debug.Log("Charlie: support version " + Version + " is running. Robots within " + Near + " m of it work " + CharlieUpgrades.Faster + " times as fast.");
            return true;
        }

        void SetUp(InspectorBotRemoteControl bot, TMP_FontAsset font)
        {
            size = ParkedRobot.Measure(robot);
            Power = RobotPower.Add(bot, Name, gameObject, null);
            Power.extra = Battery;
            Power.keep = s => s.onBreak = onBreak;
            Power.back = s => onBreak = s.onBreak;
            Power.lowAt = Keep;
            Health = Breakdowns.Add(new Breakable(Name, bot, body, null, size.center, size.size, () => !onBreak && !Off));
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material plain = cube.GetComponent<MeshRenderer>().sharedMaterial;
            sign = new RobotSign(robot, Name, SignHeight(size), 0, plain, font, transform, true);
            ring = new Ring(transform, plain, new Color32(141, 58, 219, 255), Near);
            gameObject.AddComponent<StationPower>();
            gameObject.AddComponent<PlayerBuffs>();
            Hands = gameObject.AddComponent<CharlieHands>();
            Hands.charlie = robot;
            Hands.head = size.max.y * 0.8f;
            Hands.stream = new Stream(transform, plain, new Color32(255, 210, 60, 255));
            Hands.second = new Stream(transform, plain, new Color32(255, 210, 60, 255));
            power = new Stream(transform, plain, new Color32(10, 214, 0, 255));
            look = new Stream(transform, plain, new Color32(27, 81, 223, 255));
            cube.SetActive(false);
            Destroy(cube);
            RobotTalk.All.Add(this);
        }

        public CharlieHands Hands { get; private set; }         // One for All

        static float SignHeight(Bounds size) { return size.max.y + 0.4f; }

        // LLASO > Transform to Play Mode: its sign. The ring is only there while it helps somebody.
        public static void ShowInScene(PlayLook show, TMP_FontAsset font)
        {
            InspectorBotRemoteControl bot = FindFirstObjectByType<InspectorBotRemoteControl>();
            if (bot == null || bot.GetComponent<CharacterController>() == null) return;
            RobotSign.ShowInScene(show, show.Group(Name), bot.transform, Name, SignHeight(ParkedRobot.Measure(bot.transform)), 0, font, AllWell, true);
        }

        const string AllWell = "Everyone is fine";

        void Start()
        {
            GameSave.Also(Name, () => onBreak ? "break" : "", text => onBreak = text == "break");
            StartCoroutine(Life());
        }

        // Everything is about to be replaced (a saved game, or a new mission).
        public void StartFresh()
        {
            StopAllCoroutines();
            LendsTo = null;
            LooksAt = null;
            Crew = 0;
            if (Hands != null) Hands.StartFresh();
            if (PlayerHands.Instance != null) PlayerHands.Instance.StartFresh();
            workers = null;                                     // they are found again in the next frame
            second = 0;
            nextSecond = 0f;
            lanes.Clear();
            avoid.Clear();
            gaveUp.Clear();
            stuck.Clear();
            hasPost = false;
            idle = notBefore = nextThink = 0f;
            cantMove = answered = movedAside = blockedAt = -100f;
            doing = "";
            body.stepOffset = 0.05f;
            if (driver != null) driver.Reset();
            if (isActiveAndEnabled) StartCoroutine(Life());
        }

        void OnDestroy()
        {
            if (sign != null) sign.Remove();
            if (ring != null) ring.Remove();
            if (Hands != null) { Hands.stream.Remove(); Hands.second.Remove(); }
            if (power != null) power.Remove();
            if (look != null) look.Remove();
            RobotTalk.All.Remove(this);
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- every frame: what it does for robots that are close

        void Update()
        {
            if (robot == null) return;
            Watch();
            CountCrew();
            if (Helps)
            {
                Call();
                Examine();
                Lend();
                Recharge();
                LookForStuck();
            }
            else { LendsTo = null; LooksAt = null; }
        }

        Breakable called;
        float brokenFor, looked;

        void Call()
        {
            Breakable b = Breakdowns.Broken;
            if (b != called) { called = b; brokenFor = looked = 0f; }
            if (b == null || b.Alerted) return;
            brokenFor += Time.deltaTime;
            if (brokenFor < CallAfter) return;
            b.Alert();
            if (b.Where == Stands.OnTheFloor) station.Tell(b.name + " broke down! " + Breakdowns.Instance.Help(b), 6f);
            AIHelper.Report("The robot " + Name + " called for help, because " + b.name + " broke down");
        }

        // Its camera looks at the broken robot for a moment, and then it knows.
        void Examine()
        {
            Breakable b = Breakdowns.Broken;
            LooksAt = b != null && !b.Known && Flat(b.Middle - robot.position) < Close ? b : null;
            if (LooksAt == null) return;
            looked += Time.deltaTime;
            if (looked < LookFor) return;
            LooksAt = null;
            b.FoundOut();
            station.Tell(b.name + " has " + b.Fault + "." + (GameObject.Find("Point_Repair") != null ? " Bring a " + b.Part + " to the dock." : ""), 6f);
            AIHelper.Report("The robot " + Name + " found out that " + b.name + " has " + b.Fault + ". A " + b.Part + " fixes it");
        }

        void Lend()
        {
            if (LendsTo != null && !(CanLend(LendsTo, LendUpTo) && Flat(LendsTo.Robot.position - robot.position) < Close + 1f)) LendsTo = null;
            if (LendsTo == null)
                foreach (RobotPower p in RobotPower.All)
                    if (CanLend(p, LendBelow) && Flat(p.Robot.position - robot.position) < Close && (LendsTo == null || p.Level < LendsTo.Level)) LendsTo = p;
            if (LendsTo == null) return;
            float give = Mathf.Min(LendSpeed * Time.deltaTime, (Power.Level - Keep) * Power.Holds, (LendUpTo - LendsTo.Level) * LendsTo.Holds);
            if (give <= 0f) return;
            LendsTo.Give(give / LendsTo.Holds);
            Power.Give(-give / Power.Holds);
            Lent += give;
        }

        // Lieutenant: everybody near it slowly gets more power. Retirement: faster, and more than fits in.
        void Recharge()
        {
            float each = CharlieUpgrades.RechargeSpeed * Time.deltaTime;
            if (each <= 0f) return;
            foreach (RobotPower p in RobotPower.All)
                if (p != Power && p.Robot.gameObject.activeInHierarchy && !p.Broken && Covers(p.Robot.position)) p.Give(each / p.Holds, CharlieUpgrades.Retirement);
            if (!StationPower.On) return;
            foreach (StationPower.Cell c in StationPower.Instance.cells)
                if (c.there() && Covers(c.at()) && (CharlieUpgrades.Retirement || c.level < 1f)) c.level = CharlieUpgrades.Retirement ? c.level + each : Mathf.Min(1f, c.level + each);
        }

        // Not one that stands at its station anyway, or is nearly there.
        bool CanLend(RobotPower p, float below)
        {
            return CharlieUpgrades.Lends && p != null && p != Power && p.Robot != null && p.Robot.gameObject.activeInHierarchy && p.Level < below && !p.Charging && !p.Broken && Power.Level > Keep + 0.005f &&
                   Pose2.Of(p.Robot).Distance(p.Station) > (p.Fetching ? 8f : 1f);
        }

        class Stuck { public float since, told = -100f; public bool now; }
        readonly Dictionary<string, Stuck> stuck = new Dictionary<string, Stuck>();

        void LookForStuck()
        {
            foreach (RobotPower p in RobotPower.All)
            {
                if (p == Power) continue;
                Stuck s;
                if (!stuck.TryGetValue(p.Name, out s)) stuck[p.Name] = s = new Stuck();
                string says = SaysOf(p.Name);
                bool now = !p.Broken && !p.Steered && !p.Driving && (says == "Something is in the way" || says == "I can't get there" || says.StartsWith("Carts block") || says.StartsWith("I can't reach"));
                if (now && !s.now) s.since = Time.time;
                s.now = now;
                if (!now || Time.time - s.since < StuckFor || Time.time - s.told < 60f) continue;
                s.told = Time.time;
                station.Tell(p.Name + " can't get through.", 4f);
            }
        }

        static string SaysOf(string name) { string s; return RobotSign.Says.TryGetValue(name.ToUpper(), out s) ? s : ""; }

        // ---------------------------------------------------------------- where the others work

        class Worker
        {
            public string name;
            public Func<Vector3> at;
            public Func<bool> busy, there;
            public readonly Vector3[] was = new Vector3[Memory];
            public readonly bool[] worked = new bool[Memory];
        }

        List<Worker> workers;
        int second;
        float nextSecond, nextLane;
        // Where the others drive, in squares of half a metre, and when they were there last. It doesn't stand there.
        readonly Dictionary<Vector2Int, float> lanes = new Dictionary<Vector2Int, float>();

        List<Worker> FindWorkers()
        {
            var all = new List<Worker>();
            foreach (RobotPower p in RobotPower.All)
            {
                if (p == Power) continue;
                RobotPower one = p;
                all.Add(new Worker { name = p.Name, at = () => one.Robot.position, there = () => one.Robot != null && one.Robot.gameObject.activeInHierarchy, busy = () => one.Robot.gameObject.activeInHierarchy && one.Working && !one.Fetching && !one.Visiting });
            }
            if (BobCrane.Instance != null) all.Add(new Worker { name = BobCrane.Name, at = () => BobCrane.Instance.Hook, there = () => BobCrane.Instance != null, busy = () => BobCrane.Instance != null && !BobCrane.Instance.IsControlled && !BobCrane.Instance.NothingToDo });
            if (GolfRobot.Instance != null) all.Add(new Worker { name = GolfRobot.Name, at = () => GolfRobot.Instance.Place, there = () => GolfRobot.Instance != null, busy = () => GolfRobot.Instance != null && GolfRobot.Instance.Works && GolfRobot.Instance.Doing != "" });
            if (AlphaStation.Instance != null && DeliveryManager.Instance != null) all.Add(new Worker { name = "Alpha", at = () => DeliveryManager.Instance.InspectionPoint, there = () => DeliveryManager.Instance != null, busy = () => DeliveryManager.Instance != null && DeliveryManager.Instance.UnderAlpha() != null && !AlphaStation.Instance.IsAsking });
            if (BravoStation.Instance != null && PackingBelt.Instance != null && PackingBelt.Instance.Machine != null) all.Add(new Worker { name = BravoStation.Name, at = () => PackingBelt.Instance.Machine.position, there = () => PackingBelt.Instance != null && PackingBelt.Instance.Machine != null, busy = () => PackingBelt.Instance != null && PackingBelt.Instance.Machine != null && PackingBelt.Instance.Scanning && !BravoStation.Instance.IsAsking });
            return all;
        }

        void Watch()
        {
            if (Time.time >= nextLane)
            {
                nextLane = Time.time + 0.2f;
                foreach (RobotDriver d in RobotDriver.All)
                    if (d != driver && !d.away && d.Going > 0.1f) { Pose2 p = d.At; lanes[Square(p.x, p.z)] = Time.time; }
            }
            if (Time.time < nextSecond) return;
            nextSecond = Time.time + 1f;
            if (workers == null || second == 0) { List<Worker> now = FindWorkers(); if (workers == null || now.Count != workers.Count) workers = now; }      // some start later
            foreach (Worker w in workers)
            {
                w.worked[second] = w.busy();
                if (w.worked[second]) w.was[second] = w.at();
            }
            second = (second + 1) % Memory;
            if (second != 0) return;
            foreach (Vector2Int k in new List<Vector2Int>(lanes.Keys)) if (Time.time - lanes[k] > 240f) lanes.Remove(k);
        }

        static Vector2Int Square(float x, float z) { return new Vector2Int(Mathf.FloorToInt(x * 2f), Mathf.FloorToInt(z * 2f)); }

        // How much of the others' work in the last minute was close enough to this place. One robot that worked all the time there is 1.
        float Worth(float x, float z)
        {
            float close = CharlieUpgrades.Reach - 0.6f;
            int n = 0;
            if (workers == null) return 0f;
            foreach (Worker w in workers)
                for (int i = 0; i < Memory; i++)
                {
                    if (!w.worked[i]) continue;
                    float dx = w.was[i].x - x, dz = w.was[i].z - z;
                    if (dx * dx + dz * dz < close * close) n++;
                }
            return n / (float)Memory;
        }

        // ---------------------------------------------------------------- its day

        float idle, notBefore;
        readonly Dictionary<RobotPower, float> gaveUp = new Dictionary<RobotPower, float>();
        readonly List<Vector4> avoid = new List<Vector4>();     // x, z, how far, until when: it was in the way there, or couldn't get there

        IEnumerator Life()
        {
            yield return null;
            int turn = -1;
            while (true)
            {
                if (turn == Time.frameCount) yield return null;         // never twice in one frame: that would freeze the whole game
                turn = Time.frameCount;
                doing = "";
                if (Off || !robot.gameObject.activeInHierarchy) { idle = 0f; yield return null; continue; }
                if (Power.Lost)
                {
                    yield return Prepare();
                    body.stepOffset = 0.2f;
                    yield return Power.FindBack(driver, Speed, () => Off, s => doing = s);
                    Stop();
                    hasPost = false;
                    avoid.Clear();                              // that it couldn't get there says nothing about those places
                    notBefore = 0f;
                    continue;
                }
                if (Power.HasErrand)
                {
                    doing = "On my way";
                    yield return Prepare();
                    yield return Power.Errand(driver, Speed, () => Off, s => doing = s);
                    Stop();
                    continue;
                }
                if (onBreak) { yield return Home("Going to my station"); continue; }
                Breakable b = Breakdowns.Broken;
                if (b != null && !b.Known && Time.time >= notBefore) { yield return GoLook(b); continue; }
                RobotPower low = Lowest();
                if (low != null) { yield return Bring(low); continue; }
                yield return Support();
            }
        }

        void Stop() { body.stepOffset = 0.05f; if (driver != null) driver.stop = () => Off; }

        IEnumerator Prepare()
        {
            if (driver == null) driver = ParkedRobot.MakeDriver(station, warehouse, robot, body, size, Power, Margin);
            if (!driver.Map.Ready) yield return driver.Map.Measure();
        }

        // Drives there. "enough" ends the trip early.
        IEnumerator Drive(Pose2 to, Func<bool> enough)
        {
            driver.polite = false;
            driver.shape = driver.Alone;
            driver.speed = Speed;
            driver.pace = Power.Pace(false);
            driver.stop = () => Off || onBreak || enough();
            body.stepOffset = 0.2f;                             // over the door sills
            yield return driver.GoTo(to);
            Stop();
        }

        static IEnumerator Pause(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

        IEnumerator Home(string say)
        {
            if (Pose2.Of(robot).Distance(Power.Station) < 0.6f || Time.time < notBefore) { yield return Pause(0.25f); yield break; }
            doing = say;
            yield return Prepare();
            bool rest = onBreak;
            driver.polite = false;
            driver.shape = driver.Alone;
            driver.speed = Speed;
            driver.pace = Power.Pace(false);
            driver.stop = () => Off || onBreak != rest || Power.HasErrand;
            body.stepOffset = 0.2f;
            yield return Power.Park(driver);
            if (driver.Result == Trip.NoWay) notBefore = Time.time + 15f;
            Stop();
        }

        // Nothing to look after yet: it waits near the packing benches, where most of the work is. It goes there right when the game starts.
        Pose2 post;
        bool hasPost, been;

        IEnumerator ToPost()
        {
            Pose2 me = Pose2.Of(robot);
            PackingStation packing = PackingStation.Instance;
            if ((hasPost && me.Distance(post) < 1.5f) || (been && idle < WaitFirst) || Time.time < notBefore || packing == null || !packing.Ready) { yield return Pause(0.25f); yield break; }
            yield return Prepare();
            if (!hasPost)
            {
                Transform bench = packing.BenchAt(packing.Benches / 2);
                yield return FindPlace(bench.position + bench.forward * 5f, false);
                if (!found) { notBefore = Time.time + 5f; yield break; }
                post = place;
                hasPost = true;
            }
            doing = "Going to the packing area";
            yield return Drive(post, () => (Breakdowns.Broken != null && !Breakdowns.Broken.Known) || Lowest() != null || Power.HasErrand);
            if (driver.Result == Trip.NoWay) { Avoid(post, 1.5f, 60f); hasPost = false; notBefore = Time.time + 3f; }
            if (driver.Result == Trip.Arrived) been = true;
        }

        // To the broken robot, wherever it is on its way.
        IEnumerator GoLook(Breakable b)
        {
            doing = "On my way to " + b.name;
            if (Flat(b.Middle - robot.position) > Close - 0.3f)
            {
                yield return Prepare();
                yield return FindPlace(b.Middle, false);
                if (!found) { notBefore = Time.time + 3f; yield return Pause(0.5f); yield break; }
                yield return Drive(place, () => b.Known || !b.Broken || Flat(b.Middle - robot.position) < Close - 0.8f);
                if (driver.Result == Trip.NoWay) { Avoid(place, 1.5f, 30f); yield return Pause(0.5f); }
                yield break;
            }
            doing = "Checking " + b.name;
            if (b.Where != Stands.OnTheHook) yield return TurnTo(b.Middle);
            for (float t = 0f; t < 0.5f && b.Broken && !b.Known && !Off; t += Time.deltaTime) yield return null;
        }

        // Its camera looks there, if there is room to turn.
        IEnumerator TurnTo(Vector3 at)
        {
            if (driver == null || !driver.Map.Ready || driver.Map.Room(robot.position.x, robot.position.z) < driver.Alone.Reach + 0.05f) yield break;
            float to = Mathf.Atan2(at.x - robot.position.x, at.z - robot.position.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(Mathf.DeltaAngle(driver.At.turn, to)) < 12f) yield break;
            driver.speed = Speed;
            driver.stop = () => Off || onBreak;
            yield return driver.Face(to);
        }

        // Who needs power the most? Not one that goes to charge already: that one is quicker without Charlie.
        RobotPower Lowest()
        {
            RobotPower least = null;
            foreach (RobotPower p in RobotPower.All)
            {
                float until;
                if (!CanLend(p, p == LendsTo ? LendUpTo : LendBelow) || p.Fetching || p.Visiting || (gaveUp.TryGetValue(p, out until) && Time.time < until)) continue;
                if (least == null || p.Level < least.Level) least = p;
            }
            return least;
        }

        // Power for a robot that is running out. That one goes on working, and Charlie comes to it.
        IEnumerator Bring(RobotPower p)
        {
            doing = "Bringing power to " + p.Name;
            yield return Prepare();
            for (float since = Time.time; Time.time - since < Patience && CanLend(p, p == LendsTo ? LendUpTo : LendBelow) && !Off && !onBreak; )
            {
                p.HelpComes();
                if (LendsTo == p) { doing = "Lending power to " + p.Name; yield return null; continue; }
                doing = "Bringing power to " + p.Name;
                Func<bool> arrived = () => { if (Time.time - since < Patience) p.HelpComes(); return LendsTo == p || !CanLend(p, LendBelow) || Time.time - since >= Patience; };
                bool looking = true;
                StartCoroutine(Then(FindPlace(p.Robot.position, false), () => looking = false));
                while (looking) { arrived(); yield return null; }
                if (!found) { yield return Pause(0.5f); break; }
                yield return Drive(place, arrived);
                if (driver.Result == Trip.NoWay) { Avoid(place, 1.5f, 30f); break; }
            }
            if (CanLend(p, LendBelow) && LendsTo != p) gaveUp[p] = Time.time + 45f;
        }

        static IEnumerator Then(IEnumerator first, Action after) { yield return first; after(); }

        // ---------------------------------------------------------------- standing by

        float nextThink, bestNow;
        float nextBest;

        // What the best place would be worth, more or less: right next to somebody's work.
        float Best()
        {
            if (Time.time < nextBest || workers == null) return bestNow;
            nextBest = Time.time + 1f;
            bestNow = 0f;
            foreach (Worker w in workers)
                for (int i = 0; i < Memory; i += 6)
                    if (w.worked[i]) bestNow = Mathf.Max(bestNow, Worth(w.was[i].x, w.was[i].z));
            return bestNow;
        }

        IEnumerator Support()
        {
            float now = workers != null ? Worth(robot.position.x, robot.position.z) : 0f;
            bool asked = Asked, inTheWay = asked || InTheWay();
            if (driver != null) driver.polite = Time.time > cantMove && Pose2.Of(robot).Distance(Power.Station) > 1f;
            if (!inTheWay && Best() < 0.12f && now < 0.1f)
            {
                idle += 0.25f;
                yield return ToPost();
                yield break;
            }
            idle = 0f;
            doing = Watching();
            if ((inTheWay || Time.time >= nextThink) && (inTheWay || Best() > now + 0.1f) && Time.time >= notBefore)
            {
                nextThink = Time.time + 8f;
                yield return Prepare();
                if (inTheWay) Avoid(Pose2.Of(robot), 2.5f, 45f);
                float question = driver.AskedAt;
                yield return FindPlace(robot.position, true);
                if (asked) answered = question;
                if (found && place.Distance(Pose2.Of(robot)) > 0.8f && (inTheWay || worth > now + (now < 0.1f ? 0.08f : 0.3f)))
                {
                    doing = inTheWay ? "Making room" : "On my way to help";
                    yield return Drive(place, () => (Breakdowns.Broken != null && !Breakdowns.Broken.Known) || Lowest() != null || Power.HasErrand);
                    if (driver.Result == Trip.NoWay) { Avoid(place, 1.5f, 30f); nextThink = Time.time + 3f; }
                }
                else if (!inTheWay && now < 0.1f) yield return ToPost();
                else if (inTheWay && !found) { notBefore = Time.time + 5f; cantMove = Time.time + 20f; }
                yield break;
            }
            yield return Pause(0.25f);
        }

        readonly List<string> names = new List<string>();
        string lastWords = "";
        float lastAt = -100f;

        string Watching()
        {
            names.Clear();
            if (workers != null) foreach (Worker w in workers) if (w.busy() && Flat(w.at() - robot.position) < CharlieUpgrades.Reach) names.Add(w.name);
            if (names.Count == 0) return Time.time - lastAt < 3f ? lastWords : "";       // they only stop for a moment
            lastAt = Time.time;
            return lastWords = names.Count > 2 ? "Helping " + names.Count + " robots" : "Helping " + string.Join(" and ", names);
        }

        // Another robot wants to drive right through it, and there is no other way.
        bool Asked { get { return driver != null && driver.AskedAt > answered && Time.time - driver.AskedAt < 6f; } }

        float cantMove = -100f, answered = -100f;
        float movedAside = -100f, blockedAt = -100f, patience = 12f;

        // Somebody waits for it, or found no way just now, and it stands close.
        bool InTheWay()
        {
            Pose2 me = Pose2.Of(robot);
            if (me.Distance(Power.Station) < 1f) return false;
            foreach (RobotDriver d in RobotDriver.All)
            {
                if (d == driver || d.away) continue;
                float far = d.At.Distance(me);
                if (d.SomethingInTheWay && Time.time - movedAside > 30f && far < 6f && Passes(d, me)) { movedAside = Time.time; return true; }
                if (Time.time - d.NoWayAt > 2f || far > 4.5f || Time.time - blockedAt < patience) continue;
                patience = Time.time - blockedAt > 90f ? 12f : Mathf.Min(60f, patience * 2f);       // it may be something else that is in the way
                blockedAt = Time.time;
                return true;
            }
            return false;
        }

        bool Passes(RobotDriver d, Pose2 me)
        {
            if (d.Route == null || d.shape == null) return false;                  // one that hasn't driven yet
            float mine = driver != null && driver.Alone != null ? driver.Alone.Reach : 0.8f;         // or Charlie itself hasn't
            foreach (Pose2 p in d.Route) if (p.Distance(me) < mine + d.shape.Reach * 0.7f && p.Distance(d.At) < 4f) return true;
            return false;
        }

        void Avoid(Pose2 p, float far, float seconds) { avoid.Add(new Vector4(p.x, p.z, far, Time.time + seconds)); }

        // ---------------------------------------------------------------- a good place to stand

        Pose2 place;
        bool found;
        float worth;

        // Close to "at", or with "best": where it helps the most. Free, not where the others drive, and as short a way as possible.
        IEnumerator FindPlace(Vector3 at, bool best)
        {
            found = false;
            bool asked = Asked;
            yield return driver.Look();
            avoid.RemoveAll(a => a.w < Time.time);
            RobotMap map = driver.Map;
            float need = driver.Alone.Reach + 0.1f, far = best ? Mathf.Min(CharlieUpgrades.Reach, CharlieUpgrades.Far) : Close - 1.2f;
            Bounds around = new Bounds(at, new Vector3(far * 2f, 0f, far * 2f));
            if (best)
            {
                bool any = false;
                foreach (Worker w in workers)
                    for (int i = 0; i < Memory; i += 3)
                    {
                        if (!w.worked[i]) continue;
                        Bounds one = new Bounds(w.was[i], new Vector3(far * 2f, 0f, far * 2f));
                        if (any) around.Encapsulate(one); else around = one;
                        any = true;
                    }
            }
            // where the others need room for their carts
            var busy = new List<Vector3>();
            PackingStation packing = PackingStation.Instance;
            if (packing != null && packing.Ready) for (int i = 0; i < packing.Benches; i++) busy.Add(packing.BenchAt(i).position + packing.BenchAt(i).forward * 1.5f);
            if (CartRobot.Instance != null) foreach (CartHabits.Spot s in CartRobot.Instance.Habits.spots) busy.Add(new Vector3(s.x, 0f, s.z));
            var ways = new List<Pose2>();                       // of the ones that are driving now
            foreach (RobotDriver d in RobotDriver.All)
                if (d != driver && !d.away && d.Going > 0.05f) for (int i = 0; i < d.Route.Count; i += 4) ways.Add(d.Route[i]);
            Vector3 pad = Breakdowns.Instance != null && Breakdowns.Broken != null ? Breakdowns.Instance.PadMiddle : new Vector3(0f, 0f, 1e6f);
            Pose2 me = driver.At;
            float top = float.NegativeInfinity;

            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (float x = around.min.x; x <= around.max.x; x += 0.5f)
            {
                if (clock.ElapsedMilliseconds > 2) { yield return null; clock.Restart(); }
                for (float z = around.min.z; z <= around.max.z; z += 0.5f)
                {
                    if (map.Room(x, z) < need) continue;
                    float dx = x - at.x, dz = z - at.z, away = Mathf.Sqrt(dx * dx + dz * dz), score = 0f;
                    if (!best && (away > far || away < 2.2f)) continue;
                    if (new Vector2(x - pad.x, z - pad.z).magnitude < 4f) continue;             // Bob and Foxtrot need that
                    if (PackRobot.Instance != null && PackRobot.Instance.NeedsFree(new Pose2(x, z, 0f), new Vector3(need * 2f, 1f, need * 2f))) continue;      // Hotel's way to the benches
                    if (avoid.Exists(a => new Vector2(a.x - x, a.y - z).magnitude < a.z)) continue;
                    float good = Worth(x, z);
                    if (best && good < 0.05f && !asked) continue;
                    if (asked && driver.askedFor.Exists(p => p.Distance(new Pose2(x, z, 0f)) < need + driver.askedWide + 0.1f)) continue;
                    score += good * 3f - me.Distance(new Pose2(x, z, 0f)) * 0.03f;
                    score -= 4f * Lane(x, z);
                    foreach (Vector3 b in busy) if (Flat(b - new Vector3(x, 0f, z)) < 3f) { score -= 3f; break; }
                    foreach (Pose2 w in ways) if (w.Distance(new Pose2(x, z, 0f)) < need + 0.7f) { score -= 4f; break; }
                    if (score <= top) continue;
                    top = score;
                    worth = good;
                    found = true;
                    place = new Pose2(x, z, me.turn);
                }
            }
            if (!found) yield break;
            // it looks to where the work is
            Vector3 to = best ? Middle(place) : at;
            place.turn = Mathf.Atan2(to.x - place.x, to.z - place.z) * Mathf.Rad2Deg;
        }

        Vector3 Middle(Pose2 p)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Worker w in workers) for (int i = 0; i < Memory; i++) if (w.worked[i] && Flat(w.was[i] - p.At(0f)) < CharlieUpgrades.Reach) { sum += w.was[i]; n++; }
            return n > 0 ? sum / n : robot.position;
        }

        // 1 when others drive right through there, 0 when they never do.
        float Lane(float x, float z)
        {
            int hits = 0;
            Vector2Int c = Square(x, z);
            const int r = 4;                                    // two metres
            for (int i = -r; i <= r; i++)
                for (int k = -r; k <= r; k++)
                    if (i * i + k * k <= r * r && lanes.ContainsKey(new Vector2Int(c.x + i, c.y + k))) hits++;
            return Mathf.Clamp01(hits / 5f);
        }

        // ---------------------------------------------------------------- what the player sees

        void LateUpdate()
        {
            if (robot == null) return;
            sign.Hide(Power.Steered);
            if (!Power.Steered) sign.Show(Words(), 0, Power);
            bool somebody = Helps && !Power.Charging && Watching() != "";
            ring.Show(robot.position, Helps && !CharlieUpgrades.Colonel && (CharlieUpgrades.ShowsReach || Off || somebody || LendsTo != null || LooksAt != null), RobotDriver.Halted ? 0f : Time.deltaTime, CharlieUpgrades.Reach / Near);
            Vector3 head = robot.position + Vector3.up * (size.max.y * 0.8f);
            power.Show(LendsTo != null, head, LendsTo != null ? LendsTo.Robot.position + Vector3.up * 0.7f : head);
            look.Show(LooksAt != null, LooksAt != null ? LooksAt.Middle : head, head);
        }

        string Words()
        {
            if (Health.Broken) return Health.Words;
            if (RobotDriver.Halted) return "HALTED";
            if (driver != null)
            {
                if (driver.WaitsForPerson) return "After you!";
                if (driver.WaitsForDoor) return "Opening the door";
                if (driver.SomethingInTheWay) return "Something is in the way";
            }
            if (LooksAt != null) return "Checking " + LooksAt.name;
            if (LendsTo != null) return "Lending power to " + LendsTo.Name;
            if (Hands != null && Hands.Says != "") return Hands.Says;
            if (doing != "") return doing;
            if (onBreak) return "On a break";
            if (Power.Charging) return "Charging";
            Breakable b = Breakdowns.Broken;
            return b != null ? b.name + (b.Known ? " has " + b.Fault : " needs help") : AllWell;
        }

        // E asks how everybody is. While the answer is on the screen, E gives it a break.
        float reportUntil;
        public bool Reporting { get { return Time.unscaledTime < reportUntil; } }
        public float Distance(Ray view, float reach) { return Off ? float.PositiveInfinity : RobotTalk.Distance(robot, size.center, size.size, view, reach + 0.6f); }
        public bool Answers { get { return true; } }
        public string Prompt { get { return onBreak ? "Back to work, " + Name : Reporting ? "Take a break, " + Name : "How is everyone, " + Name + "?"; } }

        public void Use(bool wantsCart)
        {
            if (onBreak) { onBreak = false; reportUntil = 0f; }
            else if (Reporting) { onBreak = true; reportUntil = 0f; }
            else reportUntil = Time.unscaledTime + 9f;
        }

        // What it knows about one robot.
        public static string StateOf(RobotPower p)
        {
            Breakable b = Breakdowns.Broken;
            if (b != null && b.robot == p.Robot) return b.Known ? "Broken: " + b.Fault : "Broken down";
            if (p.Steered) return "You steer it";
            if (p.Charging) return "Charging";
            string says = SaysOf(p.Name);
            return says == "" ? "Ready" : says;
        }

        static readonly Color Gold = new Color32(255, 210, 60, 255), Green = new Color32(10, 214, 0, 255), Red = new Color32(255, 92, 92, 255), Dark = new Color32(14, 12, 24, 225), Purple = new Color32(141, 58, 219, 255), Grey = new Color32(70, 62, 96, 255);
        static GUIStyle style;

        void OnGUI()
        {
            if (robot == null || Event.current.type != EventType.Repaint || !(Power.Steered || (Reporting && !onBreak && !Health.Broken))) return;
            float u = Screen.height / 1080f, line = 46f * u, wide = 640f * u, x = 40f * u, y = Screen.height * 0.3f;
            var all = RobotPower.All;
            bool bob = BobCrane.Instance != null, golf = GolfRobot.Instance != null, cells = StationPower.On;
            int n = all.Count + (bob ? 1 : 0) + (golf ? 1 : 0) + (cells ? 2 : 0);
            Fill(new Rect(x - 4f * u, y - 4f * u, wide + 8f * u, n * line + 28f * u), Purple);
            Fill(new Rect(x, y, wide, n * line + 20f * u), Dark);
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
            style.fontSize = Mathf.Max(10, Mathf.RoundToInt(24f * u));
            y += 10f * u;
            foreach (RobotPower p in all) { Row(ref y, x, u, line, p.Name, p.Level, p.Low, StateOf(p)); }
            if (bob) Cell(ref y, x, u, line, BobCrane.Name);
            if (golf) Cell(ref y, x, u, line, GolfRobot.Name);
            if (!cells) return;
            Cell(ref y, x, u, line, BravoStation.Name);
            Cell(ref y, x, u, line, "Alpha");
        }

        static void Cell(ref float y, float x, float u, float line, string name)
        {
            StationPower.Cell c = StationPower.On ? StationPower.Of(name) : null;
            string says = SaysOf(name);
            Row(ref y, x, u, line, name, c != null ? c.level : -1f, c != null && c.Low, c != null && c.Empty ? StationPower.Words : says == "" ? "Ready" : says);
        }

        // Name, battery, and what is going on. Alpha, Bravo, Bob and Golf only have a battery with "What doesn't kill you...".
        static void Row(ref float y, float x, float u, float line, string name, float level, bool low, string says)
        {
            style.normal.textColor = Green;
            GUI.Label(new Rect(x + 16f * u, y, 130f * u, line), name, style);
            if (level >= 0f)
            {
                Fill(new Rect(x + 150f * u, y + line * 0.3f, 110f * u, line * 0.4f), Grey);
                Fill(new Rect(x + 150f * u, y + line * 0.3f, 110f * u * Mathf.Clamp01(level), line * 0.4f), low ? Red : level > 1.005f ? Gold : Green);
            }
            style.normal.textColor = says.StartsWith("Broken") ? Red : Color.white;
            GUI.Label(new Rect(x + 278f * u, y, 350f * u, line), level > 1.005f ? Mathf.RoundToInt(level * 100f) + "%  " + says : says, style);
            y += line;
        }

        static void Fill(Rect r, Color c)
        {
            Color was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = was;
        }

        // ---------------------------------------------------------------- the ring on the floor, and the little cubes that fly

        static Material Glow(Material plain, Color color)
        {
            Material m = new Material(plain);
            m.mainTexture = null;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color); }
            return m;
        }

        // Dashes around it that turn slowly. It shows how far its help reaches.
        class Ring
        {
            const int Dashes = 36;
            const float Thick = 0.07f, High = 0.05f;            // over the hall's floor, which is a little higher than the warehouse's
            readonly Transform root;
            readonly Mesh mesh;
            readonly Material material;
            float turn, open;

            public Ring(Transform parent, Material plain, Color color, float radius)
            {
                var at = new Vector3[Dashes * 4];
                var normals = new Vector3[Dashes * 4];
                var triangles = new int[Dashes * 6];
                for (int i = 0; i < Dashes; i++)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (i + (k < 2 ? 0.2f : 0.8f)) / Dashes * Mathf.PI * 2f, r = radius + (k % 2 == 0 ? -Thick : Thick) * 0.5f;
                        at[i * 4 + k] = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                        normals[i * 4 + k] = Vector3.up;
                    }
                    int[] two = { 0, 1, 2, 2, 1, 3 };           // clockwise from above
                    for (int k = 0; k < 6; k++) triangles[i * 6 + k] = i * 4 + two[k];
                }
                mesh = new Mesh { name = "Charlie's Ring" };
                mesh.vertices = at;
                mesh.normals = normals;
                mesh.subMeshCount = 1;
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                material = Glow(plain, color);
                root = new GameObject("Charlie's Ring").transform;
                root.SetParent(parent, false);
                root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer shown = root.gameObject.AddComponent<MeshRenderer>();
                shown.sharedMaterial = material;
                shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                root.gameObject.SetActive(false);
            }

            public void Show(Vector3 at, bool on, float dt, float wide)
            {
                open = Mathf.MoveTowards(open, on ? wide : 0f, Time.deltaTime * 3f);
                if (root.gameObject.activeSelf != open > 0f) root.gameObject.SetActive(open > 0f);
                if (open <= 0f) return;
                turn += dt * 12f;
                root.position = at + Vector3.up * High;
                root.rotation = Quaternion.Euler(0f, turn, 0f);
                root.localScale = new Vector3(open, 1f, open);
            }

            public void Remove() { PlayLook.Discard(mesh); PlayLook.Discard(material); }
        }

        // Small cubes from one robot to the other: green ones carry power, blue ones are its camera looking.
        public class Stream
        {
            const int Count = 8;
            const float Life = 0.9f;
            readonly Transform root;
            readonly Transform[] cubes = new Transform[Count];
            readonly Material material;
            float t;

            public Stream(Transform parent, Material plain, Color color)
            {
                material = Glow(plain, color);
                root = new GameObject("Charlie's Stream").transform;
                root.SetParent(parent, false);
                for (int i = 0; i < Count; i++)
                {
                    GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.name = "Spark";
                    Collider c = g.GetComponent<Collider>();
                    c.enabled = false;
                    PlayLook.Discard(c);
                    g.transform.SetParent(root, false);
                    MeshRenderer r = g.GetComponent<MeshRenderer>();
                    r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    cubes[i] = g.transform;
                }
                root.gameObject.SetActive(false);
            }

            public void Show(bool on, Vector3 from, Vector3 to)
            {
                if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
                if (!on) return;
                t += Time.deltaTime / Life;
                for (int i = 0; i < Count; i++)
                {
                    float k = Mathf.Repeat(t + i / (float)Count, 1f);
                    cubes[i].position = Vector3.Lerp(from, to, k) + Vector3.up * (0.5f * Mathf.Sin(k * Mathf.PI));
                    cubes[i].localScale = Vector3.one * (0.1f * Mathf.Sin(Mathf.PI * (0.1f + 0.8f * k)));
                }
            }

            public void Remove() { PlayLook.Discard(material); }
        }
    }
}
