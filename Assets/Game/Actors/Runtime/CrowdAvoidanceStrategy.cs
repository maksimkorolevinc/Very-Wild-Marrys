using System;
using UnityEngine;
using UnityEngine.AI;

namespace Actors
{
    public enum NavigationIntent
    {
        Default,
        Queueing,
        Roaming,
        Sneaking,
        Fleeing
    }

    [Serializable]
    public readonly struct CrowdAvoidanceSettings
    {
        public readonly float RadiusMultiplier;
        public readonly float MinimumStoppingDistance;
        public readonly int PriorityMin;
        public readonly int PriorityMax;
        public readonly ObstacleAvoidanceType Quality;
        public readonly bool AutoBraking;

        public CrowdAvoidanceSettings(
            float radiusMultiplier,
            float minimumStoppingDistance,
            int priorityMin,
            int priorityMax,
            ObstacleAvoidanceType quality,
            bool autoBraking)
        {
            RadiusMultiplier = Mathf.Max(0.1f, radiusMultiplier);
            MinimumStoppingDistance = Mathf.Max(0f, minimumStoppingDistance);
            PriorityMin = Mathf.Clamp(priorityMin, 0, 99);
            PriorityMax = Mathf.Clamp(priorityMax, PriorityMin, 99);
            Quality = quality;
            AutoBraking = autoBraking;
        }
    }

    /// <summary>
    /// Replaceable navigation policy. It never receives NavMeshAgent and therefore
    /// cannot fight NavigationMotor for ownership of Unity navigation state.
    /// A prefab references its own asset, so Customer/Pig/Thief may use different
    /// policies without branching inside ActorBrain.
    /// </summary>
    [CreateAssetMenu(
        fileName = "CrowdAvoidanceStrategy",
        menuName = "Very Wild Marry's/Actors/Crowd Avoidance Strategy")]
    public sealed class CrowdAvoidanceStrategy : ScriptableObject
    {
        [SerializeField, Range(0.5f, 2f)] private float radiusMultiplier = 1.05f;
        [SerializeField, Range(0f, 2f)] private float minimumStoppingDistance = 0.2f;
        [SerializeField, Range(0, 99)] private int priorityMin = 25;
        [SerializeField, Range(0, 99)] private int priorityMax = 75;
        [SerializeField] private ObstacleAvoidanceType quality =
            ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        [SerializeField] private bool autoBraking = true;

        [Header("Intent modifiers")]
        [SerializeField, Range(-30, 30)] private int queueingPriorityOffset = -10;
        [SerializeField, Range(-30, 30)] private int fleeingPriorityOffset = -20;
        [SerializeField, Range(-30, 30)] private int roamingPriorityOffset = 10;
        [SerializeField] private bool disableBrakingWhileFleeing = true;

        public CrowdAvoidanceSettings Evaluate(NavigationIntent intent, int stableSeed)
        {
            int offset = intent switch
            {
                NavigationIntent.Queueing => queueingPriorityOffset,
                NavigationIntent.Fleeing => fleeingPriorityOffset,
                NavigationIntent.Roaming => roamingPriorityOffset,
                _ => 0
            };

            int min = Mathf.Clamp(Mathf.Min(priorityMin, priorityMax) + offset, 0, 99);
            int max = Mathf.Clamp(Mathf.Max(priorityMin, priorityMax) + offset, min, 99);
            int span = Mathf.Max(1, max - min + 1);
            int priority = min + Mathf.Abs(stableSeed) % span;

            return new CrowdAvoidanceSettings(
                radiusMultiplier,
                minimumStoppingDistance,
                priority,
                priority,
                quality,
                intent == NavigationIntent.Fleeing && disableBrakingWhileFleeing
                    ? false
                    : autoBraking);
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            float configuredRadiusMultiplier,
            float configuredMinimumStoppingDistance,
            int configuredPriorityMin,
            int configuredPriorityMax,
            bool configuredAutoBraking)
        {
            radiusMultiplier = configuredRadiusMultiplier;
            minimumStoppingDistance = configuredMinimumStoppingDistance;
            priorityMin = configuredPriorityMin;
            priorityMax = configuredPriorityMax;
            autoBraking = configuredAutoBraking;
        }
#endif
    }
}
