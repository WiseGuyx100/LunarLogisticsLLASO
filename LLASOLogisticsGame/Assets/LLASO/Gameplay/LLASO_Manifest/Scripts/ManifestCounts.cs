using System.Collections.Generic;
using LLASO.Orders;
using UnityEngine;

namespace LLASO.Manifest
{
    // One item on one day of the mission, and how far it has come.
    public class ManifestLine
    {
        public Supply supply;
        public int day;
        public int ordered, arrived, sorted, packed, loaded;
        public int inOpenCtb;       // packed, but that CTB isn't closed yet

        public int Needed { get { return supply.days[day]; } }
        public bool ToPack { get { return ManifestCounts.Packing && supply.NeedsCtb; } }
        public bool Done { get { return loaded >= Needed; } }
        public int Ready { get { return ToPack ? packed - inOpenCtb : sorted; } }       // could go in the container now, or is there already
    }

    public class ManifestDay
    {
        public int day;
        public readonly List<ManifestLine> lines = new List<ManifestLine>();
        public int needed, ready, loaded;

        public bool Ready { get { return ready >= needed; } }
        public bool Loaded { get { return loaded >= needed; } }
    }

    // Counts every item of the shop's catalog, day by day. Nothing is remembered between two counts, so it can't drift away
    // from what is really lying around in the game.
    //   ordered = ordered in the shop
    //   arrived = off the truck
    //   packed  = in a CTB for this day
    //   loaded  = put down inside the cargo container (CargoGrid), after Alpha let it through. What belongs in a CTB only
    //             counts in a closed one.
    // A CTB has a day of its own. Everything else goes to the first day that still misses one, from day 14 down.
    public class ManifestCounts
    {
        // The packing station (LLASO_Packing) sets this. Without it nothing has to be packed, and the tablet shows "-".
        public static bool Packing;

        // The rolling racks (LLASO_Loading) set this. With them only what stands on a rack counts as loaded.
        public static System.Func<SupplyItem, bool> OnRack;

        // Is it in a CTB that Bravo inspected? The packing station sets this too.
        public static System.Func<SupplyItem, bool> IsInspected;

        // The same item on all days together.
        class Kind
        {
            public Supply supply;
            public readonly ManifestLine[] lines = new ManifestLine[MissionDays.Count + 1];
            public int arrived, sorted, allLoaded;
            public readonly int[] packed = new int[MissionDays.Count + 1], open = new int[MissionDays.Count + 1], loaded = new int[MissionDays.Count + 1];

            public void Clear()
            {
                arrived = sorted = allLoaded = 0;
                System.Array.Clear(packed, 0, packed.Length);
                System.Array.Clear(open, 0, open.Length);
                System.Array.Clear(loaded, 0, loaded.Length);
            }
        }

        public readonly List<ManifestDay> days = new List<ManifestDay>();
        public int Needed { get; private set; }
        public int Loaded { get; private set; }
        public int Bonus { get; private set; }          // loaded ones that Alpha fixed. Each is worth one more research point
        public int Inspected { get; private set; }      // the points of all loaded ones in CTBs that Bravo inspected

        // Packing and loading both go from day 14 down, the order of "days". 0 = nothing left to do.
        public int DayToPack { get { ManifestDay d = days.Find(x => !x.Ready); return d != null ? d.day : 0; } }
        public int DayToLoad { get { ManifestDay d = days.Find(x => !x.Loaded); return d != null ? d.day : 0; } }

        readonly Dictionary<string, Kind> byId = new Dictionary<string, Kind>();
        readonly GridContainer container;

        public ManifestCounts(TextAsset catalog, GridContainer container)
        {
            this.container = container;
            foreach (int d in MissionDays.InOrder) days.Add(new ManifestDay { day = d });
            foreach (Supply s in SupplyCatalog.Read(catalog))
            {
                if (s.needed <= 0) continue;
                Kind kind = byId[s.id] = new Kind { supply = s };
                Needed += s.needed;
                foreach (ManifestDay d in days)
                {
                    if (s.days[d.day] == 0) continue;
                    d.lines.Add(kind.lines[d.day] = new ManifestLine { supply = s, day = d.day });
                    d.needed += s.days[d.day];
                }
            }
            days.RemoveAll(d => d.lines.Count == 0);
        }

        public void Refresh()
        {
            foreach (Kind k in byId.Values) k.Clear();
            Bonus = Inspected = 0;
            List<Collider> trucks = Trucks();               // supplies in a closed CTB are switched off, so those are included
            foreach (SupplyItem item in UnityEngine.Object.FindObjectsByType<SupplyItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Kind k;
                if (item.Gone || !byId.TryGetValue(item.id, out k) || InTruck(item, trucks)) continue;
                k.arrived++;
                if (item.Approved) k.sorted++;
                bool isLoaded = IsLoaded(item);
                if (isLoaded) k.allLoaded++;
                if (isLoaded && item.bonus) Bonus++;
                if (isLoaded && IsInspected != null && IsInspected(item)) Inspected += item.bonus ? 2 : 1;
                if (item.Day == 0) continue;
                k.packed[item.Day]++;
                if (item.Carrier == null) k.open[item.Day]++;
                if (isLoaded) k.loaded[item.Day]++;
            }

            DeliveryManager deliveries = DeliveryManager.Instance;
            foreach (Kind k in byId.Values)
            {
                Supply s = k.supply;
                int[] loaded = MissionDays.Share(s, k.allLoaded, k.loaded);
                var have = new int[MissionDays.Count + 1];                              // these belong to a day already
                for (int d = 1; d < have.Length; d++) have[d] = Mathf.Max(k.packed[d], loaded[d]);
                int[] sorted = MissionDays.Share(s, k.sorted, have);
                int[] arrived = MissionDays.Share(s, k.arrived, sorted);
                int[] ordered = MissionDays.Share(s, deliveries != null ? deliveries.Ordered(s.id) : 0, arrived);
                foreach (ManifestLine l in k.lines)
                {
                    if (l == null) continue;
                    l.ordered = ordered[l.day];
                    l.arrived = arrived[l.day];
                    l.sorted = sorted[l.day];
                    l.packed = k.packed[l.day];
                    l.inOpenCtb = k.open[l.day];
                    l.loaded = loaded[l.day];
                }
            }

            Loaded = 0;
            foreach (ManifestDay d in days)
            {
                d.ready = d.loaded = 0;
                foreach (ManifestLine l in d.lines)
                {
                    d.ready += Mathf.Min(l.Ready, l.Needed);
                    d.loaded += Mathf.Min(l.loaded, l.Needed);      // spares don't make up for something else
                }
                Loaded += d.loaded;
            }
        }

        // The closest one that is packed for this day or not packed yet. If there is none, one that is loaded or for another day.
        // Null when none has arrived.
        public SupplyItem Nearest(string id, int day, Vector3 from)
        {
            List<Collider> trucks = Trucks();
            SupplyItem best = null;
            float bestScore = float.PositiveInfinity;
            foreach (SupplyItem item in UnityEngine.Object.FindObjectsByType<SupplyItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (item.Gone || item.id != id || InTruck(item, trucks)) continue;
                float score = Vector3.Distance(item.transform.position, from) + (IsLoaded(item) ? 100000f : 0f) + (item.Day > 0 && item.Day != day ? 1000000f : 0f);
                if (score >= bestScore) continue;
                bestScore = score;
                best = item;
            }
            return best;
        }

        bool IsLoaded(SupplyItem item)
        {
            if (container == null || !item.Approved || item.Held || !container.IsInside(item.Place)) return false;
            if (OnRack != null && !OnRack(item)) return false;
            return !Packing || !item.Supply.NeedsCtb || item.Carrier != null;
        }

        static List<Collider> Trucks()
        {
            var list = new List<Collider>();
            foreach (DeliveryTruck t in UnityEngine.Object.FindObjectsByType<DeliveryTruck>(FindObjectsSortMode.None))
                list.AddRange(t.GetComponents<Collider>());
            return list;
        }

        static bool InTruck(SupplyItem item, List<Collider> trucks)
        {
            Vector3 p = item.transform.position + Vector3.up * 0.05f;
            foreach (Collider c in trucks)
                if (c.bounds.Contains(p)) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { Packing = false; OnRack = null; IsInspected = null; }
    }
}
