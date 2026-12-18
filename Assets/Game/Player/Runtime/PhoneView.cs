using DG.Tweening;
using UnityEngine;

public sealed class PhoneView : MonoBehaviour
{
    [SerializeField] private GameObject smartphone;
    [SerializeField] private PhoneHandCursor phoneHandCursor;
    [SerializeField] private CanvasGroup aimingHud;
    [SerializeField] private float showScale = 1.46f;
    [SerializeField] private float showDuration = 0.25f;
    [SerializeField] private float hideDuration = 0.2f;
    private Tween transition;
    public void Show()
    {
        transition?.Kill();
        if (smartphone == null) return;
        SetAimingHudVisible(false);
        smartphone.SetActive(true);
        smartphone.transform.localScale = Vector3.zero;
        transition = smartphone.transform.DOScale(Vector3.one * showScale, showDuration).SetEase(Ease.OutBack);
        if (phoneHandCursor != null) phoneHandCursor.gameObject.SetActive(true);
    }
    public void Hide(bool immediate)
    {
        transition?.Kill();
        if (phoneHandCursor != null) phoneHandCursor.gameObject.SetActive(false);
        if (smartphone == null || immediate)
        {
            if (smartphone != null)
                smartphone.SetActive(false);
            SetAimingHudVisible(true);
            return;
        }

        transition = smartphone.transform.DOScale(Vector3.zero, hideDuration).SetEase(Ease.InBack).OnComplete(() =>
        {
            if (smartphone != null)
                smartphone.SetActive(false);
            SetAimingHudVisible(true);
        });
    }

    private void SetAimingHudVisible(bool visible)
    {
        if (aimingHud != null)
            aimingHud.alpha = visible ? 1f : 0f;
    }

    private void OnDisable()
    {
        transition?.Kill();
        transition = null;
        SetAimingHudVisible(true);
    }
}
