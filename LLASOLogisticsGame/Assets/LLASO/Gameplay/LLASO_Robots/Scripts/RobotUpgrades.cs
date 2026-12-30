using System;
using UnityEngine;

namespace LLASO.Robots
{
    // Does a robot have an upgrade from the research tree? The tree itself is in the robot hangar (LLASO_RobotHangar), which fills
    // in "Ask". Without the hangar nothing is researched, and every robot works the way it always did.
    public static class RobotUpgrades
    {
        public static Func<string, bool> Ask;

        public static bool Has(string id) { return Ask != null && Ask(id); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { Ask = null; }
    }
}
