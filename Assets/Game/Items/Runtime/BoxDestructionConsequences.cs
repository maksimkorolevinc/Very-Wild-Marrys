using Orders;
using Progression;
using UnityEngine;
using VContainer;

public sealed class BoxDestructionConsequences : MonoBehaviour
{
    [SerializeField] private BoxHealth health;
    [SerializeField] private HealthView view;
    [SerializeField] private WorldOrderBox orderBox;
    [SerializeField] private float minimumPenalty = 10f;
    [SerializeField] private float maximumPenalty = 20f;
    private IReputationService reputation;
    private bool resolved;
    [Inject] public void Construct(IReputationService service) => reputation = service;
    private void OnEnable()
    {
        if (health == null) health = GetComponent<BoxHealth>();
        if (health != null) health.Model.Died += OnDied;
    }
    private void OnDied()
    {
        if (resolved) return;
        resolved = true;
        if (orderBox == null || orderBox.Purpose == WorldBoxPurpose.Shipment)
            reputation?.Add(-Random.Range(minimumPenalty, Mathf.Max(minimumPenalty, maximumPenalty)));
        float delay = view != null ? view.DeathDuration : 0f;
        if (orderBox != null) orderBox.Remove(WorldBoxRemovalReason.Destroyed, delay);
        else Destroy(gameObject, delay);
    }
    private void OnDisable() { if (health != null) health.Model.Died -= OnDied; }
}
