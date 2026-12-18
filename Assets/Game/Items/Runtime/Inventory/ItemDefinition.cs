using Interaction;
using Surveillance;
using Localization;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Items/Item")]
public sealed class ItemDefinition : ScriptableObject
{
    [SerializeField] private string id;
    [SerializeField] private LocalizedText displayName;
    [SerializeField] private Sprite icon;
    [SerializeField] private GameObject worldPrefab;
    [SerializeField] private GameObject equippedPrefab;
    [SerializeField] private ItemOccupancy occupancy = ItemOccupancy.Hands;
    [SerializeField] private bool consumedOnActivation;
    [SerializeField] private bool dropOnCompletion;
    [SerializeField] private bool allowParallelCopies;
    [SerializeField] private bool uninterruptibleWhileActive;
    [SerializeField] private ResourceDefinition resource;
    [SerializeField, Min(0)] private int resourceCost;
    [SerializeField] private ConductDefinition conduct;
    public string Id => id;
    public string DisplayName => displayName.Value;
    public Sprite Icon => icon;
    public GameObject WorldPrefab => worldPrefab;
    public GameObject EquippedPrefab => equippedPrefab;
    public ItemOccupancy Occupancy => occupancy;
    public bool ConsumedOnActivation => consumedOnActivation;
    public bool DropOnCompletion => dropOnCompletion;
    public bool AllowParallelCopies => allowParallelCopies;
    public bool UninterruptibleWhileActive => uninterruptibleWhileActive;
    public ResourceDefinition Resource => resource;
    public int ResourceCost => Mathf.Max(0, resourceCost);
    public ConductDefinition Conduct => conduct;
    public bool IsEquippable => equippedPrefab != null;
}
