using System;
using System.Collections;
using LLASO.Loading;
using LLASO.Packing;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Robots
{
    // Golf carries single boxes: from a rack outside to one in the container when there is no place for another rack, and from the heavy side
    // to the light side when everything is in. LoadingStation.Boxes picks the box and its place.
    public partial class GolfRobot
    {
        const float Aisle = 0.2f, Farthest = 4.3f;              // where it drives along the racks. Its hand is too wide for between the two at the far end
        const float Handing = 0.8f;                             // seconds until a box from outside hangs in its hand

        int carried;
        public int BoxesCarried { get { return carried; } }     // since the game started

        // Its arm reaches out of the door.
        static GolfPose AtTheDoor { get { return new GolfPose { z = 0f, x = FrontX, turn = 90f, reach = 0.45f, high = 1.4f, hand = 90f, lift = 0.1f }; } }

        // In the aisle, with its hand next to a place in the container.
        static GolfPose Beside(Vector3 at)
        {
            int side = at.z >= 0f ? 1 : -1;
            float z = Mathf.Clamp(Mathf.Abs(at.z) - 0.3f, 0f, Farthest);
            return new GolfPose { z = side * z, x = Aisle, turn = side > 0 ? 0f : 180f, reach = 0.3f, high = 1.4f, hand = 90f, lift = 0.1f };
        }

        bool InTheAisle { get { return Mathf.Abs(rig.Now.x - Aisle) < 0.02f && Mathf.Abs(rig.Now.z) > 0.2f; } }

        // To the middle of the container, or along the aisle.
        IEnumerator Walk(GolfPose to, Func<bool> stop)
        {
            GolfPose p = rig.Now;
            bool across = Mathf.Abs(p.z - to.z) > 0.01f && Mathf.Abs(p.x - to.x) > 0.02f;
            if (across && Mathf.Abs(to.z) < 0.3f) { p.z = Where * 0.9f; yield return To(p, stop); }
            if (across && Mathf.Abs(rig.Now.z) < 0.3f) { p = to; p.z = rig.Now.z; yield return To(p, stop); }        // it turns where there is room
            if (stop == null || !stop()) yield return To(to, stop);
        }

        IEnumerator Carry(Rigidbody body, CargoRack from, CargoRack to, int shelf)
        {
            bool inside = from.Parked;
            string name = body.GetComponent<CtbBag>() != null ? "CTB" : "box";
            Func<bool> off = () => body == null || from == null || to == null || !Works || station.ComesTo != null || !from.Holds(body);
            doing = inside && !to.Parked ? "Making room" : inside ? "Balancing the load" : "One more for the Moon";
            GolfPose get = inside ? Beside(station.In(from)) : AtTheDoor;
            if (InTheAisle || Mathf.Abs(rig.Now.z) < 0.2f) yield return Walk(get, off); else yield return Go(get, off);
            if (off() || !station.GolfCarries(body, from, to, shelf)) yield break;

            // It slides off the rack, and up the ramp to the hand.
            Transform box = body.transform, grid = station.Container;
            HeavyThing size = new HeavyThing(body);             // not its collider: that one is off on a rack, and then Unity says it has no size
            Bounds b = new Bounds(size.Middle, 2f * size.Extents(box.rotation));
            Vector3 top = box.position - new Vector3(b.center.x, b.max.y + 0.01f, b.center.z), start = box.position;      // from the middle of its top to its pivot
            Vector3 front = grid.TransformPoint(station.InFrontOf(from, b.center)) + box.position - b.center, ramp = grid.TransformPoint(new Vector3(2.2f, 1.25f, 0f)) + top;
            closeTo = 1f;
            for (float t = 0f; t < 1f && Has(to, body); )
            {
                yield return null;
                if (RobotDriver.Halted || !Has(to, body)) continue;
                t = Mathf.Min(1f, t + Time.deltaTime * Boost / Handing);
                Vector3 hand = UnderHand + top;
                float s = Mathf.SmoothStep(0f, 1f, t);
                box.position = s < 0.3f ? Vector3.Lerp(start, front, s / 0.3f) : inside ? Vector3.Lerp(front, hand, (s - 0.3f) / 0.7f) :
                               s < 0.7f ? Vector3.Lerp(front, ramp, (s - 0.3f) / 0.4f) : Vector3.Lerp(ramp, hand, (s - 0.7f) / 0.3f);
            }

            inHand = body;
            goesTo = to;
            underHand = top;
            bool outside = !to.Parked;                          // it makes room for a bigger one
            yield return Walk(outside ? AtTheDoor : Beside(station.In(to)), () => !Has(to, body));
            inHand = null;
            if (outside)
            {
                start = box.position;
                front = grid.TransformPoint(station.InFrontOf(to, to.transform.TransformPoint(new Vector3(0f, 1.1f, 0f)))) + top - Vector3.up * 0.3f;
                for (float t = 0f; t < 1f && Has(to, body); )
                {
                    yield return null;
                    if (RobotDriver.Halted || !Has(to, body)) continue;
                    t = Mathf.Min(1f, t + Time.deltaTime * Boost / Handing);
                    float s = Mathf.SmoothStep(0f, 1f, t);
                    box.position = s < 0.5f ? Vector3.Lerp(start, ramp, s / 0.5f) : Vector3.Lerp(ramp, front, (s - 0.5f) / 0.5f);
                }
            }
            closeTo = 0f;
            if (Has(to, body))
            {
                to.Release(body);                               // the rack pulls it in
                carried++;
                if (outside) AIHelper.Report(Name + " made room in the container for a big CTB");
                else if (inside) AIHelper.Report(Name + " carried a " + name + " to the lighter side of the container");
                else AIHelper.Report(Name + " put a " + name + " from a rack outside into a rack in the container");
            }
            yield return Pause(0.25f);
        }

        Rigidbody inHand;
        CargoRack goesTo;
        Vector3 underHand;

        // After the arm moved.
        void HoldBox() { if (inHand != null && Has(goesTo, inHand)) inHand.transform.position = UnderHand + underHand; }

        Vector3 UnderHand { get { return station.Container.TransformPoint(GolfRig.TipOf(rig.Now)); } }
        static bool Has(CargoRack rack, Rigidbody body) { return rack != null && body != null && rack.Holds(body); }
    }
}
