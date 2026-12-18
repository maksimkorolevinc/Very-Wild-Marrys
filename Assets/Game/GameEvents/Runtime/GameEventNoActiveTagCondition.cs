using GameplayTags;
using UnityEngine;

namespace GameEvents
{
    [CreateAssetMenu(
        fileName = "NoActiveTag",
        menuName = "Very Wild Marry's/Game Events/Conditions/No Active Tag")]
    public sealed class GameEventNoActiveTagCondition : GameEventCondition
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
