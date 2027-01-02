using System.Collections;
using System.Collections.Generic;
using LLASO.Loading;
using LLASO.Packing;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Robots
{
    // Echo brings packed CTBs from the green rollers to the racks at the ramp like Delta (CartRobot.Ctbs), but up to four at once: two next to
    // each other and two behind them. Bob puts them there. It goes when Delta is busy, or when there are more than Delta takes.
    public partial class RackRobot : ICtbCarrier
    {
        // ---- the numbers to play with ----
        const int CtbsAtOnce = 4;
        const float ForOneMore = 9f;                            // seconds that it waits for another one
        const float CtbSlide = 1.5f;                            // seconds for one from its back into the rack. Delta: 1.1
        const float CtbRow = 0.45f, CtbDeck = 0.015f, Overhang = 0.03f;

        class Bag { public CtbBag bag; public Vector2 at; }     // right and ahead of its middle
        readonly List<Bag> bags = new List<Bag>();
        CtbBag slides;
        bool waitsForBob;
        float ctbsNotBefore, comesUntil;

        IEnumerable<CtbBag> OnItsBack { get { foreach (Bag b in bags) yield return b.bag; } }
        bool HasInspected { get { return bags.Exists(b => b.bag != null && b.bag.Scanned); } }
        public int Ctbs { get { return bags.Count; } }
        public int CtbsBrought { get; private set; }            // since the game started
        public string Called { get { return Name; } }
        public CharacterController Body { get { return body; } }
        public bool ComesForCtbs { get { return Helps && Time.time < comesUntil; } }

        // Does it stand in front of that rack? Then the rack can't roll away.
        public bool Blocks(CargoRack r) { return bags.Count > 0 && Flat(bot.transform.position - r.transform.position) < 3.2f; }

        bool CtbsWait()
        {
            if (Time.time < ctbsNotBefore) return false;
            List<CtbBag> all = CtbRide.Waiting();
            if (all.Count == 0 || CartRobot.Instance.GetsCtbs(all.Count) || PlayerAway(all[0].transform.position) < 2.2f) return false;
            comesUntil = Time.time + 1.5f;
            return true;
        }

        // ---------------------------------------------------------------- on its back

        bool RoomFor(CtbBag b, out Vector2 at)
        {
            Vector3 s = b.Kind.size;
            float middle = size.center.x, aside = s.x * 0.5f + 0.005f;
            at = Vector2.zero;
            if (bags.Count >= CtbsAtOnce) return false;
            foreach (float z in new[] { -CtbRow, CtbRow })
                foreach (float x in new[] { -aside, aside, 0f })
                {
                    at = new Vector2(middle + x, size.center.z + z);
                    if (Mathf.Abs(x) + s.x * 0.5f > size.extents.x + Overhang || Mathf.Abs(z) + s.z * 0.5f > size.extents.z + Overhang) continue;
                    bool free = true;
                    foreach (Bag o in bags)
                        if (o.bag != null && Mathf.Abs(o.at.x - at.x) < (o.bag.Kind.size.x + s.x) * 0.5f + 0.005f && Mathf.Abs(o.at.y - at.y) < (o.bag.Kind.size.z + s.z) * 0.5f + 0.01f) free = false;
                    if (free) return true;
                }
            return false;
        }

        Vector3 OnTop(CtbBag b, Vector2 at) { return bot.transform.position + bot.transform.rotation * new Vector3(at.x, Deck + CtbDeck + b.Kind.size.y * 0.5f, at.y); }

        // For Bob: can he put it on Echo's back now, and where is its middle then?
        public bool Takes(CtbBag b, out Vector3 at, out float turn)
        {
            Vector2 spot = Vector2.zero;
            at = Vector3.zero;
            turn = bot.transform.eulerAngles.y;
            if (!waitsForBob || Off || b == null || b.IsOpen || !RoomFor(b, out spot) || CartRobot.RackFor(b) == null) return false;
            at = OnTop(b, spot);
            return true;
        }

        public void Gets(CtbBag b)
        {
            Vector2 spot;
            if (b != null && RoomFor(b, out spot)) bags.Add(new Bag { bag = b, at = spot });
        }

        void TakeCtbBack(CtbBag b)
        {
            Vector2 spot;
            if (b == null || !RoomFor(b, out spot)) return;
            new HeavyThing(b.Body).Take();
            Gets(b);
        }

        void RideCtbs()
        {
            bags.RemoveAll(b => b.bag == null);
            foreach (Bag b in bags) if (b.bag != slides) b.bag.transform.SetPositionAndRotation(OnTop(b.bag, b.at), bot.transform.rotation);
        }

        void ForgetCtbs()
        {
            bags.Clear();
            slides = null;
            waitsForBob = false;
            ctbsNotBefore = comesUntil = 0f;
        }

        // ---------------------------------------------------------------- getting them

        bool StillWait() { comesUntil = Time.time + 1.5f; return CtbRide.BobHelps && CtbRide.OnTheRollers() != null; }

        IEnumerator GetCtbs()
        {
            doing = "Getting CTBs";
            comesUntil = Time.time + 30f;
            yield return Prepare();
            Alone();
            Pose2 place = new Pose2();
            bool found = false;
            low.stop = () => Off || !StillWait();
            yield return CtbRide.FindPlace(low, warehouse, new Vector3(size.size.x, 1f, size.size.z), p => { place = p; found = true; });
            if (found)
            {
                yield return low.GoTo(place);
                if (low.Result == Trip.NoWay) found = false;
                else if (low.Result != Trip.Arrived) { comesUntil = 0f; yield break; }
            }
            if (!found) { ctbsNotBefore = Time.time + 20f; comesUntil = 0f; yield break; }
            doing = "Your turn, " + BobCrane.Name + "!";
            float since = Time.time;
            waitsForBob = true;
            while (!Off)
            {
                BobCrane bob = BobCrane.Instance;
                comesUntil = Time.time + 1.5f;
                if (bob != null && bob.BringsTo(this)) since = Time.time;
                else
                {
                    if (Power.HasErrand) break;                 // somebody calls it, or its battery is low. Only what it has already
                    bool more = false;
                    Vector2 spot;
                    if (bags.Count < CtbsAtOnce) foreach (CtbBag b in CtbRide.Waiting()) more |= RoomFor(b, out spot);
                    if (!more && Time.time - since > (bags.Count == 0 ? 3f : bags.Count < CtbsAtOnce && PackingBelt.Instance != null && PackingBelt.Instance.MoreToCheck ? ForOneMore : 1f)) break;
                    if (more && Time.time - since > 30f) break;                         // he has something else to do
                }
                yield return null;
            }
            waitsForBob = false;
            comesUntil = 0f;
            body.stepOffset = 0.05f;
            if (bags.Count == 0) ctbsNotBefore = Time.time + 15f;
        }

        // ---------------------------------------------------------------- to the racks at the ramp

        IEnumerator BringCtbs()
        {
            yield return Prepare();
            WithLoad(SpeedAlone);                               // and their weight makes it slower (Update)
            CargoRack rack = null;
            foreach (Bag b in bags) if (rack == null && b.bag != null) rack = CartRobot.RackFor(b.bag);
            if (rack == null) { doing = "No room on the racks"; foreach (CargoRack r in racks.Racks) if (r != null && Blocks(r)) { yield return BackOff(1.2f); break; } CartRobot.Instance.RollFilled(true); yield return Pause(2f); yield break; }
            doing = bags.Count > 1 ? bags.Count + " CTBs for the Moon" : "A CTB for the Moon";
            bool there = false;
            foreach (float farther in new[] { 0f, 0.3f, 0.6f })
            {
                foreach (float aside in new[] { 0f, 0.3f, -0.3f, 0.55f, -0.55f })
                {
                    yield return high.Look();
                    if (rack == null) yield break;
                    Transform t = rack.transform;
                    Pose2 p = Pose2.Of(t.TransformPoint(new Vector3(aside, 0f, CargoRack.Depth * 0.5f + 0.25f + size.max.z + farther)), -t.forward);
                    if (!high.Alone.Fits(high.Map, p)) continue;
                    yield return high.GoTo(p, false);
                    if (high.Result == Trip.Stopped || rack == null) yield break;
                    there = high.Result == Trip.Arrived;
                    if (there) break;
                }
                if (there) break;
            }
            if (!there) { doing = "I can't get through"; yield return BackOff(1.2f); yield return Pause(3f); if (WalledIn()) yield return ComesOut(); yield break; }
            doing = "There you go!";
            int brought = 0;
            while (!Off && CartRobot.AtRamp(rack))
            {
                Bag next = null;
                int shelf = 0;
                foreach (Bag b in new List<Bag>(bags))          // the ones in front first
                    if (b.bag != null && (next == null || b.at.y > next.at.y) && CartRobot.ShelfFor(rack, b.bag, out shelf)) next = b;
                if (next == null || !CartRobot.ShelfFor(rack, next.bag, out shelf)) break;      // the next rack, then
                while (!Off && rack != null && PlayerAway(rack.transform.position) < 1.1f) { doing = "After you!"; yield return null; }
                if (Off || rack == null) break;
                doing = "There you go!";
                float over = 0f;                                // over those that lie in front of it
                foreach (Bag b in bags) if (b != next && b.bag != null && b.at.y > next.at.y) over = Mathf.Max(over, b.bag.transform.position.y + b.bag.Kind.size.y * 0.5f + 0.02f);
                bool done = false;
                slides = next.bag;
                yield return CtbRide.Slide(next.bag, rack, shelf, CtbSlide, over, () => Off, Step, () => done = true);
                slides = null;
                if (!done) break;
                bags.Remove(next);
                new HeavyThing(next.bag.Body).Leave();
                if (rack.Put(next.bag.Body, shelf)) CartRobot.Instance.Filled(rack);
                else { TakeCtbBack(next.bag); break; }          // somebody else was faster: it goes on another rack
                brought++;
            }
            CtbsBrought += brought;
            if (brought > 0) AIHelper.Report(Name + " brought " + (brought > 1 ? brought + " CTBs" : "a CTB") + " to the racks at the cargo container");
            if (Off) yield break;
            yield return BackOff(1.6f);                         // far enough for the rack to roll (Blocks)
            body.stepOffset = 0.05f;
            CartRobot.Instance.RollFilled(bags.Count > 0);
        }

        // Straight back, as far as there is room.
        IEnumerator BackOff(float metres)
        {
            yield return high.Look();
            Pose2 p = high.At;
            float free = 0f;
            while (free < metres && high.Alone.Fits(high.Map, p.Moved(0f, -free - 0.1f))) free += 0.1f;
            if (free > 0f) yield return high.Straight(-free, 0.8f);
        }
    }
}
