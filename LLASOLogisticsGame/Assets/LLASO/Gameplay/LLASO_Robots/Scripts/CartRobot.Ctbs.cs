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
    // Echo does the same with four at once (RackRobot.Ctbs). What both need is in CtbRide.
    public partial class CartRobot : ICtbCarrier
    {
        // ---- the numbers to play with ----
        const float ForOneMore = 9f;                            // seconds that it waits for a second one
        const float RollAfter = 40f;                            // seconds without anything new: then a rack that it filled rolls in
        const float FullEnough = 0.8f;                          // of what a rack can carry: then it rolls in right away
        const float SlideTime = 1.1f, Deck = 0.015f;
        const float FarEnough = 2.6f;                           // metres from the middle of a rack: then that can roll away
        const float NotMine = 45f;                              // seconds since somebody else put something on a rack, before it may roll in

        class OnBack { public CtbBag bag; public float z; }     // how far ahead of its middle it lies
        readonly List<OnBack> loads = new List<OnBack>();
        readonly List<CargoRack> filled = new List<CargoRack>();                    // racks at the ramp with something from Delta
        bool waitsForBob;                                       // it stands under him now
        float ctbsNotBefore, wantsUntil;

        IEnumerable<CtbBag> OnItsBack { get { foreach (OnBack l in loads) yield return l.bag; } }
        float CtbPace { get { return loads.Count > 0 ? CtbUpgrades.Pace(OnItsBack, CtbUpgrades.DeltaHalf) : 1f; } }
        bool HasInspected { get { return loads.Exists(l => l.bag != null && l.bag.Scanned); } }

        public string Called { get { return Name; } }
        public int Carries { get { return loads.Count; } }
        // Bob leaves the CTBs on the rollers for Delta while this is true.
        public bool ComesForCtbs { get { return Works && Time.time < wantsUntil; } }
        public CharacterController Body { get { return body; } }

        bool CtbsWait()
        {
            if (!CtbRide.BobHelps || Time.time < ctbsNotBefore || LoadingStation.Instance == null || !LoadingStation.Instance.Ready) return false;
            if (RackRobot.Instance != null && RackRobot.Instance.ComesForCtbs) return false;           // Echo gets them
            CtbBag b = CtbRide.OnTheRollers();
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

        IEnumerator GetCtbs()
        {
            driver.heavy = false;
            driver.stop = () => Off || giveUp || !Wanted();
            doing = "Getting CTBs";
            Pose2 place = new Pose2();
            bool found = false;
            yield return CtbRide.FindPlace(driver, warehouse, new Vector3(wide, 1f, length), p => { place = p; found = true; });
            if (!found) { ctbsNotBefore = Time.time + 20f; yield break; }
            yield return driver.GoTo(place);
            if (driver.Result == Trip.NoWay) ctbsNotBefore = Time.time + 20f;
            if (driver.Result != Trip.Arrived) yield break;
            doing = "Your turn, " + BobCrane.Name + "!";
            float since = Time.time;
            waitsForBob = true;
            while (!Off && !giveUp)
            {
                BobCrane bob = BobCrane.Instance;
                bool brings = bob != null && bob.BringsTo(this);
                wantsUntil = Time.time + 1.5f;
                if (brings) since = Time.time;
                else
                {
                    CtbBag next = CtbRide.BobHelps && loads.Count < 2 ? CtbRide.OnTheRollers() : null;
                    float z;
                    bool more = next != null && RoomFor(next, out z) && RackFor(next) != null;
                    if (!more && Time.time - since > (loads.Count == 0 ? 3f : loads.Count == 1 && PackingBelt.Instance != null && PackingBelt.Instance.MoreToCheck ? ForOneMore : 1f)) break;
                    if (more && Time.time - since > 30f) break;                         // he has something else to do
                }
                yield return null;
            }
            waitsForBob = false;
            wantsUntil = 0f;
            if (loads.Count == 0) ctbsNotBefore = Time.time + 15f;
        }

        // Is it still worth the way?
        bool Wanted() { wantsUntil = Time.time + 1.5f; return CtbRide.BobHelps && CtbRide.OnTheRollers() != null; }

        // ---------------------------------------------------------------- the racks at the ramp

        const float WalledInAfter = 75f;                        // seconds without any way
        float stuckFrom, stuckLast = -100f;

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
            CargoRack rack = null;
            foreach (OnBack b in loads) if (rack == null && b.bag != null) rack = RackFor(b.bag);
            if (rack == null)
            {
                doing = "No room on the racks";
                yield return AwayFromTheRamp();                 // the racks can't roll while it stands in front of them, and Echo can't bring one
                RollFilled(true);
                yield return Stand(2f);
                yield break;
            }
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
            if (!there)
            {
                doing = "I can't get through";
                yield return AwayFromTheRamp();
                yield return Stand(3f);
                if (Time.time - stuckLast > 45f || Time.time < stuckLast) stuckFrom = Time.time;       // it did get through in between
                stuckLast = Time.time;
                if (Time.time - stuckFrom > WalledInAfter && !Off)              // something stands around it: it starts again from the hangar, with its load
                {
                    Power.PutNear(Power.Station, Power.Ground);
                    driver.Reset();
                    stuckLast = -100f;
                    station.Tell(Name + " was walled in. It starts again from the hangar.", 4f);
                }
                yield break;
            }
            doing = "There you go!";
            int brought = 0;
            while (loads.Count > 0 && !Off)
            {
                loads.RemoveAll(x => x.bag == null);
                if (!AtRamp(rack)) break;
                OnBack l = null;
                int shelf = 0;
                foreach (OnBack x in loads)                     // the one in front first. When it doesn't fit, the one behind it
                    if ((l == null || x.z > l.z) && ShelfFor(rack, x.bag, out shelf)) l = x;
                if (l == null || !ShelfFor(rack, l.bag, out shelf)) break;              // the next rack, then
                while (PlayerAway(rack.transform.position) < 1.1f && !Off) { doing = "After you!"; yield return null; }
                yield return Slide(l, rack, shelf);
                if (!loads.Contains(l)) brought++;
                else break;
            }
            sliding = null;
            driver.heavy = loads.Count > 0;
            if (brought > 0) AIHelper.Report(Name + " brought " + (brought > 1 ? "two CTBs" : "a CTB") + " to the racks at the cargo container");
            yield return BackOff(loads.Count > 0 ? 1.6f : 0.7f);
            RollFilled(loads.Count > 0);
        }

        // Back, when it stands right in front of a rack at the ramp.
        IEnumerator AwayFromTheRamp()
        {
            LoadingStation l = LoadingStation.Instance;
            for (int i = 0; i < 2; i++)
                if (driver.At.Distance(Pose2.Of(l.SpotAt(i), Vector3.forward)) < FarEnough) { yield return BackOff(1.6f); break; }
            driver.stop = () => Off || loads.Count == 0;
        }

        // Up to its shelf and then in.
        IEnumerator Slide(OnBack l, CargoRack rack, int shelf)
        {
            bool there = false;
            sliding = l.bag;
            float over = 0f;                                    // over the one that lies in front of it
            foreach (OnBack b in loads) if (b != l && b.bag != null && b.z > l.z) over = Mathf.Max(over, b.bag.transform.position.y + b.bag.Kind.size.y * 0.5f + 0.02f);
            yield return CtbRide.Slide(l.bag, rack, shelf, SlideTime, over, () => Off, () => RobotDriver.Halted ? 0f : Time.deltaTime * Power.Pace(true) * Power.Boost, () => there = true);
            sliding = null;
            if (!there) yield break;
            loads.Remove(l);
            new HeavyThing(l.bag.Body).Leave();
            if (rack.Put(l.bag.Body, shelf)) Filled(rack);
            else TakeBack(l.bag);                               // somebody else was faster: it goes on another rack
        }

        // For Echo too.
        public void Filled(CargoRack rack) { if (!filled.Contains(rack)) filled.Add(rack); }

        // A rack that Delta filled goes into the container by itself, once Echo has learned from the player how that is done.
        // "full": what a robot has on its back doesn't fit on any rack any more.
        public void RollFilled(bool full = false)
        {
            filled.RemoveAll(r => r == null || !AtRamp(r) || r.Count == 0);
            if (RackRobot.Instance == null || !RackRobot.Instance.Works) return;
            LoadingStation l = LoadingStation.Instance;
            var some = new List<CargoRack>(filled);
            if (full) foreach (CargoRack r in l.Racks) if (AtRamp(r) && r.Count > 0 && !some.Contains(r) && Time.time - r.ChangedAt > NotMine) some.Add(r);      // the player's, when it stops everybody
            foreach (CargoRack r in some)
            {
                float quiet = Time.time - r.ChangedAt;
                if (quiet < 4f || PlayerAway(r.transform.position) < 3.5f || l.TooMuch(r) || l.RoomInside <= 0 || l.StaysOut(r)) continue;
                if (r.Load < FullEnough * CargoRack.Limit && r.Used < FullEnough * CargoRack.Units && !full && (quiet < RollAfter || l.TooEmpty(r) || CtbRide.OnTheRollers() != null || loads.Count > 0 || (RackRobot.Instance != null && RackRobot.Instance.Ctbs > 0))) continue;
                if (driver.At.Distance(Pose2.Of(r.transform)) < FarEnough || (RackRobot.Instance != null && RackRobot.Instance.Blocks(r))) continue;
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
