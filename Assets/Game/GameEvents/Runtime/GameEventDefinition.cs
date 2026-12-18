using System;
using System.Collections.Generic;
using GameplayTags;
using Localization;
using UnityEngine;

namespace GameEvents
{
    /// <summary>
    /// Data-driven описание игрового события.
    /// Здесь только content: weight, cooldown, tags, conditions и effects.
    /// </summary>
    [CreateAssetMenu(
        fileName = "GameEventDefinition",
        menuName = "Very Wild Marry's/Game Events/Game Event Definition")]
    public sealed class GameEventDefinition : ScriptableObject
    {
        [SerializeField] private string stableId;
        [SerializeField] private LocalizedText displayName;
        [Tooltip("Events sharing this group cannot overlap, including manual triggers.")]
        [SerializeField] private GameplayTag exclusiveGroup;

        [Header("Selection")]
        [SerializeField, Min(0f)] private float weight = 1f;
        [SerializeField, Min(0f)] private float cooldownSeconds = 60f;

        [Tooltip("Длительность активной фазы в реальных секундах. Теги сохраняются до завершения owned outro; пауза замораживает таймер.")]
        [SerializeField, Min(0f)] private float activeDurationSeconds;

        [Header("Tags")]
        [SerializeField] private GameplayTag[] tags =
            Array.Empty<GameplayTag>();

        [Header("Conditions")]
        [SerializeField] private GameEventCondition[] conditions =
            Array.Empty<GameEventCondition>();

        [Header("Effects")]
        [SerializeField] private GameEventEffect[] effects =
            Array.Empty<GameEventEffect>();

        public string StableId => stableId;
        public string DisplayName => displayName.Value;
        public GameplayTag ExclusiveGroup => exclusiveGroup;
        public float Weight => weight;
        public float CooldownSeconds => cooldownSeconds;
        public float ActiveDurationSeconds => activeDurationSeconds;
        public IReadOnlyList<GameplayTag> Tags => tags;
        public IReadOnlyList<GameEventCondition> Conditions => conditions;
        public IReadOnlyList<GameEventEffect> Effects => effects;

#if UNITY_EDITOR
        public void EditorConfigure(
            string id,
            string configuredDisplayName,
            float configuredWeight,
            float configuredCooldownSeconds,
            float configuredActiveDurationSeconds,
            GameplayTag[] configuredTags,
            GameEventCondition[] configuredConditions,
            GameEventEffect[] configuredEffects)
        {
            stableId = id;
            displayName = new LocalizedText(configuredDisplayName, configuredDisplayName);
            weight = Mathf.Max(0f, configuredWeight);
            cooldownSeconds = Mathf.Max(0f, configuredCooldownSeconds);
            activeDurationSeconds = Mathf.Max(0f, configuredActiveDurationSeconds);
            tags = configuredTags ?? Array.Empty<GameplayTag>();
            conditions = configuredConditions ?? Array.Empty<GameEventCondition>();
            effects = configuredEffects ?? Array.Empty<GameEventEffect>();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(stableId))
                stableId = Guid.NewGuid().ToString("N");
        }
#endif
    }
}
