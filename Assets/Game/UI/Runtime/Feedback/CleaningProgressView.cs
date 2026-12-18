using Localization;
using TMPro;
using UnityEngine;
public sealed class CleaningProgressView : MonoBehaviour
{
    [SerializeField] private CanvasGroup prompt;
    [SerializeField] private TextMeshProUGUI promptText;
    [SerializeField] private CanvasGroup ring;
    [SerializeField] private ProgressRingGraphic progress;
    [SerializeField] private LocalizedText holdPrompt = new("Удерживайте для уборки", "Hold to Clean");
    private object owner;
    public bool IsShowingProgress => ring != null && ring.alpha > 0f;
    public float Progress => progress != null ? progress.Progress : 0f;
    private void Awake() => Hide();
    private void OnEnable()
    {
        GameLocale.Changed += RefreshPrompt;
        RefreshPrompt();
    }

    private void RefreshPrompt()
    {
        if (promptText != null) promptText.text = holdPrompt.Value;
    }
    public void Show(object source, bool available, bool cleaning, float amount)
    {
        if (!available) { Release(source); return; }
        owner = source;
        if (prompt != null) prompt.alpha = cleaning ? 0f : 1f;
        if (ring != null) ring.alpha = cleaning ? 1f : 0f;
        if (progress != null) progress.Progress = amount;
    }
    public void Release(object source) { if (!ReferenceEquals(owner, source)) return; owner = null; Hide(); }
    private void Hide() { if (prompt != null) prompt.alpha = 0f; if (ring != null) ring.alpha = 0f; }
    private void OnDisable()
    {
        GameLocale.Changed -= RefreshPrompt;
        owner = null;
        Hide();
    }
}
