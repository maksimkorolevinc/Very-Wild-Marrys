using Core;
using UnityEngine;

namespace Infrastructure.Unity
{
    /// <summary>
    /// Production-реализация IRandomSource.
    /// Это тонкий Adapter: вся логика остаётся в Core/feature-классах,
    /// а конкретно здесь мы связываем её с UnityEngine.Random.
    /// </summary>
    public sealed class UnityRandomSource : IRandomSource
    {
        public float Value01()
        {
            return Random.value;
        }

        public int Range(int minInclusive, int maxExclusive)
        {
            return Random.Range(minInclusive, maxExclusive);
        }

        public float Range(float minInclusive, float maxInclusive)
        {
            return Random.Range(minInclusive, maxInclusive);
        }
    }
}
