using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Robots
{
    // Nothing gets forgotten. When Hotel knows its job it also looks after:
    //   CTBs on the benches that nobody works on any more: it goes on with them, and puts empty ones away
    //   closed CTBs that lie on the floor: it brings them to the belt
    //   supplies that lie on the floor: sorted ones go in their cart, the others back in front of Alpha
    // It waits long enough, and never takes something while the player is close to it.
    public partial class PackRobot
    {
        // ---- the numbers to play with ----
        const float OwnAgain = 15f;                             // seconds until it goes on with a CTB that it had to leave
        const float NotMine = 120f;                             // the same for one that the player began
        const float ClosedFor = 25f, EmptyFor = 60f;            // for a closed one on a bench, and until an empty one is put away
        const float LiesFor = 25f;                              // for something on the floor
        const float NotNear = 3.5f;                             // metres between the player and that thing
        const float TooBig = 1.1f;                              // metres: it can't hold anything bigger

        class Seen { public int count; public bool open; public Vector3 at; public float since; }
        readonly Dictionary<Object, Seen> seen = new Dictionary<Object, Seen>();
        readonly HashSet<CtbBag> left = new HashSet<CtbBag>();  // it had begun these itself
        readonly Dictionary<Rigidbody, float> notNow = new Dictionary<Rigidbody, float>();
        readonly List<Rigidbody> lies = new List<Rigidbody>();
        float nextTidy;
        Rigidbody finds;                                        // what it carries from the floor
        Vector3 findsFrom;
        float findsAt;                                          // 0 to 1, from there to its hull

        // Seconds since anything changed there.
        float Quiet(Object o, int count, bool open, Vector3 at)
        {
            Seen s;
            if (!seen.TryGetValue(o, out s)) seen[o] = s = new Seen { count = -1 };
            Camera cam = Camera.main;
            if (s.count != count || s.open != open || (s.at - at).sqrMagnitude > 0.01f || (cam != null && Flat(cam.transform.position - at) < NotNear))
            {
                s.count = count;
                s.open = open;
                s.at = at;
                s.since = Time.time;
            }
            return Time.time - s.since;
        }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

        // Every half second.
        void LookAround()
        {
            if (Time.time < nextTidy || packing == null || !packing.Ready) return;
            nextTidy = Time.time + 0.5f;
            lies.Clear();
            if (!lesson.known) return;
            foreach (CtbBag b in new List<CtbBag>(packing.Bags))
            {
                if (b == null || b == bag || b == charlies || b.Busy) continue;
                float quiet = Quiet(b, b.Count, b.IsOpen, b.transform.position);
                if (b.IsOpen && b.Count == 0 && !b.ByRobot && quiet > EmptyFor) { packing.PutAway(b); continue; }
                if (!b.IsOpen && quiet > LiesFor && HeavyThing.IsLoose(b.Body) && !belt.Has(b) && packing.BenchOf(b) < 0 && CanFetch(b.Body, b.Scanned)) lies.Add(b.Body);
            }
            foreach (SupplyItem i in FindObjectsByType<SupplyItem>(FindObjectsSortMode.None))
                if (!i.Packed && !i.Gone && HeavyThing.IsLoose(i.Body) && Quiet(i, 0, false, i.transform.position) > LiesFor && Mathf.Max(i.size.x, Mathf.Max(i.size.y, i.size.z)) < TooBig && CanFetch(i.Body, i.Approved && !i.Supply.NeedsCtb)) lies.Add(i.Body);
            if (seen.Count > 200) foreach (Object o in new List<Object>(seen.Keys)) if (o == null) seen.Remove(o);
        }

        // What Bob lifts himself stays his.
        bool CanFetch(Rigidbody b, bool bobs)
        {
            float until;
            if (notNow.TryGetValue(b, out until) && Time.time < until) return false;
            return !bobs || BobCrane.Instance == null || !BobCrane.Instance.Lesson.known || !BobCrane.CanReach(warehouse, b.position) || !TooHeavy.Is(b);
        }

        // A CTB on a bench that nobody works on.
        CtbBag Forgotten()
        {
            foreach (CtbBag b in packing.Bags)
            {
                if (b == null || b == charlies || b.ByRobot || b.Scanned || b.Count == 0 || b.Busy || belt.Has(b) || !b.Body.useGravity || packing.BenchOf(b) < 0) continue;
                if (Quiet(b, b.Count, b.IsOpen, b.transform.position) < (!b.IsOpen ? ClosedFor : left.Contains(b) ? OwnAgain : NotMine)) continue;
                return b;
            }
            return null;
        }

        bool SomethingLies { get { lies.RemoveAll(b => b == null || !HeavyThing.IsLoose(b)); return lies.Count > 0; } }

        // Picks it up, and brings it where it belongs.
        IEnumerator Fetch(Rigidbody b)
        {
            CtbBag ctb = b.GetComponent<CtbBag>();
            SupplyItem item = b.GetComponent<SupplyItem>();
            string name = ctb != null ? "CTB" : item.itemName;
            notNow[b] = Time.time + 60f;                        // when it doesn't work out
            doing = "Who dropped this?";
            var places = new List<Stand>();
            yield return PlacesAround(b.position, places);
            driver.stop = () => Off || b == null || !HeavyThing.IsLoose(b) || NearPlayer(b.position);
            yield return DriveToOne(places);
            driver.stop = () => Off;
            if (!found || Off || b == null || !HeavyThing.IsLoose(b) || NearPlayer(b.position)) yield break;

            finds = b;
            findsFrom = b.transform.position;
            findsAt = 0f;
            b.linearVelocity = b.angularVelocity = Vector3.zero;
            Hold(true);
            doing = "Picking up a " + name;
            while (findsAt < 1f && finds != null && !Off) { if (!RobotDriver.Halted) findsAt = Mathf.Min(1f, findsAt + Step / 0.7f); yield return null; }

            bool done = false;
            driver.speed = SpeedLoaded;
            for (int tries = 0; tries < 3 && finds != null && !Off && !done; tries++)
            {
                SupplyCart cart = ctb == null && item.Approved ? CartFor(item) : null;
                doing = ctb != null ? "This goes to " + BravoStation.Name : cart != null ? "This goes in the " + cart.Name : "Alpha has to see this";
                places.Clear();
                CargoRack rack = ctb != null ? RackClose(ctb) : null;
                if (rack != null)
                {
                    doing = "This goes on the rack";
                    yield return PlacesBefore(rack, places);
                    if (places.Count == 0) rack = null;
                }
                if (rack == null && ctb != null) for (int i = 0; i < packing.Benches && places.Count == 0; i++) yield return FindPlacesAt(i, places);
                else if (cart != null) yield return FindPlacesAt(cart, places);
                else if (ctb == null && !item.Approved) yield return PlacesAround(DeliveryManager.Instance.BeforeAlpha, places);
                found = false;
                if (places.Count > 0) yield return DriveToOne(places);
                if (Off || finds == null) break;
                if (found)
                    for (int wait = 0; wait < 40 && !done && finds != null && !Off; wait++)
                    {
                        if (!RobotDriver.Halted) done = rack != null ? PutOn(ctb, rack) : PutDown(ctb, item, cart);
                        if (!done && rack != null) break;
                        if (!done) yield return Pause(0.5f);
                        if (cart != null && !Free2(cart)) break;
                    }
                else yield return StandBy(2f);
                driver.polite = false;
            }
            if (finds != null && !done) LetGo();
            finds = null;
        }

        // An inspected one that lies at the ramp goes right on a rack there.
        CargoRack RackClose(CtbBag ctb)
        {
            CargoRack r = ctb.Scanned && LoadingStation.Instance != null ? CartRobot.RackFor(ctb) : null;
            return r != null && Flat(r.transform.position - bot.transform.position) < 8f ? r : null;
        }

        IEnumerator PlacesBefore(CargoRack r, List<Stand> all)
        {
            yield return driver.Look();
            if (r == null) yield break;
            foreach (float farther in new[] { 0f, 0.3f, 0.6f })
                foreach (float aside in new[] { 0f, 0.3f, -0.3f })
                    AddIfFree(all, Pose2.Of(r.transform.TransformPoint(new Vector3(aside, 0f, CargoRack.Depth * 0.5f + 0.25f + front + farther)), -r.transform.forward), 0.1f);
        }

        bool PutOn(CtbBag ctb, CargoRack r)
        {
            int shelf;
            if (r == null || !CartRobot.AtRamp(r) || !CartRobot.ShelfFor(r, ctb, out shelf)) return false;
            Hold(false);
            if (!r.Put(ctb.Body, shelf)) { Hold(true); return false; }
            finds = null;
            if (CartRobot.Instance != null) CartRobot.Instance.Filled(r);
            AIHelper.Report(Name + " picked up the " + ctb.name + " and put it on a rack");
            return true;
        }

        bool PutDown(CtbBag ctb, SupplyItem item, SupplyCart cart)
        {
            Rigidbody b = finds;
            bool ok;
            Hold(false);
            if (ctb != null) ok = belt.Put(ctb, belt.At(bot.transform.position), 2.5f);
            else if (cart != null) ok = Free2(cart) && cart.Put(item, false);
            else ok = DeliveryManager.Instance.InFrontOfAlphaAgain(item);
            if (!ok) { Hold(true); return false; }
            finds = null;
            AIHelper.Report(Name + " picked up " + (ctb != null ? "the " + ctb.name + " and put it on the belt" : item.itemName + " from the floor"));
            return true;
        }

        // In its hands: for everybody else it is somebody else's now, and it isn't in Hotel's own way.
        void Hold(bool on)
        {
            finds.useGravity = !on;
            finds.isKinematic = on;
            foreach (Collider c in finds.GetComponents<Collider>()) c.enabled = !on;
        }

        // On the floor in front of it.
        void LetGo()
        {
            if (finds == null) return;
            Hold(false);
            finds.linearVelocity = finds.angularVelocity = Vector3.zero;
            finds = null;
        }

        static bool Free2(SupplyCart c) { return c != null && c.Ready && CartStation.Instance != null && c != CartStation.Instance.Pushed && !CartStation.Instance.RobotHolds(c); }

        // The one that is closest and has room.
        SupplyCart CartFor(SupplyItem item)
        {
            SupplyCart best = null;
            CargoKind kind = SupplyCart.KindOf(item.Supply);
            foreach (SupplyCart c in station.Carts)
                if (c.Cargo == kind && Free2(c) && c.Room(item) == CartFit.Yes && (best == null || Flat(c.transform.position - bot.transform.position) < Flat(best.transform.position - bot.transform.position))) best = c;
            return best;
        }

        static bool NearPlayer(Vector3 at) { Camera cam = Camera.main; return cam != null && Flat(cam.transform.position - at) < NotNear * 0.6f; }

        // Around a point, looking at it, so far away that its hands still get there.
        IEnumerator PlacesAround(Vector3 at, List<Stand> all)
        {
            all.Clear();
            yield return driver.Look();
            foreach (float far in new[] { 0.55f, 0.85f, 1.2f })
                for (int i = 0; i < 12; i++)
                {
                    Pose2 p = new Pose2(at.x, at.z, i * 30f).Moved(0f, -(front + far));
                    if (!HitsCart(p, null)) AddIfFree(all, p, 0.3f);
                }
            Pose2 me = driver.At;
            all.Sort((a, b) => a.at.Distance(me).CompareTo(b.at.Distance(me)));
        }

        // Every frame: it lies on the front of its hull.
        void CarryFind()
        {
            if (finds == null) return;
            CtbBag ctb = finds.GetComponent<CtbBag>();
            SupplyItem item = finds.GetComponent<SupplyItem>();
            Vector3 s = ctb != null ? ctb.Kind.size : item.size;
            Vector3 to = bot.transform.position + bot.transform.rotation * new Vector3(0f, deck + 0.02f + (ctb != null ? s.y * 0.5f : 0f), Mathf.Max(front - 0.05f - s.z * 0.5f, deckBack + 0.01f + s.z * 0.5f));
            float k = Mathf.SmoothStep(0f, 1f, findsAt);
            finds.transform.SetPositionAndRotation(Vector3.Lerp(findsFrom, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.2f), bot.transform.rotation);
        }

        // Are more of these supplies already in the building, on their way to a cart by the benches? Then a fuller CTB is worth waiting for.
        bool MoreOnTheWay(Group g)
        {
            int missing = packing.ToPack(g.day, g.kind) - g.picks.Count;
            if (missing <= 0) return false;
            var here = new HashSet<SupplyItem>();
            foreach (Pick p in g.picks) here.Add(p.item);
            foreach (SupplyItem i in FindObjectsByType<SupplyItem>(FindObjectsSortMode.None))
                if (!i.Packed && !i.Gone && !i.damaged && i.Supply.NeedsCtb && !here.Contains(i) && CargoKind.Of(i.Supply) == g.kind && packing.ToPack(i.Supply, g.day) > 0) return true;
            return false;
        }
    }
}
