using System.Collections;
using System.Collections.Generic;
using LLASO.Loading;
using LLASO.OpenArea;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Robots
{
    // Delta's second job, between two carts: it brings the packed CTBs from the green rollers to the racks in front of the container.
    // It is too low to take them from the rollers, so Bob puts them on its back, up to two at once. At the rack it slides them in.
    // It does that as soon as Delta and Bob both know their first job. Without Bob it doesn't come, and the player carries them.
    public partial class CartRobot
    {
        // ---- the numbers to play with ----
        const float ForOneMore = 9f;                            // seconds that it waits for a second one
        const float RollAfter = 40f;                            // seconds without anything new: then a rack that it filled rolls in
        const float FullEnough = 0.8f;                          // of what a rack can carry: then it rolls in right away
        const float SlideTime = 1.1f, Deck = 0.015f;

        class OnBack { public CtbBag bag; public float z; }     // how far ahead of its middle it lies
        readonly List<OnBack> loads = new List<OnBack>();
        readonly List<CargoRack> filled = new List<CargoRack>();                    // racks at the ramp with something from Delta
        bool waitsForBob;                                       // it stands under him now
        float ctbsNotBefore, wantsUntil;

        IEnumerable<CtbBag> OnItsBack { get { foreach (OnBack l in loads) yield return l.bag; } }
        float CtbPace { get { return loads.Count > 0 ? CtbUpgrades.Pace(OnItsBack, CtbUpgrades.DeltaHalf) : 1f; } }
        bool HasInspected { get { return loads.Exists(l => l.bag != null && l.bag.Scanned); } }

        public int Carries { get { return loads.Count; } }
        // Bob leaves the CTBs on the rollers for Delta while this is true.
        public bool ComesForCtbs { get { return Works && Time.time < wantsUntil; } }
        public CharacterController Body { get { return body; } }

        static bool BobHelps { get { return BobCrane.Instance != null && BobCrane.Instance.Works; } }

        // The best CTB that waits on the rollers and isn't the player's right now.
        static CtbBag OnTheRollers()
        {
            PackingBelt belt = PackingBelt.Instance;
            if (belt == null) return null;
            foreach (CtbBag b in CtbUpgrades.InOrder(belt.Waiting)) if (belt.StandsStill(b) && BobCrane.Instance.CanLift(b)) return b;
            return null;
        }

        bool CtbsWait()
        {
            if (!BobHelps || Time.time < ctbsNotBefore || LoadingStation.Instance == null || !LoadingStation.Instance.Ready) return false;
            CtbBag b = OnTheRollers();
            if (b == null || PlayerAway(b.transform.position) < 2.2f || RackFor(b) == null) return false;
            wantsUntil = Time.time + 1.5f;
            return true;
        }

        // ---------------------------------------------------------------- on its back

        // Is there room for this one, too? "z" is where it would lie.
        bool RoomFor(CtbBag b, out float z)
        {
            float middle = front - length * 0.5f, half = b.Kind.size.z * 0.5f, end = length * 0.5f - 0.02f;
            z = middle + end - half;
            if (loads.Count == 0) return true;
            z = middle - end + half;
            return loads.Count == 1 && loads[0].bag != null && loads[0].z - loads[0].bag.Kind.size.z * 0.5f > z + half + 0.01f;
        }

        // For Bob: can he put it on Delta's back now, and where is its middle then?
        public bool Takes(CtbBag b, out Vector3 at, out float turn)
        {
            float z = 0f;
            at = Vector3.zero;
            turn = bot != null ? bot.transform.eulerAngles.y : 0f;
            if (!waitsForBob || Off || b == null || b.IsOpen || !RoomFor(b, out z) || RackFor(b) == null) return false;
            at = OnTop(b, z);
            return true;
        }

        Vector3 OnTop(CtbBag b, float z) { return bot.transform.position + bot.transform.rotation * new Vector3(0f, high + Deck + b.Kind.size.y * 0.5f, z); }

        public void Gets(CtbBag b)
        {
            float z;
            if (b == null || !RoomFor(b, out z)) return;
            loads.Add(new OnBack { bag = b, z = z });
            driver.heavy = true;
        }

        // From the saved game.
        void TakeBack(CtbBag b)
        {
            float z;
            if (b == null || !RoomFor(b, out z)) return;
            new HeavyThing(b.Body).Take();
            Gets(b);
        }

        void LateUpdate()
        {
            for (int i = loads.Count - 1; i >= 0; i--)
            {
                OnBack l = loads[i];
                if (l.bag == null) { loads.RemoveAt(i); continue; }
                if (l.bag == sliding) continue;
                l.bag.transform.SetPositionAndRotation(OnTop(l.bag, l.z), bot.transform.rotation);
            }
        }

        CtbBag sliding;

        // ---------------------------------------------------------------- getting them

        // Under Bob, as close to the rollers as possible, but not where Echo gets the rack.
        IEnumerator FindPlaceForBob()
        {
            underBob = false;
            CtbBag b = OnTheRollers();
            if (b == null) yield break;
            yield return driver.Look();
            Vector3 from = b.transform.position;
            CargoRack bay = LoadingStation.Instance.BayRack;
            float best = float.PositiveInfinity;
            for (float dx = -6f; dx <= 6f; dx += 0.4f)
                for (float dz = -6f; dz <= 6f; dz += 0.4f)
                {
                    Pose2 p = new Pose2(from.x + dx, from.z + dz, 0f);
                    float score = new Vector2(dx, dz).magnitude + driver.At.Distance(p) * 0.05f;
                    if (score >= best || !BobCrane.CanReach(warehouse, p.At(0f))) continue;
                    if (driver.Map.Room(p.x, p.z) < driver.Alone.Reach + 0.12f) continue;
                    if (bay != null && Flat(bay.transform.position - p.At(0f)) < 3.6f) continue;
                    if (PackRobot.Instance != null && PackRobot.Instance.NeedsFree(p, new Vector3(wide, 1f, length))) continue;
                    best = score;
                    bobPlace = p;
                    underBob = true;
                }
            bobPlace.turn = Mathf.Round(driver.At.turn / 90f) * 90f;
            bobPlace.turn = warehouse.eulerAngles.y + Mathf.Round(Mathf.DeltaAngle(warehouse.eulerAngles.y, Toward(bobPlace, LoadingStation.Instance.Container.position)) / 90f) * 90f;       // it leaves in that direction
        }

        Pose2 bobPlace;
        bool underBob;

        IEnumerator GetCtbs()
        {
            driver.heavy = false;
            driver.stop = () => Off || giveUp || !Wanted();
            doing = "Getting CTBs";
            yield return FindPlaceForBob();
            if (!underBob) { ctbsNotBefore = Time.time + 20f; yield break; }
            yield return driver.GoTo(bobPlace);
            if (driver.Result == Trip.NoWay) ctbsNotBefore = Time.time + 20f;
            if (driver.Result != Trip.Arrived) yield break;
            doing = "Your turn, " + BobCrane.Name + "!";
            float since = Time.time;
            waitsForBob = true;
            while (!Off && !giveUp)
            {
                BobCrane bob = BobCrane.Instance;
                bool brings = bob != null && bob.BringsToDelta;
                wantsUntil = Time.time + 1.5f;
                if (brings) since = Time.time;
                else
                {
                    CtbBag next = BobHelps && loads.Count < 2 ? OnTheRollers() : null;
                    float z;
                    bool more = next != null && RoomFor(next, out z) && RackFor(next) != null;
                    if (!more && Time.time - since > (loads.Count == 0 ? 3f : loads.Count == 1 ? ForOneMore : 0f)) break;
                    if (more && Time.time - since > 30f) break;                         // he has something else to do
                }
                yield return null;
            }
            waitsForBob = false;
            wantsUntil = 0f;
            if (loads.Count == 0) ctbsNotBefore = Time.time + 15f;
        }

        // Is it still worth the way?
        bool Wanted() { wantsUntil = Time.time + 1.5f; return BobHelps && OnTheRollers() != null; }

        // ---------------------------------------------------------------- the racks at the ramp

        public static bool AtRamp(CargoRack r)
        {
            LoadingStation l = LoadingStation.Instance;
            return r != null && (r.Spot == 0 || r.Spot == 1) && r.At <= 0f && !r.Carried && !r.Parked && !l.RollsIn(r) && r != LoadingStation.Pushed && r.transform.localScale.y > 0.99f;
        }

        // One that has something on it already goes first. A new one only when the other spot stays free: Echo and the player need that.
        public static CargoRack RackFor(CtbBag b)
        {
            LoadingStation l = LoadingStation.Instance;
            CargoRack best = null;
            foreach (CargoRack r in l.Racks)
            {
                if (!AtRamp(r) || (best != null && best.Count >= r.Count) || (r.Count == 0 && !l.SpotFree(1 - r.Spot))) continue;
                int shelf;
                if (ShelfFor(r, b, out shelf)) best = r;
            }
            return best;
        }

        public static bool ShelfFor(CargoRack r, CtbBag b, out int shelf)
        {
            for (shelf = 0; shelf < r.Cells; shelf++)
            {
                List<Boxed> places;
                bool fold;
                if (r.Check(b.Body, shelf, out places, out fold) == Fit.Yes && !fold) return true;
            }
            return false;
        }

        // In front of the rack, with its front to it.
        Pose2 Before(CargoRack r, float aside, float farther)
        {
            Transform t = r.transform;
            return Pose2.Of(t.TransformPoint(new Vector3(aside, 0f, CargoRack.Depth * 0.5f + 0.2f + front + farther)), -t.forward);
        }

        IEnumerator BringCtbs()
        {
            driver.heavy = true;
            driver.speed = SpeedAlone;                          // and CtbPace makes it slower
            driver.stop = () => Off || loads.Count == 0;
            CtbBag first = loads[loads.Count - 1].bag;
            CargoRack rack = first != null ? RackFor(first) : null;
            if (rack == null) { doing = "No room on the racks"; yield return Stand(2f); yield break; }
            doing = loads.Count > 1 ? "Two CTBs for the Moon" : "A CTB for the Moon";
            yield return driver.Look();
            bool there = false;
            foreach (float farther in new[] { 0f, 0.3f, 0.6f })
            {
                foreach (float aside in new[] { 0f, 0.3f, -0.3f, 0.55f, -0.55f })
                {
                    Pose2 p = Before(rack, aside, farther);
                    if (!driver.Alone.Fits(driver.Map, p)) continue;
                    yield return driver.GoTo(p, false);
                    if (driver.Result == Trip.Stopped || rack == null) yield break;
                    there = driver.Result == Trip.Arrived;
                    if (there) break;
                    yield return driver.Look();
                }
                if (there) break;
            }
            if (!there) { doing = "I can't get through"; yield return Pause(3f); yield break; }
            doing = "There you go!";
            int brought = 0;
            while (loads.Count > 0 && !Off)
            {
                OnBack l = loads.Find(x => x.bag != null && x.z >= loads[0].z) ?? loads[0];
                int shelf = 0;
                if (l.bag == null) { loads.Remove(l); continue; }
                if (!AtRamp(rack) || !ShelfFor(rack, l.bag, out shelf)) break;          // the next rack, then
                while (PlayerAway(rack.transform.position) < 1.1f && !Off) { doing = "After you!"; yield return null; }
                yield return Slide(l, rack, shelf);
                if (!loads.Contains(l)) brought++;
                else break;
            }
            sliding = null;
            driver.heavy = loads.Count > 0;
            if (brought > 0) AIHelper.Report(Name + " brought " + (brought > 1 ? "two CTBs" : "a CTB") + " to the racks at the cargo container");
            yield return BackOff(0.7f);
            RollFilled();
        }

        // Up to its shelf and then in.
        IEnumerator Slide(OnBack l, CargoRack rack, int shelf)
        {
            sliding = l.bag;
            Vector3 from = l.bag.transform.position, half = l.bag.Kind.size * 0.5f;
            Quaternion turn = l.bag.transform.rotation, straight = rack.transform.rotation;
            Vector3 cell = new Vector3(rack.Kind.cells[shelf].Middle.x, rack.Kind.cells[shelf].min.y + half.y + 0.02f, CargoRack.Depth * 0.5f + 0.1f);
            rack.Open(shelf, SlideTime + 1.5f);
            for (float t = 0f; t < 1f; )
            {
                if (l.bag == null || rack == null || Off || !AtRamp(rack)) { sliding = null; yield break; }
                if (!RobotDriver.Halted) t += Time.deltaTime * Power.Pace(true) * Power.Boost / SlideTime;
                Vector3 to = rack.transform.TransformPoint(cell), over = from;
                over.y = Mathf.Max(from.y, to.y) + 0.02f;                               // over the one in front of it
                l.bag.transform.SetPositionAndRotation(t < 0.45f ? Vector3.Lerp(from, over, Mathf.SmoothStep(0f, 1f, t / 0.45f)) : Vector3.Lerp(over, to, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f)), Quaternion.Slerp(turn, straight, t));
                yield return null;
            }
            loads.Remove(l);
            sliding = null;
            new HeavyThing(l.bag.Body).Leave();
            if (!rack.Put(l.bag.Body, shelf)) yield break;                              // then it stands in front of it, and the player or Bob gets it
            if (!filled.Contains(rack)) filled.Add(rack);
        }

        // A rack that Delta filled goes into the container by itself, once Echo has learned from the player how that is done.
        void RollFilled()
        {
            filled.RemoveAll(r => r == null || !AtRamp(r) || r.Count == 0);
            if (filled.Count == 0 || RackRobot.Instance == null || !RackRobot.Instance.Works) return;
            LoadingStation l = LoadingStation.Instance;
            foreach (CargoRack r in filled)
            {
                float quiet = Time.time - r.ChangedAt;
                if (quiet < 4f || PlayerAway(r.transform.position) < 3.5f || l.TooMuch(r) || l.RoomInside <= 0) continue;
                if (r.Load < FullEnough * CargoRack.Limit && r.Used < FullEnough * CargoRack.Units && (quiet < RollAfter || OnTheRollers() != null || loads.Count > 0)) continue;
                if (driver.At.Distance(Pose2.Of(r.transform)) < 2.6f) continue;
                r.Strap(true);
                l.RollIn(r);
                filled.Remove(r);
                return;
            }
        }

        void GoOnFilling(int spots)
        {
            filled.Clear();
            if (LoadingStation.Instance == null) return;
            foreach (CargoRack r in LoadingStation.Instance.Racks) if (AtRamp(r) && (spots & (r.Spot + 1)) != 0) filled.Add(r);
        }
    }
}
