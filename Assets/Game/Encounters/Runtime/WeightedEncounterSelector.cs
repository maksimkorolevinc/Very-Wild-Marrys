using System.Collections.Generic;
using Core;

namespace Encounters
{
    /// <summary>
    /// Выбирает один Encounter пропорционально Weight.
    /// Например веса 10, 2, 1 означают, что первый будет выпадать заметно чаще.
    /// </summary>
    public sealed class WeightedEncounterSelector : IEncounterSelector
    {
        private readonly IRandomSource _random;

        public WeightedEncounterSelector(IRandomSource random)
        {
            _random = random;
        }

        public EncounterDefinition Select(
            IReadOnlyList<EncounterDefinition> eligible)
        {
            if (eligible == null || eligible.Count == 0)
                return null;

            float totalWeight = 0f;

            for (int i = 0; i < eligible.Count; i++)
            {
                if (eligible[i] != null)
                    totalWeight += eligible[i].Weight;
            }

            // Если дизайнер случайно поставил всем Weight=0,
            // всё равно выбираем случайный элемент вместо полного отказа системы.
            if (totalWeight <= 0f)
                return eligible[_random.Range(0, eligible.Count)];

            float roll = _random.Range(0f, totalWeight);
            float accumulated = 0f;

            for (int i = 0; i < eligible.Count; i++)
            {
                EncounterDefinition candidate = eligible[i];

                if (candidate == null)
                    continue;

                accumulated += candidate.Weight;

                if (roll <= accumulated)
                    return candidate;
            }

            // Защита от ошибок float-точности на последней границе диапазона.
            return eligible[eligible.Count - 1];
        }
    }
}
