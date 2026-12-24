using System;
using System.Collections.Generic;
using LLASO.Orders;
using UnityEngine;

namespace LLASO.Manifest
{
    // One item of the mission and how far it has come.
    public class ManifestLine
    {
        public Supply supply;
        public int ordered, arrived, packed, loaded;
        public int toSort;          // arrived, but not through Alpha yet

        public int Needed { get { return supply.needed; } }
        public bool Done { get { return loaded >= Needed; } }
        public int LoadedOfNeeded { get { return Mathf.Min(loaded, Needed); } }     // spares don't make up for something else
    }

    public class ManifestGroup
    {
        public string name;
        public readonly List<ManifestLine> lines = new List<ManifestLine>();
        public int needed, loaded;
    }

    // Counts every item of the shop's catalog. Nothing is remembered between two counts, so it can't drift away from
    // what is really lying around in the game.
    //   ordered = ordered in the shop
    //   arrived = off the truck
    //   packed  = in a CTB. Packing isn't in the game yet; it reports its numbers through PackedSource.
    //   loaded  = put down inside the cargo container (CargoGrid), after Alpha let it through
    public class ManifestCounts
    {
        // The packing step sets this: item id in, number of packed ones out. Until then the tablet shows "-".
        public static Func<string, int> PackedSource;

        public readonly List<ManifestGroup> groups = new List<ManifestGroup>();
        public int Needed { get; private set; }
        public int Loaded { get; private set; }

        readonly Dictionary<string, ManifestLine> byId = new Dictionary<string, ManifestLine>();
        readonly GridContainer container;

        public ManifestCounts(TextAsset catalog, GridContainer container)
        {
            this.container = container;
            foreach (Supply s in SupplyCatalog.Read(catalog))
            {
                if (s.needed <= 0) continue;
                ManifestGroup group = groups.Find(g => g.name == s.group);
                if (group == null) groups.Add(group = new ManifestGroup { name = s.group });
                ManifestLine line = new ManifestLine { supply = s };
                group.lines.Add(line);
                group.needed += s.needed;
                Needed += s.needed;
                byId[s.id] = line;
            }
        }

        public void Refresh()
        {
            DeliveryManager deliveries = DeliveryManager.Instance;
            foreach (ManifestLine line in byId.Values)
            {
                line.ordered = deliveries != null ? deliveries.Ordered(line.supply.id) : 0;
                line.packed = PackedSource != null ? PackedSource(line.supply.id) : 0;
                line.arrived = line.loaded = line.toSort = 0;
            }

            List<Collider> trucks = Trucks();
            foreach (SupplyItem item in UnityEngine.Object.FindObjectsByType<SupplyItem>(FindObjectsSortMode.None))
            {
                ManifestLine line;
                if (!byId.TryGetValue(item.id, out line) || InTruck(item, trucks)) continue;
                line.arrived++;
                if (!item.Approved) line.toSort++;
                else if (IsLoaded(item)) line.loaded++;
            }

            Loaded = 0;
            foreach (ManifestGroup g in groups)
            {
                g.loaded = 0;
                foreach (ManifestLine line in g.lines) g.loaded += line.LoadedOfNeeded;
                Loaded += g.loaded;
            }
        }

        // The closest one that still has to be loaded, or else the closest loaded one. Null when none has arrived.
        public SupplyItem Nearest(string id, Vector3 from)
        {
            List<Collider> trucks = Trucks();
            SupplyItem best = null;
            float bestScore = float.PositiveInfinity;
            foreach (SupplyItem item in UnityEngine.Object.FindObjectsByType<SupplyItem>(FindObjectsSortMode.None))
            {
                if (item.id != id || InTruck(item, trucks)) continue;
                float score = Vector3.Distance(item.transform.position, from) + (IsLoaded(item) ? 100000f : 0f);
                if (score >= bestScore) continue;
                bestScore = score;
                best = item;
            }
            return best;
        }

        bool IsLoaded(SupplyItem item)
        {
            return container != null && item.Approved && !item.Held && container.IsInside(item.transform.position);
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
        static void ResetOnPlay() { PackedSource = null; }
    }
}
