using UnityEngine;

namespace Encounters
{
    [CreateAssetMenu(
        fileName = "GameTimeReached",
        menuName = "Very Wild Marry's/Encounters/Conditions/Game Time Reached")]
    public sealed class GameTimeReachedCondition : EncounterCondition
    {
        [SerializeField, Min(0f)] private float seconds;
        public float Seconds => seconds;

#if UNITY_EDITOR
        public void EditorConfigure(float configuredSeconds)
        {
            seconds = Mathf.Max(0f, configuredSeconds);
        }
#endif
    }
}
