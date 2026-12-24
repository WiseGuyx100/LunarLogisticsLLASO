using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace LLASO.Orders
{
    // Tells the team's scanner about ordered supplies, so Q shows their name, mass, zone and so on, and T can check the zone.
    // They get their own ids (S-FOOD-01), because the old inventory already uses FOOD-01 for something else.
    // The team's inventory file isn't changed: this only adds to the list InventoryDatabase keeps while the game runs.
    public static class SupplyScanData
    {
        const string Prefix = "S-";
        static readonly FieldInfo Items = typeof(InventoryDatabase).GetField("items", BindingFlags.NonPublic | BindingFlags.Instance);

        // Returns the id to put on the item's ItemInfo.
        public static string Register(Supply s)
        {
            string id = Prefix + s.id;
            if (InventoryDatabase.Instance == null || InventoryDatabase.Instance.Get(id) != null) return id;
            Put(new ItemData
            {
                id = id, category = s.category, itemName = s.itemName, mass = s.mass, volume = s.volume, storage = s.storage,
                temperature = s.temperature, requiredZone = s.zone, access = s.access, qty = s.needed, missionDay = Days(s),
                fragility = s.fragility, hazard = s.hazard, container = s.container, powerW = s.powerW, handler = s.handler,
            });
            return id;
        }

        // Adds one thing to the list, or replaces it. The packed CTBs use this too.
        public static void Put(ItemData data)
        {
            if (InventoryDatabase.Instance == null) return;
            var list = Items != null ? Items.GetValue(InventoryDatabase.Instance) as Dictionary<string, ItemData> : null;
            if (list != null) list[data.id] = data;
            else Debug.LogWarning("Deliveries: InventoryDatabase changed, so the scanner can't show the details of ordered supplies.");
        }

        // Written so that people can read it but ManifestManager doesn't take it for a loading day. Otherwise supplies would
        // show up between the packed boxes in the manifest and be counted twice.
        static string Days(Supply s)
        {
            string text = "";
            for (int d = 1; d <= MissionDays.Count; d++) if (s.days[d] > 0) text += (text != "" ? ", " : "") + d;
            return text == "" ? "any day" : text.Contains(",") ? text : OnlyDay(text);
        }

        public static string OnlyDay(object day) { return day + " only"; }
    }
}
