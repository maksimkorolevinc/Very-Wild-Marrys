using Interaction;
using UnityEngine;

public sealed class DamageOnImpact : MonoBehaviour, IHoldLifecycle
{
    [SerializeField] private MonoBehaviour receiverSource;
    [SerializeField] private float damageMultiplier = 2f;
    [SerializeField] private float minVelocityToDamage = 3f;
    [SerializeField] private float maxVelocityToDamage = 6f;
    [SerializeField] private GameObject impactEffect;
    private IHitReceiver receiver;
    private bool hasBeenHeld;
    private void Awake()
    {
        receiver = receiverSource as IHitReceiver;
        damageMultiplier = Random.Range(2f, 5f);
        minVelocityToDamage = Random.Range(minVelocityToDamage, maxVelocityToDamage);
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (!hasBeenHeld || receiver == null || collision.relativeVelocity.magnitude <= minVelocityToDamage) return;
        receiver.ReceiveHit(new Hit(Mathf.Round((collision.relativeVelocity.magnitude - minVelocityToDamage) * damageMultiplier)));
        if (impactEffect != null && collision.contactCount > 0) Instantiate(impactEffect, collision.GetContact(0).point, Quaternion.identity);
    }
    public void OnHoldStarted() => hasBeenHeld = true;
    public void OnHoldEnded() { }
}
