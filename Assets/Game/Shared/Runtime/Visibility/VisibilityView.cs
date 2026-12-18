using DG.Tweening;
using UnityEngine;
namespace GamePresentation
{
    public sealed class VisibilityView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private VisibilityAnimation animation;
        private bool visible;
        private bool initialized;
        private Tween transition;
        public void SetVisible(bool value, bool immediate = false)
        {
            if (canvasGroup == null || initialized && visible == value && !immediate) return;
            initialized = true; visible = value; transition?.Kill(); transition = null;
            if (!immediate && animation != null) transition = animation.Play(canvasGroup, value)?.SetLink(gameObject, LinkBehaviour.KillOnDestroy);
            else canvasGroup.alpha = value ? 1f : 0f;
        }
        private void OnDisable()
        {
            transition?.Kill(); transition = null; visible = false; initialized = false;
            if (canvasGroup != null) canvasGroup.alpha = 0f;
        }
        private void OnDestroy() { transition?.Kill(); transition = null; }
    }
}
