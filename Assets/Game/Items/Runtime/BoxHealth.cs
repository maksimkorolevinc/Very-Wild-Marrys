using Interaction;
using UnityEngine;

public sealed class BoxHealth : MonoBehaviour, IHitReceiver
{
    [SerializeField, Min(0.01f)] private float maxHealth = 100f;
    private HealthModel model;
    public HealthModel Model => model ??= new HealthModel(maxHealth);
    public float CurrentHealth => Model.Current;
    public void TakeDamage(float amount) => Model.Damage(amount);
    public void ReceiveHit(Hit hit) => TakeDamage(hit.Damage);
}
