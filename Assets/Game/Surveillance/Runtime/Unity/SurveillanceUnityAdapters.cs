using Surveillance;
using UnityEngine;

namespace Infrastructure.Unity.Surveillance
{
    /// <summary>
    /// Reads only the player conduct facts Surveillance needs.
    /// </summary>
    public sealed class PlayerConductReader : IPlayerConductReader
    {
        private readonly ConductRegistry registry;
        public PlayerConductReader(ConductRegistry conductRegistry, Transform playerTransform)
        { registry = conductRegistry; PlayerTransform = playerTransform; }
        public System.Collections.Generic.IReadOnlyDictionary<object, ConductDefinition> ActiveConduct => registry.Active;
        public Transform PlayerTransform { get; }

    }

    /// <summary>
    /// Unity presentation boundary for surveillance feedback.
    /// </summary>
    public sealed class SurveillanceFeedback : ISurveillanceFeedback
    {
        private readonly CameraIndicator cameraIndicator;
        private readonly IndicatorService indicatorService;

        public SurveillanceFeedback(
            CameraIndicator configuredCameraIndicator,
            IndicatorService configuredIndicatorService)
        {
            cameraIndicator = configuredCameraIndicator;
            indicatorService = configuredIndicatorService;
        }

        public void SetViolation(
            bool active,
            Transform cameraTransform,
            Transform playerTransform)
        {
            if (cameraIndicator != null)
            {
                cameraIndicator.gameObject.SetActive(active);

                if (active && cameraTransform != null)
                    cameraIndicator.cameraPosition = cameraTransform.position;
            }

            if (!active || cameraTransform == null || playerTransform == null)
                return;

            Vector3 toPlayer =
                (playerTransform.position - cameraTransform.position).normalized;

            indicatorService?.ShowIndicator(
                cameraTransform,
                -1f,
                1f,
                toPlayer * 1.5f);
        }
    }
}
