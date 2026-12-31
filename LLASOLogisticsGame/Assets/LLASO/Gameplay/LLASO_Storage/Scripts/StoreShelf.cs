using System.Collections.Generic;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Saving;
using UnityEngine;

namespace LLASO.Storage
{
    // A third of one shelf in a red rack. What is put there stands neatly, and can't be bumped off. Its front is +Z, to the aisle.
    public class StoreShelf
    {
        class Thing { public SupplyItem item; public Boxed box; public Transform before; }

        const float Wide = 0.82f, Deep = 0.94f, MoveSpeed = 9f;
        const int Most = 24;                    // things in one place

        readonly List<Thing> things = new List<Thing>();
        readonly Collider[] rack;
        readonly Vector3 size;
        SupplyItem asked;                       // what Check answered last. It looks for room again only when something changed
        Fit answer;
        Boxed place;

        public Transform Root { get; private set; }             // the middle of its floor
        public string Id { get; private set; }
        public int Count { get { return things.Count; } }

        public StoreShelf(Transform rack, Transform slot, float high, Transform parent)
        {
            this.rack = rack.GetComponentsInChildren<Collider>();
            size = new Vector3(Wide, high, Deep);
            Id = rack.name + " " + slot.name.Substring(5);
            Vector3 p = rack.InverseTransformPoint(slot.position);
            Root = new GameObject(Id).transform;
            Root.SetParent(parent, false);
            Root.SetPositionAndRotation(rack.TransformPoint(new Vector3(p.x, p.y, 0f)), rack.rotation);
        }

        Vector3 Corner { get { return new Vector3(-size.x * 0.5f, 0f, -size.z * 0.5f); } }

        // Is there room? "at" is where it would stand. The others stay where the player put them.
        public Fit Check(SupplyItem item, out Boxed at)
        {
            if (item != asked)
            {
                asked = item;
                place = null;
                answer = !item.Approved || item.damaged ? Fit.NotSorted : Find(item);
            }
            at = place;
            return answer;
        }

        Fit Find(SupplyItem item)
        {
            Boxed one = new Boxed { size = item.size };
            if (!Place(one, false)) return Fit.TooBig;
            if (things.Count >= Most || !Place(one, true)) return Fit.NoRoom;
            place = one;
            return Fit.Yes;
        }

        // The lowest place, then the one closest to the back, then the most to the left. It stands on the shelf or on the others.
        bool Place(Boxed one, bool withOthers)
        {
            const float gap = 0.004f, slack = 0.0005f;
            float best = float.PositiveInfinity;
            for (int t = 0; t < BagSpace.Turns.Length; t++)
            {
                Vector3 s = BagSpace.Turned(one.size, t), max = size - s;
                if (max.x < -slack || max.y < -slack || max.z < -slack) continue;
                max = Vector3.Max(max, Vector3.zero);
                xs.Clear(); ys.Clear(); zs.Clear();
                Try(xs, 0f, max.x); Try(xs, max.x, max.x); Try(ys, 0f, max.y); Try(zs, 0f, max.z); Try(zs, max.z, max.z);
                if (withOthers) foreach (Thing o in things)
                {
                    Vector3 a = o.box.min, b = o.box.Max;
                    Try(xs, b.x + gap, max.x); Try(xs, a.x, max.x); Try(xs, a.x - gap - s.x, max.x);
                    Try(ys, b.y, max.y);
                    Try(zs, b.z + gap, max.z); Try(zs, b.z - s.z, max.z); Try(zs, a.z - gap - s.z, max.z);
                }
                xs.Sort(); ys.Sort(); zs.Sort();
                bool found = false;
                foreach (float y in ys)
                {
                    foreach (float z in zs)
                    {
                        float score = y * 100f + z + t * 0.001f;
                        if (score >= best) break;
                        foreach (float x in xs)
                        {
                            Vector3 min = new Vector3(x, y, z);
                            if (withOthers && !Good(min, s, slack)) continue;
                            best = score;
                            one.min = min;
                            one.turn = t;
                            found = true;
                            break;
                        }
                        if (found) break;
                    }
                    if (found) break;
                }
            }
            return !float.IsPositiveInfinity(best);
        }

        static readonly List<float> xs = new List<float>(), ys = new List<float>(), zs = new List<float>();

        static void Try(List<float> all, float v, float max)
        {
            if (v < -0.0005f || v > max + 0.0005f) return;
            v = Mathf.Clamp(v, 0f, max);
            foreach (float o in all) if (Mathf.Abs(o - v) < 0.001f) return;
            all.Add(v);
        }

        // Nothing in the way, and enough under it?
        bool Good(Vector3 min, Vector3 s, float slack)
        {
            float under = 0f;
            foreach (Thing o in things)
            {
                Vector3 a = o.box.min, b = o.box.Max;
                float x = Mathf.Min(b.x, min.x + s.x) - Mathf.Max(a.x, min.x), z = Mathf.Min(b.z, min.z + s.z) - Mathf.Max(a.z, min.z);
                if (x <= slack || z <= slack) continue;
                if (Mathf.Min(b.y, min.y + s.y) - Mathf.Max(a.y, min.y) > slack + 0.001f) return false;
                if (Mathf.Abs(b.y - min.y) < 0.002f) under += x * z;
            }
            return min.y < slack || under >= s.x * s.z * 0.6f;
        }

        public bool Put(SupplyItem item)
        {
            Boxed box;
            asked = null;
            if (Check(item, out box) != Fit.Yes) return false;
            Hold(new Thing { item = item, box = box, before = item.transform.parent });
            return true;
        }

        void Hold(Thing t)
        {
            asked = null;
            things.Add(t);
            SupplyItem.StopGlow(t.item.GetComponent<ItemInfo>());
            Rigidbody body = t.item.Body;
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            foreach (Collider c in t.item.GetComponents<Collider>()) c.enabled = false;
            t.item.transform.SetParent(Root, true);
        }

        // Lets it go in the place where it stands. The caller (the player's hands) has to take it.
        public void Take(SupplyItem item)
        {
            Thing t = things.Find(x => x.item == item);
            if (t == null) return;
            asked = null;
            things.Remove(t);
            item.transform.SetParent(t.before, true);
            foreach (Collider c in item.GetComponents<Collider>()) c.enabled = true;
            Rigidbody body = item.Body;
            body.useGravity = true;
            body.isKinematic = false;
            Sink();
        }

        // What stood on something that is gone comes down.
        void Sink()
        {
            things.Sort((a, b) => a.box.min.y.CompareTo(b.box.min.y));
            for (int i = 0; i < things.Count; i++)
            {
                Boxed s = things[i].box;
                float under = 0f;
                for (int k = 0; k < i; k++)
                {
                    Boxed o = things[k].box;
                    const float touch = 0.0005f;
                    if (o.min.x < s.Max.x - touch && s.min.x < o.Max.x - touch && o.min.z < s.Max.z - touch && s.min.z < o.Max.z - touch) under = Mathf.Max(under, o.Max.y);
                }
                s.min.y = Mathf.Min(s.min.y, under);
            }
        }

        public void Settle(float dt)
        {
            if (things.Count == 0) return;
            if (things.RemoveAll(t => t.item == null) > 0) asked = null;
            float k = 1f - Mathf.Exp(-MoveSpeed * dt);
            foreach (Thing t in things) Move(t, k);
        }

        void Move(Thing t, float k)
        {
            Quaternion turn = BagSpace.Turns[t.box.turn];
            Vector3 at = Corner + t.box.Middle - turn * new Vector3(0f, t.item.size.y * 0.5f, 0f);          // its pivot is on its floor
            Transform b = t.item.transform;
            if (BagSpace.Lies(b, at, turn)) return;
            b.localPosition = Vector3.Lerp(b.localPosition, at, k);
            b.localRotation = Quaternion.Slerp(b.localRotation, turn, k);
        }

        // While the hands reach in, the rack must not be in the way.
        public void OpenUp(bool open) { foreach (Collider c in rack) if (c != null) c.enabled = !open; }

        public void LetPass(Rigidbody body, bool pass)
        {
            foreach (Collider mine in rack)
                foreach (Collider c in body.GetComponents<Collider>()) if (mine != null) Physics.IgnoreCollision(mine, c, pass);
        }

        // Is it out of the rack?
        public bool Away(SupplyItem item)
        {
            Vector3 p = Root.InverseTransformPoint(item.Body.worldCenterOfMass);
            return item.transform.parent == Root || p.z > size.z * 0.5f + item.size.magnitude * 0.5f || Mathf.Abs(p.x) > 4f || p.z < -2f;
        }

        // ---------------------------------------------------------------- where the player looks

        public bool Hit(Ray view, out float distance, out SupplyItem item)
        {
            Ray local = new Ray(Root.InverseTransformPoint(view.origin), Root.InverseTransformDirection(view.direction));
            item = null;
            distance = 0f;
            if (local.origin.z < size.z * 0.5f) return false;                                               // only from the aisle
            if (!new Bounds(new Vector3(0f, size.y * 0.5f, 0f), size + new Vector3(0.06f, 0.06f, 0f)).IntersectRay(local, out distance)) return false;
            float nearest = float.PositiveInfinity, d;
            foreach (Thing t in things)
            {
                if (t.item == null || !new Bounds(Corner + t.box.Middle, t.box.Turned).IntersectRay(local, out d) || d >= nearest) continue;
                nearest = d;
                item = t.item;
            }
            if (item != null) distance = nearest;
            return true;
        }

        public Bounds Outline(Boxed box) { return new Bounds(Corner + box.Middle, box.Turned); }

        // ---------------------------------------------------------------- saved games

        public ShelfState Write(System.Func<SupplyItem, int> number)
        {
            ShelfState state = new ShelfState { shelf = Id };
            foreach (Thing t in things)
            {
                int i = t.item != null ? number(t.item) : -1;
                if (i >= 0) state.things.Add(new PlaceState { item = i, min = t.box.min, size = t.box.size, turn = t.box.turn });
            }
            return state;
        }

        // Only forgets them: the supplies themselves are taken away with all the others.
        public void Clear() { things.Clear(); asked = null; }

        public void Read(ShelfState state, List<SupplyItem> items)
        {
            foreach (PlaceState p in state.things)
            {
                SupplyItem item = GameSave.At(items, p.item);
                if (item == null) continue;
                Thing t = new Thing { item = item, before = item.transform.parent, box = new Boxed { size = item.size, min = p.min, turn = GameSave.Spot(p).turn } };
                Hold(t);
                Move(t, 1f);
            }
        }
    }
}
