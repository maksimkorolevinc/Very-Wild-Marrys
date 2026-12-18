using DG.Tweening;
using GameFlow;
using Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public sealed class ActionFeedbackView : MonoBehaviour, IGameSessionFeature
{
    [SerializeField] private RectTransform popup;
    [SerializeField] private CanvasGroup group;
    [SerializeField] private ActionResultGraphic symbol;
    [SerializeField] private Graphic border, backdrop;
    [SerializeField] private TMP_Text label;
    [SerializeField] private Color successColor = new(0.31f, 1f, 0.59f);
    [SerializeField] private Color failureColor = new(1f, 0.28f, 0.32f);
    [SerializeField] private Color paperColor = new(1f, 0.969f, 0.91f);
    [SerializeField] private LocalizedText successText = new("ГОТОВО", "DONE");
    [SerializeField] private LocalizedText failureText = new("ОШИБКА", "FAILED");
    private Sequence animation;
    public int ShowCount { get; private set; }
    public ActionFeedbackResult LastResult { get; private set; }
    public bool IsVisible => group != null && group.alpha > 0f;
    private void Awake() => Clear();

    private void OnEnable() => GameLocale.Changed += RefreshLabel;

    private void RefreshLabel()
    {
        if (label != null)
            label.text = (LastResult == ActionFeedbackResult.Success ? successText : failureText).Value;
    }
    public void Show(ActionFeedbackResult result)
    {
        if (!isActiveAndEnabled || popup == null || group == null || symbol == null) return;
        animation?.Kill(); ShowCount++; LastResult = result;
        Color color = result == ActionFeedbackResult.Success ? successColor : failureColor;
        symbol.Result = result; symbol.color = color; symbol.Progress = 0f;
        if (border != null) border.color = color;
        if (backdrop != null) backdrop.color = Color.Lerp(paperColor, color, 0.10f);
        if (label != null) label.color = color;
        RefreshLabel();
        popup.localScale = Vector3.one * 0.55f; group.alpha = 1f;
        animation = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
        animation.Append(popup.DOScale(1.1f, 0.24f).SetEase(Ease.OutBack))
            .Join(DOTween.To(() => symbol.Progress, value => symbol.Progress = value, 1f, 0.22f).SetEase(Ease.OutSine))
            .Append(popup.DOScale(1f, 0.12f).SetEase(Ease.OutSine))
            .AppendInterval(0.55f)
            .Append(group.DOFade(0f, 0.22f)).Join(popup.DOScale(0.85f, 0.22f).SetEase(Ease.InSine));
    }
    public void Clear() { animation?.Kill(); animation = null; if (group != null) group.alpha = 0f; }
    public void StartSession() { Clear(); ShowCount = 0; }
    public void PauseSession() { }
    public void ResumeSession() { }
    public void StopSession() => Clear();
    private void OnDisable()
    {
        GameLocale.Changed -= RefreshLabel;
        Clear();
    }
    private void OnDestroy() => Clear();
}
