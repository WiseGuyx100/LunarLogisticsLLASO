using System;
using System.Collections.Generic;
using LLASO.Carts;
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
        public readonly RobotDriver driver;
        public readonly Vector3 middle, size;                   // its box in metres, seen from the robot
        public readonly Pose2 home;
        readonly float ground;
        readonly MonoBehaviour control;                         // the team's remote control
        readonly Func<bool> works;
        public float waited;                                    // seconds since it had something to do
        readonly List<Collider> off = new List<Collider>();

        public bool Broken { get; private set; }
        public Stands Where { get; private set; }
        public float Since { get; private set; }                // when it came to where it is now
        public string Fault { get; private set; }               // what is wrong with it. Nobody knows until Charlie has looked at it
        public string Part { get; private set; }                // the spare part for that
        public bool Known { get; private set; }                 // Charlie found out: the repair is faster
        public bool Alerted { get; private set; }               // Charlie called for help: Foxtrot comes to the pad right away, and Bob turns around
        public Rigidbody Handle { get; private set; }           // stands for the robot while Bob lifts it. It has no colliders

        public Breakable(string name, MonoBehaviour control, CharacterController body, RobotDriver driver, Vector3 middle, Vector3 size, Func<bool> works)
        {
            this.name = name;
            this.control = control;
            this.body = body;
            this.driver = driver;
            this.middle = middle;
            this.size = size;
            this.works = works;
            robot = control.transform;
            home = Pose2.Of(robot);
            ground = robot.position.y;
        }

        public bool Works { get { return robot != null && !Broken && works(); } }
        public bool Steered { get { return control is IComputerLinkRobot && ((IComputerLinkRobot)control).IsControlled; } }
        public Vector3 Middle { get { return robot.position + robot.rotation * middle; } }
        public float FromFeet { get { return middle.y - size.y * 0.5f; } }      // from its own zero to the floor it stands on
        public float Front { get { return middle.z + size.z * 0.5f; } }

        // The hangar repairs Delta with a wheel, and Hotel with cable.
        static readonly string[] Wheels = { "a worn wheel", "a stuck wheel", "a loose wheel" }, Cables = { "a loose cable", "a worn cable", "a pinched cable" };

        void NewFault()
        {
            Known = Alerted = false;
            bool wheel = name != PackRobot.Name;
            Fault = (wheel ? Wheels : Cables)[UnityEngine.Random.Range(0, 3)];
            Part = wheel ? "spare wheel" : "roll of cable";
        }

        public void Alert() { Alerted = Broken; }
        public void FoundOut() { Known = Broken; }

        public string Words
        {
            get
            {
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
            driver.away = !still;                               // on the pad too: the pad is in the way there already
            Solid(where != Stands.OnTheHook && where != Stands.OnTheForks);
        }

        // Nobody bumps into it while it hangs or rides.
        void Solid(bool solid)
        {
            if (solid)
            {
                foreach (Collider c in off) if (c != null) c.enabled = true;
                off.Clear();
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
            Broken = Known = Alerted = false;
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

    // Now and then one of the robots breaks down while it works under Bob. The player lifts it onto the rescue pad with him,
    // Foxtrot brings it to the repair dock in the hangar, and there it is repaired. After two rescues Bob knows how to do it.
    [DefaultExecutionOrder(220)]            // after the robots and Bob
    public class Breakdowns : MonoBehaviour
    {
        // ---- the numbers to play with ----
        const float Soonest = 6f, Latest = 12f;                 // minutes that the robots work before the next one breaks down
        const float RepairTime = 20f;                           // seconds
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
        float worked, next, told;
        bool soon;                                              // somebody asked for it (the menu)
        string turnOf = "";                                     // who breaks down next, so it isn't always the same one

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
            if (where == Stands.OnTheForks || where == Stands.AtHome) { Pose2 dock; b.StandAt(DockFor(b, out dock) ? dock : b.home); b.Is(Stands.AtHome); }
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
            d.Later();
            Instance = d;
            RescueRobot.StartUp(station, warehouse, plain, font);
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
            worked = 0f;
            soon = finish = false;
            next = Mathf.Lerp(Soonest, Latest, UnityEngine.Random.value) * 60f;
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
                if (!RobotDriver.Halted) Wear();
                return;
            }
            if (b.Steered)
            {
                b.KeepOff();
                if (Time.time > told) station.Tell(b.name + " is broken down. " + Help(b), 6f);
                told = Time.time + 3f;
            }
            smoke.Show(b, Time.deltaTime);
            if (b.Where == Stands.OnThePad && Time.time - b.Since > RepairTime && (RescueRobot.Instance == null || !RescueRobot.Instance.Here)) RepairHere(b);
            if (b.Where != Stands.AtHome || (!finish && (RobotDriver.Halted || Time.time - b.Since < TimeFor(b))) || RobotControlHub.Controlled != null) return;       // Bob switches Delta's keys off and on too
            b.Repair();
            RobotPower battery = RobotPower.Of(b.name);
            if (battery != null) battery.Refill();
            Later();
            station.Tell(b.name + " is repaired and goes back to work.", 7f);
            AIHelper.Report("The robot " + b.name + " was repaired and works again");
        }

        static string Help(Breakable b)
        {
            return b.Where == Stands.OnTheFloor ? "Lift it onto the rescue pad with " + BobCrane.Name + "." : b.Where == Stands.OnThePad ? RescueRobot.Name + " fetches it." : "It is being taken care of.";
        }

        // The robots wear out while they work, and one of them breaks down at a place where Bob can reach it.
        void Wear()
        {
            float wear = 0f;                                    // upgraded robots last longer
            int busy = 0;
            foreach (Breakable x in all)
            {
                RobotPower p = RobotPower.Of(x.name);
                x.waited = p == null || p.Working ? 0f : x.waited + Time.deltaTime;
                if (!x.Works || !Reachable(x) || x.waited > 60f) continue;                  // only standing at its post isn't work
                wear += 1f / Mathf.Max(0.1f, p != null ? p.Sturdy : 1f);
                busy++;
            }
            if (busy > 0) worked += Time.deltaTime * wear / busy;
            if (worked < next) return;
            var ready = all.FindAll(CanBreak);
            Breakable b = ready.Find(x => x.name == turnOf);
            if (b == null && worked > next + 90f && ready.Count > 0) b = ready[0];
            if (b == null && (turnOf == "" || soon) && ready.Count > 0) b = ready[UnityEngine.Random.Range(0, ready.Count)];
            if (b != null) BreakDown(b);
        }

        bool Reachable(Breakable b) { return BobCrane.CanReach(warehouse, b.Middle); }

        bool CanBreak(Breakable b)
        {
            if (!b.Works || !Reachable(b)) return false;
            // not with a cart: its handle hangs over the robot, so nobody could lift it out
            if (Flat(b.robot.position - pad.position) < 2.6f) return false;
            // free all the way up
            float top = b.Middle.y + b.size.y * 0.5f + 0.1f;
            Vector3 half = new Vector3(b.size.x * 0.5f, (warehouse.position.y + 6f - top) * 0.5f, b.size.z * 0.5f), at = b.Middle;
            at.y = top + half.y;
            foreach (Collider c in Physics.OverlapBox(at, half, b.robot.rotation)) if (!c.isTrigger && !c.transform.IsChildOf(b.robot)) return false;
            return true;
        }

        // For the menu LLASO > Break Down a Robot (test): right away, if one is under Bob.
        public string BreakDownNow()
        {
            if (Broken != null) return Broken.name + " is broken down already.";
            Breakable b = all.Find(CanBreak);
            if (b == null)
            {
                if (!all.Exists(x => x.Works)) return CartRobot.Name + " and " + PackRobot.Name + " don't work by themselves yet. Only a working robot breaks down.";
                soon = true;
                worked = next;
                return "The next robot that is under " + BobCrane.Name + " without a load breaks down.";
            }
            BreakDown(b);
            return b.name + " broke down.";
        }

        public void BreakDown(Breakable b)
        {
            b.Break();
            GameObject dock = GameObject.Find("Point_Repair");  // nobody else stands in the repair dock now
            foreach (RobotPower p in RobotPower.All) if (dock != null && p.Visiting && p.Place.Distance(Pose2.Of(dock.transform)) < 1.5f) p.EndVisit();
            Breakable other = all.Find(x => x != b);
            turnOf = other != null ? other.name : "";
            bool knows = BobCrane.Instance != null && BobCrane.Instance.KnowsRescue;
            station.Tell(b.name + " broke down! " + (knows ? BobCrane.Name + " lifts it out." : "Lift it onto the rescue pad with " + BobCrane.Name + "."), 10f);
            AIHelper.Report("The robot " + b.name + " broke down in the warehouse");
        }

        // Foxtrot isn't there, or can't get through: it is repaired in the warehouse.
        public void RepairHere(Breakable b)
        {
            Vector3 at;
            b.Is(Stands.OnTheHook);                             // so it isn't in its own way
            float far = Mathf.Max(b.size.x, b.size.z) + 0.3f;
            if (BobCrane.Instance != null && BobCrane.Instance.FreeFloor(PadEdge.Moved(0f, 2f).At(0f), new Vector3(far, 1f, far), out at)) b.StandAt(new Pose2(at.x, at.z, PadEdge.turn));
            else b.StandAt(b.home);
            b.Is(Stands.AtHome);
        }

        // A saved game is about to be loaded: every robot is fine again, and at home.
        public void StartFresh()
        {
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
