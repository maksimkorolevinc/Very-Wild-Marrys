using UnityEngine;

namespace GamePresentation
{
    public sealed class ScanFeedbackView : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;
        [SerializeField, Min(0)] private int materialIndex = 1;
        [SerializeField, Min(0f)] private float pulseDelay;
        [SerializeField, Min(0.01f)] private float successFlashDuration = 1f;
        private MaterialPropertyBlock properties;
        private bool unscanned;
        private float pulseElapsed, flashRemaining;
        private static readonly int PulseActive = Shader.PropertyToID("_PulseActive");
        private static readonly int FlashAmount = Shader.PropertyToID("_FlashAmount");
        public void ShowUnscanned(bool value)
        {
            unscanned = value;
            pulseElapsed = 0f;
            flashRemaining = 0f;
            Refresh();
        }
        public void ShowScanned()
        {
            unscanned = false;
            flashRemaining = Mathf.Max(0.01f, successFlashDuration);
            Refresh();
        }
        private void Update()
        {
            pulseElapsed += Time.deltaTime;
            flashRemaining = Mathf.Max(0f, flashRemaining - Time.deltaTime);
            Refresh();
        }
        private void Refresh()
        {
            if (targetRenderer == null || materialIndex >= targetRenderer.sharedMaterials.Length) return;
            properties ??= new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(properties, materialIndex);
            properties.SetFloat(PulseActive, unscanned && pulseElapsed >= pulseDelay ? 1f : 0f);
            properties.SetFloat(FlashAmount, flashRemaining / Mathf.Max(0.01f, successFlashDuration));
            targetRenderer.SetPropertyBlock(properties, materialIndex);
        }
        private void OnDisable()
        {
            unscanned = false;
            flashRemaining = 0f;
            Refresh();
        }
    }
}
