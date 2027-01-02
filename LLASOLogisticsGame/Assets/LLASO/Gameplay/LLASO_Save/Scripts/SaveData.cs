using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Saving
{
    // What is written to the save file. Only plain values: every station fills in its own part, and builds itself again from it.

    [Serializable]
    public class SaveFile
    {
        public int version = GameSave.Format;
        public string savedAt = "";
        public Training training = new Training();
        public bool hasMission;                 // false: a new mission starts
        public Mission mission = new Mission();
    }

    // What the robots have learned. A new mission keeps this.
    [Serializable]
    public class Training
    {
        public List<LessonState> alpha = new List<LessonState>();
        public string delta = "";               // CartRobot.Save()
        public string hotel = "";               // PackRobot.Save()
        public string bob = "";                 // BobCrane.Save()
        public List<AlsoState> also = new List<AlsoState>();        // GameSave.Also()
    }

    [Serializable] public class AlsoState { public string name, text; }
    [Serializable] public class LessonState { public string name; public int inARow; public bool known; }

    [Serializable]
    public class Mission
    {
        public int budget;
        public double seconds;                                      // how long the player has been playing (MissionFinish)
        public bool won;                                            // the shipment was submitted, and "seconds" is the final time
        public int score, shipped;                                  // of that shipment: points out of 100, and how many items were on board
        public List<ItemState> items = new List<ItemState>();       // everything below points at a place in this list
        public List<OrderCount> ordered = new List<OrderCount>();
        public int orderedCount, inspectedCount;
        public List<string> broken = new List<string>();            // went back, and not ordered again yet
        public int tracks;                                          // how many belts there were
        public List<RideState> belts = new List<RideState>();
        public List<TruckState> trucks = new List<TruckState>();
        public List<CartState> carts = new List<CartState>();
        public List<CtbState> ctbs = new List<CtbState>();
        public List<RackState> racks = new List<RackState>();
        public List<ShelfState> shelves = new List<ShelfState>();
        public List<RobotState> robots = new List<RobotState>();    // empty in older files: then they start at their stations
    }

    // Where a robot is and what it is doing (RobotStates). "stands" is one of Stands, for a broken one.
    [Serializable]
    public class RobotState
    {
        public string name, fault = "";
        public Vector3 at;
        public float turn, level = 1f;
        public bool onBreak, broken, known, alerted;
        public int stands;
        public bool hasCart;                                        // it pushes the cart that stands there, that far off its middle
        public Vector3 cartAt;
        public float side;
        public List<Vector3> carts = new List<Vector3>();           // and these carts: on Echo's back
        public List<Vector3> ctbs = new List<Vector3>();            // the CTBs on its back are at these places
        public int filled;                                          // the racks at the ramp that it was filling: 1 for the first spot, 2 for the second
    }

    [Serializable] public class ItemState { public string id; public bool damaged, inspected, bonus, wise; public Vector3 at; public Quaternion turn; }
    [Serializable] public class OrderCount { public string id; public int count; }
    [Serializable] public class RideState { public int item, track, from; public float s; }

    // What was still in a truck. The truck drives up again with it. dock 0 = it was waiting for a free dock.
    [Serializable] public class TruckState { public int dock; public List<ParcelState> parcels = new List<ParcelState>(); }
    [Serializable] public class ParcelState { public string id; public bool damaged; }

    // One thing in a cart, in a CTB or on a rack, and where exactly it lies there.
    [Serializable]
    public class PlaceState
    {
        public int item = -1, ctb = -1;         // one of these two
        public Vector3 min, size;
        public int turn, shelf;
        public bool coming;                     // still on the belt, but its place in the cart is taken
    }

    // "stored": it stood on top of a red rack, which was possible for a short time.
    [Serializable] public class CartState { public string cargo, stored = ""; public bool inPlace; public Vector3 at; public Quaternion turn; public List<PlaceState> things = new List<PlaceState>(); }
    [Serializable] public class CtbState { public int kind, day, bench = -1; public string cargo; public bool open, robot, scanned; public Vector3 at, size; public Quaternion turn; public List<PlaceState> things = new List<PlaceState>(); }        // size: only for an Adaptive one
    [Serializable] public class RackState { public int spot = -1, lane = -1, onEcho, turnedOnEcho, kind; public float at; public bool tall, rollsIn, unlocked, byHand; public Vector3 stood; public Quaternion turned; public List<PlaceState> things = new List<PlaceState>(); }
    // One part of a shelf in a red rack.
    [Serializable] public class ShelfState { public string shelf; public List<PlaceState> things = new List<PlaceState>(); }
}
