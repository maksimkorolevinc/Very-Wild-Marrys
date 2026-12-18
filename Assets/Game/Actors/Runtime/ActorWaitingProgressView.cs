using UnityEngine;
using UnityEngine.UI;

namespace Actors
{
    /// <summary>
    /// Presentation-only adapter for the customer's patience bar. ActorBrain knows
    /// only progress semantics and never configures Unity UI components directly.
    /// </summary>
    public sealed class ActorWaitingProgressView : MonoBehaviour
    {
        [SerializeField] private Image bar;

        private void Awake()
        {
            ConfigureBar();
        }

        public void Show(float progress01 = 1f)
        {
            if (bar == null)
                return;

            bar.fillAmount = Mathf.Clamp01(progress01);
            bar.gameObject.SetActive(true);
        }

        public void SetProgress(float progress01)
        {
            if (bar != null)
                bar.fillAmount = Mathf.Clamp01(progress01);
        }

        public void Hide()
        {
            if (bar != null)
                bar.gameObject.SetActive(false);
        }

        private void ConfigureBar()
        {
            if (bar == null)
                return;

            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.fillOrigin = 0;
            bar.fillAmount = 1f;
            bar.gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        public void EditorConfigure(Image configuredBar)
        {
            bar = configuredBar;
            ConfigureBar();
        }
#endif
    }
}
