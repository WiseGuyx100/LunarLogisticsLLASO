using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Orders
{
    // The SUPPLY ORDERS app on the office computer. Uses the screen the team built for ShopApp: the list on the left first
    // shows the mission days and the groups, then the supplies for that day or in that group. + and - load the truck, PURCHASE sends it.
    // What is for sale comes from the item catalog (CSV), the texts next to the picture from Resources/SupplyDescriptions.txt.
    public class SupplyShop : MonoBehaviour
    {
        public const int Version = 7;       // shown in the Console, so everybody can see which one is running

        [Header("Desktop pieces")]
        public GameObject mainPanels;
        public GameObject shopApp;
        public Button openButton;
        public Button backButton;
        public CanvasGroup mainGroup;
        public CanvasGroup shopGroup;

        [Header("Catalog")]
        public TextAsset catalog;
        public ShopItemButton itemButtonPrefab;
        public Transform itemListContent;
        public TMP_Text listTitle;

        [Header("Order panel")]
        public TMP_Text selectedNameText;
        public Image selectedSwatch;
        public TMP_Text priceText;
        public TMP_Text quantityText;
        public TMP_Text totalText;
        public TMP_Text statusText;
        public TMP_Text fundsText;
        public Button minusButton;
        public Button plusButton;
        public Button purchaseButton;

        [Header("Rules")]
        [Tooltip("How many supplies fit in one truck, and so in one order.")]
        public int maxItemsPerOrder = 20;
        public bool useBudget = true;
        public int budget = 70000000;

        [Header("Animation")]
        public float fadeOutTime = 0.2f;
        public float fadeInTime = 0.3f;
        [Range(0.5f, 1f)] public float startScale = 0.95f;

        static readonly Color DayColor = new Color32(141, 58, 219, 255);
        static readonly Color Empty = new Color(0.1f, 0.2f, 0.15f);
        static readonly Color[] Colors =        // one per group, the same as on the labels of the models
        {
            new Color32(230, 140, 52, 255), new Color32(52, 140, 230, 255), new Color32(200, 172, 50, 255), new Color32(214, 92, 170, 255),
            new Color32(20, 160, 80, 255), new Color32(141, 58, 219, 255), new Color32(236, 120, 30, 255), new Color32(60, 170, 190, 255),
        };

        List<Supply> supplies = new List<Supply>();
        readonly List<string> groups = new List<string>();
        readonly Dictionary<Supply, int> cart = new Dictionary<Supply, int>();
        readonly Dictionary<Supply, ShopItemButton> rows = new Dictionary<Supply, ShopItemButton>();
        readonly Dictionary<string, int[]> packed = new Dictionary<string, int[]>();    // what already lies in a CTB, for every day
        Supply selected;
        int day;                        // the day whose list is open, 0 in a group
        bool isAnimating;
        ShopShowcase showcase;          // the picture and the texts of the selected supply

        void Awake()
        {
            openButton.onClick.AddListener(() => { if (!isAnimating) StartCoroutine(OpenRoutine()); });
            backButton.onClick.AddListener(() => { if (!isAnimating) StartCoroutine(CloseRoutine()); });
            HoldButton.On(minusButton, () => ChangeQuantity(-1));
            HoldButton.On(plusButton, () => ChangeQuantity(1));
            BigButton(minusButton);
            BigButton(plusButton);
            Calm(minusButton);
            Calm(plusButton);
            Calm(purchaseButton);
            purchaseButton.onClick.AddListener(Purchase);

            supplies = SupplyCatalog.Read(catalog);
            TextAsset texts = Resources.Load<TextAsset>("SupplyDescriptions");
            SupplyCatalog.Describe(supplies, texts != null ? texts.text : "");
            int described = 0;
            foreach (Supply s in supplies) if (s.why != "") described++;
            Debug.Log("Shop: version " + Version + " is running. " + described + " of " + supplies.Count + " supplies have a description.");
            showcase = new ShopShowcase(selectedSwatch, statusText, listTitle != null ? listTitle.font : statusText.font);
            foreach (Supply s in supplies)
                if (!groups.Contains(s.group)) groups.Add(s.group);
        }

        // The scene's color for a pressed button is almost white, which flashes on something as wide as a row of the list.
        static void Calm(Button b)
        {
            ColorBlock colors = b.colors;
            colors.pressedColor = new Color(0.16f, 0.42f, 0.28f);
            b.colors = colors;
        }

        // In the scene these two have no height of their own, which leaves them a few pixels tall.
        static void BigButton(Button b)
        {
            LayoutElement e = b.GetComponent<LayoutElement>();
            if (e == null) return;
            e.preferredWidth = 140f;
            e.preferredHeight = 85f;
        }

        // Every time the desktop appears, start with the shop closed. The order being put together is kept.
        void OnEnable()
        {
            StopAllCoroutines();
            isAnimating = false;

            shopApp.SetActive(false);
            shopGroup.alpha = 1f;
            shopApp.transform.localScale = Vector3.one;
            mainPanels.SetActive(true);
            mainGroup.alpha = 1f;

            ShowGroups();
        }

        void Update()
        {
            showcase.Turn();
        }

        void OnDisable()
        {
            showcase.Sleep();
        }

        void OnDestroy()
        {
            if (showcase != null) showcase.Remove();
        }

        // ---------- The list ----------

        void ShowGroups()
        {
            day = 0;
            ClearList("CATALOG");
            CountPacked();
            foreach (int d in MissionDays.InOrder)
            {
                int n = d, left = 0;
                foreach (Supply s in supplies) left += Mathf.Max(0, s.days[n] - Ordered(s)[n]);
                AddRow("DAY " + n + (left > 0 ? ": " + left + " TO ORDER" : ": ALL ORDERED"), DayColor, ">", () => ShowDay(n));
            }
            foreach (string g in groups)
            {
                string group = g;
                AddRow(group, ColorOf(group), ">", () => ShowGroup(group));
            }
            Select(null);
        }

        void ShowDay(int which)
        {
            day = which;
            ClearList("DAY " + which);
            CountPacked();
            AddRow("< ALL SUPPLIES", Empty, "", ShowGroups);
            if (Robots.PlayerBuffs.Works && Missing(which).Count > 0) AddRow("ORDER ALL OF DAY " + which, WholeDay, "x" + Missing(which).Count, () => OrderDay(which));
            foreach (Supply s in supplies)
            {
                if (s.days[which] == 0) continue;
                Supply supply = s;
                rows[supply] = AddRow(supply.itemName, ColorOf(supply.group), "", () => Select(supply));
                RefreshRow(supply);
            }
            Select(null);
        }

        // ---- the whole day at once (Charlie's "Machine Love")

        static readonly Color WholeDay = new Color32(255, 210, 60, 255);

        List<Supply> Missing(int which)
        {
            var list = new List<Supply>();
            foreach (Supply s in supplies) for (int i = Ordered(s)[which]; i < s.days[which]; i++) list.Add(s);
            return list;
        }

        // It doesn't matter how many trucks that takes: they come one after the other, like the ones Alpha orders.
        public void OrderDay(int which)
        {
            DeliveryManager deliveries = DeliveryManager.Instance;
            if (!Robots.PlayerBuffs.Works || deliveries == null || !deliveries.Ready) return;
            List<Supply> list = Missing(which), paid = new List<Supply>();
            foreach (Supply s in list) if (Pay(s.price)) paid.Add(s);
            int first = which;                                  // the day that is packed first gets them, as always
            foreach (int d in MissionDays.InOrder) if (Missing(d).Exists(s => s.days[which] > 0)) { first = d; break; }
            if (paid.Count > 0) deliveries.OrderForAlpha(paid);
            ShowDay(which);
            statusText.text = paid.Count == 0 ? "INSUFFICIENT FUNDS" : "ORDER PLACED: " + paid.Count + (paid.Count == 1 ? " ITEM" : " ITEMS") + " FOR DAY " + which + (first != which ? ". DAY " + first + " GETS THEM FIRST" : "") + (paid.Count < list.Count ? ". NO MONEY FOR THE REST" : "");
        }

        // How many are ordered for each day. What is in the truck now counts too when "withTruck" is on.
        int[] Ordered(Supply s, bool withTruck = false)
        {
            int[] have;
            packed.TryGetValue(s.id, out have);
            int total = DeliveryManager.Instance != null ? DeliveryManager.Instance.Ordered(s.id) : 0;
            return MissionDays.Share(s, total + (withTruck ? InCart(s) : 0), have);
        }

        void CountPacked()
        {
            packed.Clear();
            foreach (SupplyItem item in FindObjectsByType<SupplyItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (item.Day == 0 || item.Gone) continue;
                int[] days;
                if (!packed.TryGetValue(item.id, out days)) packed[item.id] = days = new int[MissionDays.Count + 1];
                days[item.Day]++;
            }
        }

        void ShowGroup(string group)
        {
            day = 0;
            ClearList(group);
            AddRow("< ALL SUPPLIES", Empty, "", ShowGroups);
            foreach (Supply s in supplies)
            {
                if (s.group != group) continue;
                Supply supply = s;
                rows[supply] = AddRow(supply.itemName, ColorOf(group), "", () => Select(supply));
                RefreshRow(supply);
            }
            Select(null);
        }

        void ClearList(string title)
        {
            rows.Clear();
            foreach (Transform child in itemListContent) Destroy(child.gameObject);
            ((RectTransform)itemListContent).anchoredPosition = Vector2.zero;        // back to the top
            if (listTitle != null) listTitle.text = "[ " + title.ToUpper() + " ]";
        }

        ShopItemButton AddRow(string label, Color color, string right, UnityEngine.Events.UnityAction onClick)
        {
            ShopItemButton row = Instantiate(itemButtonPrefab, itemListContent);
            row.swatch.color = color;
            row.nameText.text = label.ToUpper();
            row.priceText.text = right;
            LayoutElement price = row.priceText.GetComponent<LayoutElement>();
            if (price != null) price.preferredWidth = 70f;      // leaves the long names more room
            Button button = row.GetComponent<Button>();
            Calm(button);
            button.onClick.AddListener(onClick);
            return row;
        }

        // The price, or how many are in the truck. In the list of a day: how many of that day's are ordered. What only lies in the
        // truck doesn't count before PURCHASE, the big number next to + and - shows that.
        void RefreshRow(Supply s)
        {
            ShopItemButton row;
            if (!rows.TryGetValue(s, out row)) return;
            int n = InCart(s);
            if (day > 0)
            {
                int have = Ordered(s)[day];
                row.priceText.text = have + "/" + s.days[day];
                row.priceText.color = have >= s.days[day] ? totalText.color : row.nameText.color;
                return;
            }
            row.priceText.text = n > 0 ? "x" + n : Short(s.price);
            row.priceText.color = n > 0 ? totalText.color : row.nameText.color;
        }

        static string Dollars(int amount)
        {
            return "$" + amount.ToString("N0", CultureInfo.InvariantCulture);
        }

        // For the narrow list: $450, $8K, $1.5M
        static string Short(int amount)
        {
            if (amount < 1000) return "$" + amount;
            bool millions = amount >= 1000000;
            return "$" + (amount / (millions ? 1000000f : 1000f)).ToString("0.#", CultureInfo.InvariantCulture) + (millions ? "M" : "K");
        }

        Color ColorOf(string group)
        {
            return Colors[Mathf.Max(0, groups.IndexOf(group)) % Colors.Length];
        }

        // ---------- The order ----------

        int InCart(Supply s)
        {
            int n;
            return cart.TryGetValue(s, out n) ? n : 0;
        }

        int CartCount()
        {
            int n = 0;
            foreach (int q in cart.Values) n += q;
            return n;
        }

        int CartPrice()
        {
            int total = 0;
            foreach (KeyValuePair<Supply, int> c in cart) total += c.Key.price * c.Value;
            return total;
        }

        void Select(Supply s)
        {
            selected = s;
            statusText.text = s != null ? "" : "SELECT AN ITEM FROM THE CATALOG";
            showcase.Show(s);
            RefreshOrder();
        }

        void ChangeQuantity(int amount)
        {
            if (selected == null) return;
            if (amount > 0 && CartCount() >= maxItemsPerOrder)
            {
                statusText.text = "THE TRUCK IS FULL";
                return;
            }
            int[] before = Ordered(selected, true);
            if (day > 0 && amount > 0 && before[day] >= selected.days[day])      // one more would be for another day, and no CTB of this day would take it
            {
                statusText.text = "DAY " + day + " ONLY NEEDS " + selected.days[day] + " OF THESE";
                return;
            }
            if (amount > 0 && useBudget && IsExtra(selected) && budget - CartPrice() - selected.price < StillToPay())
            {
                statusText.text = "YOU HAVE ENOUGH OF THESE. THE MONEY IS NEEDED FOR THE REST";
                return;
            }
            int n = Mathf.Max(0, InCart(selected) + amount);
            if (n > 0) cart[selected] = n;
            else cart.Remove(selected);
            statusText.text = "";
            if (day > 0 && amount > 0)
            {
                int[] after = Ordered(selected, true);
                for (int d = day + 1; d <= MissionDays.Count; d++) if (after[d] > before[d]) statusText.text = "THIS ONE GOES TO DAY " + d + ", WHICH STILL MISSES IT";
            }
            RefreshRow(selected);
            RefreshOrder();
        }

        // Is one more of these more than the mission needs?
        bool IsExtra(Supply s) { return (DeliveryManager.Instance != null ? DeliveryManager.Instance.Ordered(s.id) : 0) + InCart(s) >= s.needed; }

        // What everything costs that is neither ordered nor in the truck yet. Nothing can be sold back, so that much has to stay.
        long StillToPay()
        {
            long sum = 0;
            foreach (Supply s in supplies) sum += (long)s.price * Mathf.Max(0, s.needed - InCart(s) - (DeliveryManager.Instance != null ? DeliveryManager.Instance.Ordered(s.id) : 0));
            return sum;
        }

        void RefreshOrder()
        {
            bool has = selected != null;
            minusButton.interactable = has && InCart(selected) > 0;
            plusButton.interactable = has;
            purchaseButton.interactable = CartCount() > 0;

            selectedNameText.text = has ? selected.itemName.ToUpper() : "NO ITEM SELECTED";
            selectedSwatch.color = has ? ColorOf(selected.group) : Empty;
            quantityText.text = has ? InCart(selected).ToString() : "-";
            if (has && day > 0) priceText.text = Dollars(selected.price) + " EACH     DAY " + day + ": " + Ordered(selected)[day] + " OF " + selected.days[day] + " ORDERED";
            else priceText.text = !has ? "" : Dollars(selected.price) + " EACH     NEEDED: " + selected.needed + "     ORDERED: " +
                             (DeliveryManager.Instance != null ? DeliveryManager.Instance.Ordered(selected.id) : 0);
            totalText.text = "TRUCK: " + CartCount() + "/" + maxItemsPerOrder + "     TOTAL: " + Dollars(CartPrice());
            fundsText.text = useBudget ? "FUNDS: " + Dollars(budget) : "FUNDS: UNLIMITED";
        }

        // For saved games, and for a new mission.
        public void StartWith(int funds)
        {
            budget = funds;
            cart.Clear();
            if (isActiveAndEnabled) ShowGroups();
        }

        // For a damaged supply that went back.
        public void Refund(Supply s)
        {
            if (useBudget) budget += s.price;
            Changed();
        }

        // For what Alpha orders by itself. False when there isn't enough money.
        public bool Pay(int price)
        {
            if (useBudget && price > budget) return false;
            if (useBudget) budget -= price;
            return true;
        }

        // Something was ordered or sent back while the player may be looking at the shop.
        public void Changed()
        {
            if (!isActiveAndEnabled) return;
            foreach (Supply s in new List<Supply>(rows.Keys)) RefreshRow(s);
            RefreshOrder();
        }

        void Purchase()
        {
            DeliveryManager deliveries = DeliveryManager.Instance;
            if (CartCount() == 0) return;
            if (deliveries == null || !deliveries.Ready)
            {
                statusText.text = "ERROR: NO DELIVERY DOCKS FOUND";
                return;
            }
            if (!deliveries.CanOrder)
            {
                statusText.text = "ALL DOCKS ARE BUSY. TRY AGAIN SOON";
                return;
            }
            int total = CartPrice();
            if (useBudget && total > budget)
            {
                statusText.text = "INSUFFICIENT FUNDS";
                return;
            }
            if (useBudget) budget -= total;

            var order = new List<Supply>();
            foreach (KeyValuePair<Supply, int> c in cart)
                for (int i = 0; i < c.Value; i++) order.Add(c.Key);
            var sold = new List<Supply>(cart.Keys);
            cart.Clear();

            int dock = deliveries.PlaceOrder(order);
            foreach (Supply s in sold) RefreshRow(s);
            RefreshOrder();
            statusText.text = "ORDER PLACED: " + order.Count + (order.Count == 1 ? " ITEM. " : " ITEMS. ") +
                              (dock > 0 ? "TRUCK ARRIVING AT DOCK " + dock : "WAITING FOR A FREE DOCK");
        }

        // ---------- Open and close (the same fade as the other apps) ----------

        IEnumerator OpenRoutine()
        {
            isAnimating = true;
            ShowGroups();
            yield return Animate(mainGroup, mainGroup.transform, 1f, 0f, 1f, 1f, fadeOutTime);
            mainPanels.SetActive(false);

            shopGroup.alpha = 0f;
            shopApp.transform.localScale = Vector3.one * startScale;
            shopApp.SetActive(true);
            yield return Animate(shopGroup, shopApp.transform, 0f, 1f, startScale, 1f, fadeInTime);
            isAnimating = false;
        }

        IEnumerator CloseRoutine()
        {
            isAnimating = true;
            yield return Animate(shopGroup, shopApp.transform, 1f, 0f, 1f, startScale, fadeOutTime);
            shopApp.SetActive(false);
            showcase.Sleep();
            shopApp.transform.localScale = Vector3.one;

            mainGroup.alpha = 0f;
            mainPanels.SetActive(true);
            yield return Animate(mainGroup, mainGroup.transform, 0f, 1f, 1f, 1f, fadeInTime);
            isAnimating = false;
        }

        IEnumerator Animate(CanvasGroup group, Transform target, float fromAlpha, float toAlpha, float fromScale, float toScale, float time)
        {
            for (float timer = 0f; timer < time; timer += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, timer / time);
                group.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
                target.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, t);
                yield return null;
            }
            group.alpha = toAlpha;
            target.localScale = Vector3.one * toScale;
        }
    }
}
