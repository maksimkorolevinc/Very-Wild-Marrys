using UnityEngine;

namespace DialogueSystem
{
    [CreateAssetMenu(fileName = "DialogueReputationRange", menuName = "Game/Dialogue/Conditions/Reputation Range")]
    public sealed class DialogueReputationRangeCondition : DialogueCondition
    {
        [SerializeField, Range(0f, 1f)] private float min;
        [SerializeField, Range(0f, 1f)] private float max = 1f;
        public float Min => min;
        public float Max => max;
    }
}
