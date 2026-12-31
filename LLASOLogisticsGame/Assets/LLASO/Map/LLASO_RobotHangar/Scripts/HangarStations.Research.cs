using System;
using System.Collections.Generic;
using LLASO.Loading;
using LLASO.Robots;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // Research points and what was bought with them.
    //   One point for every item in the cargo container. It counts the most items that were ever in there at the same time, so taking
    //   something out and loading it again gives nothing. With all 379 items there are 379 points.
    //   Parts that Alpha fixed can be worth one more ("Who's the alpha?" with "Alpha's Instinct"). They are counted the same way.
    //   With Bravo's "nah, imma do my own thing" every point in an inspected CTB is worth 1.5. Half a point waits for the next half.
    public partial class HangarStations
    {
        readonly List<string> known = new List<string>();       // the ids of researched upgrades
        readonly List<string> off = new List<string>();         // the ones of them that are switched off, because they clash with another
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
        public string Offs { get { return string.Join(" ", off); } }

        public void Toggle(Upgrade u)
        {
            if (!Switchable(u)) return;
            if (Active(u.id)) off.Add(u.id); else SwitchOn(u);
            foreach (HangarRobot r in Robots) r.Tune();
        }

        void SwitchOn(Upgrade u)
        {
            off.Remove(u.id);
            foreach (Upgrade o in ClashesWith(u)) if (!off.Contains(o.id)) off.Add(o.id);
        }

        public int BestLoad { get { return best; } }
        public int BonusLoad { get { return bonus; } }
        public int ExtraPoints { get { return bonus + inspected / 2; } }        // on top of one for every item
        public bool Unlimited { get { return unlimited; } }
        public int AllItems { get { return LoadingStation.Instance != null && LoadingStation.Instance.Needed > 0 ? LoadingStation.Instance.Needed : 379; } }

        public int Points
        {
            get
            {
                int left = best + ExtraPoints + gift;
                foreach (string id in known) { Upgrade u = ResearchTree.Of(id); if (u != null) left -= u.cost; }
                return Mathf.Max(0, left);
            }
        }

        public bool Open(Upgrade u) { return ResearchTree.Open(u, Knows); }

        // What was bought instead of it, or null.
        public Upgrade ShutBy(Upgrade u) { return ResearchTree.ShutBy(u, Knows); }

        public bool CanResearch(Upgrade u) { return !Knows(u.id) && Open(u) && (unlimited || Points >= u.cost); }

        public bool Research(Upgrade u)
        {
            if (!CanResearch(u)) return false;
            known.Add(u.id);
            SwitchOn(u);                                        // the new one is on, what clashes with it is off
            HangarRobot r = Robots.Find(x => x.Name == u.robot);
            if (r != null) r.Tune();
            celebrated = r;
            return true;
        }

        void CountPoints()
        {
            if (LoadingStation.Instance == null) return;
            best = Mathf.Max(best, LoadingStation.Instance.Loaded);
            bonus = Mathf.Max(bonus, LoadingStation.Instance.BonusLoaded);
            if (Active("bravo-own")) inspected = Mathf.Max(inspected, LoadingStation.Instance.InspectedLoaded);
        }

        // For the team's own testing: click the point at the top of the tree and type the secret word. Again switches it off.
        public void SwitchUnlimited()
        {
            unlimited = !unlimited;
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
        void SetResearch(int bestLoad, int bestBonus, int bestInspected, int extra, List<string> ids, List<string> switchedOff = null)
        {
            best = bestLoad;
            bonus = bestBonus;
            inspected = bestInspected;
            gift = extra;
            known.Clear();
            if (ids != null) foreach (string id in ids) if (ResearchTree.Of(id) != null && !Knows(id)) known.Add(id);
            off.Clear();
            if (switchedOff != null) foreach (string id in switchedOff) { Upgrade u = ResearchTree.Of(id); if (u != null && Switchable(u) && !off.Contains(id)) off.Add(id); }
            celebrated = null;
            foreach (HangarRobot r in Robots) r.Tune();
        }

        // ---------------------------------------------------------------- for LLASO > ... (test)

        public void GivePoints(int more) { gift += more; }
        public void ForgetResearch() { SetResearch(best, bonus, inspected, 0, null); }
    }
}
