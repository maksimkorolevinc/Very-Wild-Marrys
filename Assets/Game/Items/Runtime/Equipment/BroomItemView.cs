using Interaction;
using DG.Tweening;
using UnityEngine;
using VContainer;
public sealed class BroomItemView : MonoBehaviour, IEquippedItemView, IItemUseFeedback, IItemPauseView, ICleaningUseFeedback
{
    [SerializeField] private GameObject broomStick;
    [SerializeField] private string attackTrigger = "Attack";
    [SerializeField] private Transform sweepPivot;
    [SerializeField] private Vector3 sweepOffset = new(0f, -0.025f, 0.18f);
    [SerializeField, Min(0.1f)] private float sweepSeconds = 0.3f;
    private Animator animator;
    private float speed = 1f;
    private Vector3 restPosition;
    private Tween sweep;
    private bool cleaning;
    private CleaningProgressView progress;
    [Inject] public void Construct(CleaningProgressView progressView) => progress = progressView;
    private void Awake()
    {
        if (broomStick != null) animator = broomStick.GetComponent<Animator>();
        if (sweepPivot != null) restPosition = sweepPivot.localPosition;
    }
    public void ShowEquipped() { if (broomStick != null) broomStick.SetActive(true); }
    public void HideEquipped() { CancelPresentation(); if (broomStick != null) broomStick.SetActive(false); }
    public void CancelPresentation() { StopSweep(); progress?.Release(this); if (animator != null) { animator.speed = speed; animator.Rebind(); } }
    public void PlayUseFeedback() => animator?.SetTrigger(attackTrigger);
    public void SetPaused(bool paused)
    {
        if (animator != null) animator.speed = paused ? 0f : speed;
        if (paused) sweep?.Pause(); else sweep?.Play();
    }
    public void ShowCleaning(bool targetAvailable, bool isCleaning, float amount)
    {
        progress?.Show(this, targetAvailable, isCleaning, amount);
        if (isCleaning == cleaning) return;
        if (!isCleaning) { StopSweep(); return; }
        cleaning = true;
        if (sweepPivot != null) sweep = sweepPivot.DOLocalMove(restPosition + sweepOffset, sweepSeconds)
            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }
    private void StopSweep() { sweep?.Kill(); sweep = null; cleaning = false; if (sweepPivot != null) sweepPivot.localPosition = restPosition; }
    private void OnDisable() { StopSweep(); progress?.Release(this); }
}
