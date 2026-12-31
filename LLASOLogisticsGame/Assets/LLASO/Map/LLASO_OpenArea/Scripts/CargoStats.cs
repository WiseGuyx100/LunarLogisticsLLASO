using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLASO.OpenArea
{
    // One shared place for the live cargo numbers that the screens around the container show.
    //
    // Two ways to fill it:
    //  1. Leave a CargoStatsFeed in the scene (the builder adds one). It reads the team's RackBuilder slots,
    //     the ItemInfo boxes inside the CargoGrid and the ManifestManager day on its own.
    //  2. Or push numbers from gameplay code yourself, then untick "Read From Scene" on the feed:
    //         CargoStats.SetZone("EVA GEAR", stored, total);
    //         CargoStats.boxesStored = 12; CargoStats.boxesTotal = 60;
    //         CargoStats.status = "EVA-01 STORED";
    //         CargoStats.Notify();   // screens redraw right away
    public static class CargoStats
    {
        public struct Zone
        {
            public string name;
            public int stored, total;
            public float Fraction { get { return total > 0 ? Mathf.Clamp01((float)stored / total) : 0f; } }
        }

        public static int boxesStored, boxesTotal;
        public static int unitsStored, unitsTotal;
        public static int day = 1, totalDays = 14;
        public static int emergencyLeft;          // day-0 boxes not stored yet
        public static string status = "AWAITING MANIFEST";
        public static string lastItem = "";
        public static bool hasData;               // false until something reports real numbers

        static readonly List<Zone> zones = new List<Zone>();
        public static IReadOnlyList<Zone> Zones { get { return zones; } }

        public static event Action Changed;
        public static int Version { get; private set; }

        public static float LoadFraction { get { return boxesTotal > 0 ? Mathf.Clamp01((float)boxesStored / boxesTotal) : 0f; } }

        public static void SetZone(string name, int stored, int total)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i].name != name) continue;
                zones[i] = new Zone { name = name, stored = stored, total = total };
                return;
            }
            zones.Add(new Zone { name = name, stored = stored, total = total });
        }

        public static void ClearZones() { zones.Clear(); }

        // The numbers are counted again all the time. Only when one of them is another one do the screens redraw.
        public static void Notify()
        {
            int now = Numbers();
            if (Version > 0 && now == told) return;
            told = now;
            Version++;
            if (Changed != null) Changed();
        }

        static int told;

        static int Numbers()
        {
            unchecked
            {
                int n = 17;
                foreach (int i in new[] { boxesStored, boxesTotal, unitsStored, unitsTotal, day, totalDays, emergencyLeft, hasData ? 1 : 0 }) n = n * 31 + i;
                n = (n * 31 + (status ?? "").GetHashCode()) * 31 + (lastItem ?? "").GetHashCode();
                foreach (Zone z in zones) n = ((n * 31 + (z.name ?? "").GetHashCode()) * 31 + z.stored) * 31 + z.total;
                return n;
            }
        }

        public static void ResetAll()
        {
            boxesStored = boxesTotal = unitsStored = unitsTotal = emergencyLeft = 0;
            day = 1; totalDays = 14;
            status = "AWAITING MANIFEST";
            lastItem = "";
            hasData = false;
            zones.Clear();
            Notify();
        }

        // Domain reload can be off in Enter Play Mode settings, so start every play session clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            Changed = null;
            boxesStored = boxesTotal = unitsStored = unitsTotal = emergencyLeft = 0;
            day = 1; totalDays = 14;
            status = "AWAITING MANIFEST";
            lastItem = "";
            hasData = false;
            zones.Clear();
            Version = 0;
        }
    }
}
