using System.Collections.Generic;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Saving;
using UnityEngine;

namespace LLASO.Loading
{
    public enum Fit { Yes, NotSorted, NeedsCtb, NoRoom, TooHeavy, TooBig, SmallLocker, NeedsPlatform, NotInspected }

    // One rolling rack with three bays, open or with lockers (RackKind). The front, where it is filled, is +Z. What stands on it stays a real object, but it
    // can't be bumped off, and it moves with the rack.
    public class CargoRack : MonoBehaviour
    {
        // Made to fit through the container's door (1.6 m wide, 1.9 m high) and to hold every size of CTB on every shelf.
        public const float Width = 1.10f, Depth = 0.90f, Height = 1.80f, Board = 0.025f, FirstShelf = 0.10f, Clear = 0.54f;
        public const float Limit = 700f;                                // kg, the same as NASA's International Standard Payload Rack
        public const int Units = 24;                                    // so many CTBs of size 1U fit in any kind
        const float UnitVolume = 0.0529f;                               // m3, one 1U
        public static readonly Vector3 Shelf = new Vector3(1.04f, Clear, 0.85f);
        public const int Bays = 3;
        const float MoveSpeed = 9f;

        class Thing
        {
            public Boxed box;
            public Rigidbody body;
            public CtbBag ctb;          // one of these two
            public SupplyItem supply;
            public Transform before;    // its parent when it was loose
            public int shelf;           // index in Kind.cells
            public bool carried;        // Golf still has it in its hand
        }

        readonly List<Thing> things = new List<Thing>();
        readonly List<Collider> own = new List<Collider>();
        RackLook.Parts parts;

        // where it is on the rails, set by LoadingStation
        public int Spot = -1;                                           // the loading spot it belongs to, -1 when it is parked. 2 = under Bob, 3 = anywhere else
        public Lane Lane;                                               // the row in the container it goes to
        public float At;                                                // metres along its rails
        public float Speed;

        // In the container it has to be locked: by the player, or by Golf.
        public bool Parked { get { return Lane != null && Spot < 0; } }
        public bool Locked { get; set; }
        public bool ByHand { get; set; }                                // the player filled it or took something off it in there
        public bool Narrow { get; set; }                                // another rack stands across the aisle, so its doors open only a little
        float bolted;
        const float BoltTime = 0.35f;

        // Echo has it: it stands on its long legs, or it rides. Nobody else can use it then.
        public bool Carried { get; set; }
        public float Floor { get; set; }                                // the height of the floor under it, while it is carried
        public int OnEcho { get; set; }                                 // its place on Echo's back: 1 front, -1 back, 0 not there
        public int TurnedOnEcho { get; set; }
        public float ChangedAt { get; private set; }                    // when something was put on it or taken off
        RackLook look;
        RackLook.Legs legs;

        public RackKind Kind { get; private set; }
        public int KindNumber { get; private set; }
        public int Cells { get { return Kind.cells.Length; } }

        // The locker doors. They open by themselves where somebody looks, takes or puts something, as long as the rack isn't rolling.
        const float OpenAngle = 112f, NarrowAngle = 20f, DoorSpeed = 300f;                 // degrees, degrees a second
        float[] openUntil, angles;
        bool strapped;

        // "reach" goes from 0 (folded away) to 1, "up" is how high the rack stands on them, in metres.
        public void Stretch(float reach, float up)
        {
            if (legs == null) { if (reach <= 0f) return; legs = look.LongLegs(transform); }
            legs.Set(reach, up);
        }

        // Echo's round body is bigger than it looks, and would push against the shelves above it.
        public void LetThrough(Collider robot) { foreach (Collider c in own) if (c.enabled && robot.enabled) Physics.IgnoreCollision(c, robot, true); }

        public float Load { get; private set; }                        // kg of cargo
        // What of that is felt by whoever moves it, and the part of it that lifts instead of weighing, 0 to 1 (Bravo's upgrades).
        public float Felt { get { float kg = 0f; foreach (Thing t in things) if (t.body != null) kg += t.body.mass * CtbUpgrades.Share(t.ctb); return kg; } }
        public float Lifted { get { float kg = 0f; foreach (Thing t in things) if (t.body != null && CtbUpgrades.Lifts(t.ctb)) kg += t.body.mass; return Load > 0f ? Mathf.Clamp01(kg / Load) : 0f; } }
        public bool HasInspected { get { return things.Exists(t => t.ctb != null && t.ctb.Scanned); } }
        public bool HasAdaptive { get { return things.Exists(t => t.ctb != null && t.ctb.Kind.adaptive); } }
        public int Count { get { return things.Count; } }
        public bool HasGear { get { return things.Exists(t => t.supply != null); } }       // water, a tank, a spacesuit: what never goes in a CTB
        public int Items { get { int n = 0; foreach (Thing t in things) n += t.ctb != null ? t.ctb.Count : 1; return n; } }
        public float Used { get; private set; }                         // the room that its cargo takes, counted in 1U CTBs
        public int Ctbs { get; private set; }
        public bool Tall { get; private set; }                          // the middle shelf is folded away, for a spacesuit
        public int FirstDay { get; private set; }                       // the earliest day of its CTBs, 0 when it has none
        public string Days { get; private set; }

        public static CargoRack Create(RackLook look, Transform parent, int kind)
        {
            GameObject g = new GameObject("Rolling Rack");
            g.transform.SetParent(parent, false);
            CargoRack rack = g.AddComponent<CargoRack>();
            Rigidbody body = g.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            rack.look = look;
            rack.Kind = RackKind.Of(kind);
            rack.KindNumber = System.Array.IndexOf(RackKind.All, rack.Kind);
            rack.openUntil = new float[rack.Cells];
            rack.parts = look.Rack(g.transform, rack.Kind);
            rack.angles = new float[rack.parts.doors.Count];
            for (int i = 0; i < Bays; i++)
            {
                BoxCollider c = g.AddComponent<BoxCollider>();
                c.center = new Vector3(0f, FloorOf(i) - Board * 0.5f, 0f);
                c.size = new Vector3(Width, Board, Depth);
                rack.own.Add(c);
            }
            BoxCollider top = g.AddComponent<BoxCollider>();
            top.center = new Vector3(0f, Height - 0.015f, 0f);
            top.size = new Vector3(Width, 0.03f, Depth);
            rack.own.Add(top);
            rack.Changed();
            rack.Strap(false);
            return rack;
        }

        public static float FloorOf(int bay) { return FirstShelf + bay * (Clear + Board); }

        Vector3 SizeOf(int shelf) { return Tall && shelf == 0 ? new Vector3(Shelf.x, Clear * 2f + Board, Shelf.z) : Kind.cells[shelf].size; }

        // The lowest left back corner of a shelf or locker, in the rack's own space.
        Vector3 Corner(int shelf) { return Kind.cells[shelf].min; }

        public bool Holds(Rigidbody body) { return things.Exists(t => t.body == body); }
        public List<Rigidbody> Bodies { get { return things.ConvertAll(t => t.body); } }

        List<Thing> On(int shelf) { return things.FindAll(t => t.shelf == shelf); }

        static List<Boxed> Boxes(List<Thing> of) { return of.ConvertAll(t => t.box); }

        // ---------------------------------------------------------------- filling it

        static Boxed Measure(Rigidbody body)
        {
            CtbBag ctb = body.GetComponent<CtbBag>();
            if (ctb != null) return new Boxed { size = ctb.Kind.size, upright = true };
            SupplyItem supply = body.GetComponent<SupplyItem>();
            return supply != null ? new Boxed { size = supply.size } : null;
        }

        // Would this fit on that shelf? "places" says where everything on the shelf goes then, the new one last.
        public Fit Check(Rigidbody body, int shelf, out List<Boxed> places, out bool fold)
        {
            places = null;
            fold = false;
            SupplyItem supply = body.GetComponent<SupplyItem>();
            if (supply != null && !supply.Approved) return Fit.NotSorted;
            if (supply != null && supply.Supply.NeedsCtb) return Fit.NeedsCtb;
            CtbBag bag = body.GetComponent<CtbBag>();
            if (bag != null && !bag.Scanned && PackingBelt.Instance != null && PackingBelt.Instance.Ready) return Fit.NotInspected;
            Boxed box = Measure(body);
            if (box == null) return Fit.TooBig;
            if (Load + body.mass > Limit) return Fit.TooHeavy;
            if (Tall && shelf == 1) shelf = 0;
            places = RackSpace.Add(SizeOf(shelf), Boxes(On(shelf)), box);
            if (places != null) return Fit.Yes;

            if (RackSpace.Add(Kind.cells[shelf].size, new List<Boxed>(), box) != null) return Fit.NoRoom;
            if (!Kind.folds)
            {
                if (RackSpace.Add(Shelf, new List<Boxed>(), box) != null) return Fit.SmallLocker;
                return RackSpace.Add(new Vector3(Shelf.x, Clear * 2f + Board, Shelf.z), new List<Boxed>(), box) != null ? Fit.NeedsPlatform : Fit.TooBig;
            }
            // Too tall for one shelf: the middle one folds away when the two lowest are empty.
            Vector3 two = new Vector3(Shelf.x, Clear * 2f + Board, Shelf.z);
            List<Boxed> alone = RackSpace.Add(two, new List<Boxed>(), box);
            if (alone == null) return Fit.TooBig;
            if (Tall || shelf > 1 || On(0).Count + On(1).Count > 0) return Fit.NoRoom;
            fold = true;
            places = alone;
            return Fit.Yes;
        }

        // The smallest boxes that have to leave this shelf before "body" fits there. Null when it would never fit.
        public List<Rigidbody> InItsPlace(Rigidbody body, int shelf)
        {
            Boxed box = Measure(body);
            if (box == null || (Tall && shelf < 2) || RackSpace.Add(Kind.cells[shelf].size, new List<Boxed>(), box) == null) return null;
            List<Thing> rest = On(shelf);
            rest.Sort((a, b) => Volume(a.box).CompareTo(Volume(b.box)));
            var gone = new List<Rigidbody>();
            float kg = Load + body.mass;
            while (RackSpace.Add(Kind.cells[shelf].size, Boxes(rest), box) == null || kg > Limit)
            {
                if (rest.Count == 0) return null;
                gone.Add(rest[0].body);
                kg -= rest[0].body.mass;
                rest.RemoveAt(0);
            }
            return gone;
        }

        public static Vector3 SizeOf(Rigidbody body) { Boxed b = Measure(body); return b != null ? b.size : Vector3.zero; }

        static float Volume(Boxed b) { return b.size.x * b.size.y * b.size.z; }

        // The place for it that is closest to where the player looks. Nobody has to aim at the right locker.
        // "shelf" comes back as that place, or stays the same when there is none.
        public Fit Closest(Rigidbody body, ref int shelf, out List<Boxed> places, out bool fold)
        {
            Fit first = Check(body, shelf, out places, out fold), why = first;
            if (first != Fit.NoRoom && first != Fit.SmallLocker && first != Fit.TooBig) return first;
            Vector3 from = Kind.cells[shelf].Middle;
            var others = new List<int>();
            for (int i = 0; i < Cells; i++) if (i != shelf) others.Add(i);
            others.Sort((a, b) =>
            {
                int c = (Kind.cells[a].Middle - from).sqrMagnitude.CompareTo((Kind.cells[b].Middle - from).sqrMagnitude);
                return c != 0 ? c : a.CompareTo(b);
            });
            foreach (int i in others)
            {
                Fit fit = Check(body, i, out places, out fold);
                if (fit == Fit.Yes) { shelf = i; return fit; }
                if (fit == Fit.NoRoom) why = fit;                       // it would fit there, if that one were empty
            }
            return why;
        }

        // Takes a loose box and puts it on a shelf. Also for the robots, later on.
        public bool Put(Rigidbody body, int shelf, bool carried = false)
        {
            List<Boxed> places;
            bool fold;
            if (Check(body, shelf, out places, out fold) != Fit.Yes) return false;
            if (fold) Tall = true;
            if (Tall && shelf == 1) shelf = 0;
            List<Thing> there = On(shelf);
            Thing thing = new Thing { body = body, ctb = body.GetComponent<CtbBag>(), supply = body.GetComponent<SupplyItem>(), before = body.transform.parent, shelf = shelf, carried = carried };
            there.Add(thing);
            things.Add(thing);
            for (int i = 0; i < there.Count; i++) there[i].box = places[i];
            Open(shelf, 1.2f);
            Hold(body);
            Changed();
            return true;
        }

        // Golf lets go of it: it slides to its place.
        public void Release(Rigidbody body) { foreach (Thing t in things) if (t.body == body) { t.carried = false; Open(t.shelf, 1.2f); } }
        public void ReleaseAll() { foreach (Thing t in things) t.carried = false; }

        // The middle of its place on the rack, and how it is turned there.
        public void PlaceOf(Rigidbody body, out Vector3 middle, out Quaternion turn)
        {
            Thing t = things.Find(x => x.body == body);
            middle = transform.TransformPoint(t != null ? Corner(t.shelf) + t.box.Middle : Vector3.zero);
            turn = transform.rotation * (t != null ? BagSpace.Turns[t.box.turn] : Quaternion.identity);
        }

        // From now on it is part of the rack.
        void Hold(Rigidbody body)
        {
            SupplyItem.StopGlow(body.GetComponent<ItemInfo>());
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.useGravity = true;                                     // in nobody's hands any more, so it counts
            body.interpolation = RigidbodyInterpolation.None;           // it moves with the rack
            foreach (Collider c in body.GetComponents<Collider>()) c.enabled = false;
            body.transform.SetParent(transform, true);
        }

        // For saved games.
        public RackState Write(System.Func<SupplyItem, int> number, List<CtbBag> ctbs)
        {
            RackState state = new RackState { spot = Spot, kind = KindNumber, at = At, tall = Tall, unlocked = Parked && !Locked, byHand = ByHand, stood = transform.position, turned = transform.rotation };
            if (Carried)                                                // it is saved on the floor, right there
            {
                state.spot = LoadingStation.Loose;
                state.stood.y = Floor;
                state.onEcho = OnEcho;
                state.turnedOnEcho = TurnedOnEcho;
                state.turned = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            }
            foreach (Thing t in things)
            {
                if (t.body == null) continue;
                PlaceState p = new PlaceState { shelf = t.shelf, min = t.box.min, size = t.box.size, turn = t.box.turn };
                if (t.ctb != null) p.ctb = ctbs.IndexOf(t.ctb); else p.item = number(t.supply);
                if (p.ctb >= 0 || p.item >= 0) state.things.Add(p);
            }
            return state;
        }

        // A new rack, with everything on it where it was.
        public void Read(RackState state, List<SupplyItem> items, List<CtbBag> ctbs)
        {
            Tall = state.tall && Kind.folds;
            ByHand = state.byHand;
            foreach (PlaceState p in state.things)
            {
                CtbBag ctb = GameSave.At(ctbs, p.ctb);
                SupplyItem supply = GameSave.At(items, p.item);
                Rigidbody body = ctb != null ? ctb.Body : supply != null ? supply.Body : null;
                if (body == null) continue;
                Boxed box = Measure(body);
                box.min = p.min;
                box.turn = GameSave.Spot(p).turn;
                Thing t = new Thing { body = body, ctb = ctb, supply = supply, before = body.transform.parent, shelf = Mathf.Clamp(p.shelf, 0, Cells - 1), box = box };
                things.Add(t);
                Hold(body);
                Settle(t, 1f);
            }
            if (things.Count == 0) Tall = false;
            Changed();
            ChangedAt -= 10f;                                           // nobody is working on it right now
        }

        // Lets a box go, in the place where it stands. The caller (the player's hands) has to take it.
        public void Take(Rigidbody body)
        {
            Thing thing = things.Find(t => t.body == body);
            if (thing == null) return;
            things.Remove(thing);
            body.transform.SetParent(thing.before, true);
            foreach (Collider c in body.GetComponents<Collider>()) c.enabled = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.useGravity = true;
            body.isKinematic = false;

            List<Thing> left = On(thing.shelf);
            List<Boxed> places = RackSpace.Tidy(SizeOf(thing.shelf), Boxes(left));      // what stood on top of it comes down
            if (places != null) for (int i = 0; i < left.Count; i++) left[i].box = places[i];
            if (Tall && left.Count == 0 && thing.shelf == 0) Tall = false;
            Changed();
        }

        void Changed()
        {
            Load = Used = 0f;
            Ctbs = 0;
            ChangedAt = Time.time;
            var days = new List<int>();
            foreach (Thing t in things)
            {
                Load += t.body.mass;
                if (t.ctb != null) Ctbs++;
                Used += t.ctb != null ? t.ctb.Kind.Units : t.box.size.x * t.box.size.y * t.box.size.z / UnitVolume;
                if (t.ctb != null && !days.Contains(t.ctb.Day)) days.Add(t.ctb.Day);
            }
            days.Sort();
            FirstDay = days.Count > 0 ? days[0] : 0;
            Days = days.Count == 0 ? "" : (days.Count == 1 ? "DAY " : "DAYS ") + string.Join(", ", days);
            if (parts.middle != null) parts.middle.SetActive(!Tall);
            own[1].enabled = !Tall;
            parts.tag.text = things.Count == 0 ? "EMPTY" : (Days != "" ? Days : "WATER AND GEAR") + "\n<size=70%>" + Load.ToString("0") + " kg</size>";
        }

        // The straps and the tag, from the moment it leaves its loading spot.
        public void Strap(bool on)
        {
            strapped = on;
            ShowStraps();
        }

        // In the container they make way as long as somebody is working there.
        void ShowStraps()
        {
            bool on = strapped && !(Parked && System.Array.Exists(openUntil, t => Time.time < t));
            if (parts.straps.activeSelf != on) parts.straps.SetActive(on);
        }

        // The door of a locker, if it has one.
        public void Open(int shelf, float seconds) { if (shelf >= 0 && shelf < openUntil.Length) openUntil[shelf] = Mathf.Max(openUntil[shelf], Time.time + seconds); }

        void MoveDoors()
        {
            for (int i = 0; i < angles.Length; i++)
            {
                RackLook.Door door = parts.doors[i];
                float goal = (!strapped || Parked) && Time.time < openUntil[door.cell] ? (Parked && Narrow ? NarrowAngle : OpenAngle) : 0f;
                if (angles[i] == goal) continue;
                angles[i] = Mathf.MoveTowards(angles[i], goal, DoorSpeed * Time.deltaTime);
                door.hinge.localRotation = Quaternion.Euler(0f, -angles[i] * door.way, 0f);
            }
        }

        // While the hands reach in, the shelves must not be in the way.
        public void OpenUp(bool open)
        {
            for (int i = 0; i < own.Count; i++) own[i].enabled = !open && (i != 1 || !Tall);
        }

        // A box that was just taken must not get stuck behind a shelf on its way out.
        public void LetPass(Rigidbody body, bool pass)
        {
            foreach (Collider mine in own)
                foreach (Collider c in body.GetComponents<Collider>()) Physics.IgnoreCollision(mine, c, pass);
        }

        // Is this loose box still between the shelves?
        public bool Touches(Rigidbody body)
        {
            if (Holds(body)) return false;
            Collider c = body.GetComponent<Collider>();
            if (c == null || !c.enabled) return false;
            Vector3 p = transform.InverseTransformPoint(body.worldCenterOfMass), half = c.bounds.extents;
            float around = Mathf.Max(half.x, half.z) + 0.05f;
            return Mathf.Abs(p.x) < Width * 0.5f + around && Mathf.Abs(p.z) < Depth * 0.5f + around && p.y < Height + half.y;
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-MoveSpeed * Time.deltaTime);
            foreach (Thing t in things) if (t.body != null && !t.carried) Settle(t, k);
            MoveDoors();
            ShowStraps();
            bolted = Parked ? Mathf.MoveTowards(bolted, Locked ? 1f : 0f, Time.deltaTime / BoltTime) : 0f;
            parts.bolts.Set(Parked, bolted);
        }

        void Settle(Thing t, float k)
        {
            Quaternion turn = BagSpace.Turns[t.box.turn];
            Vector3 place = Corner(t.shelf) + t.box.Middle;
            if (t.supply != null) place -= turn * new Vector3(0f, t.supply.size.y * 0.5f, 0f);       // its pivot is on its floor
            Transform b = t.body.transform;
            if (BagSpace.Lies(b, place, turn)) return;
            b.localPosition = Vector3.Lerp(b.localPosition, place, k);
            b.localRotation = Quaternion.Slerp(b.localRotation, turn, k);
        }

        // ---------------------------------------------------------------- where the player looks

        // Does the view hit the rack? "shelf" is the one it looks into, "body" the box it looks at (or null).
        public bool Hit(Ray view, out float distance, out int shelf, out Rigidbody body)
        {
            Ray local = new Ray(transform.InverseTransformPoint(view.origin), transform.InverseTransformDirection(view.direction));
            shelf = 0;
            body = null;
            if (!new Bounds(new Vector3(0f, Height * 0.5f, 0f), new Vector3(Width, Height, Depth)).IntersectRay(local, out distance)) return false;
            distance = Mathf.Max(0f, distance);
            Vector3 at = local.origin + local.direction * distance;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < Cells; i++)
            {
                RackCell c = Kind.cells[i];
                float x = Mathf.Max(0f, Mathf.Abs(at.x - c.Middle.x) - c.size.x * 0.5f), y = Mathf.Max(0f, Mathf.Abs(at.y - c.Middle.y) - c.size.y * 0.5f);
                if (x * x + y * y >= closest) continue;
                closest = x * x + y * y;
                shelf = i;
            }
            if (Tall && shelf == 1) shelf = 0;
            float nearest = float.PositiveInfinity;
            foreach (Thing t in things)
            {
                float d;
                if (!new Bounds(Corner(t.shelf) + t.box.Middle, t.box.Turned).IntersectRay(local, out d) || d > nearest) continue;
                nearest = d;
                body = t.body;
            }
            return true;
        }

        // Is the player at the open side?
        public bool InFront(Vector3 eye) { return transform.InverseTransformPoint(eye).z > Depth * 0.5f; }

        // The middle and size of that place, in the rack's own space. For the green outline.
        public Bounds Outline(int shelf, Boxed box) { return new Bounds(Corner(Tall && shelf == 1 ? 0 : shelf) + box.Middle, box.Turned); }

        public static string NameOf(Rigidbody body)
        {
            CtbBag ctb = body.GetComponent<CtbBag>();
            if (ctb != null) return "day " + ctb.Day + " " + ctb.Cargo.name + " CTB";
            SupplyItem supply = body.GetComponent<SupplyItem>();
            return supply != null ? supply.itemName : body.name;
        }
    }
}
