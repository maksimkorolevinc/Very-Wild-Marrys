using TMPro;
using UnityEngine;
using VContainer;

public sealed class ResourceCountView : MonoBehaviour
{
    [SerializeField] private ResourceDefinition resource;
    [SerializeField] private TMP_Text label;
    [SerializeField] private bool showCapacity;
    [SerializeField] private bool tintWhenEmpty;
    [SerializeField] private Color normalColor = new(0.212f, 0.141f, 0.278f, 1f);
    [SerializeField] private Color emptyColor = new(0.710f, 0.188f, 0.290f, 1f);
    private ResourceInventory inventory;
    [Inject] public void Construct(ResourceInventory source)
    {
        if (inventory != null) inventory.Changed -= Refresh;
        inventory = source;
        inventory.Changed += Refresh;
        Refresh(resource, inventory.Count(resource));
    }
    private void Refresh(ResourceDefinition changed, int count)
    {
        if (changed != resource || label == null) return;
        label.text = showCapacity && resource != null ? $"{count}/{resource.Capacity}" : count.ToString();
        if (tintWhenEmpty) label.color = count <= 0 ? emptyColor : normalColor;
    }
    private void OnDestroy() { if (inventory != null) inventory.Changed -= Refresh; }
}
