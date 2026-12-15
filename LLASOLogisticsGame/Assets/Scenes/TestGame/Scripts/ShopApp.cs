using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One thing for sale. Add as many as you want in the Inspector.
[Serializable]
public class ShopItem
{
    public string itemName = "NEW ITEM";
    public Color color = Color.white;
    public int price = 10;
    [Tooltip("Optional. Leave empty to spawn a colored block.")]
    public GameObject prefab;
    [Tooltip("Size of the colored block. Only used when Prefab is empty.")]
    public Vector3 blockSize = new Vector3(0.5f, 0.5f, 0.5f);
}

public class ShopApp : MonoBehaviour
{
    [Header("Computer")]
    public ComputerScreen computerScreen;   // the ComputerScreen block

    [Header("Desktop pieces")]
    public GameObject mainPanels;   // the Main object
    public GameObject shopApp;      // the ShopApp object
    public Button openButton;       // Button2
    public Button backButton;       // the Back button inside ShopApp
    public CanvasGroup mainGroup;   // Canvas Group on Main
    public CanvasGroup shopGroup;   // Canvas Group on ShopApp

    [Header("Catalog (add and remove items here!)")]
    public List<ShopItem> items = new List<ShopItem>
    {
        new ShopItem { itemName = "RED BLOCK",    color = new Color(0.85f, 0.20f, 0.20f), price = 10 },
        new ShopItem { itemName = "BLUE BLOCK",   color = new Color(0.20f, 0.40f, 0.90f), price = 20 },
        new ShopItem { itemName = "GREEN BLOCK",  color = new Color(0.20f, 0.75f, 0.30f), price = 30 },
        new ShopItem { itemName = "YELLOW BLOCK", color = new Color(0.95f, 0.80f, 0.20f), price = 50 },
    };
    public ShopItemButton itemButtonPrefab;  // the ItemButton prefab
    public Transform itemListContent;        // the Content object in the scroll list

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

    [Header("Money")]
    public bool useBudget = true;   // untick for unlimited money
    public int budget = 5000;

    [Header("Delivery")]
    public Transform deliveryPoint;      // where the items appear
    public float deliveryDelay = 0f;     // seconds to wait (0 = instant)
    public int maxQuantity = 20;
    public int columns = 4;              // items per row when they spawn
    public float spacing = 1f;           // space between spawned items

    [Header("Animation")]
    public float fadeOutTime = 0.2f;
    public float fadeInTime = 0.3f;
    [Range(0.5f, 1f)] public float startScale = 0.95f;

    ShopItem selected;
    int quantity = 1;
    bool isAnimating = false;

    void Awake()
    {
        openButton.onClick.AddListener(OpenApp);
        backButton.onClick.AddListener(CloseApp);
        minusButton.onClick.AddListener(() => ChangeQuantity(-1));
        plusButton.onClick.AddListener(() => ChangeQuantity(1));
        purchaseButton.onClick.AddListener(Purchase);

        BuildCatalog();
    }

    // Every time the desktop appears, start with the shop closed
    void OnEnable()
    {
        StopAllCoroutines();
        isAnimating = false;

        shopApp.SetActive(false);
        shopGroup.alpha = 1f;
        shopApp.transform.localScale = Vector3.one;

        mainPanels.SetActive(true);
        mainGroup.alpha = 1f;

        selected = null;
        quantity = 1;
        statusText.text = "SELECT AN ITEM FROM THE CATALOG";
        RefreshOrderPanel();
        RefreshFunds();
    }

    // ---------- Catalog ----------

    void BuildCatalog()
    {
        foreach (Transform child in itemListContent)
        {
            Destroy(child.gameObject);
        }

        foreach (ShopItem item in items)
        {
            ShopItemButton button = Instantiate(itemButtonPrefab, itemListContent);
            button.Setup(item, SelectItem);
        }
    }

    void SelectItem(ShopItem item)
    {
        selected = item;
        quantity = 1;
        statusText.text = "";
        RefreshOrderPanel();
    }

    void ChangeQuantity(int amount)
    {
        if (selected == null) return;
        quantity = Mathf.Clamp(quantity + amount, 1, maxQuantity);
        RefreshOrderPanel();
    }

    void RefreshOrderPanel()
    {
        bool hasItem = selected != null;
        minusButton.interactable = hasItem;
        plusButton.interactable = hasItem;
        purchaseButton.interactable = hasItem;

        if (!hasItem)
        {
            selectedNameText.text = "NO ITEM SELECTED";
            selectedSwatch.color = new Color(0.1f, 0.2f, 0.15f);
            priceText.text = "";
            quantityText.text = "-";
            totalText.text = "TOTAL: -";
            return;
        }

        selectedNameText.text = selected.itemName.ToUpper();
        selectedSwatch.color = selected.color;
        priceText.text = "PRICE: $" + selected.price + " EACH";
        quantityText.text = quantity.ToString();
        totalText.text = "TOTAL: $" + (selected.price * quantity);
    }

    void RefreshFunds()
    {
        fundsText.text = useBudget ? "FUNDS: $" + budget : "FUNDS: UNLIMITED";
    }

    // ---------- Buying and delivery ----------

    void Purchase()
    {
        if (selected == null) return;

        if (deliveryPoint == null)
        {
            statusText.text = "ERROR: NO DELIVERY POINT SET";
            return;
        }

        int total = selected.price * quantity;
        if (useBudget && total > budget)
        {
            statusText.text = "INSUFFICIENT FUNDS";
            return;
        }

        if (useBudget) budget -= total;
        RefreshFunds();

        ShopItem item = selected;
        int count = quantity;
        statusText.text = "ORDER PLACED: " + count + "x " + item.itemName.ToUpper();

        // The delivery runs on the computer block, so it still finishes
        // even if the player leaves the computer while the order is on its way.
        MonoBehaviour runner = computerScreen != null ? (MonoBehaviour)computerScreen : this;
        runner.StartCoroutine(DeliverRoutine(item, count));
    }

    IEnumerator DeliverRoutine(ShopItem item, int count)
    {
        if (deliveryDelay > 0f)
        {
            statusText.text = "IN TRANSIT...";
            yield return new WaitForSeconds(deliveryDelay);
        }

        SpawnItems(item, count);
        statusText.text = "DELIVERED: " + count + "x " + item.itemName.ToUpper();
    }

    void SpawnItems(ShopItem item, int count)
    {
        int perRow = Mathf.Max(1, columns);

        for (int i = 0; i < count; i++)
        {
            int col = i % perRow;
            int row = i / perRow;
            Vector3 position = deliveryPoint.position
                               + deliveryPoint.right * (col * spacing)
                               + deliveryPoint.forward * (row * spacing);

            GameObject obj;
            if (item.prefab != null)
            {
                obj = Instantiate(item.prefab, position, deliveryPoint.rotation);
            }
            else
            {
                // No prefab: make a colored block
                obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.transform.SetPositionAndRotation(position, deliveryPoint.rotation);
                obj.transform.localScale = item.blockSize;
                obj.GetComponent<Renderer>().material.color = item.color;
            }

            obj.name = item.itemName;
            if (obj.GetComponent<Rigidbody>() == null) obj.AddComponent<Rigidbody>();
        }
    }

    // ---------- Open and close ----------

    void OpenApp()
    {
        if (isAnimating) return;
        StartCoroutine(OpenRoutine());
    }

    void CloseApp()
    {
        if (isAnimating) return;
        StartCoroutine(CloseRoutine());
    }

    IEnumerator OpenRoutine()
    {
        isAnimating = true;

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

    IEnumerator Animate(CanvasGroup group, Transform target,
                        float fromAlpha, float toAlpha,
                        float fromScale, float toScale, float time)
    {
        float timer = 0f;
        while (timer < time)
        {
            timer += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, timer / time);
            group.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            target.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, t);
            yield return null;
        }
        group.alpha = toAlpha;
        target.localScale = Vector3.one * toScale;
    }
}