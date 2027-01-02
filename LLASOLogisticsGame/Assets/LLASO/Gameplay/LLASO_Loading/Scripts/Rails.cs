using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Loading
{
    // One of the four rows of racks in the container: left or right of the door, against the back wall or against the front.
    public class Lane
    {
        public int side;                                                // 1 = right, -1 = left, seen from the hall
        public bool back;
        public readonly List<CargoRack> racks = new List<CargoRack>();  // the first one stands at the far end
        public int Places { get { return back ? Rails.AtTheBack : Rails.AtTheFront; } }
        public bool Full { get { return racks.Count >= Places; } }

        // The earliest day that is in here, 0 when no rack has a day. It has to stay the closest one to the door.
        public int FirstDay
        {
            get
            {
                int first = 0;
                foreach (CargoRack r in racks) if (r.FirstDay > 0 && (first == 0 || r.FirstDay < first)) first = r.FirstDay;
                return first;
            }
        }
    }

    // Where the rails run, in the space of the team's CargoGrid: x goes out of the door, z along the container, seen from the hall
    // +z is to the right. Everything was measured in GameTest: 12.17 x 2.26 x 2.26 m inside, the door in the middle.
    public static class Rails
    {
        public const int PerLane = 4;                                   // so many fit in a row. Saved games from before January 2, 2027 can have them all
        public const int AtTheBack = 4, AtTheFront = 1;                 // and so many get a place: the aisle stays free
        public const float Deck = 0.045f;                               // the top of the floor in the container
        public const float Hall = -0.066f;                              // the hall's floor
        public const float SpotX = 3.29f, SpotZ = 1.41f;                // the loading spots, left and right of the ramp
        public const float BackX = -0.68f, FrontX = 0.62f;
        public const float FarZ = 5.48f, Step = 1.12f;
        public const float RampOut = 2.5f, RampIn = 1.35f;
        public const float DoorX = 2.2f;                                // from here on it can't change sides any more

        static float LaneX(Lane lane) { return lane.back ? BackX : FrontX; }
        public static float ToDoor { get { return SpotZ; } }           // from the spot to right in front of the door
        public static float ToCommit { get { return SpotZ + SpotX - DoorX; } }
        public static float ToTurn(Lane lane) { return SpotZ + SpotX - LaneX(lane); }
        public static float RowZ(int row) { return FarZ - row * Step; }
        public static float Length(Lane lane, int row) { return ToTurn(lane) + RowZ(row); }

        // The place on the rails, "at" metres from the loading spot. spot 0 is on the left, spot 1 on the right.
        public static Vector3 Place(int spot, Lane lane, float at)
        {
            float x = SpotX, z;
            if (at <= ToDoor) z = (spot == 1 ? 1f : -1f) * (SpotZ - Mathf.Max(0f, at));
            else
            {
                float turn = lane != null ? ToTurn(lane) : ToCommit;
                x = SpotX - (Mathf.Min(at, turn) - ToDoor);
                z = lane != null ? lane.side * Mathf.Max(0f, at - turn) : 0f;
            }
            return new Vector3(x, Mathf.Lerp(Deck, Hall, Mathf.InverseLerp(RampIn, RampOut, x)), z);
        }
    }
}
