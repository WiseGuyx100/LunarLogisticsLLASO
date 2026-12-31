using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.OpenArea;
using LLASO.PlayMode;
using LLASO.Saving;
using LLASO.Storage;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    public enum Stands { OnTheFloor, OnTheHook, OnThePad, OnTheForks, AtHome }

    // A robot that can break down: it knows whether it is broken, and where it is on its way back.
    public class Breakable
    {
        public readonly string name;
        public readonly Transform robot;
        public readonly CharacterController body;
        public readonly Vector3 middle, size;                   // its box in metres, seen from the robot
        public readonly Pose2 home;
        readonly float ground;
        readonly MonoBehaviour control;                         // the team's remote control
        readonly Func<bool> works, loaded;
        readonly RobotDriver first;
        // Some robots make their driver when they need it first, so this asks for it every time.
        public RobotDriver driver { get { RobotPower p = RobotPower.Of(name); return p != null && p.Driver != null ? p.Driver : first; } }
        public bool due;                                        // its luck has run out: it breaks down at the next good place
        public float dueFor;                                    // seconds since then
        public bool mending;                                    // the player is repairing it by hand, so nobody takes it away
        public bool taken;                                      // Foxtrot's forks are under it
        public bool Lame { get { return name == RescueRobot.Name; } }          // nobody can carry Foxtrot. It limps to its station
        readonly List<Collider> off = new List<Collider>();

        public bool Broken { get; private set; }
        public Stands Where { get; private set; }
        public float Since { get; private set; }                // when it came to where it is now
        public string Fault { get; private set; }               // what is wrong with it. Nobody knows until Charlie has looked at it
        public string Part { get; private set; }                // the spare part for that
        public bool Known { get; private set; }                 // Charlie found out: the repair is faster
        public bool Alerted { get; private set; }               // Charlie called for help: Foxtrot comes to the pad right away, and Bob turns around
        public Rigidbody Handle { get; private set; }           // stands for the robot while Bob lifts it. It has no colliders

        public Breakable(string name, MonoBehaviour control, CharacterController body, RobotDriver driver, Vector3 middle, Vector3 size, Func<bool> works, Func<bool> loaded = null)
        {
            this.name = name;
            this.control = control;
            this.body = body;
            first = driver;
            this.middle = middle;
            this.size = size;
            this.works = works;
            this.loaded = loaded;
            robot = control.transform;
            RobotPower p = RobotPower.Of(name);
            home = p != null ? p.Station : Pose2.Of(robot);
            ground = robot.position.y;
        }

        public bool Works { get { return robot != null && !Broken && !Loaded && works(); } }
        public bool Loaded { get { return loaded != null && loaded(); } }       // it carries something, and doesn't break down with that
        public bool CanMend { get { return Broken && !taken && (Where == Stands.OnTheFloor || Where == Stands.OnThePad); } }
        public bool Steered { get { return control is IComputerLinkRobot && ((IComputerLinkRobot)control).IsControlled; } }
        public Vector3 Middle { get { return robot.position + robot.rotation * middle; } }
        public float FromFeet { get { return middle.y - size.y * 0.5f; } }      // from its own zero to the floor it stands on
        public float Front { get { return middle.z + size.z * 0.5f; } }

        // The hangar repairs Delta with a wheel, Hotel with cable, and the others with the toolbox. The faults go with the games in RepairGames.
        static readonly Dictionary<string, string[]> Faults = new Dictionary<string, string[]>
        {
            { CartRobot.Name, new[] { "a worn wheel", "a stuck wheel", "a loose wheel" } },
            { PackRobot.Name, new[] { "a loose cable", "a worn cable", "a pinched cable" } },
            { RackRobot.Name, new[] { "a crooked lift", "a shaky lift", "a stuck lift" } },
            { SupportRobot.Name, new[] { "a weak signal", "a noisy signal", "a bent antenna" } },
            { RescueRobot.Name, new[] { "a leaking hose", "a loose hose", "a worn hose" } },
        };

        void NewFault()
        {
            Known = Alerted = false;
            string[] mine;
            if (!Faults.TryGetValue(name, out mine)) mine = Faults[CartRobot.Name];
            Fault = mine[UnityEngine.Random.Range(0, mine.Length)];
            Part = name == CartRobot.Name ? "spare wheel" : name == PackRobot.Name ? "roll of cable" : "toolbox";
        }

        // The player picked it up (Charlie's "Machine Love"), or puts it down again.
        public bool Lifted { get; private set; }
        public void Lift(bool up)
        {
            if (Lifted == up || robot == null) return;
            Lifted = up;
            if (Broken) taken = up;                             // nobody else comes for it
            else control.enabled = !up;
            InTheWay(!up, !up);
        }

        public void Alert() { Alerted = Broken; }
        public void FoundOut() { Known = Broken; }

        public string Words
        {
            get
            {
                if (mending) return "You are fixing it";
                if (Known && Where == Stands.OnTheFloor) return "Broken: " + Fault;
                if (Known && Where == Stands.AtHome) return "Repairing " + Fault;
                switch (Where)
                {
                    case Stands.OnTheHook: return "Up in the air!";
                    case Stands.OnThePad: return "Waiting for " + RescueRobot.Name;
                    case Stands.OnTheForks: return "Going to be repaired";
                    case Stands.AtHome: return "Being repaired";
                    default: return "Broken down";
                }
            }
        }

        public void Break()
        {
            if (Broken) return;
            Broken = true;
            due = mending = taken = false;
            NewFault();
            control.enabled = false;                            // it doesn't listen to its keys, and doesn't fall off anything
            Handle = new GameObject("Broken " + name).AddComponent<Rigidbody>();
            Handle.isKinematic = true;
            Handle.useGravity = false;
            Handle.mass = 200f;
            Handle.transform.SetPositionAndRotation(robot.position, robot.rotation);
            Is(Stands.OnTheFloor);
        }

        public void Is(Stands where)
        {
            Where = where;
            Since = Time.time;
            bool still = where == Stands.OnTheFloor || where == Stands.AtHome;
            taken = false;
            InTheWay(still, where != Stands.OnTheHook && where != Stands.OnTheForks);       // not on the pad: the pad is in the way there already
        }

        void InTheWay(bool still, bool solid)
        {
            RobotDriver d = driver;
            if (d != null) d.away = !still;
            Solid(solid);
        }

        // Foxtrot's forks go under it, where it lies on the floor.
        public void Take() { taken = true; InTheWay(false, false); }

        // Nobody bumps into it while it hangs or rides.
        void Solid(bool solid)
        {
            if (solid)
            {
                if (off.Count == 0) return;
                foreach (Collider c in off) if (c != null) c.enabled = true;
                off.Clear();
                RobotPower p = RobotPower.Of(name);
                if (p != null && p.placed != null) p.placed();  // some must not bump into their own model, and Unity forgot that
                return;
            }
            foreach (Collider c in robot.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; off.Add(c); }
        }

        public void Stand(Vector3 at, Quaternion turn)
        {
            bool was = body.enabled;
            body.enabled = false;                               // a CharacterController would put it back
            robot.SetPositionAndRotation(at, turn);
            body.enabled = was;
            if (Handle != null) Handle.transform.SetPositionAndRotation(at, turn);
        }

        // On the floor of the building at that place.
        public void StandAt(Pose2 p) { Stand(new Vector3(p.x, ground, p.z), p.Rotation); }

        // For saved games. What hangs from Bob is saved on the floor below him, and what rides on Foxtrot at the repair dock.
        public void Write(RobotState s)
        {
            s.broken = true;
            s.fault = Fault;
            s.known = Known;
            s.alerted = Alerted;
            s.stands = (int)Where;
            if (Where == Stands.OnTheHook) { s.stands = (int)Stands.OnTheFloor; s.at.y = ground; }
        }

        public void Read(RobotState s)
        {
            Break();
            if (!string.IsNullOrEmpty(s.fault)) Fault = s.fault;
            Known = s.known;
            Alerted = s.alerted;
        }

        public void Repair()
        {
            if (!Broken) return;
            Is(Stands.AtHome);
            Broken = Known = Alerted = mending = due = false;
            if (Handle != null) UnityEngine.Object.Destroy(Handle.gameObject);
            Handle = null;
            control.enabled = true;
        }

        // Somebody took its controls from the computer. It lets go of them right away.
        public void KeepOff()
        {
            control.enabled = true;                             // the remote controls let go when they are switched off
            control.enabled = false;
        }
    }

    // The emptier its battery, the easier a robot breaks down while it works. Then it can't do anything until it is repaired:
    //   the player goes to it and repairs it by hand, with a little game that is different for every robot (RepairStation)
    //   or it is brought to the repair dock in the hangar, where that is quick. Under Bob, he lifts it onto the rescue pad and Foxtrot
    //   fetches it there. Everywhere else Foxtrot takes it off the floor. The player shows Bob two rescues first
    //   Foxtrot itself is too heavy for everybody. When nobody repairs it, it limps to its own station
    // Never more than one at a time.
    [DefaultExecutionOrder(220)]            // after the robots and Bob
    public class Breakdowns : MonoBehaviour
    {
        // ---- the numbers to play with ----
        const float Worst = 0.025f;                             // the chance in every second of work, when the battery is empty
        const float Steep = 8f;                                 // how suddenly that grows. 8: at half a battery it is 250 times smaller, at 15% it is a quarter
        const float Calm = 60f;                                 // seconds after a repair without a new breakdown
        const float RepairTime = 6f;                            // seconds
        const float BobLate = 40f;                              // seconds. Bob doesn't know how, and nobody helps him: then Foxtrot goes itself
        const float KnownFault = 0.5f;                          // times that, when Charlie found out what is wrong
        const float PadHalf = 1.2f;                             // from the middle of the rescue pad to the edge where Foxtrot comes
        const float PadDeck = 0.36f, Edge = 0.12f;
        public const float BlockHigh = 0.16f;                   // the blocks on the pad, so the forks fit under a robot

        public static Breakdowns Instance { get; private set; }
        static readonly List<Breakable> all = new List<Breakable>();
        static readonly Vector3 Out = Vector3.left;             // Foxtrot's side of the pad, seen from the warehouse

        CartStation station;
        Transform warehouse, pad;
        Smoke smoke;
        Material dark, purple;
        float calmUntil, told;
        OpenAreaDoor[] doors;

        public static Breakable Add(Breakable b)
        {
            all.RemoveAll(x => x.robot == null || x.name == b.name);
            all.Add(b);
            return b;
        }

        // The repair dock in the hangar, and how a robot stands there: its face to the side where Foxtrot comes from.
        public static bool DockFor(Breakable b, out Pose2 place)
        {
            GameObject dock = GameObject.Find("Point_Repair");
            place = b.home;
            if (dock == null) return false;
            place = Pose2.Of(dock.transform);
            place.turn += 180f;
            place = place.Moved(-b.middle.x, -b.middle.z);
            return true;
        }

        static bool AtDock(Breakable b) { Pose2 p; return b != null && b.Where == Stands.AtHome && DockFor(b, out p) && p.Distance(Pose2.Of(b.robot)) < 1f; }

        // From 0 to 1, while the broken robot is being repaired.
        public static float RepairProgress
        {
            get
            {
                Breakable b = Broken;
                return b == null || b.Where != Stands.AtHome ? 0f : Mathf.Clamp01((Time.time - b.Since) / TimeFor(b));
            }
        }

        static float TimeFor(Breakable b) { RobotPower p = RobotPower.Of(b.name); return RepairTime * (b.Known ? KnownFault : 1f) / Mathf.Max(0.1f, p != null ? p.Mend : 1f); }

        // The player brought the right part to the repair dock.
        public static void FinishRepair() { if (Instance != null && AtDock(Broken)) Instance.finish = true; }
        bool finish;

        public static Breakable Find(string name) { return all.Find(b => b.robot != null && b.name == name); }

        // From a saved game: it is still broken, and goes on where it was.
        public void Again(Breakable b, RobotState s)
        {
            if (Broken != null) return;
            b.Read(s);
            Stands where = (Stands)Mathf.Clamp(s.stands, 0, (int)Stands.AtHome);
            Pose2 at = new Pose2(s.at.x, s.at.z, s.turn);
            if (b.Lame) { b.StandAt(at); b.Is(where == Stands.AtHome ? where : Stands.OnTheFloor); }
            else if (where == Stands.OnTheForks || where == Stands.AtHome) { Pose2 dock; b.StandAt(DockFor(b, out dock) ? dock : b.home); b.Is(Stands.AtHome); }
            else if (where == Stands.OnThePad) { b.Stand(PadPlace(b).At(s.at.y), PadPlace(b).Rotation); b.Is(where); }
            else b.StandAt(at);
        }

        // The one that is broken now, or null. Never more than one.
        public static Breakable Broken { get { return all.Find(b => b.robot != null && b.Broken); } }

        public static void StartUp(CartStation station, Transform warehouse, Material plain, TMP_FontAsset font)
        {
            Breakdowns d = station.gameObject.AddComponent<Breakdowns>();
            d.station = station;
            d.warehouse = warehouse;
            d.pad = warehouse.Find("LoadingArea/RescuePad");
            d.dark = Of(plain, new Color32(58, 54, 74, 255));
            d.purple = Of(plain, new Color32(141, 58, 219, 255));
            d.smoke = new Smoke(station.transform, d.dark, d.purple);
            d.doors = FindObjectsByType<OpenAreaDoor>(FindObjectsSortMode.None);
            Instance = d;
            RescueRobot.StartUp(station, warehouse, plain, font);
            RepairStation.StartUp(station, font);
        }

        static Material Of(Material plain, Color color)
        {
            Material m = new Material(plain);
            m.mainTexture = null;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            return m;
        }

        void OnDestroy()
        {
            PlayLook.Discard(dark);
            PlayLook.Discard(purple);
            if (Instance == this) Instance = null;
        }

        void Later()
        {
            finish = false;
            calmUntil = Time.time + Calm;
            foreach (Breakable b in all) b.due = false;
        }

        // ---------------------------------------------------------------- the rescue pad

        // Which way a robot on the pad looks: to the side where Foxtrot comes, so it looks at Foxtrot.
        public Pose2 PadPlace(Breakable b)
        {
            return Way(warehouse, pad).Moved(0f, PadHalf - Edge - b.Front);
        }

        public static float HeightOf(Transform pad) { return pad.position.y + PadDeck + BlockHigh; }
        public static Pose2 Way(Transform warehouse, Transform pad) { return Pose2.Of(pad.position, warehouse.TransformDirection(Out)); }
        public float PadHeight { get { return HeightOf(pad); } }
        public Vector3 PadMiddle { get { return pad.position; } }
        public Quaternion PadTurn { get { return Way(warehouse, pad).Rotation; } }
        public Pose2 PadEdge { get { return Way(warehouse, pad).Moved(0f, PadHalf); } }      // looks at Foxtrot's side

        // Nothing stands on it?
        public bool PadFree
        {
            get
            {
                foreach (Collider c in Physics.OverlapBox(pad.position + Vector3.up * (PadDeck + 0.25f + 1f), new Vector3(1.05f, 1f, 1.05f), pad.rotation))
                    if (!c.isTrigger && !c.transform.IsChildOf(pad)) return false;
                return true;
            }
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            Breakable b = Broken;
            if (b == null)
            {
                smoke.Hide();
                if (!RobotDriver.Halted && Time.time >= calmUntil) Wear();
                return;
            }
            if (b.Steered)
            {
                b.KeepOff();
                if (Time.time > told) station.Tell(b.name + " is broken. " + Help(b), 4f);
                told = Time.time + 3f;
            }
            smoke.Show(b, Time.deltaTime);
            if (!b.mending && (b.Where == Stands.OnThePad || ForFoxtrot(b)) && Time.time - b.Since > 20f && (RescueRobot.Instance == null || !RescueRobot.Instance.Here)) RepairHere(b);
            if (b.Where != Stands.AtHome || (!finish && (RobotDriver.Halted || Time.time - b.Since < TimeFor(b))) || RobotControlHub.Controlled != null) return;       // Bob switches Delta's keys off and on too
            Works(b);
            AIHelper.Report("The robot " + b.name + " was repaired and works again");
        }

        // It is as good as new, with a full battery.
        void Works(Breakable b)
        {
            b.Repair();
            RobotPower battery = RobotPower.Of(b.name);
            if (battery != null) battery.Refill();
            Later();
            station.Tell(b.name + " is fixed!", 4f);
        }

        // The player repaired it, right where it is.
        public void MendedByHand(Breakable b, string by = null)
        {
            if (b != Broken || !b.CanMend) return;
            if (b.Where == Stands.OnThePad) BesideThePad(b);
            Works(b);
            AIHelper.Report(by != null ? by + " repaired the robot " + b.name + " where it stood. It had " + b.Fault : "Repaired the robot " + b.name + " by hand. It had " + b.Fault);
        }

        // Does Foxtrot take it off the floor? Not where Bob can lift it, unless Bob doesn't know how and nobody drives him.
        public bool ForFoxtrot(Breakable b)
        {
            if (b == null || !b.Broken || b.Lame || b.Where != Stands.OnTheFloor) return false;
            BobCrane bob = BobCrane.Instance;
            return !Reachable(b) || bob == null || (!bob.KnowsRescue && !bob.IsControlled && Time.time - b.Since > BobLate);
        }

        // Who comes, for the message on the screen.
        public string Help(Breakable b)
        {
            if (b.Lame) return "Fix it, or it limps home.";
            if (b.Where != Stands.OnTheFloor) return b.Where == Stands.OnThePad ? RescueRobot.Name + " fetches it." : "Help is coming.";
            if (ForFoxtrot(b)) return "Fix it, or " + RescueRobot.Name + " fetches it.";
            return "Fix it, or " + (BobCrane.Instance != null && BobCrane.Instance.KnowsRescue ? BobCrane.Name + " takes it." : "lift it with " + BobCrane.Name + ".");
        }

        // The chance that it breaks down in one second of work. "level" is its battery, "sturdy" its upgrades.
        public static float Risk(float level, float sturdy = 1f) { return Worst * Mathf.Pow(1f - Mathf.Clamp01(level), Steep) / Mathf.Max(0.1f, sturdy); }

        // Every robot that works takes its chance. Then it breaks down at the next place where it can be helped.
        void Wear()
        {
            float dt = Time.deltaTime;
            foreach (Breakable x in all)
            {
                RobotPower p = RobotPower.Of(x.name);
                if (x.robot == null || p == null || p.Charging || p.Level > 0.9f || SupportRobot.Protects(x.robot.position)) { x.due = false; continue; }      // it made it to its charger
                if (!x.due)
                {
                    if (!x.Works || !p.Busy || UnityEngine.Random.value >= Risk(p.Level, p.Sturdy) * dt) continue;
                    x.due = true;
                    x.dueFor = 0f;
                }
                x.dueFor += dt;
                if (!x.Works || !p.Busy || !CanBreak(x, x.dueFor < 20f)) continue;
                BreakDown(x);
                return;
            }
        }

        bool Reachable(Breakable b) { return BobCrane.CanReach(warehouse, b.Middle); }

        // "well": there is also room for Foxtrot, where Bob can't reach it.
        bool CanBreak(Breakable b, bool well = true)
        {
            if (!b.Works) return false;
            return Good(b, well);
        }

        bool Good(Breakable b, bool well)
        {
            RobotDriver d = b.driver;
            if (d == null || !d.Map.Ready || d.away || b.Loaded) return false;
            if (Flat(b.robot.position - pad.position) < 2.6f) return false;
            // the others still have to get through the doors, and to the stations
            foreach (OpenAreaDoor door in doors) if (door != null && Flat(door.transform.position - b.robot.position) < 3f) return false;
            if (Flat(b.robot.position - b.home.At(0f)) < 2.5f) return false;
            Pose2 dock;
            if (DockFor(b, out dock) && Flat(b.robot.position - dock.At(0f)) < 4f) return false;
            bool bob = !b.Lame && Reachable(b);
            // Under Bob free all the way up, and nowhere under something. Not with a cart: its handle hangs over the robot
            float top = b.Middle.y + b.size.y * 0.5f + 0.1f, high = bob ? warehouse.position.y + 6f - top : 0.8f;
            Vector3 half = new Vector3(b.size.x * 0.5f, high * 0.5f, b.size.z * 0.5f), at = b.Middle;
            at.y = top + half.y;
            foreach (Collider c in Physics.OverlapBox(at, half, b.robot.rotation)) if (!c.isTrigger && !c.transform.IsChildOf(b.robot)) return false;
            return bob || b.Lame || !well || RescueRobot.Instance == null || RescueRobot.Instance.HasRoom(b);
        }

        // For the menu LLASO > Break Down a Robot (test): right away, whatever its battery says. With a name it doesn't have to work.
        public string BreakDownNow(string name = null)
        {
            if (Broken != null) return Broken.name + " is broken down already.";
            if (name != null)
            {
                Breakable one = Find(name);
                if (one == null) return name + " isn't there.";
                if (one.Steered || !Good(one, false)) return name + " can't break down right now. Try again when it is out in the open, without a load.";
                BreakDown(one);
                return name + " broke down.";
            }
            Breakable b = all.Find(x => CanBreak(x));
            if (b == null)
            {
                foreach (Breakable x in all) if (x.robot != null) { x.due = true; x.dueFor = 0f; }
                foreach (RobotPower p in RobotPower.All) if (p.Level > 0.5f) p.Has(0.5f);       // or a full battery would save it
                calmUntil = 0f;
                return "The next robot that works without a load breaks down.";
            }
            BreakDown(b);
            return b.name + " broke down.";
        }

        public void BreakDown(Breakable b)
        {
            b.Break();
            GameObject dock = GameObject.Find("Point_Repair");  // nobody else stands in the repair dock now
            foreach (RobotPower p in RobotPower.All) if (dock != null && p.Visiting && p.Place.Distance(Pose2.Of(dock.transform)) < 1.5f) p.EndVisit();
            station.Tell(b.name + " broke down! " + Help(b), 6f);
            AIHelper.Report("The robot " + b.name + " broke down");
        }

        // Foxtrot isn't there, or can't get through: it is repaired in the warehouse, or where it lies.
        public void RepairHere(Breakable b)
        {
            if (b.Where != Stands.OnTheFloor) BesideThePad(b);
            b.Is(Stands.AtHome);
        }

        void BesideThePad(Breakable b)
        {
            Vector3 at;
            b.Is(Stands.OnTheHook);                             // so it isn't in its own way
            float far = Mathf.Max(b.size.x, b.size.z) + 0.3f;
            if (BobCrane.Instance != null && BobCrane.Instance.FreeFloor(PadEdge.Moved(0f, 2f).At(0f), new Vector3(far, 1f, far), out at)) b.StandAt(new Pose2(at.x, at.z, PadEdge.turn));
            else b.StandAt(b.home);
            b.Is(Stands.OnTheFloor);
        }

        // A saved game is about to be loaded: every robot is fine again, and at home.
        public void StartFresh()
        {
            if (RepairStation.Instance != null) RepairStation.Instance.Close();
            if (RescueRobot.Instance != null) RescueRobot.Instance.StartFresh();
            foreach (Breakable b in all)
            {
                if (b.robot == null || !b.Broken) continue;
                b.Is(Stands.OnTheHook);
                b.StandAt(b.home);
                b.Repair();
            }
            foreach (RobotPower p in RobotPower.All) { p.EndVisit(); p.Refill(); }
            Later();
        }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

        // Small dark cubes that rise from it, and a purple one between them.
        class Smoke
        {
            const int Count = 7;
            const float Life = 1.8f, High = 1.1f;
            readonly Transform root;
            readonly Transform[] puffs = new Transform[Count];
            readonly Vector2[] side = new Vector2[Count];
            readonly float[] age = new float[Count];

            public Smoke(Transform parent, Material dark, Material purple)
            {
                root = new GameObject("Smoke").transform;
                root.SetParent(parent, false);
                for (int i = 0; i < Count; i++)
                {
                    GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.name = "Puff";
                    Collider c = g.GetComponent<Collider>();
                    c.enabled = false;
                    PlayLook.Discard(c);
                    g.transform.SetParent(root, false);
                    MeshRenderer r = g.GetComponent<MeshRenderer>();
                    r.sharedMaterial = i % 3 == 2 ? purple : dark;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    puffs[i] = g.transform;
                    age[i] = Life * i / Count;
                }
                Hide();
            }

            public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }

            public void Show(Breakable b, float dt)
            {
                if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
                Vector3 top = b.Middle + Vector3.up * (b.size.y * 0.5f - 0.05f);
                for (int i = 0; i < Count; i++)
                {
                    age[i] += dt;
                    if (age[i] >= Life) { age[i] -= Life; side[i] = new Vector2((UnityEngine.Random.value - 0.5f) * 0.4f, (UnityEngine.Random.value - 0.5f) * 0.4f); }
                    float t = Mathf.Clamp01(age[i] / Life);
                    puffs[i].position = top + new Vector3(side[i].x * (1f + t), High * t, side[i].y * (1f + t));
                    puffs[i].localScale = Vector3.one * (0.17f * Mathf.Sin(Mathf.PI * (0.15f + 0.85f * t)));
                }
            }
        }
    }
}
