using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LLASO.Orders
{
    // One line of the shop: a row of Data/LunarItemCatalog.csv.
    public class Supply
    {
        public string id, group, itemName, contents;
        public string category, storage, temperature, zone, access, missionDay, fragility, hazard, container, handler;
        public float volume, powerW;
        public float mass;
        public int price, needed;
        public bool cold, fragile;
        public Vector3 size;            // width, height, length in metres, the way it lies on the belt
    }

    // Reads the item catalog. Prices, quotas and names are all edited in the CSV, not in code.
    public static class SupplyCatalog
    {
        const float LayDown = 0.6f;     // anything taller travels on its side, or it wouldn't fit through Alpha

        public static List<Supply> Read(TextAsset csv)
        {
            return csv != null ? Parse(csv.text) : new List<Supply>();
        }

        public static List<Supply> Parse(string csv)
        {
            var list = new List<Supply>();
            string[] lines = csv.Replace("\r", "").Trim('\uFEFF').Split('\n');
            var column = new Dictionary<string, int>();
            string[] head = lines[0].Split(',');
            for (int i = 0; i < head.Length; i++) column[head[i].Trim()] = i;

            for (int n = 1; n < lines.Length; n++)
            {
                string[] c = lines[n].Split(',');
                if (c.Length < head.Length) continue;

                var s = new Supply();
                s.id = Text(c, column, "Id");
                s.group = Text(c, column, "Group");
                s.itemName = Text(c, column, "Name");
                s.contents = Text(c, column, "Contents");
                s.mass = Number(c, column, "Mass");
                s.price = Mathf.RoundToInt(Number(c, column, "Price"));
                s.needed = Mathf.RoundToInt(Number(c, column, "Qty"));
                s.cold = Text(c, column, "Section") == "Blue";
                s.category = Text(c, column, "Category");
                s.volume = Number(c, column, "Volume");
                s.storage = Text(c, column, "Storage");
                s.temperature = Text(c, column, "Temperature");
                s.zone = Text(c, column, "RequiredZone");
                s.access = Text(c, column, "Access");
                s.missionDay = Text(c, column, "MissionDay");
                s.fragility = Text(c, column, "Fragility");
                s.hazard = Text(c, column, "Hazard");
                s.container = Text(c, column, "Container");
                s.powerW = Number(c, column, "PowerW");
                s.handler = Text(c, column, "Handler");
                s.fragile = s.fragility.EndsWith("Fragile");
                float w = Number(c, column, "WidthCm") / 100f, h = Number(c, column, "HeightCm") / 100f, l = Number(c, column, "LengthCm") / 100f;
                s.size = h > LayDown ? new Vector3(Mathf.Max(l, w), Mathf.Min(l, w), h) : new Vector3(w, h, l);
                if (s.id != "") list.Add(s);
            }
            return list;
        }

        static string Text(string[] c, Dictionary<string, int> column, string name)
        {
            int i;
            return column.TryGetValue(name, out i) ? c[i].Trim() : "";
        }

        static float Number(string[] c, Dictionary<string, int> column, string name)
        {
            float v;
            return float.TryParse(Text(c, column, name), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0f;
        }
    }
}
