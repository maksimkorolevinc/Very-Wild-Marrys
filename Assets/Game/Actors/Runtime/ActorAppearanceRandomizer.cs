using System;
using Core;
using UnityEngine;
using VContainer;

namespace Actors
{
    /// <summary>
    /// Переносит старую BaseCustomer.SetAppearance() в отдельную capability.
    ///
    /// Внешний вид теперь не является обязанностью Brain: один и тот же Brain
    /// может работать с разными наборами моделей.
    /// </summary>
    public sealed class ActorAppearanceRandomizer : MonoBehaviour
    {
        [SerializeField] private GameObject[] appearances = Array.Empty<GameObject>();

        // Random тоже является зависимостью gameplay-логики.
        // Не используем UnityEngine.Random напрямую: иначе этот компонент
        // нельзя нормально контролировать в тестах и мы снова обходим Core abstraction.
        private IRandomSource _random;

        [Inject]
        public void Construct(IRandomSource random)
        {
            _random = random;
        }

        private void Start()
        {
            CollectAndRandomize();
        }

        public void CollectAndRandomize()
        {
            if (appearances == null || appearances.Length == 0)
                return;

            for (int i = 0; i < appearances.Length; i++)
                if (appearances[i] != null)
                    appearances[i].SetActive(false);

            if (_random == null)
            {
                // Такое возможно только если prefab был создан НЕ через VContainer.
                // Лучше явно увидеть ошибку, чем тихо свалиться обратно на
                // UnityEngine.Random и получить две разные архитектурные модели.
                Debug.LogError(
                    $"[{nameof(ActorAppearanceRandomizer)}] IRandomSource was not injected on '{name}'. " +
                    "Spawn this Actor through VContainer/IObjectResolver.",
                    this);

                return;
            }

            int randomIndex = _random.Range(0, appearances.Length);
            if (appearances[randomIndex] != null)
                appearances[randomIndex].SetActive(true);
        }

#if UNITY_EDITOR
        public void EditorConfigure(GameObject[] configuredAppearances)
        {
            appearances = configuredAppearances ?? Array.Empty<GameObject>();
        }
#endif
    }
}
