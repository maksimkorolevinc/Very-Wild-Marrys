using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameEvents
{
    [CreateAssetMenu(
        fileName = "GameEventCatalog",
        menuName = "Very Wild Marry's/Game Events/Game Event Catalog")]
    public sealed class GameEventCatalog : ScriptableObject
    {
        [Header("Scheduler")]
        [Tooltip("Минимальное реальное время между попытками запуска GameEvent.")]
        [SerializeField, Min(0.1f)] private float minAttemptDelay = 20f;

        [Tooltip("Максимальное реальное время между попытками запуска GameEvent.")]
        [SerializeField, Min(0.1f)] private float maxAttemptDelay = 30f;

        [SerializeField] private GameEventDefinition[] events =
            Array.Empty<GameEventDefinition>();

        public IReadOnlyList<GameEventDefinition> Events => events;
        public float MinAttemptDelay => minAttemptDelay;
        public float MaxAttemptDelay => Mathf.Max(minAttemptDelay, maxAttemptDelay);

#if UNITY_EDITOR
        public void EditorConfigure(
            GameEventDefinition[] configuredEvents,
            float configuredMinAttemptDelay = 20f,
            float configuredMaxAttemptDelay = 30f)
        {
            events = configuredEvents ?? Array.Empty<GameEventDefinition>();
            minAttemptDelay = Mathf.Max(0.1f, configuredMinAttemptDelay);
            maxAttemptDelay = Mathf.Max(minAttemptDelay, configuredMaxAttemptDelay);
        }
#endif
    }
}
