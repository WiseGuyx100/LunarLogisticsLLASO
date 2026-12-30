using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Manifest;
using LLASO.Orders;
using UnityEngine;

namespace LLASO.Sorting
{
    // Alpha on the phone. What it orders by itself, once that is researched:
    //   Alpha's Instinct      a new one for every broken part that went back, one every few seconds
    //   Alpha's Guidance      the next part the mission needs, from day 14 down, one every four seconds
    //   Your Bestest Friend   everything a day needs at once, and the next day as soon as that one is packed in CTBs
    // It pays from the same budget as the player, and never orders more than the mission needs.
    public class AlphaOrders : MonoBehaviour
    {
        public const float BrokenEvery = 6f, PartEvery = 4f;    // seconds between two parts
        const float LookEvery = 1f;                             // seconds between two looks at the day's list

        DeliveryManager deliveries;
        SupplyShop shop;
        ManifestCounts counts;
        readonly Dictionary<string, Supply> catalog = new Dictionary<string, Supply>();
        float nextBroken, nextPart, nextLook, nextPoor;
        int told;                                               // the day it last said something about

        public static AlphaOrders StartUp(GameObject on, DeliveryManager deliveries, TextAsset csv)
        {
            AlphaOrders a = on.AddComponent<AlphaOrders>();
            a.deliveries = deliveries;
            a.shop = FindFirstObjectByType<SupplyShop>(FindObjectsInactive.Include);
            a.counts = new ManifestCounts(csv, FindFirstObjectByType<GridContainer>());
            foreach (Supply s in SupplyCatalog.Read(csv)) a.catalog[s.id] = s;
            return a;
        }

        void Update()
        {
            if (deliveries == null || !deliveries.Ready) return;
            float now = Time.time;
            if (!AlphaUpgrades.OrdersBroken) nextBroken = now + BrokenEvery;
            else if (now >= nextBroken)
            {
                nextBroken = now + BrokenEvery;
                OrderBroken();
            }
            if (AlphaUpgrades.OrdersDays)
            {
                if (now < nextLook) return;
                nextLook = now + LookEvery;
                OrderDay();
            }
            else if (AlphaUpgrades.OrdersParts && now >= nextPart)
            {
                nextPart = now + PartEvery;
                OrderPart();
            }
        }

        // The oldest one that is really missing. The player may have ordered it again already.
        void OrderBroken()
        {
            List<string> broken = deliveries.Broken;
            while (broken.Count > 0)
            {
                Supply s;
                if (catalog.TryGetValue(broken[0], out s) && deliveries.Ordered(s.id) < s.needed)
                {
                    Order(new List<Supply> { s });              // takes it off that list
                    return;
                }
                broken.RemoveAt(0);
            }
        }

        void OrderPart()
        {
            counts.Refresh();
            foreach (ManifestDay d in counts.days)
                foreach (ManifestLine l in d.lines)
                {
                    if (l.ordered >= l.Needed) continue;
                    Order(new List<Supply> { l.supply });
                    return;
                }
        }

        // The first day that isn't ready for the container yet: its CTBs aren't all packed and closed, or something that needs no CTB
        // hasn't been through Alpha. Broken parts count as missing again, so they are ordered again here too.
        void OrderDay()
        {
            counts.Refresh();
            ManifestDay day = counts.days.Find(d => !d.Ready);
            if (day == null) return;
            var list = new List<Supply>();
            foreach (ManifestLine l in day.lines) for (int i = l.ordered; i < l.Needed; i++) list.Add(l.supply);
            if (list.Count == 0) return;
            int n = Order(list);
            if (n == 0 || told == day.day) return;
            told = day.day;
            Say("Alpha ordered day " + day.day + " for you: " + n + (n == 1 ? " part." : " parts."), 6f);
        }

        static void Say(string text, float seconds) { if (CartStation.Instance != null) CartStation.Instance.Tell(text, seconds); }

        // As much of it as there is money for. Returns how many.
        int Order(List<Supply> list)
        {
            var paid = new List<Supply>();
            foreach (Supply s in list) if (shop == null || shop.Pay(s.price)) paid.Add(s);
            if (paid.Count > 0) deliveries.OrderForAlpha(paid);
            if (shop != null) shop.Changed();
            if (paid.Count < list.Count && Time.time >= nextPoor)
            {
                nextPoor = Time.time + 60f;
                Say("Alpha can't order everything. There isn't enough money.", 6f);
            }
            return paid.Count;
        }
    }
}
