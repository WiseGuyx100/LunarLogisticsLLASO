using System.Collections.Generic;
using LLASO.Packing;
using UnityEngine;

namespace LLASO.Loading
{
    // Filling racks in the container. A rack may go in empty, and then the player walks in with one CTB after the other:
    //   E with a CTB at a rack in there       it goes on, and counts as loaded right away
    //   E on a box, with empty hands          take it off again
    // The open side of both rows is at the aisle between them, so a rack for the front row turns around on its way through the door.
    // With racks on both sides the aisle is only 40 cm wide. The player goes through it sideways, and a box in their hands doesn't get stuck.
    public partial class LoadingStation
    {
        const float TurnFrom = 0.1f, TurnTo = 0.95f;            // metres behind the door sill, where a rack turns
        const float TurnRoom = 0.95f;                           // from its middle to the player's
        const float SpinTime = 1.2f;                            // seconds, when Golf brings one to the other row
        const float SlimRadius = 0.14f, SlimSkin = 0.03f;       // the player, sideways
        const float RowsFrom = 1.25f;                           // from here on racks can stand on both sides, along the container

        class Pass { public Rigidbody body; public CargoRack rack; }
        readonly List<Pass> passing = new List<Pass>();         // boxes that go through the shelves of these racks
        float nextPass;
        float spin = 1f, spinFrom;
        bool slim;
        float usualRadius, usualSkin, nextLook;
        float tellAt;
        int loadedBefore;

        // ---------------------------------------------------------------- turning

        // 0 = its open side is at the door side, 1 = turned around.
        static float Faces(Lane lane, float at) { return lane == null || lane.back ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Rails.ToCommit + TurnFrom, Rails.ToCommit + TurnTo, at)); }

        float Turned(CargoRack r)
        {
            float faces = Faces(r.Lane, r.At);
            return r == tidying && spin < 1f ? Mathf.Lerp(spinFrom, faces, Mathf.SmoothStep(0f, 1f, spin)) : faces;
        }

        bool Turns(CargoRack r) { float t = Turned(r); return t > 0.001f && t < 0.999f; }

        void StartSpin(CargoRack r, Lane to)
        {
            spinFrom = Turned(r);
            spin = Mathf.Abs(spinFrom - Faces(to, r.At)) > 0.01f ? 0f : 1f;
        }

        // Golf has a rack in the middle that still has to turn around.
        public bool Spinning { get { return tidying != null && spin < 1f; } }

        // One step. False when the player is too close.
        public bool GolfSpins(float seconds)
        {
            Camera cam = View();
            if (cam != null)
            {
                Vector3 away = grid.transform.InverseTransformPoint(cam.transform.position) - In(tidying);
                if (Mathf.Abs(away.x) < TurnRoom && Mathf.Abs(away.z) < TurnRoom) return false;
            }
            spin = Mathf.Min(1f, spin + seconds / SpinTime);
            Stand(tidying);
            return true;
        }

        // ---------------------------------------------------------------- filling

        // The player put something on a rack in the container.
        void FilledInside(CargoRack r)
        {
            r.ByHand = true;
            quietSince = Time.time;
            if (counts != null && tellAt <= 0f) loadedBefore = counts.Loaded;
            tellAt = Time.time + 0.4f;                          // it still flies to its place
            if (Blocks(r)) return;
            // A rack that came in empty is a lesson for Echo and Golf from now on. They count every rack only once.
            if (PlayerStored != null) PlayerStored(r, false, r.Lane.side);
            if (r.Locked && PlayerLocked != null) PlayerLocked(r);
        }

        void TakenInside(CargoRack r, Rigidbody body)
        {
            r.ByHand = true;
            quietSince = Time.time;
            r.LetPass(body, true);                              // its shelves were switched off for a moment, and that makes Unity forget it
            nextCount = 0f;
        }

        // Does something earlier stand behind something later, because of this rack?
        bool Blocks(CargoRack r) { return r.FirstDay > 0 && StuckDay(r, r.FirstDay) > 0; }

        // With something for this day on it: the day that gets stuck in its row, or 0.
        int StuckDay(CargoRack r, int day)
        {
            int at = r.Lane.racks.IndexOf(r), stuck = 0;
            for (int i = 0; i < r.Lane.racks.Count; i++)
            {
                int other = r.Lane.racks[i].FirstDay;
                if (i == at || other <= 0) continue;
                int behind = i < at ? other : day, before = i < at ? day : other;
                if (behind < before && (stuck == 0 || behind < stuck)) stuck = behind;
            }
            return stuck;
        }

        string StuckWith(CargoRack r, Rigidbody held)
        {
            CtbBag ctb = held.GetComponent<CtbBag>();
            int first = ctb == null ? 0 : r.FirstDay > 0 ? Mathf.Min(r.FirstDay, ctb.Day) : ctb.Day;
            int stuck = first > 0 ? StuckDay(r, first) : 0;
            return stuck > 0 ? ". Day " + stuck + " gets stuck behind a later one!" : "";
        }

        // E was only pressed for a moment: the rack goes back to its spot, so it can still be filled or changed there.
        void OnlyATap(CargoRack r)
        {
            if (r.At <= 0f || r.At > 0.15f || r.Spot < 0 || r.Spot >= BaySpot) return;
            if (gliding != null) { glide = 1f; Glide(); }
            glideFrom = r.transform.position;
            glideTurn = r.transform.rotation;
            glide = 0f;
            gliding = r;
            r.At = 0f;
            r.Lane = null;
            r.Strap(false);
        }

        // An empty rack on that side that could be pulled out.
        bool EmptyInFront(int side)
        {
            foreach (Lane l in lanes) if (l.side == side && l.racks.Count > 0 && l.racks[l.racks.Count - 1].Count == 0) return true;
            return false;
        }

        // ---------------------------------------------------------------- every frame

        void InTheRows()
        {
            foreach (Lane l in lanes)
                foreach (Lane across in lanes)
                    if (across.side == l.side && across != l)
                        for (int i = 0; i < l.racks.Count; i++) l.racks[i].Narrow = across.racks.Count > i;
            Squeeze();
            PassThrough();
            if (tellAt <= 0f || Time.time < tellAt) return;
            tellAt = 0f;
            if (counts == null) return;
            message = Time.unscaledTime < messageUntil ? message : null;
            Count();
            int more = counts.Loaded - loadedBefore;
            if (more > 0 && message == null) Tell("+" + more + (more == 1 ? " item" : " items") + " loaded", 1.5f);
        }

        void Squeeze()
        {
            if (player == null)
            {
                if (Time.time < nextLook) return;
                nextLook = Time.time + 1f;
                FirstPersonPickup hands = FindFirstObjectByType<FirstPersonPickup>();
                if (hands != null) player = hands.GetComponentInParent<CharacterController>();
                if (player == null) return;
            }
            Vector3 at = grid.transform.InverseTransformPoint(player.transform.position);
            bool both = false;
            if (Mathf.Abs(at.z) > RowsFrom && Mathf.Abs(at.z) < 6.2f && Mathf.Abs(at.x) < 1.2f && at.y > -0.5f && at.y < 2f)
            {
                both = true;
                foreach (Lane l in lanes) if (l.side * at.z > 0f && l.racks.Count == 0) both = false;
            }
            Slim(both);
        }

        void Slim(bool on)
        {
            if (on == slim || player == null) return;
            slim = on;
            if (on) { usualRadius = player.radius; usualSkin = player.skinWidth; }
            player.radius = on ? SlimRadius : usualRadius;
            player.skinWidth = on ? SlimSkin : usualSkin;
        }

        void PassAll(Rigidbody body)
        {
            foreach (Lane l in lanes)
                foreach (CargoRack r in l.racks)
                {
                    if (passing.Exists(p => p.body == body && p.rack == r)) continue;
                    passing.Add(new Pass { body = body, rack = r });
                    r.LetPass(body, true);
                }
        }

        // What the player carries in the container goes through the shelves there, until it is out of them again.
        void PassThrough()
        {
            ItemInfo item = inspector != null ? inspector.heldItem : null;
            Rigidbody held = item != null ? item.GetComponent<Rigidbody>() : null;
            if (held != null && Inside(held.position)) PassAll(held);
            bool again = Time.time >= nextPass;                 // Unity forgets it when a shelf is switched off and on
            if (again) nextPass = Time.time + 0.25f;
            for (int i = passing.Count - 1; i >= 0; i--)
            {
                Pass p = passing[i];
                if (p.body == null || p.rack == null) { passing.RemoveAt(i); continue; }
                if (p.body == held || p.rack.Touches(p.body)) { if (again) p.rack.LetPass(p.body, true); continue; }
                p.rack.LetPass(p.body, false);
                passing.RemoveAt(i);
            }
        }

        void ForgetInside()
        {
            foreach (Pass p in passing) if (p.body != null && p.rack != null) p.rack.LetPass(p.body, false);
            passing.Clear();
            spin = 1f;
            tellAt = 0f;
            Slim(false);
        }
    }
}
