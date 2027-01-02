using System.Collections.Generic;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Saving;
using UnityEngine;

namespace LLASO.Carts
{
    public enum CartFit { Yes, NotSorted, OtherCart, TooHeavy, Full }

    // One cart, for one color of supplies. What lies in it stays a real object, but it can't fall out. The handle is at +Z.
    public class SupplyCart : MonoBehaviour
    {
        // How a cart is made. The blue one is bigger, for gas tanks and spacesuits.
        public class Model
        {
            public Vector3 room;            // inside: width, height it can be filled to, length
            public float floor, rim;        // height of its floor, and of its walls
            public float limit;             // kg
            public Vector3 Outside { get { return new Vector3(room.x + 2f * Wall, rim, room.z + 2f * Wall); } }
        }

        public static readonly Model Small = new Model { room = new Vector3(0.66f, 0.56f, 0.95f), floor = 0.22f, rim = 0.66f, limit = 150f };
        public static readonly Model Big = new Model { room = new Vector3(0.96f, 0.82f, 1.15f), floor = 0.16f, rim = 0.60f, limit = 400f };

        public const float Wall = 0.02f, HandleOut = 0.12f, HandleHeight = 1.0f;
        const float MoveSpeed = 9f, FallTime = 0.55f;
        const int TidyUpTo = 14;                    // with more in it, nothing is moved around to make room

        class Thing
        {
            public SupplyItem item;
            public Spot spot;
            public Transform before;        // its parent when it was loose
            public float fall;              // 1 to 0 while it drops in
            public Vector3 from;
            public Quaternion fromTurn;
            public bool coming;             // still on the belt, its place is kept free
        }

        readonly List<Thing> things = new List<Thing>();
        readonly List<Collider> own = new List<Collider>();
        float grown;

        public CargoKind Cargo { get; private set; }
        public Model Made { get; private set; }
        public float Load { get; private set; }                 // kg
        public int Count { get; private set; }
        // From 0, empty, to 1: by weight or by room, whichever comes first. Things never fill a cart to the last corner.
        public float Filled
        {
            get
            {
                float used = 0f;
                foreach (Thing t in things) if (!t.coming) used += t.spot.size.x * t.spot.size.y * t.spot.size.z;
                return Mathf.Clamp01(Mathf.Max(Load / Made.limit, used / (Made.room.x * Made.room.y * Made.room.z * 0.6f)));
            }
        }
        public bool Ready { get { return grown >= 1f; } }
        public string Name { get { return NameOf(Cargo) + " cart"; } }

        // Everything that never goes in a CTB rides in the blue cart: water, gas tanks, spacesuits and cold lockers.
        public static CargoKind KindOf(Supply s)
        {
            CargoKind kind = CargoKind.Of(s);
            return s.NeedsCtb && System.Array.IndexOf(CargoKind.All, kind) >= 0 ? kind : Gear;
        }

        public static CargoKind Gear { get { return CargoKind.All[CargoKind.All.Length - 1]; } }
        public static string NameOf(CargoKind kind) { return kind == Gear ? "Water and Gear" : kind.name; }
        public static Model ModelOf(CargoKind kind) { return kind == Gear ? Big : Small; }

        public static SupplyCart Create(CargoKind cargo, CartLook look, Transform parent)
        {
            GameObject g = new GameObject(NameOf(cargo) + " Cart");
            g.transform.SetParent(parent, false);
            SupplyCart cart = g.AddComponent<SupplyCart>();
            cart.Cargo = cargo;
            cart.Made = ModelOf(cargo);
            Rigidbody body = g.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            Vector3 size = cart.Made.Outside;
            BoxCollider c = g.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, size.y * 0.5f + 0.03f, 0f);
            c.size = new Vector3(size.x, size.y - 0.06f, size.z);
            cart.own.Add(c);
            BoxCollider handle = g.AddComponent<BoxCollider>();
            handle.center = new Vector3(0f, HandleHeight - 0.15f, size.z * 0.5f + HandleOut * 0.5f);
            handle.size = new Vector3(size.x, 0.34f, HandleOut);
            cart.own.Add(handle);
            look.Cart(g.transform, cart.Made, cargo);
            g.transform.localScale = Vector3.one * 0.01f;       // it pops up
            return cart;
        }

        // What lies in it now, without what is still dropping in.
        public List<SupplyItem> Items()
        {
            var all = new List<SupplyItem>();
            foreach (Thing t in things) if (!t.coming && t.fall <= 0f && t.item != null) all.Add(t.item);
            return all;
        }

        // ---------------------------------------------------------------- what goes in and out

        public CartFit Check(SupplyItem item)
        {
            if (!item.Approved || item.damaged) return CartFit.NotSorted;
            return KindOf(item.Supply) != Cargo ? CartFit.OtherCart : Room(item);
        }

        // Only the room, for one that Alpha is still looking at.
        public CartFit Room(SupplyItem item)
        {
            List<Spot> spots;
            return Try(things, Made, item, null, out spots);
        }

        // The same for a new, empty cart, with some others on their way to it.
        public static CartFit CheckEmpty(SupplyItem item, List<SupplyItem> coming)
        {
            List<Spot> spots;
            return Try(new List<Thing>(), ModelOf(KindOf(item.Supply)), item, coming, out spots);
        }

        static CartFit Try(List<Thing> things, Model made, SupplyItem item, List<SupplyItem> coming, out List<Spot> spots)
        {
            spots = new List<Spot>();
            var sizes = new List<Vector3>();
            float kg = 0f;
            foreach (Thing t in things) { spots.Add(t.spot); sizes.Add(t.item.size); kg += t.item.Supply.mass; }
            var more = new List<SupplyItem>();
            if (coming != null) more.AddRange(coming);
            more.Add(item);
            foreach (SupplyItem s in more)
            {
                kg += s.Supply.mass;
                if (kg > made.limit && sizes.Count > 0) return CartFit.TooHeavy;
                var next = new List<Spot>();
                if (!BagSpace.Add(made.room, spots, sizes, s.size, next, sizes.Count < TidyUpTo)) return CartFit.Full;
                spots = next;
                sizes.Add(s.size);
            }
            return CartFit.Yes;
        }

        // Keeps a place free for a supply that is on its way, so the cart can't be full when it arrives.
        public bool Keep(SupplyItem item)
        {
            if (item.Packed) { things.RemoveAll(t => t.item == item); return false; }       // somebody packed it in the meantime. It can't be in two places
            if (things.Exists(t => t.item == item)) return true;
            List<Spot> spots;
            if (!item.Approved || item.damaged || KindOf(item.Supply) != Cargo || Try(things, Made, item, null, out spots) != CartFit.Yes) return false;
            things.Add(new Thing { item = item, coming = true });
            for (int i = 0; i < things.Count; i++) things[i].spot = spots[i];       // the others may move up a bit
            return true;
        }

        // It isn't coming after all.
        public void Forget(SupplyItem item) { if (things.RemoveAll(t => t.coming && ReferenceEquals(t.item, item)) > 0) Sink(); }

        public void ForgetAll() { if (things.RemoveAll(t => t.coming) > 0) Sink(); }

        // Takes a supply from the belt, the player's hands or, later on, a robot. "falls" lets it drop in from where it is.
        public bool Put(SupplyItem item, bool falls)
        {
            if (!Keep(item)) return false;
            Thing thing = things.Find(t => t.item == item);
            thing.fall = falls ? 1f : 0f;
            Hold(thing);
            Weigh();
            return true;
        }

        // From now on it is part of the cart.
        void Hold(Thing thing)
        {
            SupplyItem item = thing.item;
            thing.coming = false;
            thing.before = item.transform.parent;
            SupplyItem.StopGlow(item.GetComponent<ItemInfo>());
            Rigidbody body = item.Body;
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;           // it moves with the cart
            foreach (Collider c in item.GetComponents<Collider>()) c.enabled = false;
            item.transform.SetParent(transform, true);
            thing.from = item.transform.localPosition;
            thing.fromTurn = item.transform.localRotation;
        }

        // For saved games.
        public CartState Write(System.Func<SupplyItem, int> number)
        {
            CartState state = new CartState { cargo = Cargo.group, at = transform.position, turn = transform.rotation };
            foreach (Thing t in things)
            {
                int i = t.item != null ? number(t.item) : -1;
                if (i >= 0) state.things.Add(new PlaceState { item = i, min = t.spot.min, size = t.spot.size, turn = t.spot.turn, coming = t.coming });
            }
            return state;
        }

        // A new cart, with everything in it where it was.
        public void Read(CartState state, List<SupplyItem> items)
        {
            grown = 1f;
            transform.localScale = Vector3.one;
            foreach (PlaceState p in state.things)
            {
                SupplyItem item = GameSave.At(items, p.item);
                if (item == null || item.Packed) continue;
                Thing t = new Thing { item = item, spot = GameSave.Spot(p), coming = true };
                things.Add(t);
                if (p.coming) continue;
                Hold(t);
                Quaternion turn = BagSpace.Turns[t.spot.turn];
                item.transform.localPosition = MiddleOf(t) - turn * new Vector3(0f, item.size.y * 0.5f, 0f);
                item.transform.localRotation = turn;
            }
            Weigh();
        }

        // Lets a supply go, in the place where it lies. The caller (the player's hands) has to take it.
        public void Take(SupplyItem item)
        {
            Thing thing = things.Find(t => t.item == item && !t.coming);
            if (thing == null) return;
            things.Remove(thing);
            item.transform.SetParent(thing.before, true);
            foreach (Collider c in item.GetComponents<Collider>()) c.enabled = true;
            Rigidbody body = item.Body;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.useGravity = true;
            body.isKinematic = false;
            Sink();
            Weigh();
        }

        // What lay on top of something that is gone comes down.
        void Sink()
        {
            var order = new List<Thing>(things);
            order.Sort((a, b) => a.spot.min.y.CompareTo(b.spot.min.y));
            for (int i = 0; i < order.Count; i++)
            {
                Spot s = order[i].spot;
                float under = 0f;
                for (int k = 0; k < i; k++)
                {
                    Spot o = order[k].spot;
                    const float touch = 0.0005f;
                    if (o.min.x < s.Max.x - touch && s.min.x < o.Max.x - touch && o.min.z < s.Max.z - touch && s.min.z < o.Max.z - touch) under = Mathf.Max(under, o.Max.y);
                }
                s.min.y = Mathf.Min(s.min.y, under);
                order[i].spot = s;
            }
        }

        void Weigh()
        {
            Load = 0f;
            Count = 0;
            foreach (Thing t in things)
            {
                if (t.coming) continue;
                Load += t.item.Supply.mass;
                Count++;
            }
        }

        // While the hands reach in, the cart must not be in the way.
        public void OpenUp(bool open) { foreach (Collider c in own) c.enabled = !open; }

        // A supply that was just taken must not get stuck in the cart on its way out.
        public void LetPass(Rigidbody body, bool pass)
        {
            foreach (Collider mine in own)
                foreach (Collider c in body.GetComponents<Collider>()) Physics.IgnoreCollision(mine, c, pass);
        }

        // ---------------------------------------------------------------- moving

        void Update()
        {
            if (grown < 1f)
            {
                grown = Mathf.Min(1f, grown + Time.deltaTime / 0.3f);
                transform.localScale = Vector3.one * Mathf.SmoothStep(0.01f, 1f, grown);
            }
            float k = 1f - Mathf.Exp(-MoveSpeed * Time.deltaTime);
            foreach (Thing t in things)
            {
                if (t.coming) continue;
                Quaternion turn = BagSpace.Turns[t.spot.turn];
                Vector3 place = MiddleOf(t) - turn * new Vector3(0f, t.item.size.y * 0.5f, 0f);       // its pivot is on its floor
                Transform b = t.item.transform;
                if (t.fall > 0f)                            // over the edge of the belt, and down into the cart
                {
                    t.fall = Mathf.Max(0f, t.fall - Time.deltaTime / FallTime);
                    float done = 1f - t.fall, over = Mathf.Max(t.from.y, place.y) + 0.12f;
                    Vector3 p = Vector3.Lerp(t.from, place, Mathf.Clamp01(done * 1.5f));
                    p.y = done < 0.35f ? Mathf.Lerp(t.from.y, over, Mathf.SmoothStep(0f, 1f, done / 0.35f)) : Mathf.Lerp(over, place.y, Squared((done - 0.35f) / 0.65f));
                    b.localPosition = p;
                    b.localRotation = Quaternion.Slerp(t.fromTurn, turn, done);
                    continue;
                }
                if (BagSpace.Lies(b, place, turn)) continue;
                b.localPosition = Vector3.Lerp(b.localPosition, place, k);
                b.localRotation = Quaternion.Slerp(b.localRotation, turn, k);
            }
        }

        static float Squared(float x) { return x * x; }

        Vector3 MiddleOf(Thing t) { return t.spot.Middle + new Vector3(-Made.room.x * 0.5f, Made.floor, -Made.room.z * 0.5f); }

        // ---------------------------------------------------------------- where the player looks

        // Does the view hit the cart? "item" is the supply it looks at. The walls hide what is behind them, the open top doesn't.
        public bool Hit(Ray view, out float distance, out SupplyItem item)
        {
            Ray local = new Ray(transform.InverseTransformPoint(view.origin), transform.InverseTransformDirection(view.direction));
            item = null;
            distance = float.PositiveInfinity;
            Vector3 size = Made.Outside;
            float body, handle, d;
            if (!new Bounds(new Vector3(0f, size.y * 0.5f, 0f), size).IntersectRay(local, out body)) body = float.PositiveInfinity;
            Vector3 bar = new Vector3(0f, HandleHeight - 0.1f, size.z * 0.5f + HandleOut * 0.5f);
            if (!new Bounds(bar, new Vector3(size.x, 0.3f, HandleOut + 0.04f)).IntersectRay(local, out handle)) handle = float.PositiveInfinity;
            bool fromTop = local.origin.y + local.direction.y * body > size.y - 0.005f;

            foreach (Thing t in things)
            {
                if (t.coming || t.fall > 0f || !new Bounds(MiddleOf(t), t.spot.size).IntersectRay(local, out d) || d <= 0f || d >= distance) continue;
                if (d > body && !fromTop) continue;
                distance = d;
                item = t.item;
            }
            if (item != null && handle > distance) return true;
            item = null;
            distance = Mathf.Max(0f, Mathf.Min(body, handle));
            return !float.IsPositiveInfinity(distance);
        }

        // Is the player at the end with the handle?
        public bool AtHandle(Vector3 eye)
        {
            Vector3 p = transform.InverseTransformPoint(eye);
            return p.z > Made.Outside.z * 0.5f && Mathf.Abs(p.x) < Made.Outside.x * 0.5f + 0.5f;
        }

        // How far a point is from the cart, seen from above.
        public float Away(Vector3 point) { return Away(transform.position, transform.rotation, point); }

        public float Away(Vector3 at, Quaternion turn, Vector3 point)
        {
            Vector3 p = Quaternion.Inverse(turn) * (point - at), half = Made.Outside * 0.5f;
            float x = Mathf.Max(0f, Mathf.Abs(p.x) - half.x), z = Mathf.Max(0f, Mathf.Max(-p.z - half.z, p.z - half.z - HandleOut));
            return Mathf.Sqrt(x * x + z * z);
        }
    }
}
