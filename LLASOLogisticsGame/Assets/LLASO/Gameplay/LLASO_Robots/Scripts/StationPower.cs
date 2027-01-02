using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Saving;
using LLASO.Sorting;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Robots
{
    // Batteries for the four robots that never drive to a charger: Alpha, Bravo, Golf and Bob. They only need them after Charlie's
    // upgrade "What doesn't kill you...", and start with full ones then. The player brings a spare battery from the hangar
    // (HangarStations) when one runs out. Without power they stand still.
    // SupportRobot adds this when the game starts.
    public class StationPower : MonoBehaviour
    {
        // ---- the numbers to play with ----
        const float WorkMinutes = 5f;                           // how long a full battery lasts while the robot works
        const float Waiting = 0.15f;                            // how fast it runs down while the robot only waits
        const float TellAgain = 75f;                            // seconds: an empty one says it again
        const float LowAt = 0.2f;                               // then it says so

        public class Cell
        {
            public string name;
            public float level = 1f;                            // 1 is full. More than that after Charlie's "Retirement"
            public Func<bool> there, busy;
            public Func<Vector3> at;
            public Func<Ray, float, float> distance;            // how far away it is when the player looks at it
            public bool toldLow, toldEmpty;
            public float toldAt;
            public bool Empty { get { return level <= 0f; } }
            public bool Low { get { return level <= LowAt; } }
            public void Fill() { level = Mathf.Max(1f, level); toldLow = toldEmpty = false; }
        }

        public static StationPower Instance { get; private set; }
        public readonly List<Cell> cells = new List<Cell>();

        // Do they need batteries at all?
        public static bool On { get { return Instance != null && CharlieUpgrades.Kill; } }
        public static Cell Of(string name) { return Instance != null ? Instance.cells.Find(c => c.name == name) : null; }
        public static bool Empty(string name) { if (!On) return false; Cell c = Of(name); return c != null && c.Empty; }
        // Times its speed.
        public static float Factor(string name) { return Empty(name) ? 0f : 1f; }
        public const string Words = "Out of power";

        [Serializable] class Memory { public List<string> names = new List<string>(); public List<float> levels = new List<float>(); }

        void Awake()
        {
            Instance = this;
            cells.Add(new Cell { name = "Alpha", there = () => AlphaStation.Instance != null && AlphaStation.Instance.Ready, at = () => DeliveryManager.Instance.InspectionPoint,
                busy = () => DeliveryManager.Instance.UnderAlpha() != null, distance = (v, r) => AlphaStation.Instance.Distance(v, r) });
            cells.Add(new Cell { name = BravoStation.Name, there = () => BravoStation.Instance != null && PackingBelt.Instance != null, at = () => PackingBelt.Instance.Scanner,
                busy = () => PackingBelt.Instance.Scanning, distance = (v, r) => BravoStation.Instance.Away(v, r) });
            cells.Add(new Cell { name = GolfRobot.Name, there = () => GolfRobot.Instance != null, at = () => GolfRobot.Instance.Place,
                busy = () => GolfRobot.Instance.Works && GolfRobot.Instance.Doing != "", distance = (v, r) => GolfRobot.Instance.Distance(v, r) });
            cells.Add(new Cell { name = BobCrane.Name, there = () => BobCrane.Instance != null, at = () => BobCrane.Instance.Hook,
                busy = () => BobCrane.Instance.IsControlled || !BobCrane.Instance.NothingToDo, distance = (v, r) => BobCrane.Instance.Distance(v, r) });
        }

        void Start() { GameSave.Also("StationPower", Save, Load); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        string Save()
        {
            var m = new Memory();
            foreach (Cell c in cells) { m.names.Add(c.name); m.levels.Add(c.level); }
            return JsonUtility.ToJson(m);
        }

        // Nothing saved: all full.
        void Load(string text)
        {
            Memory m = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<Memory>(text);
            foreach (Cell c in cells)
            {
                int i = m != null && m.names != null && m.levels != null ? m.names.IndexOf(c.name) : -1;
                c.level = i >= 0 && i < m.levels.Count ? Mathf.Max(0f, m.levels[i]) : 1f;
                c.toldLow = c.Low;
                c.toldEmpty = c.Empty;
            }
        }

        void Update()
        {
            if (!On || RobotDriver.Halted) return;
            foreach (Cell c in cells)
            {
                if (!c.there()) continue;
                c.level = Mathf.Max(0f, c.level - Time.deltaTime * (c.busy() ? 1f : Waiting) / (WorkMinutes * 60f));
                if (c.level > LowAt) c.toldLow = false;
                if (!c.Empty) c.toldEmpty = false;
                if (c.Empty && (!c.toldEmpty || Time.time - c.toldAt > TellAgain || Time.time < c.toldAt)) { c.toldEmpty = c.toldLow = true; c.toldAt = Time.time; Tell(c.name + " is out of power! Bring it a battery from the hangar."); }
                else if (c.Low && !c.toldLow) { c.toldLow = true; Tell(c.name + " runs low. It needs a battery from the hangar soon."); }
            }
        }

        static void Tell(string words) { if (CartStation.Instance != null) CartStation.Instance.Tell(words, 6f); }

        // The one that the player looks at, or null.
        public static Cell LookedAt(Ray view, float reach, out float distance)
        {
            distance = float.PositiveInfinity;
            Cell found = null;
            if (!On) return null;
            foreach (Cell c in Instance.cells)
            {
                if (!c.there()) continue;
                float d = c.distance(view, reach);
                if (d >= distance) continue;
                distance = d;
                found = c;
            }
            return found;
        }
    }
}
