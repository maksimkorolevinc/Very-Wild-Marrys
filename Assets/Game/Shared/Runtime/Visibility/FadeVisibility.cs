using DG.Tweening;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Presentation/Fade")]
public sealed class FadeVisibility : VisibilityAnimation
{
    [SerializeField, Min(0f)] private float duration = 0.5f;
    [SerializeField] private bool useUnscaledTime = true;
    public override Tween Play(CanvasGroup target, bool visible) => target.DOFade(visible ? 1f : 0f, duration).SetUpdate(useUnscaledTime);
}
