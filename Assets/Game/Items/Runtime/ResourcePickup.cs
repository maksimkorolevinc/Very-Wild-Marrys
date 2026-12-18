using Core;
using Interaction;
using UnityEngine;
using VContainer;

public sealed class ResourcePickup : MonoBehaviour, IInteractionTarget, ISessionResettable
{
    [SerializeField] private ResourceDefinition resource;
    [SerializeField, Min(0)] private int quantity = 6;
    [SerializeField] private bool fillToCapacity = true;
    [SerializeField] private bool destroyOnPickup;
    [SerializeField] private bool hasLimitedStock;
    [SerializeField, Min(1)] private int initialStock = 10;
    [SerializeField, Min(0f)] private float cooldown = 1f;
    [SerializeField] private SoundData pickUp;
    private ResourceInventory inventory;
    private AudioService audio;
    private float availableAt;
    private bool consumed;
    private int remainingStock;
    public ResourceDefinition Resource => resource;
    public bool HasLimitedStock => hasLimitedStock;
    public int RemainingStock => hasLimitedStock ? remainingStock : -1;
    public bool CanInteract => !consumed && resource != null && inventory != null && Time.time >= availableAt
        && (!hasLimitedStock || (remainingStock > 0 && inventory.Count(resource) < resource.Capacity))
        && (!destroyOnPickup || inventory.Count(resource) < resource.Capacity);
    public InteractionAction Action => InteractionAction.TakeSupplies;
    private void Awake() => remainingStock = Mathf.Max(1, initialStock);
    [Inject] public void Construct(ResourceInventory store, AudioService service) { inventory = store; audio = service; }
    public bool TryInteract()
    {
        if (!CanInteract) return false;
        if (hasLimitedStock)
        {
            int space = Mathf.Max(0, resource.Capacity - inventory.Count(resource));
            int take = fillToCapacity
                ? Mathf.Min(remainingStock, space)
                : Mathf.Min(remainingStock, Mathf.Min(quantity, space));
            if (take <= 0) return false;
            inventory.Add(resource, take, false);
            remainingStock = Mathf.Max(0, remainingStock - take);
            availableAt = Time.time + cooldown;
            audio?.CreateSound().WithSoundData(pickUp).With2D().Play();
            if (destroyOnPickup && remainingStock <= 0)
            {
                consumed = true;
                Destroy(gameObject);
            }
            return true;
        }
        inventory.Add(resource, quantity, fillToCapacity);
        availableAt = Time.time + cooldown;
        audio?.CreateSound().WithSoundData(pickUp).With2D().Play();
        if (destroyOnPickup)
        {
            consumed = true;
            Destroy(gameObject);
        }
        return true;
    }
    public void ResetSessionState() { availableAt = 0f; consumed = false; remainingStock = Mathf.Max(1, initialStock); }
}
