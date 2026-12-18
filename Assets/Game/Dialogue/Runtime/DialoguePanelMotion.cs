using UnityEngine;

namespace DialogueSystem
{
    [RequireComponent(typeof(CanvasGroup), typeof(RectTransform))]
    public sealed class DialoguePanelMotion : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float showDuration = 0.32f;
        [SerializeField, Min(0.01f)] private float hideDuration = 0.16f;

        private static readonly Vector3 RestingScale = new(0.89f, 0.75f, 1f);
        private const float RestingOffset = -24f;
        private const float RestingAngle = -3f;

        private CanvasGroup group;
        private bool visible;
        private bool animating;
        private float elapsed;
        private float startAlpha, startOffset, startAngle;
        private Vector3 startScale;

        public bool Paused { get; set; }

        public void SetVisible(bool show, bool immediate = false)
        {
            if (!immediate && visible == show)
                return;

            group ??= GetComponent<CanvasGroup>();
            var rect = (RectTransform)transform;
            visible = show;
            animating = !immediate && isActiveAndEnabled;
            if (!animating)
            {
                ApplyPose(rect, 1f, 1f);
                return;
            }

            elapsed = 0f;
            startAlpha = group.alpha;
            startOffset = rect.anchoredPosition.y;
            startAngle = Mathf.DeltaAngle(0f, rect.localEulerAngles.z);
            startScale = rect.localScale;
        }

        private void Update()
        {
            if (!animating || Paused)
                return;

            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / (visible ? showDuration : hideDuration));
            float remaining = progress - 1f;
            float motion = visible
                ? 1f + remaining * remaining * (2.8f * remaining + 1.8f)
                : progress * progress;
            float fade = Mathf.SmoothStep(0f, 1f, visible ? Mathf.Clamp01(progress * 1.8f) : progress);
            ApplyPose((RectTransform)transform, motion, fade);
            animating = progress < 1f;
        }

        private void ApplyPose(RectTransform rect, float motion, float fade)
        {
            group.alpha = Mathf.Lerp(startAlpha, visible ? 1f : 0f, fade);
            rect.localScale = Vector3.LerpUnclamped(startScale, visible ? Vector3.one : RestingScale, motion);
            rect.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(startOffset, visible ? 0f : RestingOffset, motion));
            float angle = Mathf.LerpUnclamped(startAngle, visible ? 0f : RestingAngle, motion);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void OnDisable() => SetVisible(visible, true);
    }
}
