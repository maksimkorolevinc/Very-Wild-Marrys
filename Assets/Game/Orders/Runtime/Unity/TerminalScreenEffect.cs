using DG.Tweening;
using UnityEngine;
namespace Infrastructure.Unity
{
    public sealed class TerminalScreenEffect : MonoBehaviour
    {
        [SerializeField] private RectTransform sweep;
        [SerializeField, Min(0.1f)] private float sweepSeconds = 4.5f;
        private Tween animation;
        private float phase;
        private void OnEnable()
        {
            if (sweep == null) return;
            phase = 0f;
            animation = DOTween.To(() => phase, value => phase = value, 1f, sweepSeconds)
                .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
        }
        private void LateUpdate()
        {
            if (sweep == null || sweep.parent is not RectTransform area) return;
            sweep.anchoredPosition = new(0f, (0.5f - phase) * area.rect.height);
        }
        private void OnDisable() { animation?.Kill(); animation = null; }
    }
}
