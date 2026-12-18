using UnityEngine;

namespace Encounters
{
    /// <summary>
    /// Используется Pig/Thief: если физической коробки нет, им нечего красть/есть.
    /// </summary>
    [CreateAssetMenu(
        fileName = "MinimumBoxes",
        menuName = "Very Wild Marry's/Encounters/Conditions/Minimum Boxes")]
    public sealed class MinimumBoxesCondition : EncounterCondition
    {
        [SerializeField, Min(0)] private int minimum = 1;
        public int Minimum => minimum;

#if UNITY_EDITOR
        public void EditorConfigure(int configuredMinimum)
        {
            minimum = Mathf.Max(0, configuredMinimum);
        }
#endif
    }
}
