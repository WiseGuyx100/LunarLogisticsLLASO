using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // One upgrade in the research tree. Every number starts at 0, which means that it changes nothing.
    public class Upgrade
    {
        public string id;                               // never change it once people have it in their saved game
        public string robot, name, words;               // whose branch, and the two texts on the screen
        public string picture;                          // Resources/Research/<picture>.png, 16 x 16 pixels
        public int cost;                                // in research points. One item in the container is one point
        public string[] needs = new string[0];          // the ids that have to be researched first. They decide its place in the tree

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
    // one new entry in All: the rows, the lines and the sizes follow from "needs".
    public static class ResearchTree
    {
        // From left to right.
        public static readonly Branch[] Branches =
        {
            new Branch { robot = "Alpha", job = "Scans every supply", color = new Color32(255, 110, 160, 255) },
            new Branch { robot = "Bravo", job = "Inspects the CTBs", color = new Color32(40, 214, 170, 255) },
            new Branch { robot = "Bob", job = "Lifts what is heavy", color = new Color32(255, 128, 60, 255) },
            new Branch { robot = "Charlie", job = "Helps the other robots", color = new Color32(190, 120, 255, 255) },
            new Branch { robot = "Delta", job = "Moves the carts", color = new Color32(10, 214, 0, 255) },
            new Branch { robot = "Echo", job = "Carries the racks", color = new Color32(43, 185, 222, 255) },
            new Branch { robot = "Foxtrot", job = "Rescues broken robots", color = new Color32(255, 190, 40, 255) },
            new Branch { robot = "Golf", job = "Installs the racks", color = new Color32(214, 232, 80, 255) },
            new Branch { robot = "Hotel", job = "Packs the CTBs", color = new Color32(90, 150, 255, 255) },
        };

        public static readonly List<Upgrade> All = Test();

        public static Upgrade Of(string id) { return All.Find(u => u.id == id); }
        public static Branch BranchOf(string robot) { return Array.Find(Branches, b => b.robot == robot); }

        // Only to try the tree out: these cost points and do nothing. The real upgrades replace this whole method. Their ids must not
        // start with "test-": then the points that were spent on these come back by themselves.
        static List<Upgrade> Test()
        {
            var all = new List<Upgrade>();
            for (int i = 0; i < Branches.Length; i++)
            {
                string robot = Branches[i].robot, start = "test-" + robot.ToLowerInvariant() + "-";
                Action<int, string, string, int, int[]> add = (number, name, picture, cost, needs) => all.Add(new Upgrade
                {
                    id = start + number, robot = robot, name = name, picture = picture, cost = cost, needs = Array.ConvertAll(needs, n => start + n),
                    words = "A test upgrade. It doesn't change " + robot + " yet."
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

        // In which row it stands: right below the last thing it needs.
        public static int Row(Upgrade u) { return Row(u, 0); }

        static int Row(Upgrade u, int deep)
        {
            int row = 0;
            if (deep > All.Count) { Debug.LogWarning("Research tree: " + u.id + " needs itself."); return 0; }
            foreach (string n in u.needs)
            {
                Upgrade before = Of(n);
                if (before != null && before.robot == u.robot) row = Mathf.Max(row, Row(before, deep + 1) + 1);
            }
            return row;
        }
    }
}
