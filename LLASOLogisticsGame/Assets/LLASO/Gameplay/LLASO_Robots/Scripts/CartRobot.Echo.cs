using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using UnityEngine;

namespace LLASO.Robots
{
    // What Echo asks Delta. Echo does Delta's job too, with what Delta has learned: which cart goes first, how full it is by then, and
    // where it is parked. So the player teaches it only once. RackRobot.Carts is how Echo does it.
    public partial class CartRobot
    {
        static bool Echos(SupplyCart c) { return RackRobot.Instance != null && RackRobot.Instance.Gets(c); }

        // It has nothing to do and would take the next job itself.
        bool IsFree { get { return Works && target == null && loads.Count == 0 && !waitsForBob && !errand && !ComesForCtbs; } }

        // The next cart for Echo, or null when there is none or Delta gets it. "share": how full it has to be, as a part of what Delta waits for.
        public SupplyCart ForEcho(Func<SupplyCart, bool> may, float share)
        {
            if (!lesson.known) return null;
            var all = new List<KeyValuePair<float, SupplyCart>>();
            bool quiet = Time.time - station.LastDrop > LeftOvers, free = IsFree;
            SupplyCart mine = null;                             // Delta takes this one
            float most = 0f;
            foreach (SupplyCart c in station.Carts)
            {
                if (c.Count == 0 || !c.Ready || c == station.Pushed || station.RobotHolds(c) || c == target || Seen(c) == null) continue;
                float score = habits.Score(KindOf(c), c.Filled), until;
                bool now = true;                                // Delta would go now
                if (station.InPlace(c))
                {
                    if (station.IsFull(c)) score += 2f;
                    else if (station.Expects(c)) continue;
                    else if (!quiet && c.Filled < habits.GoesAt * 0.95f)
                    {
                        if (c.Filled < habits.GoesAt * 0.95f * share) continue;
                        now = false;
                    }
                }
                else
                {
                    if (RightPlace(c, c.transform.position) || PlayerAway(c.transform.position) < 5f) continue;
                    score += 1f;
                }
                if (free && now && Time.time >= fullUntil[IsGear(c) ? 1 : 0] && !(later.TryGetValue(c, out until) && Time.time < until) && (mine == null || score > most)) { mine = c; most = score; }
                if (may(c)) all.Add(new KeyValuePair<float, SupplyCart>(score, c));
            }
            SupplyCart best = null;
            float top = 0f;
            foreach (KeyValuePair<float, SupplyCart> k in all) if (k.Value != mine && (best == null || k.Key > top)) { best = k.Value; top = k.Key; }
            return best;
        }

        // Does Delta get the CTBs on the rollers by itself? It takes two.
        public bool GetsCtbs(int waiting) { return ComesForCtbs || waitsForBob || (waiting <= 2 && IsFree && Time.time >= ctbsNotBefore); }

        // The places for that cart, as Delta would try them. The best one first.
        public IEnumerable<Pose2> PlacesFor(SupplyCart c)
        {
            foreach (KeyValuePair<float, Pose2> t in Around(c))
                if (RightPlace(c, t.Value.At(0f)) && (PackRobot.Instance == null || !PackRobot.Instance.NeedsFree(t.Value, c.Made.Outside))) yield return t.Value;
        }

        public string PlaceName(SupplyCart c) { return IsGear(c) ? (toBob ? "to Bob's bay" : "to the cargo container") : "to the packing area"; }
        public string Full(SupplyCart c) { return IsGear(c) ? (toBob ? "Bob's bay is full" : "No room at the container") : "Packing is full"; }
    }
}
