using System;
using System.Collections.Generic;
using Actors;
using Core;
using GameplayTags;
using Localization;
using UnityEngine;

namespace Encounters
{
    /// <summary>
    /// Одна запись о том, какого Actor'а и в каком количестве надо создать
    /// внутри конкретного Encounter.
    ///
    /// Никаких speculative role/context данных здесь нет: если конкретной механике
    /// позже действительно понадобится роль, она получит отдельную обоснованную модель.
    /// </summary>
    [Serializable]
    public sealed class ActorSpawnEntry
    {
        [SerializeField] private ActorDefinition actor;
        [SerializeField, Min(1)] private int count = 1;
        [Tooltip("Другие ActorDefinition для случайного выбора в этом месте встречи.")]
        [SerializeField] private ActorDefinition[] alternatives = Array.Empty<ActorDefinition>();

        public ActorDefinition Actor => actor;
        public int Count => Mathf.Max(1, count);

        public ActorDefinition SelectActor(IRandomSource random)
        {
            if (alternatives == null || alternatives.Length == 0)
                return actor;

            var choices = new List<ActorDefinition>(alternatives.Length + 1);
            if (actor != null && actor.Prefab != null)
                choices.Add(actor);
            foreach (var alternative in alternatives)
                if (alternative != null && alternative.Prefab != null)
                    choices.Add(alternative);

            if (choices.Count == 0)
                return null;
            return choices.Count == 1 ? choices[0] : choices[random.Range(0, choices.Count)];
        }
    }

    /// <summary>
    /// Encounter = не NPC, а целая игровая ситуация/встреча.
    /// Он может содержать одного обычного клиента, одного вора
    /// или сразу группу из нескольких вооружённых Actor'ов.
    /// </summary>
    [CreateAssetMenu(
        fileName = "EncounterDefinition",
        menuName = "Very Wild Marry's/Encounters/Encounter Definition")]
    public sealed class EncounterDefinition : ScriptableObject
    {
        [SerializeField] private string stableId;
        [SerializeField] private LocalizedText displayName;

        [Header("Selection")]
        [Tooltip("Относительный вес при случайном выборе среди разрешённых Encounter'ов.")]
        [SerializeField, Min(0f)] private float weight = 1f;

        [Tooltip("Минимальная пауза перед повторным запуском именно этого Encounter.")]
        [SerializeField, Min(0f)] private float cooldownSeconds = 30f;

        [Tooltip("Сколько экземпляров этого Encounter может быть активно одновременно.")]
        [SerializeField, Min(1)] private int maxConcurrent = 1;

        [Header("Runtime tags")]
        [Tooltip(
            "Не строки, а GameplayTag assets. Так один и тот же смысл нельзя случайно " +
            "написать с разным регистром или опечаткой.")]
        [SerializeField] private GameplayTag[] tags = Array.Empty<GameplayTag>();

        [Header("Eligibility")]
        [SerializeField] private EncounterCondition[] conditions =
            Array.Empty<EncounterCondition>();

        [Header("Actors")]
        [Tooltip("Actors arrive together through one randomly selected entrance.")]
        [SerializeField] private bool spawnTogether;
        [SerializeField] private ActorSpawnEntry[] actors =
            Array.Empty<ActorSpawnEntry>();

        [SerializeField] private OutcomeReward[] outcomeRewards = Array.Empty<OutcomeReward>();
        public IReadOnlyList<OutcomeReward> OutcomeRewards => outcomeRewards;

        public string StableId => stableId;
        public string DisplayName => displayName.Value;
        public float Weight => weight;
        public float CooldownSeconds => cooldownSeconds;
        public int MaxConcurrent => maxConcurrent;
        public IReadOnlyList<GameplayTag> Tags => tags;
        public IReadOnlyList<EncounterCondition> Conditions => conditions;
        public IReadOnlyList<ActorSpawnEntry> Actors => actors;
        public bool SpawnTogether => spawnTogether;

    }

}
