using UnityEngine;

namespace LLASO.Robots
{
    // What Charlie's branch of the research tree does, and all its numbers. The ids are the ones in ResearchTree.cs (LLASO_RobotHangar).
    // Two of them can be switched off again after "Perkaholic": then Has says no.
    public static class CharlieUpgrades
    {
        // ---- the numbers to play with ----
        public const float Alone = 0.7f;                        // how fast every robot works without Charlie. 1 is the speed from before
        public const float Faster = 1.5f;                       // next to Charlie, times that
        public const float Twice = 2f;                          // the same with Nullscape
        public const float PerRobot = 1f;                       // LLASO Company: this much more for every robot that is near Charlie
        public const float Near = 9f, Far = 14f;                // metres. Far with LLASO Company or Major
        public const float RechargeMinutes = 3f;                // Lieutenant: an empty battery is full after that
        public const float OverchargeMinutes = 1f;              // the same with Retirement, and it goes on after 100%
        public const float Desperate = 1f;                      // What doesn't kill you...: this much faster with an empty battery. 1 = twice as fast

        static bool Has(string id) { return RobotUpgrades.Has("charlie-" + id); }

        public static bool Nullscape { get { return Has("nullscape"); } }           // works at 2x, lends no power
        public static bool Lieutenant { get { return Has("lieutenant"); } }         // recharges them, makes nobody faster
        public static bool Company { get { return Has("company"); } }               // LLASO Company: faster for every robot that is there
        public static bool Major { get { return Has("major"); } }                   // nobody breaks down there
        public static bool Kill { get { return Has("kill"); } }                     // What doesn't kill you...: the emptier, the quicker they drive. Everybody needs power
        public static bool Retirement { get { return Has("retirement"); } }         // past 100%
        public static bool Colonel { get { return Has("colonel"); } }               // everywhere
        public static bool OneForAll { get { return Has("one"); } }                 // does the others' jobs (CharlieHands)
        public static bool MachineLove { get { return Has("love"); } }              // the player gets it all too (PlayerBuffs)

        public static float Reach { get { return Colonel ? 100000f : Company || Major ? Far : Near; } }
        public static bool ShowsReach { get { return !Colonel && (Company || Major); } }
        public static bool Lends { get { return !Nullscape; } }
        public static bool Recharges { get { return Lieutenant || Retirement; } }

        // How many times as fast they work next to Charlie. "robots": how many are there.
        public static float Work(int robots)
        {
            if (Lieutenant) return 1f;
            return (Nullscape ? Twice : Faster) + (Company ? PerRobot * robots : 0f);
        }

        // Of a normal battery, in every second.
        public static float RechargeSpeed { get { return Recharges ? 1f / (60f * (Retirement ? OverchargeMinutes : RechargeMinutes)) : 0f; } }
    }
}
