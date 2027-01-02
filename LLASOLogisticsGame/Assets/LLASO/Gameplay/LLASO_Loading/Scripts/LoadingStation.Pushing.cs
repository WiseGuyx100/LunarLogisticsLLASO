using System.Collections.Generic;
using LLASO.Carts;
using UnityEngine;

namespace LLASO.Loading
{
    // The rack under Bob, and rolling it over the floor. It works like pushing a cart, but from any side:
    //   E on the rack      hold on to it, it rolls in front of the player
    //   E                  let go. Next to the ramp it rolls onto its rails, and in Bob's bay back into its frame
    // As soon as the rack is gone, an empty one comes for Bob.
    public partial class LoadingStation
    {
        public const int BaySpot = 2, Loose = 3;           // CargoRack.Spot: 0 and 1 are the loading spots on the rails
        const float Arms = 0.42f;                   // from the player's middle to the rack
        const float StuckAt = 1.1f;                 // the rack is stuck, and the player walked on
        const float DockReach = 1.9f;               // this close to its place it rolls there by itself
        const float GlideTime = 0.5f;

        static bool hasBay;
        static Vector3 bayAt;
        static Quaternion bayTurn;
        static CargoRack pushed;

        public static CargoRack Pushed { get { return pushed; } }

        bool canFree;                               // R takes this one off its rails
        CharacterController player;
        Quaternion held;                            // how the rack is turned, seen from the player
        Vector3 off;                                // how far it is from where the player holds it
        int dock = -1;                              // letting go here puts it on this spot
        CargoRack gliding;
        Vector3 glideFrom;
        Quaternion glideTurn;
        float glide;

        // StorageStation: Bob fills a rack there.
        public static void UseBay(Vector3 at, Quaternion turn)
        {
            hasBay = true;
            bayAt = at;
            bayTurn = turn;
        }

        // The rack in Bob's bay, when it stands still there.
        public CargoRack BayRack
        {
            get
            {
                CargoRack r = AtSpot(BaySpot);
                return r != null && r != pushed && r != gliding && !r.Carried ? r : null;
            }
        }

        // The container holds only so many. Empty ones don't count. With Golf more racks come, because it puts their boxes on the ones inside.
        bool MoreRacks { get { return racks.FindAll(r => r.Count > 0 || IsParked(r)).Count < Places || (GolfWorks && Used < 0.94f * RacksIn * CargoRack.Units); } }

        void RefillBay()
        {
            if (!hasBay || AtSpot(BaySpot) != null || !MoreRacks) return;
            foreach (Collider c in Physics.OverlapBox(bayAt + Vector3.up * 0.9f, new Vector3(CargoRack.Width * 0.5f, 0.8f, CargoRack.Depth * 0.5f), bayTurn))
                if (!c.isTrigger) return;
            Camera cam = View();
            if (cam != null && Flat(cam.transform.position - bayAt) < 1.4f) return;
            NewRack(BaySpot);
        }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

        // ---------------------------------------------------------------- pushing

        Vector3 Feet() { return player != null ? player.transform.position : View().transform.position; }

        void GrabFree(CargoRack r)
        {
            if (player == null)
            {
                FirstPersonPickup hands = FindFirstObjectByType<FirstPersonPickup>();
                if (hands != null) player = hands.GetComponentInParent<CharacterController>();
            }
            Vector3 ahead = View().transform.forward;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 0.0001f) return;
            Moved(r);
            pushed = r;
            action = Do.Nothing;
            message = null;
            ghost.Hide();
            r.Strap(true);
            // The side that the player stands at stays on their side.
            Quaternion facing = Quaternion.LookRotation(ahead.normalized);
            float turn = (Quaternion.Inverse(facing) * r.transform.rotation).eulerAngles.y;
            held = Quaternion.Euler(0f, Mathf.Round(turn / 90f) * 90f, 0f);
            off = r.transform.position - Goal(r, facing);
            off.y = 0f;
        }

        // In front of the player, at arm's length.
        Vector3 Goal(CargoRack r, Quaternion facing)
        {
            float deep = Mathf.Abs((held * Vector3.forward).z) > 0.5f ? CargoRack.Depth : CargoRack.Width;
            Vector3 p = Feet() + facing * Vector3.forward * (deep * 0.5f + Arms);
            p.y = r.transform.position.y;
            return p;
        }

        void Pushing()
        {
            action = Do.Nothing;
            if (!CanUse()) { LetGoOfRack(false); return; }
            dock = DockFor(pushed);
            if (dock >= 0)
            {
                Vector3 at;
                Quaternion turn;
                PlaceOf(dock, out at, out turn);
                ghost.Show(pushed.transform.parent, new Bounds(pushed.transform.parent.InverseTransformPoint(at + Vector3.up * CargoRack.Height * 0.5f), Sideways(turn)));
            }
            else ghost.Hide();
            if (UsePressed() && (CartStation.Instance == null || !CartStation.Instance.AtDoor()))
            {
                AIHelper.IsChatOpen = true;                 // this E is only ours
                swallowed = true;
                LetGoOfRack(true);
            }
        }

        static Vector3 Sideways(Quaternion turn)
        {
            bool across = Mathf.Abs((turn * Vector3.right).z) > 0.7f;
            return new Vector3(across ? CargoRack.Depth : CargoRack.Width, CargoRack.Height, across ? CargoRack.Width : CargoRack.Depth);
        }

        // Runs in LateUpdate, after the player has walked.
        void RollFree()
        {
            CargoRack r = pushed;
            Transform t = r.transform;
            Vector3 ahead = View().transform.forward;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 0.0001f) return;
            float dt = Time.deltaTime;
            Quaternion facing = Quaternion.LookRotation(ahead.normalized), now = t.rotation, turn = Quaternion.Slerp(now, facing * held, 1f - Mathf.Exp(-6f * dt));
            Quaternion way = turn * Quaternion.Inverse(held);
            off *= Mathf.Exp(-6f * dt);
            Vector3 from = t.position, to = Goal(r, way) + off, step = to - from;
            if (step.magnitude > 0.2f) to = from + step.normalized * 0.2f;
            bool blocked = !CanStand(r, to, turn);
            if (blocked && !Around(r, from, to, now, turn, out to, out turn)) { to = from; turn = now; }
            t.SetPositionAndRotation(to, turn);
            if (blocked || step.magnitude > 0.2f)
            {
                off = t.position - Goal(r, t.rotation * Quaternion.Inverse(held));
                off.y = 0f;
            }
            Ground(r);
            if (r.Spot != Loose)                            // out of its place, so a new one can come
            {
                Vector3 at;
                Quaternion usual;
                PlaceOf(r.Spot, out at, out usual);
                if (Flat(t.position - at) > 0.6f) { r.Spot = Loose; r.Lane = null; r.At = 0f; Refill(); }
            }
            if (off.magnitude <= StuckAt) return;
            LetGoOfRack(false);
            Tell("The rack is stuck.", 2f);
        }

        void LetGoOfRack(bool mayDock)
        {
            CargoRack r = pushed;
            pushed = null;
            if (r == null) return;
            if (ghost != null && ghost.root != null) ghost.Hide();
            int spot = mayDock ? DockFor(r) : -1;
            if (spot < 0 && r.Spot != Loose) spot = r.Spot;                              // it hardly moved
            if (spot < 0) { r.Strap(false); return; }
            CargoRack empty = AtSpot(spot);
            if (empty != null && empty != r) Drop(empty);
            r.Spot = spot;
            r.Lane = null;
            r.At = 0f;
            r.Strap(false);
            gliding = r;
            glide = 0f;
            glideFrom = r.transform.position;
            glideTurn = r.transform.rotation;
            if (spot < BaySpot) AIHelper.Report("Rolled a rack to the container (" + r.Load.ToString("0") + " kg)");
        }

        // The last bit goes by itself.
        void Glide()
        {
            if (gliding == null) return;
            Vector3 at;
            Quaternion turn;
            PlaceOf(gliding.Spot, out at, out turn);
            glide = Mathf.Min(1f, glide + Time.deltaTime / GlideTime);
            float k = Mathf.SmoothStep(0f, 1f, glide);
            // Turned around it looks the same from a distance, but its open side has to be in front.
            gliding.transform.SetPositionAndRotation(Vector3.Lerp(glideFrom, at, k), Quaternion.Slerp(glideTurn, turn, k));
            if (glide >= 1f) gliding = null;
        }

        void PlaceOf(int spot, out Vector3 at, out Quaternion turn)
        {
            at = spot == BaySpot ? bayAt : grid.transform.TransformPoint(Rails.Place(spot, null, 0f));
            turn = spot == BaySpot ? bayTurn : TurnIn(grid.transform);
        }

        // A place next to the ramp, or in Bob's bay, that has no rack or only an empty one. -1 when there is none close by.
        int DockFor(CargoRack r)
        {
            int best = -1;
            float near = DockReach;
            for (int i = 0; i <= BaySpot; i++)
            {
                if (i == BaySpot && !hasBay) continue;
                CargoRack there = AtSpot(i);
                if (i < BaySpot && kept[i]) continue;           // Echo comes with a rack
                if (there != null && there != r && (there.Count > 0 || there.At > 0f || there.Carried)) continue;
                Vector3 at;
                Quaternion turn;
                PlaceOf(i, out at, out turn);
                float d = Flat(at - r.transform.position);
                if (d >= near) continue;
                near = d;
                best = i;
            }
            return best;
        }

        // ---------------------------------------------------------------- what is in the way

        // Blocked: it slides along the wall if it can, or squeezes a little sideways around a corner, and turns as far as there is room.
        bool Around(CargoRack r, Vector3 from, Vector3 to, Quaternion now, Quaternion turn, out Vector3 place, out Quaternion facing)
        {
            Vector3 side = Quaternion.Euler(0f, 90f, 0f) * (now * Quaternion.Inverse(held)) * Vector3.forward * (2.5f * Time.deltaTime);
            Vector3[] places = { new Vector3(to.x, from.y, from.z), new Vector3(from.x, from.y, to.z), to + side, to - side, from + side, from - side, from };
            for (int half = 0; half < 3; half++)
            {
                facing = Quaternion.Slerp(turn, now, half * 0.5f);
                if (half > 0 && CanStand(r, to, facing)) { place = to; return true; }
                for (int i = 0; i < places.Length; i++)
                {
                    if ((half == 2 && i == places.Length - 1) || !CanStand(r, places[i], facing)) continue;
                    place = places[i];
                    return true;
                }
            }
            place = from;
            facing = now;
            return false;
        }

        // Is there room for it? Things it touches already don't count, or it could never get away from them.
        bool CanStand(CargoRack r, Vector3 at, Quaternion turn)
        {
            Vector3 feet = Feet();
            float before = Gap(r.transform.position, r.transform.rotation, feet), after = Gap(at, turn, feet);
            if (after < 0.24f && after < before) return false;                      // not through the player's legs
            List<Collider> hits = Touches(r, at, turn);
            if (hits.Count == 0) return true;
            List<Collider> already = Touches(r, r.transform.position, r.transform.rotation);
            foreach (Collider hit in hits) if (!already.Contains(hit)) return false;
            return true;
        }

        // How far a point is from the rack, seen from above.
        static float Gap(Vector3 at, Quaternion turn, Vector3 point)
        {
            Vector3 p = Quaternion.Inverse(turn) * (point - at);
            float x = Mathf.Max(0f, Mathf.Abs(p.x) - CargoRack.Width * 0.5f), z = Mathf.Max(0f, Mathf.Abs(p.z) - CargoRack.Depth * 0.5f);
            return Mathf.Sqrt(x * x + z * z);
        }

        List<Collider> Touches(CargoRack r, Vector3 at, Quaternion turn)
        {
            var found = new List<Collider>();
            const float low = 0.12f, high = 1.76f;                                  // it rolls over door sills
            foreach (Collider hit in Physics.OverlapBox(at + Vector3.up * (low + high) * 0.5f, new Vector3(CargoRack.Width * 0.5f, (high - low) * 0.5f, CargoRack.Depth * 0.5f), turn))
            {
                if (hit.isTrigger || hit.transform.IsChildOf(r.transform)) continue;
                if (player != null && hit.transform.IsChildOf(player.transform)) continue;
                found.Add(hit);
            }
            return found;
        }

        // Follows the floor, which isn't exactly as high in the hall as in the warehouse.
        void Ground(CargoRack r)
        {
            Transform t = r.transform;
            float best = float.NegativeInfinity;
            foreach (RaycastHit hit in Physics.RaycastAll(new Ray(t.position + Vector3.up * 0.3f, Vector3.down), 0.8f))
            {
                if (hit.collider.isTrigger || hit.transform.IsChildOf(t) || hit.transform.GetComponentInParent<ItemInfo>() != null) continue;
                if (player != null && hit.transform.IsChildOf(player.transform)) continue;
                best = Mathf.Max(best, hit.point.y);
            }
            if (float.IsNegativeInfinity(best)) return;
            Vector3 p = t.position;
            p.y = Mathf.MoveTowards(p.y, best, Time.deltaTime * 1.5f);
            t.position = p;
        }
    }
}
