using Interaction;
using UnityEngine;
using Infrastructure.Unity.Interaction;

public sealed class EquipmentPickup : MonoBehaviour, IEquipmentPickup, IHoldable
{
    [SerializeField] private ItemDefinition definition;
    [SerializeField] private bool exhausted;
    [SerializeField] private bool holdWhenExhausted;
    [SerializeField] private bool holdWhenAvailable;
    [SerializeField, Min(0f)] private float dropSpeed = 1.5f;
    [SerializeField, Min(0f)] private float dropLift = 0.5f;
    private bool equipped;
    private Rigidbody body;
    private Collider itemCollider;
    public ItemDefinition Definition => definition;
    public bool CanEquip => isActiveAndEnabled && !equipped && !exhausted && definition != null && definition.IsEquippable;
    public bool CanHold => isActiveAndEnabled && !equipped
        && ((exhausted && holdWhenExhausted) || (!exhausted && holdWhenAvailable))
        && body != null && !body.isKinematic && itemCollider != null && itemCollider.enabled && !itemCollider.isTrigger;
    private void Awake() { body = GetComponent<Rigidbody>(); itemCollider = GetComponent<Collider>(); }
    public void SetEquipped(bool value, Vector3 position)
    {
        equipped = value;
        if (!value) transform.position = position;
        gameObject.SetActive(!value);
    }
    public void Release(Vector3 position, bool spent, Ray view, Collider thrower = null, float? speed = null)
    {
        exhausted |= spent;
        SetEquipped(false, position);
        if (body != null)
        {
            Vector3 velocity = view.direction * (speed ?? dropSpeed);
            if (!speed.HasValue)
                velocity += Vector3.up * dropLift;
            WorldThrowMotion.Launch(gameObject, position, velocity, thrower, speed.HasValue ? view : null);
        }
    }
}
