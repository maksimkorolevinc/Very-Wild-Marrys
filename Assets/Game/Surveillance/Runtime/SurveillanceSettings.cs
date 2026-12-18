using UnityEngine;

namespace Surveillance
{
    [CreateAssetMenu(
        fileName = "SurveillanceSettings",
        menuName = "Very Wild Marry's/Surveillance/Surveillance Settings")]
    public sealed class SurveillanceSettings : ScriptableObject
    {
        [Header("Camera active interval")]
        [SerializeField, Min(0.1f)] private float minActiveSeconds = 10f;
        [SerializeField, Min(0.1f)] private float maxActiveSeconds = 30f;

        [Header("Camera idle interval")]
        [SerializeField, Min(0.1f)] private float minIdleSeconds = 5f;
        [SerializeField, Min(0.1f)] private float maxIdleSeconds = 10f;

        public float MinActiveSeconds => Mathf.Max(0.1f, minActiveSeconds);
        public float MaxActiveSeconds => Mathf.Max(MinActiveSeconds, maxActiveSeconds);
        public float MinIdleSeconds => Mathf.Max(0.1f, minIdleSeconds);
        public float MaxIdleSeconds => Mathf.Max(MinIdleSeconds, maxIdleSeconds);
    }
}
