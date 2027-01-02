using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.Saving;
using UnityEngine;

namespace LLASO.Packing
{
    public enum Room { Yes, NotSorted, OwnCarrier, OtherKind, OtherDay, TooBig, Full, TooHeavy }

    // One CTB. Open, it stands on a packing bench and has no collider, so hands and supplies can reach into it. Closed, it is
    // a normal cargo box that the player can carry, scan and load. The supplies stay real objects inside it all the time.
    public class CtbBag : MonoBehaviour
    {
        public const string AdaptiveName = "Adaptive";
        const float Wall = 0.012f, LidOpen = -108f, FrontOpen = 174f, LidTime = 0.4f, MoveSpeed = 9f;

        static int made;

        class Content { public SupplyItem item; public Spot spot; public bool carried; }     // carried: a robot still has it in its hands

        public CtbKind Kind { get; private set; }
        public CargoKind Cargo { get; private set; }            // only this kind of supplies goes in
        public int Day { get; private set; }                    // the mission day it is packed for, 1 to 14
        public Rigidbody Body { get; private set; }
        public bool IsOpen { get; private set; }
        public bool Busy { get { return lidAt != lidGoal; } }          // the lid is moving
        public float Load { get; private set; }                // kg of what is in it
        public float Filled { get; private set; }               // 0 to 1, by volume
        public int Count { get { return contents.Count; } }
        public bool ByRobot { get; set; }                       // a robot packs it, or has packed it
        public GameObject ClosedLook { get { return closedLook; } }

        // It passed the inspection, and wasn't opened since. Then all of its latches are locked.
        public bool Scanned
        {
            get { return scanned; }
            set { scanned = value; ShowLatches(value ? BravoStation.Latches(Kind) : 0); }
        }
        bool scanned;
        CtbLook look;
        Vector3 stretch = Vector3.one;                          // an Adaptive one that just grew, still a little small
        public bool Grown { get { return grown >= 1f; } }

        readonly List<Content> contents = new List<Content>();
        readonly List<Spot> spots = new List<Spot>();
        BoxCollider box;
        GameObject openLook, closedLook;
        Transform lid, front;
        float lidAt = 1f, lidGoal = 1f;                         // 0 = closed, 1 = open
        float grown;

        SupplyItem askedFor;                                    // the last answer of Check
        Room answer;
        int askedCount = -1;

        public static CtbBag Create(CtbKind kind, CargoKind cargo, int day, CtbLook look, Transform parent)
        {
            GameObject g = new GameObject("Day " + day + " " + cargo.name + " CTB, " + kind.name);
            g.transform.SetParent(parent, false);
            CtbBag bag = g.AddComponent<CtbBag>();
            bag.Kind = kind;
            bag.Cargo = cargo;
            bag.Day = day;
            bag.look = look;
            bag.box = g.AddComponent<BoxCollider>();
            bag.box.size = kind.size;
            bag.Body = g.AddComponent<Rigidbody>();
            bag.Body.interpolation = RigidbodyInterpolation.Interpolate;
            ItemInfo info = g.AddComponent<ItemInfo>();
            info.itemId = "CTB-" + ++made;
            info.day = day;
            bag.openLook = look.Open(kind, cargo, g.transform, Wall, out bag.lid, out bag.front);
            bag.closedLook = look.Closed(kind, cargo, day, g.transform);
            bag.BeOpen(true);
            bag.PoseLid();
            g.transform.localScale = Vector3.one * 0.01f;       // it pops up
            return bag;
        }

        // ---------------------------------------------------------------- what goes in and out

        public Room Check(SupplyItem item)
        {
            if (item.Approved && item.Supply.NeedsCtb && Fits(item) && !ForThisDay(item)) return Room.OtherDay;     // other CTBs change this answer too
            if (item == askedFor && askedCount == contents.Count && answer != Room.NotSorted) return answer;     // asked every frame
            askedFor = item;
            askedCount = contents.Count;
            return answer = Ask(item);
        }

        Room Ask(SupplyItem item)
        {
            if (!item.Approved) return Room.NotSorted;
            if (!item.Supply.NeedsCtb) return Room.OwnCarrier;
            if (!Fits(item)) return Room.OtherKind;
            if (!ForThisDay(item)) return Room.OtherDay;
            if (Kind.adaptive) return Find(item) ? Room.Yes : Room.Full;        // it grows
            if (!BagSpace.FitsEmpty(Kind.size, item.size)) return Room.TooBig;
            if (Load + item.Supply.mass > Kind.limit) return Room.TooHeavy;
            return Find(item) ? Room.Yes : Room.Full;
        }

        bool Fits(SupplyItem item) { return CargoKind.Of(item.Supply) == Cargo; }

        bool ForThisDay(SupplyItem item)
        {
            return PackingStation.Instance == null || PackingStation.Instance.ToPack(item.Supply, Day) > 0;
        }

        public int CountOf(string id)
        {
            int n = 0;
            foreach (Content c in contents) if (c.item.id == id) n++;
            return n;
        }

        Vector3 next;                                           // the size that it needs for that one

        bool Find(SupplyItem item)
        {
            var now = new List<Spot>();
            var sizes = new List<Vector3>();
            foreach (Content c in contents) { now.Add(c.spot); sizes.Add(c.item.size); }
            if (!Kind.adaptive) return BagSpace.Add(Kind.size, now, sizes, item.size, spots);
            next = CtbGrowth.Add(Kind.size, now, sizes, item.size, Load + item.Supply.mass, spots);
            return spots.Count > now.Count;
        }

        // Takes a loose supply out of the world and lays it in the bag. Also for the robots, later on.
        public bool Put(SupplyItem item)
        {
            if (!IsOpen || Busy || item.Packed || Ask(item) != Room.Yes) return false;
            SupplyCart cart = item.GetComponentInParent<SupplyCart>();
            if (cart != null) cart.Take(item);                                          // never in two places
            contents.Add(new Content { item = item });
            for (int i = 0; i < contents.Count; i++) contents[i].spot = spots[i];       // the others may move up a bit
            item.GoIntoBag(transform, Day);
            Changed();
            if (Kind.adaptive) Become(next);
            return true;
        }

        // ---------------------------------------------------------------- for robots

        // From here on the supply belongs to this bag and its place is kept, but the robot still moves it.
        public bool PutCarried(SupplyItem item)
        {
            if (!Grown || !Put(item)) return false;
            contents[contents.Count - 1].carried = true;
            return true;
        }

        // It lies in the bag now, or slides there from where it is.
        public void Release(SupplyItem item) { foreach (Content c in contents) if (c.item == item) c.carried = false; }

        public void ReleaseAll() { foreach (Content c in contents) c.carried = false; }

        // What the robot still has in its hands. What lies lowest in the bag comes first.
        public List<SupplyItem> Carried()
        {
            var some = contents.FindAll(c => c.carried && c.item != null);
            some.Sort((a, b) => a.spot.min.y.CompareTo(b.spot.min.y));
            return some.ConvertAll(c => c.item);
        }

        // Where a supply belongs, seen from the middle of the bag.
        public void PlaceOf(SupplyItem item, out Vector3 place, out Quaternion turn)
        {
            Content c = contents.Find(x => x.item == item);
            turn = c != null ? BagSpace.Turns[c.spot.turn] : Quaternion.identity;
            place = c != null ? PlaceOf(c) : Vector3.zero;
        }

        Vector3 PlaceOf(Content c) { return c.spot.Middle - Kind.size * 0.5f - BagSpace.Turns[c.spot.turn] * new Vector3(0f, c.item.size.y * 0.5f, 0f); }     // its pivot is on its floor

        // Lets a supply go, in the place where it lies. The caller (the player's hands) has to take it.
        public void Take(SupplyItem item)
        {
            contents.RemoveAll(c => c.item == item);
            item.ComeOut();
            Changed();
            if (Kind.adaptive) Become(CtbGrowth.Around(contents.ConvertAll(c => c.spot), Load));
        }

        // An Adaptive one gets another size. It keeps standing on its floor, and what is in it stays where it is.
        void Become(Vector3 size)
        {
            if ((size - Kind.size).sqrMagnitude < 0.000001f) return;
            Vector3 was = Kind.size;
            Kind.size = size;
            Kind.empty = CtbKinds.All[0].empty * Kind.Volume / CtbKinds.All[0].Volume;
            Vector3 low = (size - was) * 0.5f;
            transform.position += Vector3.up * low.y;
            foreach (Content c in contents) if (!c.carried && c.item != null) c.item.transform.localPosition -= low;
            box.size = size;
            DestroyNow(openLook);
            openLook = look.Open(Kind, Cargo, transform, Wall, out lid, out front);
            openLook.SetActive(IsOpen);
            stretch = new Vector3(was.x / size.x, was.y / size.y, was.z / size.z);
            Filled = VolumeOf(contents) / Kind.Volume;
            askedCount = -1;
            PoseLid();
            ShowStretch();
        }

        static void DestroyNow(GameObject g)
        {
            g.SetActive(false);                                 // Destroy only happens at the end of the frame
            Destroy(g);
        }

        // It is seen growing. Its floor stays on the bench.
        void ShowStretch()
        {
            openLook.transform.localScale = stretch;
            openLook.transform.localPosition = Vector3.down * (Kind.size.y * 0.5f * (1f - stretch.y));
        }

        static float VolumeOf(List<Content> of)
        {
            float volume = 0f;
            foreach (Content c in of) volume += c.item.size.x * c.item.size.y * c.item.size.z;
            return volume;
        }

        void Changed()
        {
            askedCount = -1;
            Load = 0f;
            foreach (Content c in contents) Load += c.item.Supply.mass;
            Filled = VolumeOf(contents) / Kind.Volume;
        }

        // ---------------------------------------------------------------- open and closed

        public void Close()
        {
            if (IsOpen && !Busy && contents.Count > 0) lidGoal = 0f;
        }

        // Puts a closed bag on a bench and opens it again.
        public void OpenAt(Vector3 position, Quaternion rotation)
        {
            if (IsOpen) return;
            Scanned = ByRobot = false;
            BeOpen(true);
            transform.SetPositionAndRotation(position, rotation);
            lidAt = 0f;
            lidGoal = 1f;
            PoseLid();
        }

        // The first ones are locked, the others can't be seen. They are only made when there is something to see.
        public void ShowLatches(int locked)
        {
            if (!hasLatches)
            {
                if (locked == 0) return;
                look.AddLatches(closedLook.transform, Kind);
                hasLatches = true;
            }
            CtbLook.ShowLatches(closedLook.transform, locked);
        }
        bool hasLatches;

        void BeOpen(bool open)
        {
            SupplyItem.StopGlow(GetComponent<ItemInfo>());
            IsOpen = open;
            if (open && !Body.isKinematic) Body.linearVelocity = Body.angularVelocity = Vector3.zero;
            Body.isKinematic = open;
            Body.useGravity = true;
            box.enabled = !open;
            openLook.SetActive(open);
            closedLook.SetActive(!open);
            foreach (Content c in contents)
            {
                // Off, not just hidden: the hands and the shelves measure all colliders of the box they hold, these too.
                c.item.gameObject.SetActive(open);
                c.item.Carrier = open ? null : Body;
            }
        }

        void Update()
        {
            if (grown < 1f)
            {
                grown = Mathf.Min(1f, grown + Time.deltaTime / 0.25f);
                transform.localScale = Vector3.one * Mathf.SmoothStep(0.01f, 1f, grown);
            }
            if (stretch != Vector3.one)
            {
                stretch = Vector3.MoveTowards(stretch, Vector3.one, Time.deltaTime * 1.5f);
                ShowStretch();
            }
            if (!IsOpen) return;

            float k = 1f - Mathf.Exp(-MoveSpeed * Time.deltaTime);
            foreach (Content c in contents) if (!c.carried) Settle(c, k);
            if (!Busy) return;

            lidAt = Mathf.MoveTowards(lidAt, lidGoal, Time.deltaTime / LidTime);
            PoseLid();
            if (lidAt > 0f || lidGoal > 0f) return;
            Shut();
        }

        void Shut()
        {
            ReleaseAll();
            foreach (Content c in contents) Settle(c, 1f);
            if (Kind.adaptive)                                  // what it looks like depends on what is in it
            {
                DestroyNow(closedLook);
                closedLook = look.Closed(Kind, Cargo, Day, transform, contents.ConvertAll(c => c.spot));
                hasLatches = false;
                Scanned = Scanned;
            }
            Body.mass = Kind.empty + Load;
            GetComponent<ItemInfo>().units = contents.Count;
            Label();
            BeOpen(false);
        }

        // For saved games. A lid that is just closing counts as closed.
        public CtbState Write(System.Func<SupplyItem, int> number)
        {
            CtbState state = new CtbState { kind = Kind.id, cargo = Cargo.group, day = Day, open = IsOpen && lidGoal > 0f, robot = ByRobot, scanned = Scanned, size = Kind.adaptive ? Kind.size : Vector3.zero, at = CtbFlight.PlaceToSave(this), turn = CtbFlight.TurnToSave(this) };
            foreach (Content c in contents)
            {
                int i = c.item != null ? number(c.item) : -1;
                if (i >= 0) state.things.Add(new PlaceState { item = i, min = c.spot.min, size = c.spot.size, turn = c.spot.turn });
            }
            return state;
        }

        // A new bag, with everything in it where it was. It has to stand in its place already.
        public void Read(CtbState state, List<SupplyItem> items, bool open)
        {
            grown = 1f;
            ByRobot = state.robot;
            Scanned = state.scanned && !open;
            transform.localScale = Vector3.one;
            foreach (PlaceState p in state.things)
            {
                SupplyItem item = GameSave.At(items, p.item);
                if (item == null) continue;
                SupplyCart cart = item.GetComponentInParent<SupplyCart>();
                if (cart != null) cart.Take(item);                                      // an older save could have it in both
                Content c = new Content { item = item, spot = GameSave.Spot(p) };
                contents.Add(c);
                item.GoIntoBag(transform, Day);
                Settle(c, 1f);
            }
            Changed();
            if (Kind.adaptive)
            {
                stretch = Vector3.one;
                ShowStretch();
            }
            if (open) return;
            lidAt = lidGoal = 0f;
            PoseLid();
            Shut();
        }

        void Settle(Content c, float k)
        {
            Quaternion turn = BagSpace.Turns[c.spot.turn];
            Transform t = c.item.transform;
            Vector3 place = PlaceOf(c);
            if (BagSpace.Lies(t, place, turn)) return;
            t.localPosition = Vector3.Lerp(t.localPosition, place, k);
            t.localRotation = Quaternion.Slerp(t.localRotation, turn, k);
        }

        // What the scanner (Q) says about it.
        void Label()
        {
            var amounts = new Dictionary<string, int>();
            var zones = new Dictionary<string, float>();
            foreach (Content c in contents)
            {
                AddOne(amounts, c.item.itemName);
                float v;
                zones.TryGetValue(c.item.Supply.zone, out v);
                zones[c.item.Supply.zone] = v + c.item.Supply.mass;
            }
            string zone = "", inside = "";
            float most = -1f;
            foreach (KeyValuePair<string, float> z in zones) if (z.Value > most) { most = z.Value; zone = z.Key; }
            int shown = 0;
            foreach (KeyValuePair<string, int> a in amounts)
            {
                if (shown == 3) { inside += " and " + (amounts.Count - 3) + " more"; break; }
                inside += (shown++ > 0 ? ", " : "") + a.Value + " " + a.Key;
            }
            bool cold = contents.Exists(c => c.item.cold), fragile = contents.Exists(c => c.item.fragile);
            SupplyScanData.Put(new ItemData
            {
                id = GetComponent<ItemInfo>().itemId, category = "CTB", itemName = "Day " + Day + " " + Cargo.name + " CTB, " + Kind.name + " with " + Items(contents.Count),
                mass = Mathf.Round(Body.mass * 10f) / 10f, volume = Mathf.Round(Kind.Volume * 1000f) / 1000f, storage = inside,
                temperature = cold ? "Has cold items" : "Ambient", requiredZone = zone, access = "-", qty = 1, missionDay = SupplyScanData.OnlyDay(Day),
                fragility = fragile ? "Fragile" : "Robust", container = Kind.container,
            });
        }

        static void AddOne(Dictionary<string, int> counts, string name)
        {
            int n;
            counts.TryGetValue(name, out n);
            counts[name] = n + 1;
        }

        public static string Items(int n) { return n + (n == 1 ? " item" : " items"); }

        // ---------------------------------------------------------------- where the player looks

        // The nearest thing the view hits: a supply, or the bag itself (then "item" is null).
        public bool Hit(Ray view, out float distance, out SupplyItem item)
        {
            Vector3 from = transform.InverseTransformPoint(view.origin), along = transform.InverseTransformDirection(view.direction);
            item = null;
            distance = float.PositiveInfinity;
            float d;
            foreach (Content c in contents)
                if (!c.carried && Meets(from, along, c.spot.Middle - Kind.size * 0.5f, c.spot.size, out d) && d < distance)
                {
                    distance = d;
                    item = c.item;
                }

            // the lid stands behind the bag
            Vector3 lidFrom = lid.InverseTransformPoint(view.origin), lidAlong = lid.InverseTransformDirection(view.direction);
            Vector3 lidSize = new Vector3(Kind.size.x + 2f * Wall, 0.05f, Kind.size.z + 2f * Wall);
            if (Meets(lidFrom, lidAlong, new Vector3(0f, 0f, lidSize.z / 2f), lidSize, out d) && d < distance) { distance = d; item = null; }

            // Walls don't hide what is in it, or a deep bag would be hard to reach into. They only count when nothing else is hit.
            if (float.IsPositiveInfinity(distance) && Meets(from, along, Vector3.zero, Kind.size + Vector3.one * 0.06f, out d)) distance = d;
            return !float.IsPositiveInfinity(distance);
        }

        // Is this point in the bag, or up to half a metre above it?
        public bool Below(Vector3 point)
        {
            Vector3 p = transform.InverseTransformPoint(point), half = Kind.size * 0.5f;
            return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.z) <= half.z && p.y > -half.y && p.y < half.y + 0.5f;
        }

        static bool Meets(Vector3 from, Vector3 along, Vector3 middle, Vector3 size, out float distance)
        {
            return new Bounds(middle, size).IntersectRay(new Ray(from, along), out distance) && distance > 0f;
        }

        void PoseLid()
        {
            float k = Mathf.SmoothStep(0f, 1f, lidAt);
            lid.localRotation = Quaternion.Euler(LidOpen * k, 0f, 0f);
            front.localRotation = Quaternion.Euler(FrontOpen * k, 0f, 0f);
        }
    }
}
