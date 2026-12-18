using GameplayTags;
using UnityEngine;

namespace Encounters
{
    /// <summary>
    /// Запрещает Encounter, пока активен указанный SO GameplayTag.
    /// Здесь нет строк — одинаковый смысл всегда ссылается на один asset.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NoActiveTag",
        menuName = "Very Wild Marry's/Encounters/Conditions/No Active Tag")]
    public sealed class NoActiveTagCondition : EncounterCondition
    {
        [SerializeField] private GameplayTag tag;
        public GameplayTag Tag => tag;

#if UNITY_EDITOR
        public void EditorConfigure(GameplayTag configuredTag)
        {
            tag = configuredTag;
        }
#endif
    }
}
