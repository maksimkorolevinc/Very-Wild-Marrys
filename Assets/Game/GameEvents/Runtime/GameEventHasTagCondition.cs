using GameplayTags;
using UnityEngine;

namespace GameEvents
{
    /// <summary>
    /// Проверяет наличие SO GameplayTag среди активных tags мира.
    /// Никаких строк — typo в Inspector невозможен.
    /// </summary>
    [CreateAssetMenu(
        fileName = "HasTag",
        menuName = "Very Wild Marry's/Game Events/Conditions/Has Tag")]
    public sealed class GameEventHasTagCondition : GameEventCondition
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
