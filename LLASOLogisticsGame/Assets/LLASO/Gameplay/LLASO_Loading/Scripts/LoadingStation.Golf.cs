using System;
using System.Collections.Generic;
using LLASO.Robots;
using UnityEngine;

namespace LLASO.Loading
{
    // What happens inside the container: locking the racks, and what Golf needs (GolfRobot).
    //   hold E at a rack in the container     lock it, and the ones behind it
    // Golf watches that. When it knows the job, the rails bring a rack only through the door, and Golf installs it.
    public partial class LoadingStation
    {
        public event Action<CargoRack> PlayerLocked;            // a rack with something on it

        const float LockTime = 0.7f;                            // seconds
        const float LeftAtDoor = 2.5f;                          // seconds until Golf takes a rack that the player left there
        const float EmptyAtDoor = 12f;                          // and until an empty one goes in without Golf
        const int InGolfsHand = 4;                              // CargoRack.Spot of one that Golf brings to another row

        CargoRack locking;
        float lockFor;
        CargoRack golfHas, tidying;
        CargoRack comesOut;                                     // the player pulled this one out, so it doesn't go back in by itself
        float leftFor, quietSince;

        static bool GolfWorks { get { return GolfRobot.Instance != null && GolfRobot.Instance.Works; } }
        bool FromEcho(CargoRack r) { return byThemselves.Contains(r); }

        // ---------------------------------------------------------------- locking

        // A bolted rack holds the ones behind it too.
        public void Lock(CargoRack r)
        {
            if (!IsParked(r)) return;
            for (int i = r.Lane.racks.IndexOf(r); i >= 0; i--) r.Lane.racks[i].Locked = true;
        }

        public int Unlocked
        {
            get
            {
                int n = 0;
                foreach (Lane l in lanes) foreach (CargoRack r in l.racks) if (!r.Locked) n++;
                return n;
            }
        }

        // The player holds E. True as long as that is going on.
        bool Locking()
        {
            if (locking == null) return false;
            Camera cam = View();
            if (!IsParked(locking) || !UseHeld() || !CanUse() || cam == null || Away(locking, cam.transform.position) > reach) { locking = null; return false; }
            lockFor += Time.deltaTime;
            if (lockFor < LockTime) return true;
            CargoRack r = locking;
            locking = null;
            Lock(r);
            AIHelper.Report("Locked a rack in the container (" + r.Load.ToString("0") + " kg)");
            if (r.Count > 0 && PlayerLocked != null) PlayerLocked(r);
            return false;
        }

        // ---------------------------------------------------------------- for Golf

        // From here on Golf has a rack in its hand: it is through the door, and up the ramp.
        static float ToGolf { get { return Rails.ToCommit + 1.31f; } }

        // The rack that comes next, as soon as it is on its way through the door. Its lane is known by then.
        public CargoRack ForGolf { get { return byThemselves.Count > 0 && byThemselves[0].Lane != null && byThemselves[0].At >= Rails.ToDoor * 0.5f && gliding == null ? byThemselves[0] : null; } }
        public bool WaitsForGolf(CargoRack r) { return r != null && !r.Carried && r.At >= ToGolf - 0.001f; }
        public bool GolfTakes(CargoRack r)
        {
            if (ForGolf != r || !WaitsForGolf(r) || r.Lane == null || r.Lane.Full) return false;
            golfHas = r;
            r.Speed = 0f;
            return true;
        }

        // One step to its place. True when it is there, and then it is parked. "why" says what is in the way.
        public bool GolfPushes(out string why)
        {
            why = null;
            CargoRack r = golfHas;
            if (r == null || r.Lane == null) return false;
            if (!Carefully(r, Rails.Length(r.Lane, r.Lane.racks.Count), out why)) return false;
            bool moved = r == tidying;
            golfHas = tidying = null;
            byThemselves.Remove(r);
            Park(r);
            if (!moved) AIHelper.Report("Golf installed a rack in the " + (r.Lane.side > 0 ? "right" : "left") + " side of the container (" + r.Load.ToString("0") + " kg)");
            return true;
        }

        bool Carefully(CargoRack r, float goal, out string why)
        {
            string was = message;
            float until = messageUntil;
            stopped = null;
            Camera cam = View();
            farAway = cam == null || Flat(cam.transform.position - r.transform.position) > Near;
            bool there = Move(r, goal, 1f);
            farAway = false;
            why = stopped;
            if (why == null) { message = was; messageUntil = until; }
            return there;
        }

        string stopped;                                         // why the last step of a rack didn't work

        void Park(CargoRack r)
        {
            r.Lane.racks.Add(r);
            r.Spot = -1;
            r.Speed = 0f;
            r.Locked = false;
            quietSince = Time.time;
            Refill();
            Count();
        }

        // The place of a rack in the space of the CargoGrid.
        public Vector3 In(CargoRack r) { return grid.transform.InverseTransformPoint(r.transform.position); }

        // The row that a rack is on its way to when it isn't in Golf's hand, or null. Golf has to be on the other side then.
        public Lane ComesTo
        {
            get
            {
                foreach (CargoRack r in racks)
                    if (r != golfHas && r.Lane != null && !IsParked(r) && r.At >= Rails.ToDoor * 0.5f) return r.Lane;
                return rolling != null && IsParked(rolling) ? rolling.Lane : null;
            }
        }

        // Is there a rack on the rails somewhere, between its loading spot and its place?
        public bool OnTheRails { get { return rolling != null || byThemselves.Count > 0 || racks.Exists(r => r.At > 0f && !IsParked(r)); } }

        // The rack in the middle of the container, or null.
        public CargoRack InTheMiddle
        {
            get
            {
                foreach (CargoRack r in racks)
                {
                    if (r.Carried || r.At < Rails.ToCommit || IsParked(r)) continue;
                    Vector3 p = In(r);
                    if (p.x < 1.8f && Mathf.Abs(p.z) < 1.5f) return r;
                }
                return null;
            }
        }

        // The last rack of a row when it isn't locked yet, and nobody is busy with it.
        public CargoRack ToLock
        {
            get
            {
                Camera cam = View();
                foreach (Lane l in lanes)
                {
                    if (l.racks.Count == 0) continue;
                    CargoRack r = l.racks[l.racks.Count - 1];
                    if (r.Locked || r == rolling || r == locking || (cam != null && Away(r, cam.transform.position) < 1.5f)) continue;
                    return r;
                }
                return null;
            }
        }

        // ---------------------------------------------------------------- putting things right

        // A rack at the end of its row that stands better in another one: because something for an earlier day is stuck behind it, or, when
        // everything is loaded, because one side is too heavy.
        public bool BetterPlace(out CargoRack rack, out Lane to)
        {
            rack = null;
            to = null;
            Camera cam = View();
            if (OnTheRails || golfHas != null || Time.time < quietSince + 10f || (cam != null && Flat(cam.transform.position - grid.transform.position) < 7f && Inside(cam.transform.position))) return false;
            bool all = counts != null && counts.Needed > 0 && counts.Loaded >= counts.Needed;
            float now = Trouble(null, null, all), best = now - 0.03f;
            foreach (Lane from in lanes)
            {
                if (from.racks.Count == 0) continue;
                CargoRack r = from.racks[from.racks.Count - 1];
                if (r.Count == 0 || (r.ByHand && !all)) continue;       // the player is still filling that one, right there
                foreach (Lane l in lanes)
                {
                    if (l == from || l.Full) continue;
                    float then = Trouble(r, l, all);
                    if (then >= best) continue;
                    best = then;
                    rack = r;
                    to = l;
                }
            }
            return rack != null;
        }

        bool Inside(Vector3 world)
        {
            Vector3 p = grid.transform.InverseTransformPoint(world);
            return Mathf.Abs(p.x) < 1.8f && Mathf.Abs(p.z) < 6.2f;
        }

        // 1 for every rack that keeps an earlier one from coming out, and the balance when that counts. As if "moved" stood in "to".
        float Trouble(CargoRack moved, Lane to, bool balance)
        {
            float sum = 0f, left = 0f, right = 0f;
            foreach (Lane l in lanes)
            {
                int first = 0;                                  // the earliest day behind it
                var row = new List<CargoRack>(l.racks);
                row.Remove(moved);
                if (l == to) row.Add(moved);
                foreach (CargoRack r in row)
                {
                    if (l.side > 0) right += r.Load; else left += r.Load;
                    if (r.FirstDay <= 0) continue;
                    if (first > 0 && first < r.FirstDay) sum += 1f;
                    if (first == 0 || r.FirstDay < first) first = r.FirstDay;
                }
            }
            float tilt = left + right > 0f ? Mathf.Abs(left - right) / (left + right) : 0f;
            return balance && tilt > balanced ? sum + tilt : sum;
        }

        // Golf holds the last rack of a row, and takes it out.
        public bool GolfTakesOut(CargoRack r, Lane to)
        {
            if (!IsParked(r) || golfHas != null || OnTheRails || to.Full || r.Lane.racks[r.Lane.racks.Count - 1] != r) return false;
            r.Lane.racks.Remove(r);
            r.Locked = false;
            r.Spot = InGolfsHand;
            r.Speed = 0f;
            golfHas = tidying = r;
            Count();
            return true;
        }

        // Back to the middle of the container, until it can go into the other row.
        public bool GolfPulls(Lane to, out string why)
        {
            why = null;
            CargoRack r = golfHas;
            if (r == null || r != tidying) return false;
            if (!Carefully(r, Mathf.Min(Rails.ToTurn(r.Lane), Rails.ToTurn(to)), out why)) return false;
            StartSpin(r, to);
            r.Lane = to;
            r.Speed = 0f;
            return true;
        }

        // ---------------------------------------------------------------- the player and Golf

        // The rack may not go there yet, because of Golf. Null when it may.
        string BecauseOfGolf(CargoRack r, float next)
        {
            GolfRobot golf = GolfRobot.Instance;
            if (golf == null || r == golfHas || r.Lane == null || next <= Rails.ToDoor + 0.01f) return null;
            if (tidying != null && next < Rails.ToCommit + 0.05f) return next > r.At ? "Golf is moving another rack." : null;
            return next >= Rails.ToCommit && !golf.OutOfTheWay(r.Lane, !FromEcho(r)) ? "Golf steps aside." : null;
        }

        // The player pushed a rack to the door, and let go of it. Golf does the rest. One that stopped somewhere on the rails, or an empty one
        // without Golf, rolls in by itself when the player is gone. It would keep everybody else out. With no place for it, it goes back.
        void LeaveItToGolf()
        {
            GoesOn();
            bool golf = GolfWorks;                                  // it reaches a rack at the door, not one that stopped on the way there
            CargoRack left = racks.Find(r => (r.Spot == 0 || r.Spot == 1) && r != rolling && r != comesOut && !FromEcho(r) && r.At > 0f);
            golf = golf && left != null && left.At >= Rails.ToDoor - 0.001f;
            Camera cam = View();
            bool alone = golf || (left != null && (cam == null || Flat(cam.transform.position - left.transform.position) > Near));
            leftFor = left != null && alone && !TooMuch(left) && RoomInside > 0 ? leftFor + Time.deltaTime : 0f;
            if (left != null && alone && leftFor <= 0f) { GoesBack(left); return; }
            if (left == null || leftFor < (golf ? LeftAtDoor : EmptyAtDoor)) return;
            leftFor = 0f;
            RollIn(left);
        }

        // A box that lies on the rails and holds up a rack slides off to the side after a moment.
        Rigidbody lies;
        float lay, laySeen;

        void Aside(Rigidbody b, Vector3 at)
        {
            if (b == null || b.isKinematic || !b.useGravity) return;
            if (lies != b || Time.time - laySeen > 2f) lay = Time.time;
            lies = b;
            laySeen = Time.time;
            if (Time.time - lay < 4f) return;
            bool ramp = at.x > 1.2f;                            // outside: away from the ramp. Inside: to the back wall
            Vector3 way = grid.transform.TransformDirection(ramp ? new Vector3(0.4f, 0f, at.z >= 0f ? 1f : -1f).normalized : Vector3.left);
            b.transform.position += way * (Time.deltaTime * 0.6f);
            b.linearVelocity = Vector3.zero;
        }

        // The player pulled a rack half way out and left. It goes the rest of the way by itself.
        float outFor;
        void GoesOn()
        {
            CargoRack r = comesOut;
            if (r != null && r != rolling && (r.At <= 0f || byThemselves.Contains(r))) { comesOut = null; outFor = 0f; return; }     // it is out, or on its way in again
            Camera cam = View();
            if (r == null || r == rolling || IsParked(r) || r.At <= 0f || r == golfHas || gliding != null || (cam != null && Flat(cam.transform.position - r.transform.position) < Near * 1.5f)) { outFor = 0f; return; }
            outFor += Time.deltaTime;
            if (outFor < 6f) return;
            farAway = true;
            if (Move(r, 0f, -1f)) { r.Lane = null; r.Speed = 0f; r.Strap(false); comesOut = null; Count(); }
            farAway = false;
        }

        // There is no place for it in the container, or it is too heavy.
        void GoesBack(CargoRack r)
        {
            if (r.At >= Rails.ToCommit || gliding != null) return;
            farAway = true;
            if (Move(r, 0f, -1f)) { r.Lane = null; r.Speed = 0f; r.Strap(false); }
            farAway = false;
        }

        void ForgetGolf()
        {
            foreach (CargoRack r in racks) if (r != null) r.ReleaseAll();
            fits.Clear();
            golfHas = tidying = comesOut = locking = null;
            leftFor = 0f;
            quietSince = Time.time;
            if (GolfRobot.Instance != null) GolfRobot.Instance.StartFresh();
        }
    }
}
