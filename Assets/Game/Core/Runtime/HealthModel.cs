using System;

public sealed class HealthModel
{
    public HealthModel(float maximum) { Maximum = Math.Max(0.01f, maximum); Current = Maximum; }
    public float Maximum { get; }
    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;
    public event Action Changed;
    public event Action Died;
    public bool Damage(float amount)
    {
        if (IsDead || amount <= 0f || float.IsNaN(amount)) return false;
        Current = Math.Max(0f, Current - amount);
        Changed?.Invoke();
        if (IsDead) Died?.Invoke();
        return true;
    }
}
