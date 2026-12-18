using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public sealed class StressBarView : MonoBehaviour
{
    [SerializeField] private PlayerStress source;
    [SerializeField] private Image stressBar;
    [SerializeField] private Color emptyStressColor = new(0.847f, 0.416f, 0.369f, 1f);
    [SerializeField] private Color fullStressColor = new(0.847f, 0.69f, 0.267f, 1f);
    [SerializeField] private CanvasGroup stressCG;
    private Vector2 fullSize, originalPosition;
    private RectTransform bar;
    private bool initialized, visible;
    private Tween visibility;
    public void Initialize()
    {
        if (initialized || stressBar == null) return;
        initialized = true;
        stressBar.type = Image.Type.Simple;
        bar = stressBar.rectTransform;
        fullSize = bar.sizeDelta;
        originalPosition = bar.anchoredPosition;
    }
    private void LateUpdate()
    {
        if (source == null) return;
        Refresh(source.CurrentStress / source.MaxStress);
        bool next = source.IsStressActive;
        if (visible == next || stressCG == null) return;
        visible = next;
        visibility?.Kill();
        visibility = stressCG.DOFade(next ? 1f : 0f, 0.5f);
    }
    public void Refresh(float percent)
    {
        Initialize();
        if (bar == null) return;
        percent = Mathf.Clamp01(percent);
        bar.sizeDelta = new Vector2(fullSize.x * percent, fullSize.y);
        bar.anchoredPosition = originalPosition - new Vector2(fullSize.x * (1f - percent) * 0.5f, 0f);
        stressBar.color = Color.Lerp(fullStressColor, emptyStressColor, percent);
    }
    private void OnDisable() { visibility?.Kill(); visibility = null; }
}
