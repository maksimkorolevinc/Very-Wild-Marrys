using Localization;
using UnityEngine;

/// <summary>
/// Commercial offer for one item definition.
/// </summary>
[CreateAssetMenu(fileName = "New Shop Offer", menuName = "Shop/Shop Offer", order = 0)]
public sealed class ShopOffer : ScriptableObject
{
    [Header("Display")]
    public LocalizedText itemName;
    public LocalizedText description;
    public Sprite icon;

    [Header("Economy")]
    public int price;

    [Header("Delivery")]
    [Tooltip("Stable item definition delivered by this offer.")]
    public ItemDefinition deliverableItem;

    [Tooltip("Optional world pickup prefab spawned from a drone delivery crate. Falls back to deliverableItem.WorldPrefab.")]
    public GameObject worldDeliveryPrefab;

    public GameObject DeliveryPrefab =>
        worldDeliveryPrefab != null
            ? worldDeliveryPrefab
            : deliverableItem != null ? deliverableItem.WorldPrefab : null;
}
