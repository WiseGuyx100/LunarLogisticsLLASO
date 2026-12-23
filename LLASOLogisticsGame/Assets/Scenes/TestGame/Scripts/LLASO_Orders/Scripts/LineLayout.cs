using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Orders
{
    // Turns the warehouse's BeltPaths into conveyor tracks:
    //
    //   dock 1 --- dock 2 ---.   .--- dock 3 --- dock 4      each lane starts inside its truck
    //                         merge
    //                           |  Alpha
    //               red  ---  sorter  ---  cold
    public class LineLayout
    {
        public class Lane
        {
            public int dock;
            public BeltTrack track;
            public float doorAt, beltAt;        // distances along the track: the truck's door, and the start of the belt
            public Vector3 truckPosition, direction;
        }

        public const float OnBelt = 0.005f;     // loads ride just above the belt, so nothing flickers
        const float AlphaHalf = 1.17f, AlphaLift = 0.035f;      // Alpha's own bed is a little higher than the belts
        const float PickupLength = 0.57f;       // from the middle of a pickup station to its end stop
        const float BeltHeight = 0.761f;        // the paths run this high above the truck yard
        const float DockDepth = 1.3f;           // from the start of a path back to the outside of the wall

        public readonly BeltTrack trunk, red, cold;
        public readonly List<Lane> lanes = new List<Lane>();
        readonly BeltLine line;

        // Every dock path is: start of the belt, corner, merge, Alpha, sorter. The pickup paths are: sorter, pickup.
        public LineLayout(BeltLine line, Vector3[][] docks, Vector3[] toRed, Vector3[] toCold)
        {
            this.line = line;
            Vector3 up = Vector3.up * OnBelt;
            red = line.Add(new BeltTrack(toRed[0] + up, toRed[1] + up + (toRed[1] - toRed[0]).normalized * PickupLength));
            cold = line.Add(new BeltTrack(toCold[0] + up, toCold[1] + up + (toCold[1] - toCold[0]).normalized * PickupLength));

            Vector3 merge = docks[0][2] + up, alpha = docks[0][3] + up, sorter = docks[0][4] + up;
            Vector3 along = (sorter - merge).normalized, lift = Vector3.up * AlphaLift;
            trunk = line.Add(new BeltTrack(merge, alpha - along * (AlphaHalf + 0.2f), alpha - along * AlphaHalf + lift,
                                           alpha + along * AlphaHalf + lift, alpha + along * (AlphaHalf + 0.2f), sorter));
            trunk.LeadsTo(red);
            trunk.LeadsTo(cold);

            Vector3 right = Vector3.Cross(Vector3.up, along);
            for (int side = -1; side <= 1; side += 2) BuildSide(docks, merge, right * side);
            lanes.Sort((a, b) => a.dock.CompareTo(b.dock));
        }

        // On each side of the merge the lanes join one after the other. Goes from the merge outwards.
        void BuildSide(Vector3[][] docks, Vector3 merge, Vector3 side)
        {
            var here = new List<int>();
            for (int i = 0; i < docks.Length; i++)
                if (Vector3.Dot(docks[i][1] - merge, side) > 0f) here.Add(i);
            here.Sort((a, b) => Vector3.Distance(docks[a][1], merge).CompareTo(Vector3.Distance(docks[b][1], merge)));

            BeltTrack after = trunk;
            Vector3 end = merge;
            for (int n = 0; n < here.Count; n++)
            {
                Vector3 corner = docks[here[n]][1] + Vector3.up * OnBelt;
                if (n == here.Count - 1)
                {
                    AddLane(here[n] + 1, docks[here[n]][0], after, corner, end);
                    return;
                }
                BeltTrack joined = line.Add(new BeltTrack(corner, end));
                joined.LeadsTo(after);
                AddLane(here[n] + 1, docks[here[n]][0], joined, corner);
                after = joined;
                end = corner;
            }
        }

        // From the front of the truck, over its edge, down the ramp and along the belt.
        void AddLane(int dock, Vector3 start, BeltTrack next, params Vector3[] onwards)
        {
            Vector3 dir = onwards[0] - start, up = Vector3.up;
            dir.y = 0f;
            dir.Normalize();
            Vector3 rear = start - up * BeltHeight - dir * DockDepth;
            Vector3 bed = rear + up * (DeliveryTruck.BedHeight + OnBelt);

            var points = new List<Vector3>
            {
                bed - dir * DeliveryTruck.BedLength, bed,
                rear + dir * DeliveryTruck.RampLength + up * (DeliveryTruck.RampEnd + OnBelt),
                start + dir * 0.1f + up * OnBelt,
            };
            points.AddRange(onwards);

            Lane lane = new Lane { dock = dock, truckPosition = rear, direction = dir, track = line.Add(new BeltTrack(points.ToArray())) };
            lane.track.LeadsTo(next);
            lane.doorAt = lane.track.DistanceOf(1) - 0.1f;
            lane.beltAt = lane.track.DistanceOf(3);
            lanes.Add(lane);
        }
    }
}
