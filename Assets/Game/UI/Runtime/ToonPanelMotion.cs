using UnityEngine;

namespace GamePresentation
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class ToonPanelMotion : MonoBehaviour
    {
        [SerializeField] private CanvasGroup visibility;
        [SerializeField, Min(0.01f)] private float enterDuration = 0.30f;
        [SerializeField, Min(0f)] private float enterOffset = 16f;

        private RectTransform panel;
        private Vector2 restingPosition;
        private bool wasVisible;
        private float progress = 1f;

        private void Awake()
        {
            panel = (RectTransform)transform;
            restingPosition = panel.anchoredPosition;
        }

        private void Update()
        {
            bool visible = visibility == null || visibility.alpha > 0.01f;
            if (visible && !wasVisible)
                progress = 0f;

            wasVisible = visible;
            if (!visible || progress >= 1f)
                return;

            progress = Mathf.Min(1f, progress + Time.unscaledDeltaTime / enterDuration);
            float remaining = progress - 1f;
            float eased = 1f + remaining * remaining * (2.8f * remaining + 1.8f);
            panel.localScale = Vector3.LerpUnclamped(new Vector3(0.96f, 0.90f, 1f), Vector3.one, eased);
            panel.anchoredPosition = restingPosition + new Vector2(0f, Mathf.LerpUnclamped(-enterOffset, 0f, eased));
        }

        private void OnDisable()
        {
            if (panel == null)
                return;

            wasVisible = false;
            progress = 1f;
            panel.localScale = Vector3.one;
            panel.anchoredPosition = restingPosition;
        }
    }
}
