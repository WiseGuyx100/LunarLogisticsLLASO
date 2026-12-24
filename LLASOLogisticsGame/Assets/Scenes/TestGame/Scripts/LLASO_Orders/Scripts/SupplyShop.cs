using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Orders
{
    // The SUPPLY ORDERS app on the office computer. Uses the screen the team built for ShopApp: the list on the left first
    // shows the groups, then the supplies in one group. + and - load the truck, PURCHASE sends it.
    // What is for sale comes from the item catalog (CSV).
    public class SupplyShop : MonoBehaviour
    {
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
        Supply selected;
        bool isAnimating;

        void Awake()
        {
            openButton.onClick.AddListener(() => { if (!isAnimating) StartCoroutine(OpenRoutine()); });
            backButton.onClick.AddListener(() => { if (!isAnimating) StartCoroutine(CloseRoutine()); });
            HoldButton.On(minusButton, () => ChangeQuantity(-1));
            HoldButton.On(plusButton, () => ChangeQuantity(1));
            BigButton(minusButton);
            BigButton(plusButton);
            purchaseButton.onClick.AddListener(Purchase);

            supplies = SupplyCatalog.Read(catalog);
            foreach (Supply s in supplies)
                if (!groups.Contains(s.group)) groups.Add(s.group);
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

        // ---------- The list ----------

        void ShowGroups()
        {
            ClearList("CATALOG");
            foreach (string g in groups)
            {
                string group = g;
                AddRow(group, ColorOf(group), ">", () => ShowGroup(group));
            }
            Select(null);
        }

        void ShowGroup(string group)
        {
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
            row.GetComponent<Button>().onClick.AddListener(onClick);
            return row;
        }

        // The price, or how many are in the truck.
        void RefreshRow(Supply s)
        {
            ShopItemButton row;
            if (!rows.TryGetValue(s, out row)) return;
            int n = InCart(s);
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
            statusText.text = s != null ? s.contents.ToUpper() : "SELECT AN ITEM FROM THE CATALOG";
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
            int n = Mathf.Max(0, InCart(selected) + amount);
            if (n > 0) cart[selected] = n;
            else cart.Remove(selected);
            statusText.text = selected.contents.ToUpper();
            RefreshRow(selected);
            RefreshOrder();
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
            priceText.text = !has ? "" : Dollars(selected.price) + " EACH     NEEDED: " + selected.needed + "     ORDERED: " +
                             (DeliveryManager.Instance != null ? DeliveryManager.Instance.Ordered(selected.id) : 0);
            totalText.text = "TRUCK: " + CartCount() + "/" + maxItemsPerOrder + "     TOTAL: " + Dollars(CartPrice());
            fundsText.text = useBudget ? "FUNDS: " + Dollars(budget) : "FUNDS: UNLIMITED";
        }

        // For a damaged supply that went back.
        public void Refund(Supply s)
        {
            if (useBudget) budget += s.price;
            if (isActiveAndEnabled) RefreshOrder();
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
            foreach (Supply s in sold) RefreshRow(s);

            int dock = deliveries.PlaceOrder(order);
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
