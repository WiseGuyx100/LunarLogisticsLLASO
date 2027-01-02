using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // One upgrade in the research tree. Every number starts at 0, which means that it changes nothing.
    public class Upgrade
    {
        public string id;                               // never change it once people have it in their saved game
        public string robot, name, words;               // whose branch, and the two texts on the screen. Red(...) and Yellow(...) color a part of it
        public string picture;                          // Resources/Research/<picture>.png, 16 x 16 pixels
        public int cost;                                // in research points. One item in the container is one point
        public string[] needs = new string[0];          // the ids that have to be researched first. They decide its place in the tree
        public string[] needsOne = new string[0];       // the same, but one of these is enough
        public string[] shuts = new string[0];          // buying this one locks these for good, and everything that needs them
        public bool max;                                // a Max Upgrade: golden, and bigger
        public string[] clashes = new string[0];        // it can't work at the same time as these. Whoever has both switches between them
        public bool always;                             // what it locks stays locked, also with Charlie's "Perkaholic"
        public bool soon;                               // it isn't ready yet: shown, but nobody can buy it
        public string quote = "";                       // a line in red above the words

        // What it does. These work for the five robots that drive (Charlie, Delta, Echo, Foxtrot, Hotel). Anything else, and the
        // robots that don't drive, ask HangarStations.Researched("id") in their own scripts.
        public float speed, work, battery;              // 0.2 = 20% faster driving, faster work, a bigger battery
        public float lessPower;                         // 0.25 = uses 25% less power
        public float sturdy, repair;                    // 1 = breaks down half as often, is repaired twice as fast
        public float view;                              // degrees wider when the player steers it
        public bool lamp, antenna;                      // a headlight, and its name is seen through walls
    }

    public class Branch
    {
        public string robot, job;
        public Color32 color;
    }

    // The whole research tree: nine robots, and the upgrades of each. The screen draws itself from these lists, so a new upgrade is
    // one new entry: its place, the lines and the sizes follow from "needs".
    public static class ResearchTree
    {
        // From top to bottom.
        public static readonly Branch[] Branches =
        {
            new Branch { robot = "Alpha", job = "Scans every supply", color = new Color32(255, 110, 160, 255) },
            new Branch { robot = "Bravo", job = "Inspects the CTBs", color = new Color32(40, 214, 170, 255) },
            new Branch { robot = "Charlie", job = "Helps the other robots", color = new Color32(190, 120, 255, 255) },
            new Branch { robot = "Delta", job = "Moves the carts", color = new Color32(10, 214, 0, 255) },
            new Branch { robot = "Echo", job = "Carries the racks", color = new Color32(43, 185, 222, 255) },
            new Branch { robot = "Foxtrot", job = "Rescues broken robots", color = new Color32(255, 190, 40, 255) },
            new Branch { robot = "Golf", job = "Installs the racks", color = new Color32(214, 232, 80, 255) },
            new Branch { robot = "Hotel", job = "Packs the CTBs", color = new Color32(90, 150, 255, 255) },
            new Branch { robot = "Bob", job = "Lifts what is heavy", color = new Color32(255, 128, 60, 255) },
        };

        public static readonly List<Upgrade> All = Everything();

        static List<Upgrade> Everything()
        {
            List<Upgrade> all = Alpha();
            all.AddRange(Bravo());
            all.AddRange(Charlie());
            all.AddRange(Test());                       // for the robots that have no real upgrades yet
            return all;
        }

        // What these do is in AlphaUpgrades.cs (LLASO_Sorting), under the same ids.
        static List<Upgrade> Alpha()
        {
            return new List<Upgrade>
            {
                new Upgrade { id = "alpha-wolf-1", robot = "Alpha", name = "Alpha Wolf I", picture = "bolt", cost = 3,
                    words = "Feeling confident, Alpha will now scan items 50% faster." },
                new Upgrade { id = "alpha-instinct", robot = "Alpha", name = "Alpha's Instinct", picture = "clipboard", cost = 10,
                    needs = new[] { "alpha-wolf-1" }, shuts = new[] { "alpha-mainframe" },
                    words = "Alpha will now re-order broken parts for you." },
                new Upgrade { id = "alpha-mainframe", robot = "Alpha", name = "Mainframe", picture = "brain", cost = 10,
                    needs = new[] { "alpha-wolf-1" }, shuts = new[] { "alpha-instinct" },
                    words = "Hacking into the mainframe, Alpha now recognizes any item, ridding itself of any additional training. Additionally, scanned items now grant wisdom to the robots who handle them, ridding them of any needed further training." },
                new Upgrade { id = "alpha-wolf-2", robot = "Alpha", name = "Alpha Wolf II", picture = "bolt_blue", cost = 27,
                    needsOne = new[] { "alpha-instinct", "alpha-mainframe" },
                    words = "Finding its place among robots, Alpha will now scan items 150% faster." },
                new Upgrade { id = "alpha-guidance", robot = "Alpha", name = "Alpha's Guidance", picture = "monitor", cost = 40,
                    needs = new[] { "alpha-wolf-2" }, shuts = new[] { "alpha-wolf-3" },
                    words = "Alpha lowers its virtual hand to your aid, now periodically ordering needed parts on its own." },
                new Upgrade { id = "alpha-wolf-3", robot = "Alpha", name = "Alpha Wolf III", picture = "bolts_blue", cost = 40,
                    needs = new[] { "alpha-wolf-2" }, shuts = new[] { "alpha-guidance" },
                    words = "Alpha upgrades its scanners, allowing it to now scan three items at once." },
                new Upgrade { id = "alpha-friend", robot = "Alpha", name = "Your Bestest Friend", picture = "friend", cost = 70, max = true,
                    needs = new[] { "alpha-guidance" },
                    words = "Proving itself trustworthy, Alpha will be granted the ability to automatically order any needed parts for you." },
                new Upgrade { id = "alpha-boss", robot = "Alpha", name = "Who's the alpha?", picture = "crate_wrench", cost = 70, max = true,
                    needs = new[] { "alpha-wolf-3" },
                    quote = "\"You're looking at him, kid.\" - Owen Grady",
                    words = "The Alpha now fixes broken parts by scanning them, and scanning is now instantaneous.\n" +
                            "If \"Alpha's Instinct\" was researched, fixed broken parts now give +1 research point when packed." },
            };
        }

        // What these do is in CtbUpgrades.cs (LLASO_Packing), under the same ids.
        static List<Upgrade> Bravo()
        {
            return new List<Upgrade>
            {
                new Upgrade { id = "bravo-tight", robot = "Bravo", name = "Air Tight", picture = "tape", cost = 3,
                    words = "Inspected CTBs are much lighter." },
                new Upgrade { id = "bravo-nano", robot = "Bravo", name = "Nanomachines, son", picture = "nano", cost = 5,
                    needs = new[] { "bravo-tight" }, shuts = new[] { "bravo-pizza", "bravo-own" },
                    words = "Inspected CTBs grant robots unlimited energy while being held." },
                new Upgrade { id = "bravo-pizza", robot = "Bravo", name = "Pizza Man", picture = "pizza", cost = 5,
                    needs = new[] { "bravo-tight" }, shuts = new[] { "bravo-nano", "bravo-own" },
                    words = "Bravo can continue to scan even when the queue is full." },
                new Upgrade { id = "bravo-own", robot = "Bravo", name = "nah, imma do my own thing", picture = "gear_points", cost = 5,
                    needs = new[] { "bravo-tight" }, shuts = new[] { "bravo-nano", "bravo-pizza" },
                    words = "<color=#FFFFFF>" + Red("Disables the ability for Bravo to inspect automatically") + ", but all inspected CTBs give " + Yellow("1.5x research points") + " when loaded. (Stacks with other point multipliers)</color>" },
                new Upgrade { id = "bravo-vacuum", robot = "Bravo", name = "Vacuum Seal", picture = "bravo_badge", cost = 22,
                    needsOne = new[] { "bravo-nano", "bravo-pizza", "bravo-own" },
                    words = "Inspected CTBs no longer weigh holders down, but instead now speed them up by 1.5x." },
                new Upgrade { id = "bravo-wings", robot = "Bravo", name = "wha...what?", picture = "drone_ctb", cost = 50, max = true,
                    needs = new[] { "bravo-vacuum" }, shuts = new[] { "bravo-adaptive" },
                    words = "Inspected CTBs \u2264 2U can now fly toward the cargo container." },
                new Upgrade { id = "bravo-adaptive", robot = "Bravo", name = "Powering Imagination", picture = "ctb_unknown", cost = 50, max = true,
                    needs = new[] { "bravo-vacuum" }, shuts = new[] { "bravo-wings" },
                    words = "Adds a new CTB type called \"Adaptive.\" This CTB type starts out as a 1U, but upon being filled will continue to grow past its limit endlessly, maximizing efficiency to 100%. Robots prefer this type." },
            };
        }

        // What these do is in CharlieUpgrades.cs, CharlieHands.cs and PlayerBuffs.cs (LLASO_Robots), under the same ids. Perkaholic is in here.
        static List<Upgrade> Charlie()
        {
            return new List<Upgrade>
            {
                new Upgrade { id = "charlie-nullscape", robot = "Charlie", name = "Nullscape", picture = "null_battery", cost = 3,
                    shuts = new[] { "charlie-lieutenant" }, clashes = new[] { "charlie-lieutenant", "charlie-retirement" },
                    words = White("Robots near Charlie now " + Yellow("work at 2x speed") + ", but " + Red("Charlie no longer lends power") + ".") },
                new Upgrade { id = "charlie-lieutenant", robot = "Charlie", name = "Lieutenant", picture = "rank_lieutenant", cost = 3,
                    shuts = new[] { "charlie-nullscape" }, clashes = new[] { "charlie-company" },
                    words = White("Robots near Charlie " + Yellow("slowly recharge their power") + " over time, but " + Red("Charlie no longer speeds up nearby robots") + ".") },
                new Upgrade { id = "charlie-company", robot = "Charlie", name = "LLASO Company", picture = "llaso_badge", cost = 15,
                    needs = new[] { "charlie-nullscape" },
                    words = "Robots near Charlie work an additional 100% faster for every robot near Charlie. Charlie's Range increased and is now visible." },
                new Upgrade { id = "charlie-major", robot = "Charlie", name = "Major", picture = "rank_major", cost = 15,
                    needs = new[] { "charlie-lieutenant" },
                    words = "Motivated by their newfound leader, robots near Charlie will not break down. Charlie's Range increased." },
                new Upgrade { id = "charlie-kill", robot = "Charlie", name = "What doesn't kill you...", picture = "tools_up", cost = 32,
                    needs = new[] { "charlie-company" },
                    words = White("Robots near Charlie " + Yellow("move even faster") + " the closer they are to powering out. " + Red("All robots now require power to function") + ".") },
                new Upgrade { id = "charlie-retirement", robot = "Charlie", name = "Retirement", picture = "battery_storm", cost = 32,
                    needs = new[] { "charlie-major" }, shuts = new[] { "charlie-colonel" },
                    words = "Charlie now overcharges nearby robots once they are past their maximum, <i>indefinitely.</i>" },
                new Upgrade { id = "charlie-colonel", robot = "Charlie", name = "Colonel", picture = "rank_colonel", cost = 32,
                    needs = new[] { "charlie-major" }, shuts = new[] { "charlie-retirement" },
                    words = "Charlie's range is now map-wide." },
                new Upgrade { id = "charlie-one", robot = "Charlie", name = "One for All", picture = "hands", cost = 45,
                    needsOne = new[] { "charlie-kill", "charlie-retirement", "charlie-colonel" },
                    words = "Charlie can now do the tasks of robots in his range." },
                new Upgrade { id = Perkaholic, robot = "Charlie", name = "Perkaholic", picture = "perk_ball", cost = 65, max = true, always = true,
                    needs = new[] { "charlie-one" }, shuts = new[] { "charlie-love" },
                    words = "Research branches no longer lock each other out. Conflicting branches must be activated/de-activated." },
                new Upgrade { id = "charlie-love", robot = "Charlie", name = "Machine Love", picture = "computer_smile", cost = 65, max = true, always = true,
                    needs = new[] { "charlie-one" }, shuts = new[] { Perkaholic },
                    words = "All buffs Charlie applies to robots now apply to you, too." },
            };
        }

        // After this one the locks are gone, for every robot. Upgrades that can't work together say so in "clashes": then only one of
        // them is on, and the player chooses which. A new tree that should keep its locks sets "always".
        public const string Perkaholic = "charlie-perk";

        // Can't these two work at the same time? It doesn't matter which of them says so.
        public static bool Clash(Upgrade a, Upgrade b) { return a != b && (Array.IndexOf(a.clashes, b.id) >= 0 || Array.IndexOf(b.clashes, a.id) >= 0); }

        // Does buying "u" lock things now?
        public static bool Locks(Upgrade u, Func<string, bool> knows) { return u.always || !knows(Perkaholic); }

        // The other words on the screen are a little purple. Next to red and yellow they are white.
        static string White(string words) { return "<color=#FFFFFF>" + words + "</color>"; }
        static string Red(string words) { return "<color=#FF5C5C>" + words + "</color>"; }
        static string Yellow(string words) { return "<color=#FFD23C>" + words + "</color>"; }

        // The biggest letters, up to "most", that show the whole text in a box.
        public static float Fit(string words, float wide, float high, float most)
        {
            var plain = new System.Text.StringBuilder();                // without its colors
            bool inside = false;
            foreach (char c in words) { if (c == '<') inside = true; if (!inside) plain.Append(c); if (c == '>') inside = false; }
            float size = most;
            while (size > 24f && Lines(plain.ToString(), Mathf.FloorToInt(wide / (size * 0.405f))) * size > high) size -= 2f;       // a letter is 0.4 wide
            return size;
        }

        static int Lines(string words, int most)
        {
            int lines = 0;
            foreach (string part in words.Split('\n'))
            {
                int at = 0;
                lines++;
                foreach (string word in part.Split(' '))
                {
                    if (at > 0 && at + 1 + word.Length > most) { lines++; at = word.Length; }
                    else at += word.Length + (at > 0 ? 1 : 0);
                }
            }
            return lines;
        }

        public static Upgrade Of(string id) { return All.Find(u => u.id == id); }
        public static Branch BranchOf(string robot) { return Array.Find(Branches, b => b.robot == robot); }

        // Places for upgrades that come later: they are shown, but nobody can buy them, because they do nothing. A robot that gets its real upgrades leaves this method. Their ids must not
        // start with "test-": then the points that were spent on these come back by themselves.
        static List<Upgrade> Test()
        {
            var all = new List<Upgrade>();
            for (int i = 0; i < Branches.Length; i++)
            {
                if (Branches[i].robot == "Alpha" || Branches[i].robot == "Bravo" || Branches[i].robot == "Charlie") continue;
                string robot = Branches[i].robot, start = "test-" + robot.ToLowerInvariant() + "-";
                Action<int, string, string, int, int[]> add = (number, name, picture, cost, needs) => all.Add(new Upgrade
                {
                    id = start + number, robot = robot, name = name, picture = picture, cost = cost, needs = Array.ConvertAll(needs, n => start + n),
                    soon = true, words = "Coming soon. " + robot + "'s real upgrades aren't ready yet, so this one can't be bought."
                });
                add(1, "Test Bolt", "bolt", 1, new int[0]);
                if (i % 3 == 0)                             // three shapes, so every kind of line can be seen
                {
                    add(2, "Test Heart", "heart", 2, new[] { 1 });
                    add(3, "Test Magnet", "magnet", 3, new[] { 1 });
                    add(4, "Test Battery", "battery", 5, new[] { 2, 3 });
                    add(5, "Test Rocket", "rocket", 10, new[] { 4 });
                }
                else if (i % 3 == 1)
                {
                    add(2, "Test Wheel", "wheel", 2, new[] { 1 });
                    add(3, "Test Shield", "shield", 4, new[] { 2 });
                    add(4, "Test Eye", "eye", 4, new[] { 2 });
                    add(5, "Test Star", "star", 10, new[] { 3, 4 });
                }
                else
                {
                    add(2, "Test Wrench", "wrench", 2, new[] { 1 });
                    add(3, "Test Chip", "chip", 3, new[] { 1 });
                    add(4, "Test Magnet", "magnet", 5, new[] { 2 });
                    add(5, "Test Eye", "eye", 5, new[] { 3 });
                    add(6, "Test Moon", "moon", 10, new[] { 4, 5 });
                }
            }
            return all;
        }

        // In which column it stands: right behind the last thing it needs.
        public static int Column(Upgrade u) { return Column(u, 0); }

        static int Column(Upgrade u, int deep)
        {
            int column = 0;
            if (deep > All.Count) { Debug.LogWarning("Research tree: " + u.id + " needs itself."); return 0; }
            foreach (string n in Before(u))
            {
                Upgrade before = Of(n);
                if (before != null && before.robot == u.robot) column = Mathf.Max(column, Column(before, deep + 1) + 1);
            }
            return column;
        }

        public static IEnumerable<string> Before(Upgrade u)
        {
            foreach (string n in u.needs) yield return n;
            foreach (string n in u.needsOne) yield return n;
        }

        // How many of a robot's upgrades somebody can have in the end, with what was bought already. Some of them lock others out.
        public static int Most(string robot, Func<string, bool> knows)
        {
            List<Upgrade> mine = All.FindAll(u => u.robot == robot);
            long have = 0;
            for (int i = 0; i < mine.Count; i++) if (knows(mine[i].id)) have |= 1L << i;
            return Most(mine, have, knows, new HashSet<long>());
        }

        static int Most(List<Upgrade> mine, long have, Func<string, bool> knows, HashSet<long> seen)
        {
            int most = 0;
            for (int i = 0; i < mine.Count; i++) if ((have & 1L << i) != 0) most++;
            if (!seen.Add(have)) return most;
            Func<string, bool> then = id => { int k = mine.FindIndex(u => u.id == id); return k < 0 ? knows(id) : (have & 1L << k) != 0; };
            for (int i = 0; i < mine.Count; i++)
                if ((have & 1L << i) == 0 && Open(mine[i], then)) most = Mathf.Max(most, Most(mine, have | 1L << i, knows, seen));
            return most;
        }

        // Everything it needs is there, and nothing locks it out.
        public static bool Open(Upgrade u, Func<string, bool> knows)
        {
            if (ShutBy(u, knows) != null) return false;
            foreach (string n in u.needs) if (!knows(n)) return false;
            return u.needsOne.Length == 0 || Array.Exists(u.needsOne, n => knows(n));
        }

        // The researched upgrade that locks this one out for good, or null. Whatever needs a locked one is locked with it.
        public static Upgrade ShutBy(Upgrade u, Func<string, bool> knows) { return ShutBy(u, knows, 0); }

        static Upgrade ShutBy(Upgrade u, Func<string, bool> knows, int deep)
        {
            if (knows(u.id) || deep > All.Count) return null;
            foreach (Upgrade other in All) if (knows(other.id) && Locks(other, knows) && Array.IndexOf(other.shuts, u.id) >= 0) return other;
            foreach (string n in u.needs)
            {
                Upgrade before = Of(n), by = before != null ? ShutBy(before, knows, deep + 1) : null;
                if (by != null) return by;
            }
            Upgrade one = null;
            foreach (string n in u.needsOne)
            {
                Upgrade before = Of(n);
                one = before != null ? ShutBy(before, knows, deep + 1) : null;
                if (one == null) return null;           // this way is still open
            }
            return one;
        }
    }
}
