using Core;
using Interaction;
using Infrastructure.Unity.Player;
using UnityEngine;
using VContainer;

public sealed class ItemSupply : MonoBehaviour, IInteractionTarget, ISessionResettable
{
    [SerializeField] private ItemDefinition item;
    [SerializeField, Min(1)] private int initialQuantity = 6;
    [SerializeField] private GameObject[] quantityVisuals;
    private int quantity;
    private PlayerItemController player;
    public int Quantity => quantity;
    public bool CanInteract => quantity > 0 && player != null;
    public InteractionAction Action => InteractionAction.TakeSupplies;
    [Inject] public void Construct(PlayerItemController items) => player = items;
    private void Awake() { quantity = initialQuantity; Refresh(); }
    public bool TryInteract()
    {
        if (!CanInteract || !player.TryAcquire(item)) return false;
        quantity--;
        Refresh();
        return true;
    }
    private void Refresh()
    {
        if (quantityVisuals == null) return;
        for (int i = 0; i < quantityVisuals.Length; i++)
            if (quantityVisuals[i] != null) quantityVisuals[i].SetActive(i < quantity);
    }
    public void ResetSessionState() { quantity = initialQuantity; Refresh(); }
}
