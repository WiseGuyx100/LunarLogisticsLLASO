using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace LLASO.OpenArea
{
    // Fills CargoStats from the team's cargo gameplay, so the screens follow the player's progress.
    //   totals  = RackBuilder's slots (every box the load plan has a shelf spot for), per zone
    //   stored  = ItemInfo boxes that are inside a GridContainer (the CargoGrid in the container)
    //   day     = ManifestManager.currentDay / totalDays
    // It finds those classes by name, so this pack still compiles in a project that doesn't have them.
    // If gameplay code sets CargoStats itself, untick Read From Scene.
    [DisallowMultipleComponent]
    public class CargoStatsFeed : MonoBehaviour
    {
        public bool readFromScene = true;
        [Tooltip("Seconds between scene reads.")]
        [Range(0.1f, 5f)] public float interval = 0.5f;

        float next;
        readonly HashSet<Component> storedLastTime = new HashSet<Component>();
        bool firstRead = true;

        static bool typesLooked;
        static Type tRack, tGrid, tItem, tManifest;
        static FieldInfo fSlots, fSlotZone, fSlotUnits, fSlotDay;
        static FieldInfo fItemId, fItemUnits, fItemDay, fItemSlot;
        static FieldInfo fDay, fTotalDays;
        static MethodInfo mInside;

        void OnEnable() { next = 0f; firstRead = true; storedLastTime.Clear(); }

        void Update()
        {
            if (!readFromScene || Time.unscaledTime < next) return;
            next = Time.unscaledTime + interval;
            Read();
        }

        void Read()
        {
            LookUpTypes();
            if (tRack == null || fSlots == null) return;

            UnityEngine.Object[] racks = FindObjectsByType(tRack, FindObjectsSortMode.None);
            var totals = new Dictionary<string, int>();
            var stored = new Dictionary<string, int>();
            var order = new List<string>();
            var slotZone = new List<string>();
            var slotDay = new List<int>();
            int boxesTotal = 0, unitsTotal = 0, emergencyTotal = 0;

            foreach (UnityEngine.Object r in racks)
            {
                IList slots = fSlots.GetValue(r) as IList;
                if (slots == null) continue;
                foreach (object s in slots)
                {
                    string zone = ZoneName(Get<string>(fSlotZone, s, "OTHER"));
                    int units = Get<int>(fSlotUnits, s, 1);
                    int d = Get<int>(fSlotDay, s, 15);
                    slotZone.Add(zone);
                    slotDay.Add(d);
                    if (!totals.ContainsKey(zone)) { totals[zone] = 0; stored[zone] = 0; order.Add(zone); }
                    totals[zone]++;
                    boxesTotal++;
                    unitsTotal += units;
                    if (d == 0) emergencyTotal++;
                }
            }

            int boxesStored = 0, unitsStored = 0, emergencyStored = 0;
            string newest = null;
            var storedNow = new HashSet<Component>();
            if (tItem != null && tGrid != null && mInside != null)
            {
                UnityEngine.Object[] grids = FindObjectsByType(tGrid, FindObjectsSortMode.None);
                UnityEngine.Object[] items = FindObjectsByType(tItem, FindObjectsSortMode.None);
                var args = new object[1];
                foreach (UnityEngine.Object o in items)
                {
                    Component item = o as Component;
                    if (item == null) continue;
                    args[0] = item.transform.position;
                    bool inside = false;
                    foreach (UnityEngine.Object g in grids)
                        if ((bool)mInside.Invoke(g, args)) { inside = true; break; }
                    if (!inside) continue;

                    int slot = Get<int>(fItemSlot, item, -1);
                    string zone = slot >= 0 && slot < slotZone.Count ? slotZone[slot] : "OTHER";
                    if (!stored.ContainsKey(zone)) { stored[zone] = 0; totals[zone] = 0; order.Add(zone); }
                    stored[zone]++;
                    boxesStored++;
                    unitsStored += Mathf.Max(1, Get<int>(fItemUnits, item, 1));
                    int d = slot >= 0 && slot < slotDay.Count ? slotDay[slot] : Get<int>(fItemDay, item, 15);
                    if (d == 0) emergencyStored++;

                    storedNow.Add(item);
                    if (!firstRead && !storedLastTime.Contains(item)) newest = Get<string>(fItemId, item, item.name);
                }
            }
            storedLastTime.Clear();
            storedLastTime.UnionWith(storedNow);
            firstRead = false;

            CargoStats.ClearZones();
            foreach (string z in order) CargoStats.SetZone(z, stored[z], Mathf.Max(totals[z], stored[z]));
            CargoStats.boxesTotal = boxesTotal;
            CargoStats.boxesStored = boxesStored;
            CargoStats.unitsTotal = unitsTotal;
            CargoStats.unitsStored = unitsStored;
            CargoStats.emergencyLeft = Mathf.Max(0, emergencyTotal - emergencyStored);
            CargoStats.hasData = boxesTotal > 0;
            if (newest != null) CargoStats.lastItem = newest + " STORED";

            if (tManifest != null && fDay != null)
            {
                UnityEngine.Object m = FindFirstObjectByType(tManifest);
                if (m != null)
                {
                    CargoStats.day = Get<int>(fDay, m, CargoStats.day);
                    if (fTotalDays != null) CargoStats.totalDays = Get<int>(fTotalDays, m, CargoStats.totalDays);
                }
            }

            if (boxesTotal == 0) CargoStats.status = "AWAITING MANIFEST";
            else if (boxesStored >= boxesTotal) CargoStats.status = "FULLY LOADED";
            else if (CargoStats.emergencyLeft > 0) CargoStats.status = "EMERGENCY ITEMS: " + CargoStats.emergencyLeft;
            else if (boxesStored == 0) CargoStats.status = "READY TO LOAD";
            else CargoStats.status = "LOADING";

            CargoStats.Notify();
        }

        static T Get<T>(FieldInfo f, object o, T fallback)
        {
            if (f == null || o == null) return fallback;
            object v = f.GetValue(o);
            return v is T ? (T)v : fallback;
        }

        static string ZoneName(string key)
        {
            if (string.IsNullOrEmpty(key)) return "OTHER";
            switch (key.Trim().ToUpperInvariant())
            {
                case "GAS TALL": return "GAS TANKS";
                case "EVA": return "EVA GEAR";
                case "EVA TALL": return "SPACESUITS";
                case "MAINT": return "REPAIR AND POWER";
            }
            return key.Trim().ToUpperInvariant();
        }

        static void LookUpTypes()
        {
            if (typesLooked) return;
            typesLooked = true;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (tRack == null) tRack = a.GetType("RackBuilder");
                if (tGrid == null) tGrid = a.GetType("GridContainer");
                if (tItem == null) tItem = a.GetType("ItemInfo");
                if (tManifest == null) tManifest = a.GetType("ManifestManager");
            }
            const BindingFlags F = BindingFlags.Public | BindingFlags.Instance;
            if (tRack != null)
            {
                fSlots = tRack.GetField("slots", F);
                Type tSlot = tRack.GetNestedType("SlotInfo");
                if (tSlot != null)
                {
                    fSlotZone = tSlot.GetField("zone", F);
                    fSlotUnits = tSlot.GetField("units", F);
                    fSlotDay = tSlot.GetField("day", F);
                }
            }
            if (tGrid != null) mInside = tGrid.GetMethod("IsInside", F, null, new[] { typeof(Vector3) }, null);
            if (tItem != null)
            {
                fItemId = tItem.GetField("itemId", F);
                fItemUnits = tItem.GetField("units", F);
                fItemDay = tItem.GetField("day", F);
                fItemSlot = tItem.GetField("slotNumber", F);
            }
            if (tManifest != null)
            {
                fDay = tManifest.GetField("currentDay", F);
                fTotalDays = tManifest.GetField("totalDays", F);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTypes() { typesLooked = false; tRack = tGrid = tItem = tManifest = null; }
    }
}
