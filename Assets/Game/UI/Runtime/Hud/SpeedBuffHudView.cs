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

    /// <summary>
    /// Crisp vector lightning bolt graphic for the Energy Drink speed buff HUD icon.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SpeedBoltGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float w = r.width;
            float h = r.height;
            float x0 = r.x;
            float y0 = r.y;

            // Classic comic zigzag lightning bolt (2 overlapping triangles + quad = 7 vertices)
            Vector2 p0 = new(x0 + w * 0.58f, y0 + h * 0.98f); // top tip
            Vector2 p1 = new(x0 + w * 0.16f, y0 + h * 0.44f); // mid-left outer
            Vector2 p2 = new(x0 + w * 0.48f, y0 + h * 0.44f); // mid-center inner
            Vector2 p3 = new(x0 + w * 0.36f, y0 + h * 0.02f); // bottom tip
            Vector2 p4 = new(x0 + w * 0.84f, y0 + h * 0.56f); // mid-right outer
            Vector2 p5 = new(x0 + w * 0.52f, y0 + h * 0.56f); // mid-center upper

            Color32 col = color;
            AddVert(vh, p0, col);
            AddVert(vh, p1, col);
            AddVert(vh, p2, col);
            AddVert(vh, p3, col);
            AddVert(vh, p4, col);
            AddVert(vh, p5, col);

            // Upper shard: p0 -> p1 -> p5 and p1 -> p2 -> p5
            vh.AddTriangle(0, 1, 5);
            vh.AddTriangle(1, 2, 5);
            // Lower shard: p5 -> p2 -> p4 and p2 -> p3 -> p4
            vh.AddTriangle(5, 2, 4);
            vh.AddTriangle(2, 3, 4);
        }

        private static void AddVert(VertexHelper vh, Vector2 pos, Color32 col)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = pos;
            v.color = col;
            vh.AddVert(v);
        }
    }
}
