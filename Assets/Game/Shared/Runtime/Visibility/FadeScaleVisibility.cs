using DG.Tweening;
using UnityEngine;
[CreateAssetMenu(menuName = "Game/Presentation/Fade And Scale")]
public sealed class FadeScaleVisibility : VisibilityAnimation
{
    [SerializeField, Min(0f)] private float duration = 0.2f;
    [SerializeField] private float hiddenScale = 0.5f;
    public override Tween Play(CanvasGroup target, bool visible)
    {
        if (visible) target.transform.localScale = Vector3.one * hiddenScale;
        return DOTween.Sequence().Append(target.DOFade(visible ? 1f : 0f, duration))
            .Join(target.transform.DOScale(visible ? 1f : hiddenScale, duration).SetEase(visible ? Ease.OutBack : Ease.InBack));
    }
}
