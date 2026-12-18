using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class StressEffectsView : MonoBehaviour
{
    [SerializeField] private PlayerStress source;
    [SerializeField] private Volume volume;
    private void LateUpdate()
    {
        if (source == null || volume == null || volume.profile == null) return;
        bool critical = source.CurrentStress >= source.MaxStress;
        if (volume.profile.TryGet(out DepthOfField depth)) depth.focusDistance.value = critical ? 0.1f : 100f;
        if (volume.profile.TryGet(out Vignette vignette)) vignette.intensity.value = critical ? 0.9f : 0.3f;
    }
}
