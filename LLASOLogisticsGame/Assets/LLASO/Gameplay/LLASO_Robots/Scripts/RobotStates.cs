using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Packing;
using LLASO.Saving;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Robots
{
    // Where every robot is, what it is doing, how full its battery is, and whether it broke down: for the saved game (LLASO_Save).
    // Every robot adds what only it knows with RobotPower.keep and RobotPower.back.
    public static class RobotStates
    {
        public static List<RobotState> Write()
        {
            var all = new List<RobotState>();
            foreach (RobotPower p in RobotPower.All)
            {
                if (p.Robot == null) continue;
                RobotState s = new RobotState { name = p.Name, at = p.Robot.position, turn = p.Robot.eulerAngles.y, level = p.Level };
                Breakable b = Breakdowns.Broken;
                if (b != null && b.robot == p.Robot) b.Write(s);
                if (p.keep != null) p.keep(s);
                all.Add(s);
            }
            if (BobCrane.Instance != null) all.Add(BobCrane.Instance.Where());
            return all;
        }

        // Call this when everything else of the saved game stands in its place. It returns the ones that aren't there yet.
        public static List<RobotState> Read(List<RobotState> all)
        {
            var late = new List<RobotState>();
            if (all == null) return late;
            foreach (RobotState s in all)
            {
                if (s.name == BobCrane.Name)
                {
                    if (BobCrane.Instance != null) BobCrane.Instance.StandAt(s);
                    continue;
                }
                RobotPower p = RobotPower.Of(s.name);
                if (p == null || p.Robot == null) { late.Add(s); continue; }
                if (p.Steered) continue;
                p.Has(s.level);
                Breakable b = Breakdowns.Find(s.name);
                if (s.broken && b != null && Breakdowns.Instance != null) { Breakdowns.Instance.Again(b, s); continue; }
                Physics.SyncTransforms();
                if (s.name == RackRobot.Name && RackRobot.Instance != null && RackRobot.Instance.Riding > 0) { }          // the racks on its back brought it there already
                else if (IsReal(s.at.x + s.at.y + s.at.z + s.turn)) p.PutNear(new Pose2(s.at.x, s.at.z, s.turn), s.at.y);
                else p.PutNear(p.Station, p.Ground);
                if (p.back != null) p.back(s);
            }
            Physics.SyncTransforms();
            return late;
        }

        // A new mission: every robot starts at its station.
        public static void Home()
        {
            foreach (RobotPower p in RobotPower.All) if (p.Robot != null && !p.Steered) p.PutNear(p.Station, p.Ground);
            Physics.SyncTransforms();
        }

        static bool IsReal(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }

        // What stood at that place when the game was saved.
        public static SupplyCart CartAt(Vector3 at)
        {
            if (CartStation.Instance != null) foreach (SupplyCart c in CartStation.Instance.Carts) if (Flat(c.transform.position - at) < 0.1f) return c;
            return null;
        }

        public static CtbBag CtbAt(Vector3 at)
        {
            if (PackingStation.Instance != null) foreach (CtbBag b in PackingStation.Instance.Bags) if (b != null && !b.IsOpen && (b.transform.position - at).magnitude < 0.05f) return b;
            return null;
        }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }
    }
}
