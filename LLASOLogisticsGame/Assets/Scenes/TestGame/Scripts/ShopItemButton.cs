using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopItemButton : MonoBehaviour
{
    public Image swatch;       // the little color square
    public TMP_Text nameText;  // the item name
    public TMP_Text priceText; // the price

    public void Setup(ShopItem item, Action<ShopItem> onClick)
    {
        swatch.color = item.color;
        nameText.text = item.itemName.ToUpper();
        priceText.text = "$" + item.price;
        GetComponent<Button>().onClick.AddListener(() => onClick(item));
    }
}