using System;
using System.Collections.Generic;
using Core;

public sealed class ResourceInventory : ISessionResettable
{
    private readonly Dictionary<ResourceDefinition, int> quantities = new();
    public event Action<ResourceDefinition, int> Changed;
    public int Count(ResourceDefinition resource)
    {
        if (resource == null) return 0;
        return quantities.TryGetValue(resource, out int count) ? count : resource.InitialAmount;
    }
    public bool CanSpend(ResourceDefinition resource, int amount) => amount >= 0 && (amount == 0 || resource != null && Count(resource) >= amount);
    public bool TrySpend(ResourceDefinition resource, int amount)
    {
        if (!CanSpend(resource, amount)) return false;
        if (amount > 0) Set(resource, Count(resource) - amount);
        return true;
    }
    public void Add(ResourceDefinition resource, int amount, bool fillToCapacity = false)
    {
        if (resource == null) return;
        Set(resource, fillToCapacity ? resource.Capacity : Math.Min(resource.Capacity, Count(resource) + Math.Max(0, amount)));
    }
    private void Set(ResourceDefinition resource, int amount)
    {
        quantities[resource] = amount;
        Changed?.Invoke(resource, amount);
    }
    public void ResetSessionState()
    {
        var previous = new List<ResourceDefinition>(quantities.Keys);
        quantities.Clear();
        foreach (var resource in previous)
            Changed?.Invoke(resource, resource != null ? resource.InitialAmount : 0);
    }
}
