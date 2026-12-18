using UnityEngine;

namespace Encounters
{
    [CreateAssetMenu(
        fileName = "ReputationBelow",
        menuName = "Very Wild Marry's/Encounters/Conditions/Reputation Below")]
    public sealed class ReputationBelowCondition : EncounterCondition
    {
        [SerializeField, Range(0f, 1f)] private float threshold = 0.5f;
        public float Threshold => threshold;
    }
}
