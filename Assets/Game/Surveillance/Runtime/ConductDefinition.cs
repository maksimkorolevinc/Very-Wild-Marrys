using UnityEngine;

namespace Surveillance
{
    public enum PenaltyMode { PerObservedSecond, OncePerObservation }
    [CreateAssetMenu(menuName = "Game/Surveillance/Conduct")]
    public sealed class ConductDefinition : ScriptableObject
    {
        [SerializeField] private PenaltyMode penaltyMode;
        [SerializeField] private float reputationPenalty = -1.8f;
        public PenaltyMode Mode => penaltyMode;
        public float ReputationPenalty => reputationPenalty;
    }
}
