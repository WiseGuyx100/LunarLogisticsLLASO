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
            InventoryDatabase database = InventoryDatabase.Instance;
            if (database == null || database.Get(id) != null) return id;

            var list = Items != null ? Items.GetValue(database) as Dictionary<string, ItemData> : null;
            if (list == null)
            {
                Debug.LogWarning("Deliveries: InventoryDatabase changed, so the scanner can't show the details of ordered supplies.");
                return id;
            }
            list[id] = new ItemData
            {
                id = id, category = s.category, itemName = s.itemName, mass = s.mass, volume = s.volume, storage = s.storage,
                temperature = s.temperature, requiredZone = s.zone, access = s.access, qty = s.needed, missionDay = Days(s.missionDay),
                fragility = s.fragility, hazard = s.hazard, container = s.container, powerW = s.powerW, handler = s.handler,
            };
            return id;
        }

        // Written so that people can read it but ManifestManager doesn't take it for a loading day. Otherwise supplies would
        // show up between the packed boxes in the manifest and be counted twice.
        static string Days(string days)
        {
            if (days == "ALL" || days == "ANY") return "any day";
            if (days.Contains("-")) return days.Replace("-", " to ");
            if (days.Contains(";")) return days.Replace(";", ", ");
            return days + " only";
        }
    }
}
