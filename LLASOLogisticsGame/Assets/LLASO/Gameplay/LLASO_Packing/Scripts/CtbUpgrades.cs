using System.Collections.Generic;
using LLASO.Robots;
using UnityEngine;

namespace LLASO.Packing
{
    // What a CTB weighs for whoever carries it, and Bravo's upgrades from the research tree (their prices and texts are in
    // ResearchTree.cs, under the same ids). Everything here is about closed CTBs. "Inspected" is one that Bravo let through.
    // The real weight never changes: the racks, the balance and the labels go on counting that one.
    public static class CtbUpgrades
    {
        // ---- the numbers to play with ----
        const float Awkward = 3f;               // kg on top of the real weight: even an almost empty 1U is felt
        const float Tight = 0.5f;               // Air Tight: what is left of the weight
        public const float Quick = 1.5f;        // Vacuum Seal: so much faster
        public const float DeltaHalf = 70f, BobHalf = 300f, EchoHalf = 700f, EchoCtbHalf = 210f;       // Echo: with racks, and with CTBs on its back.
        // with this many kg they go half as fast
        const float SlowestRobot = 0.4f;

        public static bool AirTight { get { return RobotUpgrades.Has("bravo-tight"); } }
        public static bool Nanomachines { get { return RobotUpgrades.Has("bravo-nano"); } }
        public static bool PizzaMan { get { return RobotUpgrades.Has("bravo-pizza"); } }
        public static bool OwnThing { get { return RobotUpgrades.Has("bravo-own"); } }
        public static bool VacuumSeal { get { return RobotUpgrades.Has("bravo-vacuum"); } }
        public static bool Wings { get { return RobotUpgrades.Has("bravo-wings"); } }
        public static bool Adaptive { get { return RobotUpgrades.Has("bravo-adaptive"); } }

        // The part of its weight that is still felt.
        public static float Share(CtbBag b) { return b == null || !b.Scanned ? 1f : VacuumSeal ? 0f : AirTight ? Tight : 1f; }

        // It lifts whoever holds it.
        public static bool Lifts(CtbBag b) { return b != null && b.Scanned && VacuumSeal; }

        // The kg that somebody feels who carries this. Anything that isn't a CTB feels like what it weighs.
        public static float Felt(Rigidbody body)
        {
            CtbBag b = body != null ? body.GetComponent<CtbBag>() : null;
            return b == null ? (body != null ? body.mass : 0f) : (b.Body.mass + Awkward) * Share(b);
        }

        // The part of its normal speed that a robot has with these CTBs. "half" is the weight that halves it.
        public static float Pace(IEnumerable<CtbBag> carried, float half)
        {
            float felt = 0f, light = 0f, all = 0f;
            foreach (CtbBag b in carried)
            {
                if (b == null) continue;
                felt += (b.Body.mass + Awkward) * Share(b);
                all += b.Body.mass;
                if (Lifts(b)) light += b.Body.mass;
            }
            return Pace(felt, all > 0f ? light / all : 0f, half);
        }

        // "lifted" is the part of the load that lifts instead of weighing: 1 = all of it.
        public static float Pace(float felt, float lifted, float half)
        {
            return Mathf.Lerp(Mathf.Max(SlowestRobot, 1f / (1f + felt / half)), Quick, lifted);
        }

        // Which one a robot takes first: the latest day, then an Adaptive one, then the one in front.
        public static bool Before(CtbBag a, CtbBag b)
        {
            return a.Day != b.Day ? a.Day > b.Day : a.Kind.adaptive && !b.Kind.adaptive;
        }

        public static List<CtbBag> InOrder(List<CtbBag> all)
        {
            var sorted = new List<CtbBag>();
            foreach (CtbBag b in all)
            {
                int at = sorted.FindIndex(o => Before(b, o));
                if (at < 0) sorted.Add(b); else sorted.Insert(at, b);
            }
            return sorted;
        }
    }
}
