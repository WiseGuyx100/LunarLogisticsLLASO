using System;
using System.Collections.Generic;
using LLASO.Loading;
using LLASO.Packing;
using LLASO.Robots;
using LLASO.Sorting;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // Research points and what was bought with them.
    //   One point for every item in the cargo container. It counts the most items that were ever in there at the same time, so taking
    //   something out and loading it again gives nothing. With all 379 items there are 379 points.
    //   Parts that Alpha fixed can be worth one more ("Who's the alpha?" with "Alpha's Instinct"). They are counted the same way.
    //   Before anything is loaded there are a few points for teaching: 3 for every job a robot learned, 1 for every group that Alpha knows and
    //   every CTB size that Bravo knows, and 1 for every CTB that Bravo approved (the first 30).
    //   With Bravo's "nah, imma do my own thing" every point in an inspected CTB is worth 1.5. Half a point waits for the next half.
    public partial class HangarStations
    {
        readonly List<string> known = new List<string>();       // the ids of researched upgrades
        readonly List<string> off = new List<string>();         // the ones of them that are switched off, because they clash with another
        readonly List<string> waiting = new List<string>();     // the ones of those that go on again by themselves when nothing clashes any more
        readonly List<string> free = new List<string>();        // researched with the secret word: they never cost points
        int early;                                              // the most points for teaching so far
        int best;                                               // the most items that were ever in the container
        int bonus;                                              // the most fixed parts that were ever in there
        int inspected;                                          // the most points that were ever in inspected CTBs in there, with that upgrade
        bool unlimited;                                         // the secret word was typed in this saved game
        int gift;                                               // points from LLASO > Give 50 Research Points (test)
        ResearchScreen research;
        HangarRobot celebrated;                                 // the hologram shows the robot that got something new
        float celebrateUntil;

        // For every other script: does the robot have this upgrade?
        public static bool Researched(string id) { return Instance != null && Instance.Active(id); }

        public bool Knows(string id) { return known.Contains(id); }
        public bool Active(string id) { return known.Contains(id) && !off.Contains(id); }

        // Upgrades that can't work together, after "Perkaholic": only one of them is on.
        public List<Upgrade> ClashesWith(Upgrade u) { return ResearchTree.All.FindAll(o => Knows(o.id) && ResearchTree.Clash(u, o)); }
        public bool Switchable(Upgrade u) { return Knows(u.id) && ClashesWith(u).Count > 0; }
        public string Offs { get { return string.Join(" ", off) + early; } }

        public void Toggle(Upgrade u)
        {
            if (!Switchable(u)) return;
            if (Active(u.id)) { off.Add(u.id); BackOn(); } else SwitchOn(u);
            foreach (HangarRobot r in Robots) r.Tune();
        }

        void SwitchOn(Upgrade u)
        {
            off.Remove(u.id);
            waiting.Remove(u.id);
            foreach (Upgrade o in ClashesWith(u)) if (!off.Contains(o.id)) { off.Add(o.id); waiting.Add(o.id); }
            BackOn();
        }

        // What was only switched off because of another one comes back when that one is off.
        void BackOn()
        {
            foreach (string id in waiting.ToArray())
            {
                Upgrade u = ResearchTree.Of(id);
                if (u != null && ClashesWith(u).Exists(o => Active(o.id))) continue;
                waiting.Remove(id);
                off.Remove(id);
            }
        }

        public int BestLoad { get { return best; } }
        public int BonusLoad { get { return bonus; } }
        public int ExtraPoints { get { return bonus + inspected / 2 + early; } }        // on top of one for every item
        public bool Unlimited { get { return unlimited; } }
        public int AllItems { get { return LoadingStation.Instance != null && LoadingStation.Instance.Needed > 0 ? LoadingStation.Instance.Needed : 379; } }

        public int Points
        {
            get
            {
                return Mathf.Max(0, Left);
            }
        }

        int Left
        {
            get
            {
                int left = best + ExtraPoints + gift;
                foreach (string id in known) { Upgrade u = ResearchTree.Of(id); if (u != null && !free.Contains(id)) left -= u.cost; }
                return left;
            }
        }

        // A game where more was researched than there were points for, with the secret word: the last ones were free.
        void NoDebt()
        {
            if (unlimited) return;
            for (int i = known.Count - 1; i >= 0 && Left < 0; i--) if (!free.Contains(known[i])) free.Add(known[i]);
        }

        public bool Open(Upgrade u) { return ResearchTree.Open(u, Knows); }

        // What was bought instead of it, or null.
        public Upgrade ShutBy(Upgrade u) { return ResearchTree.ShutBy(u, Knows); }

        public bool CanResearch(Upgrade u) { return !u.soon && !Knows(u.id) && Open(u) && (unlimited || Points >= u.cost); }

        public bool Research(Upgrade u)
        {
            if (!CanResearch(u)) return false;
            known.Add(u.id);
            if (unlimited) free.Add(u.id);
            SwitchOn(u);                                        // the new one is on, what clashes with it is off
            HangarRobot r = Robots.Find(x => x.Name == u.robot);
            if (r != null) r.Tune();
            celebrated = r;
            return true;
        }

        void CountPoints()
        {
            early = Mathf.Max(early, ForTeaching());
            if (LoadingStation.Instance == null) return;
            best = Mathf.Max(best, LoadingStation.Instance.Loaded);
            bonus = Mathf.Max(bonus, LoadingStation.Instance.BonusLoaded);
            if (Active("bravo-own")) inspected = Mathf.Max(inspected, LoadingStation.Instance.InspectedLoaded);
        }

        const int PerJob = 3, MostApproved = 30;

        static int ForTeaching()
        {
            int n = 0;
            if (CartRobot.Instance != null && CartRobot.Instance.Lesson.known) n += PerJob;
            if (PackRobot.Instance != null && PackRobot.Instance.Lesson.known) n += PerJob;
            if (RackRobot.Instance != null && RackRobot.Instance.Lesson.known) n += PerJob;
            if (GolfRobot.Instance != null && GolfRobot.Instance.Lesson.known) n += PerJob;
            if (BobCrane.Instance != null && BobCrane.Instance.Lesson.known) n += PerJob;
            if (AlphaStation.Instance != null && AlphaStation.Instance.Ready) foreach (Lesson l in AlphaStation.Instance.Lessons.lessons) if (l.known) n++;
            if (BravoStation.Instance != null) foreach (RobotLesson l in BravoStation.Instance.Lessons) if (l.known) n++;
            int approved = 0;
            if (PackingStation.Instance != null) foreach (CtbBag b in PackingStation.Instance.Bags) if (b != null && b.Scanned) approved++;
            return n + Mathf.Min(approved, MostApproved);
        }

        // For the team's own testing: click the point at the top of the tree and type the secret word. Again switches it off.
        public void SwitchUnlimited()
        {
            unlimited = !unlimited;
            NoDebt();
            Debug.Log("Research: unlimited points are " + (unlimited ? "on" : "off") + " in this saved game.");
        }

        // The other packs ask through RobotUpgrades, which doesn't need the hangar.
        static void TellOthers() { RobotUpgrades.Ask = Researched; }

        void OpenResearch()
        {
            if (research == null) research = new ResearchScreen(home, Font, this, ClosePanel);
            shown = research.Show;
            OpenScreen();
        }

        // When the player looks up from the console again.
        void Celebrate()
        {
            if (celebrated == null) return;
            celebrateUntil = Time.time + 8f;
            if (podHologram != null) Sparkle(podHologram.position + Vector3.up * 0.4f, "glow_cyan");
        }

        // Only what is still in the tree. The points of everything else are free again.
        void SetResearch(int bestLoad, int bestBonus, int bestInspected, int extra, List<string> ids, List<string> switchedOff = null, List<string> comesBack = null, List<string> forFree = null, int taught = 0)
        {
            best = bestLoad;
            bonus = bestBonus;
            inspected = bestInspected;
            gift = extra;
            early = taught;
            free.Clear();
            known.Clear();
            if (ids != null) foreach (string id in ids) { Upgrade u = ResearchTree.Of(id); if (u != null && !u.soon && !Knows(id)) known.Add(id); }
            if (forFree != null) foreach (string id in forFree) if (Knows(id)) free.Add(id);
            NoDebt();
            off.Clear();
            waiting.Clear();
            if (switchedOff != null) foreach (string id in switchedOff) { Upgrade u = ResearchTree.Of(id); if (u != null && Switchable(u) && !off.Contains(id)) off.Add(id); }
            if (comesBack != null) foreach (string id in comesBack) if (off.Contains(id)) waiting.Add(id);
            celebrated = null;
            foreach (HangarRobot r in Robots) r.Tune();
        }

        // ---------------------------------------------------------------- for LLASO > ... (test)

        public void GivePoints(int more) { gift += more; }
        public void ForgetResearch() { SetResearch(best, bonus, inspected, 0, null, taught: early); }
    }
}
