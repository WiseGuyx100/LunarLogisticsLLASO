using System.Collections.Generic;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Saving;
using UnityEngine;

namespace LLASO.Loading
{
    public enum Fit { Yes, NotSorted, NeedsCtb, NoRoom, TooHeavy, TooBig }

    // One rolling rack with three shelves. The front, where it is filled, is +Z. What stands on it stays a real object, but it
    // can't be bumped off, and it moves with the rack.
    public class CargoRack : MonoBehaviour
    {
        // Made to fit through the container's door (1.6 m wide, 1.9 m high) and to hold every size of CTB on every shelf.
        public const float Width = 1.10f, Depth = 0.90f, Height = 1.80f, Board = 0.025f, FirstShelf = 0.10f, Clear = 0.54f;
        public const float Empty = 60f, Limit = 700f;                  // kg
        public static readonly Vector3 Shelf = new Vector3(1.04f, Clear, 0.85f);
        public const int Shelves = 3;
        const float MoveSpeed = 9f;

        class Thing
        {
            public Boxed box;
            public Rigidbody body;
            public CtbBag ctb;          // one of these two
            public SupplyItem supply;
            public Transform before;    // its parent when it was loose
            public int shelf;
        }

        readonly List<Thing> things = new List<Thing>();
        readonly List<Collider> own = new List<Collider>();
        RackLook.Parts parts;

        // where it is on the rails, set by LoadingStation
        public int Spot = -1;                                           // the loading spot it belongs to, -1 when it is parked. 2 = under Bob, 3 = anywhere else
        public Lane Lane;                                               // the row in the container it goes to
        public float At;                                                // metres along its rails
        public float Speed;

        // Echo has it: it stands on its long legs, or it rides. Nobody else can use it then.
        public bool Carried { get; set; }
        public float Floor { get; set; }                                // the height of the floor under it, while it is carried
        public int OnEcho { get; set; }                                 // its place on Echo's back: 1 front, -1 back, 0 not there
        public int TurnedOnEcho { get; set; }
        public float ChangedAt { get; private set; }                    // when something was put on it or taken off
        RackLook look;
        RackLook.Legs legs;

        // "reach" goes from 0 (folded away) to 1, "up" is how high the rack stands on them, in metres.
        public void Stretch(float reach, float up)
        {
            if (legs == null) { if (reach <= 0f) return; legs = look.LongLegs(transform); }
            legs.Set(reach, up);
        }

        // Echo's round body is bigger than it looks, and would push against the shelves above it.
        public void LetThrough(Collider robot) { foreach (Collider c in own) if (c.enabled && robot.enabled) Physics.IgnoreCollision(c, robot, true); }

        public float Load { get; private set; }                        // kg of cargo
        public int Count { get { return things.Count; } }
        public bool Tall { get; private set; }                          // the middle shelf is folded away, for a spacesuit
        public int FirstDay { get; private set; }                       // the earliest day of its CTBs, 0 when it has none
        public string Days { get; private set; }

        public static CargoRack Create(RackLook look, Transform parent)
        {
            GameObject g = new GameObject("Rolling Rack");
            g.transform.SetParent(parent, false);
            CargoRack rack = g.AddComponent<CargoRack>();
            Rigidbody body = g.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            rack.look = look;
            rack.parts = look.Rack(g.transform);
            for (int i = 0; i < Shelves; i++)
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

        public static float FloorOf(int shelf) { return FirstShelf + shelf * (Clear + Board); }

        Vector3 SizeOf(int shelf) { return Tall && shelf == 0 ? new Vector3(Shelf.x, Clear * 2f + Board, Shelf.z) : Shelf; }

        // A shelf's lowest left back corner, in the rack's own space.
        static Vector3 Corner(int shelf) { return new Vector3(-Shelf.x * 0.5f, FloorOf(shelf), -Shelf.z * 0.5f); }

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
            Boxed box = Measure(body);
            if (box == null) return Fit.TooBig;
            if (Load + body.mass > Limit) return Fit.TooHeavy;
            if (Tall && shelf == 1) shelf = 0;
            places = RackSpace.Add(SizeOf(shelf), Boxes(On(shelf)), box);
            if (places != null) return Fit.Yes;

            // Too tall for one shelf: the middle one folds away when the two lowest are empty.
            if (RackSpace.Add(Shelf, new List<Boxed>(), box) != null) return Fit.NoRoom;
            Vector3 two = new Vector3(Shelf.x, Clear * 2f + Board, Shelf.z);
            List<Boxed> alone = RackSpace.Add(two, new List<Boxed>(), box);
            if (alone == null) return Fit.TooBig;
            if (Tall || shelf > 1 || On(0).Count + On(1).Count > 0) return Fit.NoRoom;
            fold = true;
            places = alone;
            return Fit.Yes;
        }

        // Takes a loose box and puts it on a shelf. Also for the robots, later on.
        public bool Put(Rigidbody body, int shelf)
        {
            List<Boxed> places;
            bool fold;
            if (Check(body, shelf, out places, out fold) != Fit.Yes) return false;
            if (fold) Tall = true;
            if (Tall && shelf == 1) shelf = 0;
            List<Thing> there = On(shelf);
            Thing thing = new Thing { body = body, ctb = body.GetComponent<CtbBag>(), supply = body.GetComponent<SupplyItem>(), before = body.transform.parent, shelf = shelf };
            there.Add(thing);
            things.Add(thing);
            for (int i = 0; i < there.Count; i++) there[i].box = places[i];

            Hold(body);
            Changed();
            return true;
        }

        // From now on it is part of the rack.
        void Hold(Rigidbody body)
        {
            SupplyItem.StopGlow(body.GetComponent<ItemInfo>());
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;           // it moves with the rack
            foreach (Collider c in body.GetComponents<Collider>()) c.enabled = false;
            body.transform.SetParent(transform, true);
        }

        // For saved games.
        public RackState Write(System.Func<SupplyItem, int> number, List<CtbBag> ctbs)
        {
            RackState state = new RackState { spot = Spot, at = At, tall = Tall, stood = transform.position, turned = transform.rotation };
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
            Tall = state.tall;
            foreach (PlaceState p in state.things)
            {
                CtbBag ctb = GameSave.At(ctbs, p.ctb);
                SupplyItem supply = GameSave.At(items, p.item);
                Rigidbody body = ctb != null ? ctb.Body : supply != null ? supply.Body : null;
                if (body == null) continue;
                Boxed box = Measure(body);
                box.min = p.min;
                box.turn = GameSave.Spot(p).turn;
                Thing t = new Thing { body = body, ctb = ctb, supply = supply, before = body.transform.parent, shelf = Mathf.Clamp(p.shelf, 0, Shelves - 1), box = box };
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
            Load = 0f;
            ChangedAt = Time.time;
            var days = new List<int>();
            foreach (Thing t in things)
            {
                Load += t.body.mass;
                if (t.ctb != null && !days.Contains(t.ctb.Day)) days.Add(t.ctb.Day);
            }
            days.Sort();
            FirstDay = days.Count > 0 ? days[0] : 0;
            Days = days.Count == 0 ? "" : (days.Count == 1 ? "DAY " : "DAYS ") + string.Join(", ", days);
            parts.middle.SetActive(!Tall);
            own[1].enabled = !Tall;
            parts.tag.text = (Days != "" ? Days : "WATER AND GEAR") + "\n<size=70%>" + Load.ToString("0") + " kg</size>";
        }

        // The straps and the tag, from the moment it leaves its loading spot.
        public void Strap(bool on) { parts.straps.SetActive(on); }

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

        void Update()
        {
            float k = 1f - Mathf.Exp(-MoveSpeed * Time.deltaTime);
            foreach (Thing t in things) if (t.body != null) Settle(t, k);
        }

        void Settle(Thing t, float k)
        {
            Quaternion turn = BagSpace.Turns[t.box.turn];
            Vector3 place = Corner(t.shelf) + t.box.Middle;
            if (t.supply != null) place -= turn * new Vector3(0f, t.supply.size.y * 0.5f, 0f);       // its pivot is on its floor
            Transform b = t.body.transform;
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
            float y = local.origin.y + local.direction.y * distance;
            shelf = Mathf.Clamp(Mathf.FloorToInt((y - FirstShelf + Board) / (Clear + Board)), 0, Shelves - 1);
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
