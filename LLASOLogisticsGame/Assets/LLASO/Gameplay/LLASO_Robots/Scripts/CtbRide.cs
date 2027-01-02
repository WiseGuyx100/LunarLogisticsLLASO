using System;
using System.Collections;
using System.Collections.Generic;
using LLASO.Loading;
using LLASO.Packing;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Robots
{
    // A robot that Bob can put CTBs on: Delta and Echo.
    public interface ICtbCarrier
    {
        string Called { get; }
        CharacterController Body { get; }
        bool ComesForCtbs { get; }                              // it is on its way to the rollers, or waits there
        bool Takes(CtbBag b, out Vector3 at, out float turn);   // can Bob put it on its back now, and where is its middle then?
        void Gets(CtbBag b);
    }

    // What Delta and Echo share when they bring the packed CTBs from the green rollers to the racks at the ramp.
    // Only one of them goes to the rollers at a time.
    public static class CtbRide
    {
        public static IEnumerable<ICtbCarrier> Carriers
        {
            get
            {
                if (CartRobot.Instance != null) yield return CartRobot.Instance;
                if (RackRobot.Instance != null) yield return RackRobot.Instance;
            }
        }

        // Bob, Charlie and Bravo leave the CTBs on the rollers for them while this is true.
        public static bool SomebodyComes { get { foreach (ICtbCarrier c in Carriers) if (c.ComesForCtbs) return true; return false; } }

        public static bool BobHelps { get { return BobCrane.Instance != null && BobCrane.Instance.Works; } }

        // The CTBs on the rollers that Bob can lift and that fit on a rack, the best one first.
        public static List<CtbBag> Waiting()
        {
            var all = new List<CtbBag>();
            PackingBelt belt = PackingBelt.Instance;
            if (belt == null || !BobHelps || LoadingStation.Instance == null || !LoadingStation.Instance.Ready) return all;
            foreach (CtbBag b in CtbUpgrades.InOrder(belt.Waiting)) if (belt.StandsStill(b) && BobCrane.Instance.CanLift(b) && CartRobot.RackFor(b) != null) all.Add(b);
            return all;
        }

        public static CtbBag OnTheRollers()
        {
            PackingBelt belt = PackingBelt.Instance;
            if (belt == null || BobCrane.Instance == null) return null;
            foreach (CtbBag b in CtbUpgrades.InOrder(belt.Waiting)) if (belt.StandsStill(b) && BobCrane.Instance.CanLift(b)) return b;
            return null;
        }

        // Under Bob, as close to the rollers as possible, but not where Echo gets the rack. It calls "found" when there is one.
        public static IEnumerator FindPlace(RobotDriver driver, Transform warehouse, Vector3 size, Action<Pose2> found)
        {
            CtbBag b = OnTheRollers();
            if (b == null) yield break;
            yield return driver.Look();
            bool any = false;
            if (b == null) yield break;
            Vector3 from = b.transform.position;
            CargoRack bay = LoadingStation.Instance.BayRack;
            float best = float.PositiveInfinity;
            Pose2 place = new Pose2();
            for (float dx = -6f; dx <= 6f; dx += 0.4f)
                for (float dz = -6f; dz <= 6f; dz += 0.4f)
                {
                    Pose2 p = new Pose2(from.x + dx, from.z + dz, 0f);
                    float score = new Vector2(dx, dz).magnitude + driver.At.Distance(p) * 0.05f;
                    if (score >= best || !BobCrane.CanReach(warehouse, p.At(0f))) continue;
                    if (driver.Map.Room(p.x, p.z) < driver.Alone.Reach + 0.12f) continue;
                    if (bay != null && Flat(bay.transform.position - p.At(0f)) < 3.6f) continue;
                    if (PackRobot.Instance != null && PackRobot.Instance.NeedsFree(p, size)) continue;
                    best = score;
                    place = p;
                    any = true;
                }
            if (!any) yield break;
            // it leaves in that direction
            Vector3 to = LoadingStation.Instance.Container.position;
            float turn = Mathf.Atan2(to.x - place.x, to.z - place.z) * Mathf.Rad2Deg, straight = warehouse.eulerAngles.y;
            place.turn = straight + Mathf.Round(Mathf.DeltaAngle(straight, turn) / 90f) * 90f;
            found(place);
        }

        // From a robot's back up to its shelf and then in. "over" is how high it has to go at least. It calls "done" when it is there.
        public static IEnumerator Slide(CtbBag b, CargoRack rack, int shelf, float takes, float over, Func<bool> off, Func<float> step, Action done)
        {
            Vector3 from = b.transform.position, half = b.Kind.size * 0.5f;
            Quaternion turn = b.transform.rotation, straight = rack.transform.rotation;
            Vector3 cell = new Vector3(rack.Kind.cells[shelf].Middle.x, rack.Kind.cells[shelf].min.y + half.y + 0.02f, CargoRack.Depth * 0.5f + 0.1f);
            rack.Open(shelf, takes + 1.5f);
            for (float t = 0f; t < 1f; )
            {
                if (b == null || rack == null || off() || !CartRobot.AtRamp(rack)) yield break;
                t += step() / takes;
                Vector3 to = rack.transform.TransformPoint(cell), up = from;
                up.y = Mathf.Max(Mathf.Max(from.y, to.y) + 0.02f, over + half.y);       // over the one in front of it
                b.transform.SetPositionAndRotation(t < 0.45f ? Vector3.Lerp(from, up, Mathf.SmoothStep(0f, 1f, t / 0.45f)) : Vector3.Lerp(up, to, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f)), Quaternion.Slerp(turn, straight, t));
                yield return null;
            }
            done();
        }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }
    }
}
