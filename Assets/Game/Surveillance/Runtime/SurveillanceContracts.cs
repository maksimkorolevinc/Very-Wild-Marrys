using UnityEngine;

namespace Surveillance
{
    /// <summary>
    /// Boundary for consequences outside the Surveillance feature. Surveillance
    /// only reports the penalty it calculated; it does not know Progression.
    /// </summary>
    public interface ISurveillancePenaltySink
    {
        void ApplyReputationDelta(float delta);
    }

    public interface IPlayerConductReader
    {
        System.Collections.Generic.IReadOnlyDictionary<object, ConductDefinition> ActiveConduct { get; }
        Transform PlayerTransform { get; }
    }

    public interface ISurveillanceCamera
    {
        Transform Transform { get; }
        bool PlayerInsideZone { get; }

        void LightOn();
        void LightOff();
    }

    /// <summary>
    /// UI/indicator feedback отделён от gameplay penalty rules.
    /// </summary>
    public interface ISurveillanceFeedback
    {
        void SetViolation(
            bool active,
            Transform cameraTransform,
            Transform playerTransform);
    }
}
