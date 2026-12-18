using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace WorldCleaning
{
    [RequireComponent(typeof(DecalProjector))]
    public sealed class DirtDecalView : MonoBehaviour
    {
        private DecalProjector projector;
        private float fullOpacity;
        private void Awake() { projector = GetComponent<DecalProjector>(); fullOpacity = projector.fadeFactor; }
        public void ShowProgress(float progress)
        {
            if (projector != null) projector.fadeFactor = fullOpacity * (1f - Mathf.Clamp01(progress));
        }
    }
}
