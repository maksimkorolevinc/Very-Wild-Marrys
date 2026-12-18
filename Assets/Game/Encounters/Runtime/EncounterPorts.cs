using System;
using System.Collections.Generic;

namespace Encounters
{
    /// <summary>
    /// Strategy выбора одного Encounter из списка подходящих.
    /// Director не обязан знать, случайный ли выбор, приоритетный или сюжетный.
    /// </summary>
    public interface IEncounterSelector
    {
        EncounterDefinition Select(
            IReadOnlyList<EncounterDefinition> eligible);
    }

    /// <summary>
    /// Runtime-handle уже заспавненного Encounter.
    /// Director подписывается на Completed и снимает cooldown/active counters,
    /// когда все Actor'ы ситуации закончили жизнь.
    /// </summary>
    public interface IEncounterInstance : IDisposable
    {
        event Action Completed;
    }

    /// <summary>
    /// Порт между чистым Director и Unity Instantiate.
    /// </summary>
    public interface IEncounterSpawner
    {
        IEncounterInstance Spawn(EncounterDefinition definition);
    }
}
