using System;
using System.Collections.Generic;
using GameplayTags;
using Localization;
using UnityEngine;

namespace Actors
{
    /// <summary>
    /// Статическое описание Actor'а.
    ///
    /// В ScriptableObject лежит только definition/config:
    /// какой prefab спавнить, как actor называется и какие у него content-tags.
    /// Runtime-состояние конкретного заспавненного NPC (HP, текущий state, orderId)
    /// сюда НИКОГДА не записываем, иначе разные экземпляры начнут делить одно состояние.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ActorDefinition",
        menuName = "Very Wild Marry's/Actors/Actor Definition")]
    public sealed class ActorDefinition : ScriptableObject
    {
        [SerializeField] private string stableId;
        [SerializeField] private LocalizedText displayName;
        [SerializeField] private GameObject prefab;
        [Header("Content tags")]
        [Tooltip(
            "Actor tags тоже ScriptableObject assets. Например Customer, DeskUser, Crime. " +
            "Строки вручную больше не вводятся.")]
        [SerializeField] private GameplayTag[] tags = Array.Empty<GameplayTag>();

        public string StableId => stableId;
        public string DisplayName => displayName.Value;
        public GameObject Prefab => prefab;
        public IReadOnlyList<GameplayTag> Tags => tags;

#if UNITY_EDITOR
        /// <summary>
        /// Editor migration helper переносит данные из старого CustomerData сюда.
        /// В runtime definition остаётся immutable configuration.
        /// </summary>
        public void EditorConfigure(
            string id,
            string configuredDisplayName,
            GameObject configuredPrefab,
            GameplayTag[] configuredTags)
        {
            stableId = id;
            displayName = new LocalizedText(configuredDisplayName, configuredDisplayName);
            prefab = configuredPrefab;
            tags = configuredTags ?? Array.Empty<GameplayTag>();
        }

        private void OnValidate()
        {
            // ID генерируем в Editor, а не во время игры.
            // Поэтому сохранённый asset получает постоянный идентификатор,
            // который не меняется между запусками.
            if (string.IsNullOrWhiteSpace(stableId))
                stableId = Guid.NewGuid().ToString("N");
        }
#endif
    }
}
