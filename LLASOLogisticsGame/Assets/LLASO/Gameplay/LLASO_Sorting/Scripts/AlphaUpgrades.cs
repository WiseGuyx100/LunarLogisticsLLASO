using LLASO.Robots;

namespace LLASO.Sorting
{
    // What Alpha's branch of the research tree does. The ids are the ones in ResearchTree.cs (LLASO_RobotHangar).
    public static class AlphaUpgrades
    {
        // 1 = as fast as without any upgrade. 50% faster is 1.5, and 150% faster is 2.5. Wolf II takes the place of Wolf I.
        public static float Speed { get { return RobotUpgrades.Has("alpha-wolf-2") ? 2.5f : RobotUpgrades.Has("alpha-wolf-1") ? 1.5f : 1f; } }

        public static bool OrdersBroken { get { return RobotUpgrades.Has("alpha-instinct"); } }        // Alpha's Instinct
        public static bool KnowsAll { get { return RobotUpgrades.Has("alpha-mainframe"); } }           // Mainframe
        public static bool OrdersParts { get { return RobotUpgrades.Has("alpha-guidance"); } }         // Alpha's Guidance
        public static bool ThreeAtOnce { get { return RobotUpgrades.Has("alpha-wolf-3"); } }           // Alpha Wolf III
        public static bool OrdersDays { get { return RobotUpgrades.Has("alpha-friend"); } }            // Your Bestest Friend
        public static bool Boss { get { return RobotUpgrades.Has("alpha-boss"); } }                    // Who's the alpha?: fixes, and never stops the belt
    }
}
