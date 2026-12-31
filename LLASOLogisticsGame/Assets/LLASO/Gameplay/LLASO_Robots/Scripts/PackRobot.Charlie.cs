using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.Packing;
using UnityEngine;

namespace LLASO.Robots
{
    // Charlie's upgrade "One for All" at the packing benches: the supplies float one by one from the carts into a CTB, also when Hotel
    // never learned it. What goes together and which size it needs is decided the same way as for Hotel.
    public partial class PackRobot
    {
        const float CharlieWaits = 12f;                         // seconds without a new supply: then it packs what is there

        CtbBag charlies;                                        // the one that Charlie packs
        int charlieSaw = -1;
        float charlieSince;

        public CtbBag Charlies { get { return charlies; } }

        // The CTBs and carts are about to be replaced.
        public void CharlieLetsGo() { charlies = null; charlieSaw = -1; }

        public IEnumerator PackForCharlie(CharlieHands hands)
        {
            PackingStation packs = PackingStation.Instance;
            PackingBelt to = PackingBelt.Instance;
            if (packs == null || !packs.Ready || to == null || driver == null) yield break;
            if (packing == null) packing = packs;               // Hotel looks for them a little later
            if (belt == null) belt = to;

            CtbBag begun = Works || charlies != null ? null : Begun();        // from the saved game
            if (begun != null && CharlieHands.Covers(begun.transform.position))
            {
                charlies = begun;
                yield return CharlieSends(hands);
                yield break;
            }

            List<Group> groups = Groups(bag);
            int count = 0;
            foreach (Group g in groups) { g.picks.RemoveAll(p => !CharlieHands.Covers(p.cart.transform.position)); count += g.picks.Count; }
            if (count != charlieSaw) { charlieSaw = count; charlieSince = Time.time; }
            if (count == 0) yield break;
            bool quiet = Time.time - charlieSince > CharlieWaits;
            Group best = null;
            foreach (Group g in groups)
                if (g.picks.Count > 0 && (quiet || g.picks.Count >= packs.ToPack(g.day, g.kind)) && (best == null || g.day > best.day)) best = g;
            if (best == null) yield break;

            int bench = -1, free = 0;                           // one bench always stays free for the player and Hotel
            for (int i = 0; i < packs.Benches; i++) if (packs.IsFree(i)) { free++; if (CharlieHands.Covers(packs.BenchAt(i).position)) bench = i; }
            if (bench < 0 || free < 2) yield break;

            Plan plan = new Plan { group = best, bench = bench };
            yield return ChooseSize(plan);
            if (plan.picks == null || plan.picks.Count == 0) yield break;
            CtbBag b = packs.GetBagAt(bench, plan.size, best.kind, best.day);
            if (b == null) yield break;
            b.ByRobot = true;
            charlies = b;
            string what = "Packing " + best.kind.name;
            while (b != null && charlies == b && !b.Grown) yield return null;                 // it folds open first
            foreach (Pick p in plan.picks)
            {
                if (b == null || !b.IsOpen || charlies != b) break;
                if (p.item == null || !Free(p.cart) || !p.cart.Items().Contains(p.item) || packs.ToPack(p.item.Supply, b.Day) <= 0) continue;     // somebody was faster
                Transform one = p.item.transform;
                Vector3 from = one.position;
                Quaternion turn = one.rotation;
                p.cart.Take(p.item);
                if (!b.PutCarried(p.item)) { p.cart.Put(p.item, false); continue; }
                for (float k = 0f; k < 1f && b != null && p.item != null && charlies == b; )
                {
                    k = Mathf.Min(1f, k + hands.Step / CharlieHands.ItemTakes);
                    Vector3 place;
                    Quaternion lies;
                    b.PlaceOf(p.item, out place, out lies);
                    float s = Mathf.SmoothStep(0f, 1f, k);
                    one.SetPositionAndRotation(Vector3.Lerp(from, b.transform.TransformPoint(place), s) + Vector3.up * (Mathf.Sin(s * Mathf.PI) * 0.8f), Quaternion.Slerp(turn, b.transform.rotation * lies, s));
                    hands.Packs(what, one.position);
                    yield return null;
                }
                if (b != null && p.item != null) b.Release(p.item);
            }
            hands.Packs("", null);
            if (b == null || charlies != b) yield break;
            if (b.Count == 0) { packs.PutAway(b); charlies = null; yield break; }
            yield return CharlieSends(hands);
        }

        // It closes, and floats onto the belt as soon as there is room.
        IEnumerator CharlieSends(CharlieHands hands)
        {
            CtbBag b = charlies;
            b.ReleaseAll();
            float wait = 0f;
            while (b != null && b.Busy) yield return null;
            if (b != null && b.IsOpen) b.Close();
            while (b != null && b.IsOpen && wait < 5f) { wait += Time.deltaTime; yield return null; }
            while (b != null && charlies == b && !b.IsOpen && b.Body.useGravity && packing.BenchOf(b) >= 0 && !belt.Has(b))
            {
                float s = belt.At(b.transform.position);
                if (CharlieHands.Works && !RobotDriver.Halted && belt.Put(b, s, 0.6f))
                {
                    AIHelper.Report(SupportRobot.Name + " packed the " + b.name + " (" + CtbBag.Items(b.Count) + ") and put it on the belt");
                    break;
                }
                hands.Packs("Waiting for room on the belt", null);
                yield return null;
            }
            charlies = null;
        }
    }
}
