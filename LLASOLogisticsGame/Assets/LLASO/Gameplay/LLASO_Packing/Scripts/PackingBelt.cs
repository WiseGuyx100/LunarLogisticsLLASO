using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.PlayMode;
using UnityEngine;

namespace LLASO.Packing
{
    // The belt behind the packing benches. A closed CTB rides through the inspection machine, Bravo, which looks at it from all sides.
    // A size that Bravo doesn't know yet stays there until the player has checked it (BravoStation). Then it waits on the green rollers.
    // Bravo checks up to three ahead, and then waits until somebody takes one. With the upgrade "Pizza Man" Bravo goes on, and the next one hops on top of it. "Waiting" has the CTBs that stand there, for whatever comes next.
    // PackingStation adds this when the game starts. The belt's line comes from the warehouse's own Path_Packing_To_Pickup.
    [DefaultExecutionOrder(50)]
    public class PackingBelt : MonoBehaviour
    {
        public static PackingBelt Instance { get; private set; }

        // ---- the numbers to play with ----
        const float ScanTime = 2.4f, ApprovedTime = 2.6f;       // seconds
        const float Gap = 0.06f;                                // metres between two CTBs
        const float BeforeStart = 0.35f;                        // there is this much belt before the line's first point
        const int Ahead = 3;                                    // so many approved ones may stand behind Bravo before it waits
        const float Rollers = 0.6f;                             // half the length of the green end
        const float UnderIt = 0.4f;                             // the scanner sees a CTB that is this far from its middle
        const float SlideTime = 0.45f, HopTime = 0.8f;
        const float StackHigh = 1.6f;                           // metres. Then the next stack starts, if there is room
        const float Highest = 4f;                               // then Bravo has to wait after all
        const float StackHalf = 0.51f;                          // half of the widest CTB: stacks keep that far apart
        const float Sinks = 2.5f;                               // metres a second, when the one below is taken
        const float ComesOn = 0.3f;                             // so far from the middle of a stack something still lies on top of it

        class Ride
        {
            public CtbBag bag;
            public float s, half;                               // its middle along the line, and half its length there
            public Quaternion turn, fromTurn;
            public Vector3 from;
            public float joining = 1f;                          // 1 to 0 while it slides onto the belt
            public float scan;                                  // seconds under the scanner
            public bool rolls, hops;
            public Ride below;                                  // it lies on this one, null = on the belt
            public float high;                                  // its floor above the belt
        }

        readonly List<Ride> rides = new List<Ride>();           // the front one first
        Vector3 start, along, side;
        float scanAt, end, machineHalf = 0.8f, speed, nextLook, approvedUntil, wrongUntil;
        bool ready;

        // Called when a CTB has passed the inspection.
        public event Action<CtbBag> Approved;

        public bool Ready { get { return ready; } }
        public Vector3 Along { get { return along; } }          // the way it runs

        public Transform Machine { get; private set; }          // Bravo. Null when it isn't in the scene
        public Vector3 Scanner { get { return start + along * scanAt; } }
        public bool Scanning { get; private set; }              // a CTB stands under it
        public bool MoreToCheck { get { return rides.Exists(r => r.bag != null && !r.bag.Scanned); } }

        // The player made a mistake at the check: the red lamp.
        public void Wrong() { wrongUntil = Time.time + 1f; }

        // Enough approved ones wait behind Bravo.
        public bool QueueFull { get { return rides.FindAll(r => r.bag != null && r.bag.Scanned && r.below == null && r.s > scanAt + 0.01f).Count >= Ahead; } }

        // Enough checked ones wait behind Bravo already, so nothing new is inspected. An approved one that somebody laid down in front of
        // Bravo again doesn't count: it can't get away before the others.
        bool FullFor(Ride one) { return !CtbUpgrades.PizzaMan && rides.FindAll(r => r.bag != null && r.bag.Scanned && r.below == null && r.s > one.s).Count >= Ahead; }
        public bool Blocked { get; private set; }               // one stands under it and has to wait for that

        // Approved CTBs on the green rollers that nothing lies on, the front one first.
        public List<CtbBag> Waiting
        {
            get
            {
                var all = new List<CtbBag>();
                foreach (Ride r in rides) if (r.bag != null && r.bag.Scanned && r.joining <= 0f && r.s + r.half > end - 2f * Rollers && On(r) == null) all.Add(r.bag);
                return all;
            }
        }

        static Transform PathIn(Transform warehouse)
        {
            Transform path = warehouse.Find("BeltPaths/Path_Packing_To_Pickup");
            return path != null && path.childCount >= 3 ? path : null;
        }

        // LLASO > Transform to Play Mode: the machine is dark until something lies under it.
        public static void ShowInScene(PlayLook look, Transform warehouse, Vector3 biggest, TMPro.TMP_FontAsset font)
        {
            Transform path = PathIn(warehouse);
            if (path == null) return;
            Vector3 way = path.GetChild(path.childCount - 1).position - path.GetChild(0).position;
            look.Mark("Approved CTBs", path.GetChild(path.childCount - 1).position + Vector3.up * biggest.y * 0.5f, Quaternion.LookRotation(way), new Vector3(biggest.z, biggest.y, 2f * Rollers));
            Transform machine = MachineAt(path.GetChild(1).position);
            if (machine == null) return;
            BravoStation.ShowInScene(look, machine, font);
            foreach (Renderer r in machine.GetComponentsInChildren<Renderer>())
            {
                if (r.name.StartsWith("ScanBeam")) look.Hide(r.gameObject);
                else if (r.name.StartsWith("StackLight_") || r.name == "Screens") look.Darken(r, Dark, DarkGlow, r.name == "Screens" ? "Approved" : "");
            }
        }

        public static PackingBelt StartUp(GameObject on, Transform warehouse)
        {
            Transform path = PathIn(warehouse);
            if (path == null)
            {
                Debug.LogWarning("Packing belt: BeltPaths/Path_Packing_To_Pickup wasn't found, so CTBs can't ride through the inspection.");
                return null;
            }
            PackingBelt b = on.AddComponent<PackingBelt>();
            b.SetUp(path.GetChild(0).position, path.GetChild(1).position, path.GetChild(path.childCount - 1).position);
            return b;
        }

        void SetUp(Vector3 first, Vector3 scanner, Vector3 last)
        {
            start = first;
            along = last - first;
            along.y = 0f;
            end = along.magnitude + Rollers - 0.03f;
            along = along.normalized;
            side = Vector3.Cross(Vector3.up, along);
            scanAt = Vector3.Dot(scanner - start, along);
            speed = DeliveryManager.Instance != null ? DeliveryManager.Instance.beltSpeed : 0.8f;
            FindMachine(scanner);
            Instance = this;
            ready = true;
        }

        void OnDestroy()
        {
            foreach (Material m in made) Destroy(m);
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- where on the belt

        public float At(Vector3 p) { return Vector3.Dot(p - start, along); }

        float Off(Vector3 p) { return Vector3.Dot(p - start, side); }

        Vector3 Place(Ride r) { return start + along * r.s + Vector3.up * (r.high + r.bag.Kind.size.y * 0.5f + 0.004f); }

        // ---------------------------------------------------------------- stacks

        Ride On(Ride below) { return rides.Find(r => r.below == below); }

        Ride Top(Ride bottom)
        {
            Ride top = bottom;
            for (Ride next = On(top); next != null; next = On(top)) top = next;
            return top;
        }

        // The height of the floor for something that lies on that one.
        static float HighOn(Ride below) { return below == null ? 0f : HighOn(below.below) + below.bag.Kind.size.y + 0.004f; }

        // The widest one in it.
        float HalfOf(Ride bottom)
        {
            float half = CtbUpgrades.PizzaMan && bottom.bag != null && bottom.bag.Scanned ? Mathf.Max(StackHalf, bottom.half) : bottom.half;
            for (Ride next = On(bottom); next != null; next = On(next)) half = Mathf.Max(half, next.half);
            return half;
        }

        // Pizza Man: the front stack that isn't too high yet. The last one gets everything when there is no room for another one.
        Ride StackFor(Ride r)
        {
            if (!CtbUpgrades.PizzaMan) return null;
            Ride last = null;
            foreach (Ride bottom in rides)
            {
                if (bottom == r || bottom.below != null || bottom.bag == null || !bottom.bag.Scanned || bottom.rolls || bottom.joining > 0f || bottom.s <= r.s) continue;
                last = bottom;
                if (HighOn(Top(bottom)) + r.bag.Kind.size.y <= StackHigh) return bottom;
            }
            bool nextFits = r.s - 2f * StackHalf - Gap > scanAt - UnderIt + 0.02f;               // under the scanner, behind a second stack
            return last != null && !nextFits && HighOn(Top(last)) < Highest ? last : null;
        }

        void HopOn(Ride r, Ride bottom, float seconds)
        {
            r.below = Top(bottom);
            r.s = bottom.s;
            r.high = HighOn(r.below);
            r.from = r.bag.transform.position;
            r.fromTurn = r.bag.transform.rotation;
            r.joining = 1f;
            r.hops = seconds > 0f;
            r.rolls = false;
            Order();
        }

        // Stacks keep their order, from the belt up.
        void Order()
        {
            rides.Sort((a, b) => { int c = b.s.CompareTo(a.s); return c != 0 ? c : HighOn(a.below).CompareTo(HighOn(b.below)); });
        }

        // What lay on it comes down.
        void Remove(Ride r)
        {
            rides.Remove(r);
            foreach (Ride o in rides) if (o.below == r) o.below = r.below;
        }

        // Where the player looks: at the belt, or right over it. "s" is the place along it.
        public bool Aim(Ray view, float reach, out float s)
        {
            s = 0f;
            Vector3 flat = view.direction;
            flat.y = 0f;
            Vector3 p = view.origin;
            bool hit = false;
            if (view.direction.y < -0.02f)                                              // on its surface
            {
                p = view.origin + view.direction * ((start.y + 0.1f - view.origin.y) / view.direction.y);
                hit = view.origin.y > start.y + 0.1f && Mathf.Abs(Off(p)) < 0.6f;
            }
            float across = Vector3.Dot(view.direction, side);
            if (!hit && Mathf.Abs(across) > 0.1f)                                       // or through the air above its middle
            {
                float t = -Off(view.origin) / across;
                p = view.origin + view.direction * t;
                hit = t > 0f && p.y > start.y - 0.05f && p.y < start.y + 0.85f;
            }
            if (!hit) return false;
            s = At(p);
            p.y = view.origin.y;
            return (p - view.origin).magnitude <= reach && s > -BeforeStart && s < end;
        }

        // In front of the machine. What is approved already may lie down behind it too.
        float Last(CtbBag bag) { return bag.Scanned ? end - bag.Kind.size.x * 0.5f : scanAt - machineHalf - bag.Kind.size.x * 0.5f; }

        public bool PastTheScanner(CtbBag bag, float s) { return !bag.Scanned && s > scanAt - machineHalf; }

        // The free place nearest to "s", not farther away than "within".
        public bool Room(CtbBag bag, ref float s, float within = 0.8f)
        {
            float half = bag.Kind.size.x * 0.5f, low = half - BeforeStart, high = Last(bag);
            for (float d = 0f; d <= within + 0.001f; d += 0.05f)
                for (int way = -1; way <= 1; way += 2)
                {
                    float at = Mathf.Clamp(s + d * way, low, high);
                    if (Mathf.Abs(at - s) > within + 0.3f || !Free(at, half)) continue;
                    s = at;
                    return true;
                }
            return false;
        }

        bool Free(float s, float half)
        {
            foreach (Ride r in rides) if (r.below == null && Mathf.Abs(r.s - s) < HalfOf(r) + half + Gap * 0.5f) return false;
            return true;
        }

        // ---------------------------------------------------------------- on and off

        // Lays a closed CTB on the belt. It slides there from where it is now.
        public bool Put(CtbBag bag, float s, float within = 0.8f)
        {
            if (!ready || bag == null || bag.IsOpen || Has(bag) || !Room(bag, ref s, within)) return false;
            Join(bag, s);
            return true;
        }

        public bool Has(CtbBag bag) { return rides.Exists(r => r.bag == bag); }

        // It has rolled as far as it can.
        public bool StandsStill(CtbBag bag) { return rides.Exists(r => r.bag == bag && !r.rolls && r.joining <= 0f && Mathf.Abs(r.high - HighOn(r.below)) < 0.002f); }

        // Bob lifts it off.
        public void Take(CtbBag bag) { Ride r = rides.Find(x => x.bag == bag); if (r != null) Remove(r); }

        // Can a closed CTB slide onto the belt from here? It lies on a bench next to it.
        public bool InReach(CtbBag bag, out float s)
        {
            Vector3 p = bag.transform.position;
            s = At(p);
            return ready && !bag.IsOpen && Mathf.Abs(Off(p)) < 2f && p.y > start.y - 0.1f && Room(bag, ref s, 1.5f);
        }

        void Join(CtbBag bag, float s)
        {
            Ride r = new Ride { bag = bag, s = s, half = bag.Kind.size.x * 0.5f, from = bag.transform.position, fromTurn = bag.transform.rotation };
            r.turn = Quaternion.LookRotation(Vector3.Dot(bag.transform.forward, side) >= 0f ? side : -side);       // the long side along the belt
            Rigidbody body = bag.Body;
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            rides.Add(r);
            Order();
        }

        // A CTB that was just dropped on the belt, or that lay there when the game was saved.
        void FindLoose()
        {
            nextLook = Time.time + 0.25f;
            if (PackingStation.Instance == null) return;
            var some = new List<CtbBag>(PackingStation.Instance.Bags);
            some.RemoveAll(b => b == null);
            some.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));      // a stack is built from the belt up
            foreach (CtbBag b in some)
            {
                if (b == null || b.IsOpen || b.Body.isKinematic || !b.Body.useGravity || Has(b)) continue;
                Vector3 p = b.transform.position;
                float s = At(p), half = b.Kind.size.x * 0.5f;
                if (Mathf.Abs(Off(p)) > 0.5f || p.y < start.y || s < -BeforeStart || s > end) continue;
                Ride under = b.Scanned ? rides.Find(r => r.below == null && r.bag != null && r.bag.Scanned && Mathf.Abs(r.s - s) < ComesOn) : null;
                if (under != null && p.y - b.Kind.size.y * 0.5f > start.y + HighOn(Top(under)) - 0.1f)      // it lies on that one
                {
                    if (p.y - b.Kind.size.y * 0.5f > start.y + HighOn(Top(under)) + 0.3f) continue;
                    Join(b, s);
                    HopOn(rides.Find(r => r.bag == b), under, 0f);
                    continue;
                }
                if (p.y > start.y + b.Kind.size.y * 0.5f + 0.35f) continue;
                s = Mathf.Clamp(s, half - BeforeStart, end - half);
                if (Free(s, half)) Join(b, s);
            }
        }

        // The whole mission is cleared.
        public void Clear()
        {
            rides.Clear();
            approvedUntil = wrongUntil = 0f;
        }

        // ---------------------------------------------------------------- riding

        void Update()
        {
            if (!ready) return;
            if (Time.time >= nextLook) FindLoose();
            float limit = end;
            Ride under = null;
            BravoStation bravo = BravoStation.Instance;
            Ride hop = null;
            Blocked = false;
            foreach (Ride r in rides)
            {
                if (r.bag == null) continue;
                if (r.below != null)
                {
                    if (r.joining > 0f) r.joining = Mathf.Max(0f, r.joining - Time.deltaTime / (r.hops ? HopTime : SlideTime));
                    r.rolls = false;
                    Ride bottom = r.below;
                    while (bottom.below != null) bottom = bottom.below;
                    r.s = bottom.s;
                    r.high = r.joining > 0f ? HighOn(r.below) : Mathf.MoveTowards(r.high, HighOn(r.below), Sinks * Time.deltaTime);
                    Show(r);
                    continue;
                }
                r.high = Mathf.MoveTowards(r.high, 0f, Sinks * Time.deltaTime);
                bool past = r.bag.Scanned || r.s > scanAt + 0.01f;
                float to = Mathf.Min(limit - (r.bag.Scanned && limit < end ? HalfOf(r) : r.half), past ? end : scanAt);
                if (r.joining > 0f) r.joining = Mathf.Max(0f, r.joining - Time.deltaTime / SlideTime);
                else if (r.rolls = r.s < to) r.s = Mathf.Min(to, r.s + speed * Time.deltaTime);
                else if (!past && r.s >= scanAt - UnderIt)       // right under it, or nearly when the ones in front of it wait
                {
                    if (FullFor(r) && (bravo == null || bravo.Bag != r.bag)) Blocked = true;          // somebody has to take the one in front of it first
                    else
                    {
                        under = r;
                        r.scan += Time.deltaTime * (bravo != null ? bravo.Speed : 1f);
                    }
                }
                else if (r.bag.Scanned && hop == null && StackFor(r) != null) hop = r;
                limit = r.s - HalfOf(r) - Gap;
                Show(r);
            }
            if (hop != null) HopOn(hop, StackFor(hop), HopTime);

            Scanning = under != null;
            if (under != null && under.scan >= ScanTime && (bravo == null || bravo.Passes(under.bag)))
            {
                CtbBag b = under.bag;
                under = null;
                b.Scanned = true;
                approvedUntil = Time.time + ApprovedTime;
                AIHelper.Report("The " + b.name + " passed the inspection");
                if (Approved != null) Approved(b);
            }
            Light(under != null ? under.scan : -1f);
            if (CtbUpgrades.Wings) LetFly();
        }

        // wha...what? The small ones that nothing lies on fly to the container.
        void LetFly()
        {
            foreach (CtbBag b in Waiting)
            {
                if (!StandsStill(b) || !CtbFlight.Wants(b)) continue;
                if (!CtbFlight.Start(b)) return;                // no room over there now
                Take(b);
                return;
            }
        }

        void Show(Ride r)
        {
            float k = Mathf.SmoothStep(0f, 1f, 1f - r.joining);
            Vector3 to = Place(r), p = Vector3.Lerp(r.from, to, k);
            if (r.hops && r.joining > 0f)                       // up first, and then over the others
            {
                p = Vector3.Lerp(r.from, to, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.9f, 1f - r.joining)));
                p.y = Mathf.Lerp(r.from.y, Mathf.Max(r.from.y, to.y) + 0.1f, Mathf.SmoothStep(0f, 1f, (1f - r.joining) / 0.45f)) - 0.1f * Mathf.InverseLerp(0.85f, 1f, 1f - r.joining);
            }
            else p.y += Mathf.Sin(k * Mathf.PI) * 0.06f;
            r.bag.Body.position = r.bag.transform.position = p;
            r.bag.Body.rotation = r.bag.transform.rotation = Quaternion.Slerp(r.fromTurn, r.turn, k);
        }

        // Somebody took it: the player's hands, or a robot later on.
        void LateUpdate()
        {
            for (int i = rides.Count - 1; i >= 0; i--)
            {
                CtbBag b = rides[i].bag;
                if (b != null && !b.IsOpen && b.Body.useGravity) continue;
                if (b != null && !b.IsOpen) b.Body.isKinematic = false;
                Remove(rides[i]);
            }
        }

        // ---------------------------------------------------------------- the machine: beams, lamps, and the APPROVED screen

        const float Dark = 0.22f, DarkGlow = 0.02f;             // a lamp that is off

        class Lamp { public Renderer renderer; public Material[] on, off; public bool lit = true; }

        readonly List<Material> made = new List<Material>();
        readonly List<GameObject> beams = new List<GameObject>();
        Lamp red, amber, green, screen;

        static Transform MachineAt(Vector3 scanner)
        {
            Transform found = null;
            float nearest = 3f;
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name != "StackLight_Green") continue;
                Vector3 d = t.position - scanner;
                d.y = 0f;
                if (d.magnitude >= nearest) continue;
                nearest = d.magnitude;
                found = t.parent;
            }
            return found;
        }

        void FindMachine(Vector3 scanner)
        {
            Transform found = MachineAt(scanner);
            if (found == null) { Debug.LogWarning("Packing belt: the inspection machine wasn't found, so CTBs are inspected without its lights."); return; }
            Machine = found;
            scanAt = At(found.position);                        // where it really stands
            foreach (Renderer r in found.GetComponentsInChildren<Renderer>())
            {
                if (r.name == "Frame" || r.name == "Base") machineHalf = Mathf.Max(machineHalf, Mathf.Abs(Vector3.Dot(r.bounds.extents, along)));
                if (r.name.StartsWith("ScanBeam")) beams.Add(r.gameObject);
                else if (r.name == "StackLight_Red") red = Make(r, "");
                else if (r.name == "StackLight_Amber") amber = Make(r, "");
                else if (r.name == "StackLight_Green") green = Make(r, "");
                else if (r.name == "Screens") screen = Make(r, "Approved");
            }
        }

        // The same lamp when it is off. The team's materials stay as they are.
        Lamp Make(Renderer r, string only)
        {
            Lamp lamp = new Lamp { renderer = r, on = r.sharedMaterials };
            lamp.off = (Material[])lamp.on.Clone();
            for (int i = 0; i < lamp.off.Length; i++)
            {
                if (lamp.on[i] == null || !(lamp.on[i].name ?? "").Contains(only)) continue;
                Material m = new Material(lamp.on[i]);
                foreach (string name in new[] { "_BaseColor", "_Color", "_EmissionColor" })
                {
                    if (!m.HasProperty(name)) continue;
                    Color c = m.GetColor(name);
                    float k = name == "_EmissionColor" ? DarkGlow : Dark;
                    m.SetColor(name, new Color(c.r * k, c.g * k, c.b * k, c.a));
                }
                made.Add(m);
                lamp.off[i] = m;
            }
            return lamp;
        }

        static void Set(Lamp lamp, bool lit)
        {
            if (lamp == null || lamp.lit == lit || lamp.renderer == null) return;
            lamp.lit = lit;
            lamp.renderer.sharedMaterials = lit ? lamp.on : lamp.off;
        }

        // "scan" is how long it has been looking, below zero when nothing is there.
        void Light(float scan)
        {
            bool waits = scan >= ScanTime, looks = scan >= 0f && !waits, good = Time.time < approvedUntil;      // it waits for the player
            foreach (GameObject g in beams) if (g != null && g.activeSelf != looks) g.SetActive(looks);
            Set(amber, waits || (looks && Mathf.Repeat(scan, 0.5f) < 0.3f));
            Set(green, good);
            Set(screen, good);
            Set(red, Time.time < wrongUntil);
        }
    }
}
