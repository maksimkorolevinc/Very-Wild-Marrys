using System;
using Localization;
using UnityEngine;

namespace GameplayTags
{
    /// <summary>
    /// Narrow read-only query used by rules that only need to ask whether one tag
    /// is active. It intentionally does not expose registries or tag collections.
    /// </summary>
    public interface IActiveGameplayTagQuery
    {
        bool IsActive(GameplayTag tag);
    }

    /// <summary>
    /// Типобезопасный gameplay tag в виде ScriptableObject asset.
    ///
    /// Зачем это лучше строки:
    /// вместо "Combat" / "combat" / "Comabt" в Inspector мы всегда перетаскиваем
    /// ОДИН И ТОТ ЖЕ asset. Поэтому опечатка в названии больше не создаёт новый tag.
    ///
    /// В runtime tag сравнивается как ссылка на asset. stableId нужен не для
    /// сравнения, а для сохранений, логов и возможной сериализации в будущем.
    /// </summary>
    [CreateAssetMenu(
        fileName = "GameplayTag",
        menuName = "Very Wild Marry's/Gameplay Tags/Tag")]
    public sealed class GameplayTag : ScriptableObject
    {
        [SerializeField] private string stableId;
        [SerializeField] private LocalizedText displayName;

        [TextArea(2, 5)]
        [SerializeField] private string description;

        public string StableId => stableId;
        public string DisplayName =>
            string.IsNullOrWhiteSpace(displayName.Value) ? name : displayName.Value;
        public string Description => description;

#if UNITY_EDITOR
        /// <summary>
        /// Используется только Editor setup-helper'ами, чтобы создавать стандартные
        /// tags автоматически. Gameplay-код не должен менять tag asset во время игры.
        /// </summary>
        public void EditorConfigure(
            string id,
            string configuredDisplayName,
            string configuredDescription)
        {
            stableId = id;
            displayName = new LocalizedText(configuredDisplayName, configuredDisplayName);
            description = configuredDescription;
        }

        private void OnValidate()
        {
            // GUID-подобный stable id создаём один раз. Переименование asset после
            // этого не ломает его логическую идентичность.
            if (string.IsNullOrWhiteSpace(stableId))
                stableId = Guid.NewGuid().ToString("N");
        }
#endif
    }
}
