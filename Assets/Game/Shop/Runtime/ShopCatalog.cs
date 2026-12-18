using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ScriptableObject that holds the list of items available in the online shop.
/// Assign ShopOffer assets to this catalog in the Inspector.
/// </summary>
[CreateAssetMenu(fileName = "ShopCatalog", menuName = "Shop/Shop Catalog", order = 1)]
public class ShopCatalog : ScriptableObject
{
    [Tooltip("All items available for purchase in the shop.")]
    public List<ShopOffer> items = new();
}
