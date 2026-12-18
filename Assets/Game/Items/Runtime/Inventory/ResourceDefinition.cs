using Localization;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Items/Resource")]
public sealed class ResourceDefinition : ScriptableObject
{
    [SerializeField] private LocalizedText displayName;
    [SerializeField, Min(1)] private int capacity = 6;
    [SerializeField, Min(0)] private int initialAmount;
    public string DisplayName => displayName.Value;
    public int Capacity => Mathf.Max(1, capacity);
    public int InitialAmount => Mathf.Clamp(initialAmount, 0, Capacity);
}
