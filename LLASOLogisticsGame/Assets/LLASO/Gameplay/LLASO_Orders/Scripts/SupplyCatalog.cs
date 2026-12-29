using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LLASO.Orders
{
    // One line of the shop: a row of Data/LunarItemCatalog.csv.
    public class Supply
    {
        public string id, group, itemName, contents;
        public string what = "", why = "";     // for the shop: what it is, and why NASA needs it
        public string category, storage, temperature, zone, access, missionDay, fragility, hazard, container, handler;
        public float volume, powerW;
        public float mass;
        public int price, needed;
        public readonly int[] days = new int[MissionDays.Count + 1];    // how many of them are for day 1 to 14
        public bool cold, fragile;
        public Vector3 size;            // width, height, length in metres, the way it lies on the belt

        // Water, gas, suits and cold lockers travel in carriers of their own.
        public bool NeedsCtb { get { return container != null && container.EndsWith("CTB"); } }
    }

    // What a CTB is for. Every group of the shop has a color of its own, and a CTB only takes one group, so food never lies next
    // to space equipment. "group" is the name in the CSV.
    public class CargoKind
    {
        public string group;
        public string name;             // short, for the CTB and the screens
        public string colorName;
        public Color color;

        // Close to the shop's colors. Maintenance is white, because the shop's orange for it looks like the one for food.
        public static readonly CargoKind[] All =
        {
            new CargoKind { group = "Food",                  name = "Food",        colorName = "orange", color = new Color32(255, 128, 20, 255) },
            new CargoKind { group = "Clothing and Personal", name = "Clothing",    colorName = "yellow", color = new Color32(255, 214, 10, 255) },
            new CargoKind { group = "Hygiene and Waste",     name = "Hygiene",     colorName = "pink",   color = new Color32(255, 110, 190, 255) },
            new CargoKind { group = "Medical and Safety",    name = "Medical",     colorName = "green",  color = new Color32(10, 214, 0, 255) },
            new CargoKind { group = "Spacewalk",             name = "Spacewalk",   colorName = "purple", color = new Color32(141, 58, 219, 255) },
            new CargoKind { group = "Maintenance",           name = "Maintenance", colorName = "white",  color = new Color32(240, 240, 250, 255) },
            new CargoKind { group = "Science",               name = "Science",     colorName = "cyan",   color = new Color32(40, 205, 225, 255) },
            new CargoKind { group = "Water and Gas",         name = "Water",       colorName = "blue",   color = new Color32(27, 81, 223, 255) },     // never in a CTB
        };

        static readonly CargoKind other = new CargoKind { group = "", name = "Other", colorName = "grey", color = new Color32(150, 150, 165, 255) };

        public static CargoKind Of(string group)
        {
            foreach (CargoKind k in All) if (k.group == group) return k;
            return other;                       // a group that was added to the CSV later
        }

        public static CargoKind Of(Supply s) { return Of(s.group); }

        // Easy to read on that color.
        public Color Ink { get { return color.r * 0.3f + color.g * 0.59f + color.b * 0.11f > 0.45f ? new Color(0.03f, 0.03f, 0.06f) : Color.white; } }
    }

    // The mission's days. Everything goes from day 14 down to day 1: ordering, packing and loading. That way day 14 ends up at the
    // very back of the container and day 1 by the door. Two of the same item are the same thing, so which day an ordered one is
    // for is only a matter of counting: the first day in that order that still misses one gets it.
    public static class MissionDays
    {
        public const int Count = 14;

        // 14, 13, 12 ... 1: the order in which the days are worked on, and shown on every screen.
        public static readonly int[] InOrder = CountDown();

        static int[] CountDown()
        {
            var days = new int[Count];
            for (int i = 0; i < Count; i++) days[i] = Count - i;
            return days;
        }

        // Shares "total" of a supply out over the days, from day 14 down. "have" are the ones that already belong to a day.
        public static int[] Share(Supply s, int total, int[] have)
        {
            var share = new int[Count + 1];
            for (int d = 1; d <= Count; d++) { share[d] = have != null ? have[d] : 0; total -= share[d]; }
            foreach (int d in InOrder)
            {
                if (total <= 0) break;
                int n = Mathf.Clamp(s.days[d] - share[d], 0, total);
                share[d] += n;
                total -= n;
            }
            return share;
        }

        // "1:4 8:4" means 4 for day 1 and 4 for day 8. What isn't written down there is for day 1.
        public static void Read(Supply s, string text)
        {
            int left = s.needed;
            foreach (string part in text.Split(' '))
            {
                string[] p = part.Split(':');
                int day, n;
                if (p.Length != 2 || !int.TryParse(p[0], out day) || !int.TryParse(p[1], out n) || day < 1 || day > Count) continue;
                n = Mathf.Clamp(n, 0, left);
                s.days[day] += n;
                left -= n;
            }
            s.days[1] += left;
        }
    }

    // Reads the item catalog. Prices, quotas and names are all edited in the CSV, not in code.
    public static class SupplyCatalog
    {
        const float LayDown = 0.6f;     // anything taller travels on its side, or it wouldn't fit through Alpha

        public static List<Supply> Read(TextAsset csv)
        {
            return csv != null ? Parse(csv.text) : new List<Supply>();
        }

        // Fills in "what" and "why" from Resources/SupplyDescriptions.txt. A supply that isn't in there shows its contents.
        public static void Describe(List<Supply> supplies, string text)
        {
            var byId = new Dictionary<string, Supply>();
            foreach (Supply s in supplies) { byId[s.id] = s; s.what = s.contents; }
            Supply on = null;
            foreach (string row in text.Replace("\r", "").Trim('\uFEFF').Split('\n'))
            {
                string l = row.Trim();
                if (l.StartsWith("[") && l.EndsWith("]")) byId.TryGetValue(l.Substring(1, l.Length - 2).Trim(), out on);
                else if (on != null && l.StartsWith("What:")) on.what = l.Substring(5).Trim();
                else if (on != null && l.StartsWith("Why:")) on.why = l.Substring(4).Trim();
            }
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
                MissionDays.Read(s, Text(c, column, "Days"));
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
