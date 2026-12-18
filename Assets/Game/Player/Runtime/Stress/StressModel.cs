using System;
using System.Collections.Generic;

public sealed class StressModel
{
    private readonly Dictionary<object, float> recoveryRates = new();
    public StressModel(float maxStress) => MaxStress = Math.Max(0.01f, maxStress);
    public float Current { get; private set; }
    public float MaxStress { get; }
    public bool Frozen { get; private set; }
    public void Reset() { Current = 0f; Frozen = false; recoveryRates.Clear(); }
    public void SetFrozen(bool frozen) => Frozen = frozen;
    public void Set(float value, bool ignoreFreeze = false) { if (!Frozen || ignoreFreeze) Current = Math.Clamp(value, 0f, MaxStress); }
    public void Add(float delta) { if (!Frozen) Set(Current + delta); }
    public void Tick(float deltaTime, float passiveStressPerSecond)
    {
        if (Frozen || deltaTime <= 0f) return;
        float recovery = 0f;
        foreach (float rate in recoveryRates.Values) recovery += rate;
        Add((passiveStressPerSecond - recovery) * deltaTime);
    }
    public void SetRecoveryRate(object owner, float rate)
    {
        if (owner == null) throw new ArgumentNullException(nameof(owner));
        if (rate > 0f) recoveryRates[owner] = rate; else recoveryRates.Remove(owner);
    }
    public void RemoveRecoveryRate(object owner) { if (owner != null) recoveryRates.Remove(owner); }
}
