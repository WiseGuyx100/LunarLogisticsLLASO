using System.Collections.Generic;
using LLASO.Loading;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // Research points and what was bought with them.
    //   One point for every item in the cargo container. It counts the most items that were ever in there at the same time, so taking
    //   something out and loading it again gives nothing. With all 379 items there are 379 points.
    public partial class HangarStations
    {
        readonly List<string> known = new List<string>();       // the ids of researched upgrades
        int best;                                               // the most items that were ever in the container
        int gift;                                               // points from LLASO > Give 50 Research Points (test)
        ResearchScreen research;
        HangarRobot celebrated;                                 // the hologram shows the robot that got something new
        float celebrateUntil;

        // For every other script: does the robot have this upgrade?
        public static bool Researched(string id) { return Instance != null && Instance.Knows(id); }

        public bool Knows(string id) { return known.Contains(id); }
        public int BestLoad { get { return best; } }
        public int AllItems { get { return LoadingStation.Instance != null && LoadingStation.Instance.Needed > 0 ? LoadingStation.Instance.Needed : 379; } }

        public int Points
        {
            get
            {
                int left = best + gift;
                foreach (string id in known) { Upgrade u = ResearchTree.Of(id); if (u != null) left -= u.cost; }
                return Mathf.Max(0, left);
            }
        }

        public bool Open(Upgrade u)
        {
            foreach (string n in u.needs) if (!Knows(n)) return false;
            return true;
        }

        public bool CanResearch(Upgrade u) { return !Knows(u.id) && Open(u) && Points >= u.cost; }

        public bool Research(Upgrade u)
        {
            if (!CanResearch(u)) return false;
            known.Add(u.id);
            HangarRobot r = Robots.Find(x => x.Name == u.robot);
            if (r != null) r.Tune();
            celebrated = r;
            return true;
        }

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
        void SetResearch(int bestLoad, int extra, List<string> ids)
        {
            best = bestLoad;
            gift = extra;
            known.Clear();
            if (ids != null) foreach (string id in ids) if (ResearchTree.Of(id) != null && !Knows(id)) known.Add(id);
            celebrated = null;
            foreach (HangarRobot r in Robots) r.Tune();
        }

        // ---------------------------------------------------------------- for LLASO > ... (test)

        public void GivePoints(int more) { gift += more; }
        public void ForgetResearch() { SetResearch(best, 0, null); }
    }
}
