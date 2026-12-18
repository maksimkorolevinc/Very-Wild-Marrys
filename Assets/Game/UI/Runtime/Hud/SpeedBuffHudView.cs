using DG.Tweening;
using Infrastructure.Unity.Player;
using Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace UI.Hud
{
    /// <summary>
    /// Bottom HUD badge indicating that the Energy Drink speed boost is currently active,
    /// displaying a crisp lightning bolt icon, localized label, live M:SS countdown, and progress bar.
    /// Styled per Docs/UIStyle.md (comic paper card, plum outline, mint accent).
    /// </summary>
    public sealed class SpeedBuffHudView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform cardTransform;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private Image progressFill;

        private PlayerSpeedBuffService buffService;
        private Tween visibilityTween;
        private bool shown;
        private int lastDisplayedSeconds = -1;

        public bool IsVisible => shown;

        [Inject]
        public void Construct(PlayerSpeedBuffService service)
        {
            Unsubscribe();
            buffService = service;
            if (isActiveAndEnabled)
            {
                Subscribe();
                RefreshImmediate();
            }
        }

        private void Awake()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            shown = false;
        }

        private void OnEnable()
        {
            GameLocale.Changed += RefreshLocalizedTitle;
            Subscribe();
            RefreshImmediate();
        }

        private void OnDisable()
        {
            GameLocale.Changed -= RefreshLocalizedTitle;
            Unsubscribe();
            visibilityTween?.Kill();
            visibilityTween = null;
        }

        private void Update()
        {
            if (buffService == null) return;
            bool active = buffService.IsActive;
            if (active != shown)
                SetVisible(active, animate: true);

            if (!active) return;

            int wholeSeconds = Mathf.CeilToInt(buffService.RemainingSeconds);
            if (wholeSeconds != lastDisplayedSeconds)
            {
                lastDisplayedSeconds = wholeSeconds;
                int minutes = wholeSeconds / 60;
                int seconds = wholeSeconds % 60;
                if (timerText != null)
                    timerText.text = $"{minutes}:{seconds:00}";
            }

            if (progressFill != null)
                progressFill.fillAmount = buffService.NormalizedRemaining;
        }

        private void OnBuffChanged()
        {
            if (buffService == null) return;
            lastDisplayedSeconds = -1;
            SetVisible(buffService.IsActive, animate: true);
            RefreshLocalizedTitle();
        }

        private void RefreshImmediate()
        {
            RefreshLocalizedTitle();
            lastDisplayedSeconds = -1;
            bool active = buffService != null && buffService.IsActive;
            SetVisible(active, animate: false);
        }

        private void RefreshLocalizedTitle()
        {
            if (titleText != null)
                titleText.text = GameLocale.Text("УСКОРЕНИЕ", "SPEED BOOST");
        }

        private void SetVisible(bool visible, bool animate)
        {
            shown = visible;
            visibilityTween?.Kill();

            if (canvasGroup == null) return;

            if (!animate)
            {
                canvasGroup.alpha = visible ? 1f : 0f;
                if (cardTransform != null) cardTransform.localScale = Vector3.one;
                return;
            }

            if (visible)
            {
                if (cardTransform != null) cardTransform.localScale = Vector3.one * 0.72f;
                var seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
                seq.Append(canvasGroup.DOFade(1f, 0.20f));
                if (cardTransform != null)
                    seq.Join(cardTransform.DOScale(1f, 0.28f).SetEase(Ease.OutBack));
                visibilityTween = seq;
            }
            else
            {
                var seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
                seq.Append(canvasGroup.DOFade(0f, 0.18f));
                if (cardTransform != null)
                    seq.Join(cardTransform.DOScale(0.86f, 0.18f).SetEase(Ease.InQuad));
                visibilityTween = seq;
            }
        }

        private void Subscribe()
        {
            if (buffService != null) buffService.Changed += OnBuffChanged;
        }

        private void Unsubscribe()
        {
            if (buffService != null) buffService.Changed -= OnBuffChanged;
        }
    }
}
