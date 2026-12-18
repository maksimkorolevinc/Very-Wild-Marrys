using DG.Tweening;
using Interaction;
using UnityEngine;
using VContainer;

/// <summary>
/// Scanner presentation only. Scan rules live in ScanUseStrategy.
/// </summary>
public sealed class ScannerItemView : MonoBehaviour, IEquippedItemView, IItemUseFeedback, IItemPauseView, IItemReleaseView
{
    [SerializeField] private GameObject scannerModel;
    [Header("Feedback")]
    [SerializeField] private SoundData scanSound;
    [SerializeField, Range(0f, 1f)] private float scanVolume = 0.3f;
    private AudioService audioService;

    [Inject]
    public void Construct(AudioService configuredAudioService) => audioService = configuredAudioService;

    [Header("Animation")]
    [SerializeField] private float showDuration = 0.35f;
    [SerializeField] private float hideDuration = 0.25f;
    [SerializeField] private float scanPunchDuration = 0.25f;
    [SerializeField] private float scanPunchStrength = 0.15f;

    private bool isAnimating;
    private Tween currentTween;

    // Cached original transform to restore after animations
    private Vector3 _origLocalPos;
    private Quaternion _origLocalRot;
    private Vector3 _origLocalScale;

    private void Awake()
    {
        // Runtime equipment can be instantiated and equipped in the same frame,
        // so presentation must be initialized before Start.
        if (scannerModel != null)
        {
            _origLocalPos = scannerModel.transform.localPosition;
            _origLocalRot = scannerModel.transform.localRotation;
            _origLocalScale = scannerModel.transform.localScale;
            scannerModel.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        KillTween();
    }

    public void ShowEquipped()
    {
        ShowScanner();
    }

    public void HideEquipped()
    {
        HideScanner();
    }

    public void CancelPresentation()
    {
        KillTween();
        isAnimating = false;
        if (scannerModel != null && scannerModel.activeSelf)
            RestoreTransform();
    }

    // ──── Show: pop up from zero with overshoot bounce ────
    private void ShowScanner()
    {
        if (scannerModel == null) return;

        KillTween();
        isAnimating = true;

        scannerModel.transform.localScale = Vector3.zero;
        scannerModel.transform.localPosition = _origLocalPos;
        scannerModel.transform.localRotation = _origLocalRot * Quaternion.Euler(0f, 0f, -30f);
        scannerModel.SetActive(true);

        Sequence seq = DOTween.Sequence();
        // Scale up with a fun overshoot
        seq.Append(scannerModel.transform
            .DOScale(_origLocalScale, showDuration)
            .SetEase(Ease.OutBack, 3f));
        // Twist into original rotation
        seq.Join(scannerModel.transform
            .DOLocalRotateQuaternion(_origLocalRot, showDuration)
            .SetEase(Ease.OutBack, 2f));
        // Tiny punch at the end for extra juice
        seq.Append(scannerModel.transform
            .DOPunchScale(Vector3.one * 0.08f, 0.15f, 6, 0.5f));

        seq.OnComplete(() =>
        {
            RestoreTransform();
            isAnimating = false;
        });
        currentTween = seq;
    }

    // ──── Hide: spin away and shrink ────
    private void HideScanner()
    {
        if (scannerModel == null) return;

        KillTween();
        isAnimating = true;

        Sequence seq = DOTween.Sequence();
        // Scale down with anticipation ease
        seq.Append(scannerModel.transform
            .DOScale(Vector3.zero, hideDuration)
            .SetEase(Ease.InBack, 2.5f));
        // Twist away from current rotation
        seq.Join(scannerModel.transform
            .DOLocalRotateQuaternion(_origLocalRot * Quaternion.Euler(0f, 0f, 45f), hideDuration)
            .SetEase(Ease.InBack, 2f));

        seq.OnComplete(() =>
        {
            RestoreTransform();
            scannerModel.SetActive(false);
            isAnimating = false;
        });
        currentTween = seq;
    }

    private void RestoreTransform()
    {
        if (scannerModel == null) return;
        scannerModel.transform.localPosition = _origLocalPos;
        scannerModel.transform.localRotation = _origLocalRot;
        scannerModel.transform.localScale = _origLocalScale;
    }

    public void PlayUseFeedback()
    {
        if (scannerModel != null && !isAnimating)
        {
            positionPunch?.Kill(); scalePunch?.Kill();
            positionPunch = scannerModel.transform.DOPunchPosition(
                new Vector3(0f, 0f, scanPunchStrength), scanPunchDuration, 8, 0.4f);
            scalePunch = scannerModel.transform.DOPunchScale(
                Vector3.one * 0.1f, scanPunchDuration, 6, 0.5f);
        }

        if (scanSound != null && scanSound.clip != null)
        {
            audioService?.CreateSound()
                .WithSoundData(scanSound)
                .With2D()
                .WithVolume(scanVolume)
                .Play();
        }
    }

    public float ReleaseDuration => hideDuration;
    public void SetPaused(bool paused)
    {
        if (paused) currentTween?.Pause(); else currentTween?.Play();
        if (paused) positionPunch?.Pause(); else positionPunch?.Play();
        if (paused) scalePunch?.Pause(); else scalePunch?.Play();
    }
    private Tween positionPunch, scalePunch;
    private void OnDisable() => KillTween();
    private void KillTween()
    {
        positionPunch?.Kill();
        scalePunch?.Kill();
        currentTween?.Kill();
        currentTween = null;
    }

}
