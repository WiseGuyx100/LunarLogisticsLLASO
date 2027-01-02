using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Loading
{
    // What Echo needs (RackRobot): it watches how the player brings the racks in, takes a rack, and puts it on a loading spot.
    // Echo is too wide for the container's door, so from there the rails pull the rack in, and Golf takes it when it knows how.
    public partial class LoadingStation
    {
        public event Action<CargoRack> PlayerMoved;             // the player starts to roll a rack that has something on it
        public event Action<CargoRack, bool, int> PlayerStored; // it is in the container. True: something earlier is stuck behind it. Then the side

        readonly bool[] kept = new bool[2];                     // Echo brings a rack to this loading spot
        readonly List<CargoRack> byThemselves = new List<CargoRack>();       // these roll in, one after the other
        readonly List<CargoRack> folding = new List<CargoRack>();            // empty ones that make room
        bool farAway;
        const float FoldTime = 0.35f, Near = 6f;

        void Moved(CargoRack r) { if (r.Count > 0 && PlayerMoved != null) PlayerMoved(r); }

        // Right before it joins the others in its row.
        void Stored(CargoRack r)
        {
            int first = r.Lane.FirstDay;
            if (r.Count > 0 && PlayerStored != null) PlayerStored(r, r.FirstDay > 0 && first > 0 && first < r.FirstDay, r.Lane.side);
        }

        // ---------------------------------------------------------------- the racks

        public bool RollsIn(CargoRack r) { return byThemselves.Contains(r); }

        // It stands somewhere on the floor, and nobody is doing anything with it.
        public bool CanTake(CargoRack r)
        {
            return ready && r != null && !r.Carried && !TooMuch(r) && r.Count > 0 && r.At <= 0f && (r.Spot == BaySpot || r.Spot == Loose) && r != pushed && r != rolling && r != gliding && r != leavingFrom &&
                   !(waiting != Do.Nothing && rack == r);
        }

        public bool EchoTakes(CargoRack r)
        {
            if (!CanTake(r)) return false;
            r.Carried = true;
            r.Floor = r.transform.position.y;
            r.Speed = 0f;
            if (rack == r) { rack = null; action = Do.Nothing; }
            return true;
        }

        // It rides now, so Bob can get a new one.
        public void EchoHas(CargoRack r)
        {
            r.Spot = Loose;
            r.Lane = null;
            r.At = 0f;
            r.Strap(true);
        }

        // It stands on the floor again, anywhere.
        public void EchoLeaves(CargoRack r)
        {
            r.Carried = false;
            r.Strap(false);
        }

        // On its loading spot. The last centimetres go by themselves.
        public void EchoBrings(CargoRack r, int spot)
        {
            if (gliding != null) { glide = 1f; Glide(); }
            r.Carried = false;
            kept[spot] = false;
            r.Spot = spot;
            r.Lane = null;
            r.At = 0f;
            bool stays = RoomInside <= 0 || StaysOut(r);
            r.Strap(!stays);
            gliding = r;
            glide = 0f;
            glideFrom = r.transform.position;
            glideTurn = r.transform.rotation;
            if (!stays) RollIn(r);                                  // else Golf takes its boxes
        }

        // ---------------------------------------------------------------- the loading spots

        // Nothing there, or an empty rack that nobody uses.
        public bool SpotFree(int i)
        {
            CargoRack r = AtSpot(i);
            return r == null || (r.Count == 0 && r.At <= 0f && r != pushed && r != rolling && !(waiting != Do.Nothing && rack == r) && !byThemselves.Contains(r));
        }

        // The rack there that the player has filled, when it could go in and nobody has it in hand. Else null.
        public CargoRack MayRollIn(int i)
        {
            CargoRack r = AtSpot(i);
            if (!ready || r == null || r.Count == 0 || r.Carried || r.At > 0f || r == pushed || r == rolling || r == gliding || r == leavingFrom || byThemselves.Contains(r)) return null;
            return (waiting != Do.Nothing && rack == r) || TooMuch(r) || RoomInside <= 0 || StaysOut(r) ? null : r;
        }

        // The empty rack folds away, and no new one comes before Echo has put down what it brings.
        public bool Keep(int i)
        {
            if (!SpotFree(i)) return false;
            kept[i] = true;
            CargoRack r = AtSpot(i);
            if (r == null) return true;
            racks.Remove(r);
            r.Carried = true;
            folding.Add(r);
            return true;
        }

        // It doesn't bring one after all, so an empty one comes back.
        public void KeepNot(int i)
        {
            kept[i] = false;
            if (ready) Refill();
        }

        // One that rolls by itself still has to get through the door.
        public bool RackAtDoor { get { return byThemselves.Exists(r => r != null && r.At < Rails.ToCommit + 1.3f); } }

        public CargoRack EmptyAt(int i) { CargoRack r = AtSpot(i); return r != null && r.Count == 0 ? r : null; }
        public Vector3 SpotAt(int i) { Vector3 at; Quaternion turn; PlaceOf(i, out at, out turn); return at; }
        public Quaternion SpotTurn { get { return TurnIn(grid.transform); } }
        public Transform Container { get { return grid.transform; } }

        // How many more racks fit in, without the ones that roll there already.
        public int RoomInside
        {
            get
            {
                int n = -byThemselves.Count - (tidying != null ? 1 : 0);
                foreach (Lane l in lanes) n += Mathf.Max(0, l.Places - l.racks.Count);       // an old saved game can have more
                return Mathf.Max(0, n);
            }
        }

        // ---------------------------------------------------------------- rolling in by themselves

        // One that is farther along on the rails goes first: the others can't pass it.
        public void RollIn(CargoRack r)
        {
            if (byThemselves.Contains(r) || IsParked(r)) return;
            int i = byThemselves.FindIndex(x => x != null && x.At < r.At - 0.01f);
            byThemselves.Insert(i < 0 ? byThemselves.Count : i, r);
        }

        // To the lighter side, but not in front of something that is needed earlier.
        Lane LaneFor(CargoRack r)
        {
            bool stuckLeft, stuckRight;
            Lane left = Choose(r, -1, out stuckLeft), right = Choose(r, 1, out stuckRight);
            if (left == null || right == null) return left ?? right;
            if (stuckLeft != stuckRight) return stuckLeft ? right : left;
            return Left <= Right ? left : right;
        }

        void RollByThemselves()
        {
            for (int i = folding.Count - 1; i >= 0; i--)
            {
                CargoRack f = folding[i];
                if (f == null) { folding.RemoveAt(i); continue; }
                Vector3 s = f.transform.localScale;
                s.y -= Time.deltaTime / FoldTime;
                if (s.y > 0.05f) { f.transform.localScale = s; continue; }
                folding.RemoveAt(i);
                Destroy(f.gameObject);
            }
            byThemselves.RemoveAll(x => x == null || IsParked(x) || !racks.Contains(x));
            if (byThemselves.Count == 0 || gliding != null) return;
            CargoRack r = byThemselves[0];
            if (r == rolling || r.Carried || r == golfHas) return;
            if (Robots.RobotDriver.Halted) { r.Speed = 0f; return; }
            if (r.At < Rails.ToCommit && TooMuch(r))                // the player filled the container up in the meantime. It waits here
            {
                byThemselves.RemoveAt(0);
                r.Lane = null;
                r.Speed = 0f;
                r.Strap(r.At > 0f);
                Tell(Heavy(r), 6f);
                return;
            }
            if (r.At < Rails.ToCommit || r.Lane == null) r.Lane = LaneFor(r);
            if (r.Lane == null || r.Lane.Full) { r.Speed = 0f; return; }
            Camera cam = View();
            farAway = cam == null || Flat(cam.transform.position - r.transform.position) > Near;
            bool golf = GolfWorks;                                  // it takes the rack behind the door
            bool there = golf && r.At >= ToGolf || Move(r, golf ? ToGolf : Rails.Length(r.Lane, r.Lane.racks.Count), 1f);
            farAway = false;
            if (!there || golf) return;
            byThemselves.RemoveAt(0);
            AIHelper.Report("A rack rolled by itself into the " + (r.Lane.side > 0 ? "right" : "left") + " side of the container (" + r.Load.ToString("0") + " kg)");
            Park(r);
        }

        void ForgetEcho()
        {
            kept[0] = kept[1] = false;
            byThemselves.Clear();
            foreach (CargoRack f in folding) if (f != null) Destroy(f.gameObject);
            folding.Clear();
        }
    }
}
